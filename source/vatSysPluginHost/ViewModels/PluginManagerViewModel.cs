using System.Collections.ObjectModel;
using System.Windows.Forms;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using vatSysToolbox;
using Clipboard = System.Windows.Clipboard;

namespace vatSysPluginHost.ViewModels;

/// <summary>
/// The list of the loaded plugins, and the details and the log of the selected plugin.
/// </summary>
/// <remarks>
/// Make this class on the UI thread.
/// </remarks>
public partial class PluginManagerViewModel : ObservableObject, IDisposable
{
    // The plugins can write logs on all threads. If each entry posted to the UI thread, a plugin that writes many logs
    // could fill the message queue of the UI thread. Thus, the view model gets the new entries at an interval.
    static readonly TimeSpan LogRefreshInterval = TimeSpan.FromMilliseconds(500);

    readonly PluginHostLoader _loader = null!;
    readonly IErrorWindow _errorWindow = null!;
    readonly DispatcherTimer _logRefreshTimer = null!;

    // The index of the next entry to get from the log of the selected plugin
    long _nextLogIndex;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearLogCommand))]
    PluginItemViewModel? selectedPlugin;

    [ObservableProperty] LogLevel minimumLogLevel = LogLevel.Information;

    public ObservableCollection<PluginItemViewModel> Plugins { get; } = [];

    /// <summary>
    /// The entries in the log of the selected plugin that have <see cref="MinimumLogLevel"/> or a higher level.
    /// </summary>
    public ObservableCollection<LogEntry> LogEntries { get; } = [];

    public IReadOnlyList<LogLevel> LogLevels { get; } =
    [
        LogLevel.Trace,
        LogLevel.Debug,
        LogLevel.Information,
        LogLevel.Warning,
        LogLevel.Error,
        LogLevel.Critical
    ];

    // Example data for the XAML designer. Do not use at runtime.
    public PluginManagerViewModel()
    {
        Plugins.Add(new PluginItemViewModel("My Plugin", "Example Developer", "dev.example.my-plugin", "1.2.0", @"C:\Plugins\MyPlugin.dll", PluginState.Stopped));
        Plugins.Add(new PluginItemViewModel("My Plugin", "Example Developer", "dev.example.my-plugin", "1.3.0-beta", @"C:\Dev\MyPlugin.dll", PluginState.Running));
        Plugins.Add(new PluginItemViewModel("Other Plugin", "Unknown", "dev.example.other-plugin", "0.1.0", @"C:\Plugins\OtherPlugin.dll", PluginState.Failed));
        SelectedPlugin = Plugins[1];
        LogEntries.Add(new LogEntry(DateTimeOffset.UtcNow, LogLevel.Information, "PluginHost", "Started", null));
        LogEntries.Add(new LogEntry(DateTimeOffset.UtcNow, LogLevel.Warning, "MyPlugin.Plugin", "Cannot find the menu item", null));
    }

    internal PluginManagerViewModel(PluginHostLoader loader, IErrorWindow errorWindow)
    {
        _loader = loader;
        _errorWindow = errorWindow;

        SyncPlugins();
        _loader.Changed += OnLoaderChanged;

        _logRefreshTimer = new DispatcherTimer { Interval = LogRefreshInterval };
        _logRefreshTimer.Tick += (_, _) => AddNewLogEntries();
        _logRefreshTimer.Start();
    }

    // The loader raises the event on the UI thread
    void OnLoaderChanged(object sender, EventArgs e) => SyncPlugins();

    // Makes the items the same as the plugins of the loader, in the same sequence. A change to one plugin can change if
    // the plugins with the same ID can start, thus refresh all the items.
    void SyncPlugins()
    {
        var selectedIndex = SelectedPlugin is null ? -1 : Plugins.IndexOf(SelectedPlugin);

        for (var i = Plugins.Count - 1; i >= 0; i--)
        {
            if (!_loader.Plugins.Contains(Plugins[i].Plugin))
                Plugins.RemoveAt(i);
        }

        for (var i = 0; i < _loader.Plugins.Count; i++)
        {
            if (i >= Plugins.Count || Plugins[i].Plugin != _loader.Plugins[i])
                Plugins.Insert(i, new PluginItemViewModel(_loader.Plugins[i], _loader, _errorWindow));
        }

        foreach (var plugin in Plugins)
            plugin.Refresh();

        // If the selected plugin was unloaded, select the plugin in its place. After a reload, this is the new build.
        if (SelectedPlugin is not null && Plugins.Contains(SelectedPlugin))
            return;

        SelectedPlugin = selectedIndex < 0 || Plugins.Count == 0
            ? null
            : Plugins[Math.Min(selectedIndex, Plugins.Count - 1)];
    }

    partial void OnSelectedPluginChanged(PluginItemViewModel? value) => ResetLogEntries();

    partial void OnMinimumLogLevelChanged(LogLevel value) => ResetLogEntries();

    void ResetLogEntries()
    {
        LogEntries.Clear();
        _nextLogIndex = 0;
        AddNewLogEntries();
    }

    void AddNewLogEntries()
    {
        if (SelectedPlugin is null)
            return;

        var (entries, nextIndex) = SelectedPlugin.Plugin.Log.GetEntries(_nextLogIndex);
        _nextLogIndex = nextIndex;

        foreach (var entry in entries.Where(e => e.Level >= MinimumLogLevel))
            LogEntries.Add(entry);

        // Keep the same number of entries as the log
        while (LogEntries.Count > PluginLog.MaxEntries)
            LogEntries.RemoveAt(0);
    }

    [RelayCommand]
    void AddPlugin()
    {
        // An exception that is not caught on the UI thread stops vatSys.
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Add Plugin",
                Filter = "Plugin assemblies (*.dll)|*.dll",
                CheckFileExists = true
            };

            if (dialog.ShowDialog() != DialogResult.OK)
                return;

            // The loader raises Changed, and SyncPlugins adds the items
            var newPlugins = _loader.Load(dialog.FileName);
            SelectedPlugin = Plugins.First(p => p.Plugin == newPlugins[0]);
        }
        catch (Exception ex)
        {
            _errorWindow.Show($"Cannot add the plugin: {ex.Message}");
        }
    }

    bool CanClearLog() => SelectedPlugin is not null;

    [RelayCommand(CanExecute = nameof(CanClearLog))]
    void ClearLog()
    {
        SelectedPlugin?.Plugin.Log.Clear();
        LogEntries.Clear();
    }

    // Copies the entries that show
    [RelayCommand]
    void CopyLog()
    {
        if (LogEntries.Count == 0)
            return;

        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, LogEntries.Select(e => e.Text)));
        }
        catch (Exception ex)
        {
            // Another application can lock the clipboard
            _errorWindow.Show($"Cannot copy the log: {ex.Message}");
        }
    }

    public void Dispose()
    {
        _loader.Changed -= OnLoaderChanged;
        _logRefreshTimer.Stop();
    }
}
