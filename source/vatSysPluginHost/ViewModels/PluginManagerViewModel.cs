using System.Collections.ObjectModel;
using System.Windows.Forms;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using vatSysToolbox;

namespace vatSysPluginHost.ViewModels;

/// <summary>
/// The list of the loaded plugins, and the log of the selected plugin.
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
    readonly IErrorReporter _errorReporter = null!;
    readonly DispatcherTimer _logRefreshTimer = null!;

    [ObservableProperty] PluginItemViewModel? selectedPlugin;

    public ObservableCollection<PluginItemViewModel> Plugins { get; } = [];

    public ObservableCollection<LogEntry> LogEntries { get; } = [];

    // Example data for the XAML designer. Do not use at runtime.
    public PluginManagerViewModel()
    {
        Plugins.Add(new PluginItemViewModel("dev.example.my-plugin", "1.2.0", "MyPlugin.dll", PluginState.Stopped));
        Plugins.Add(new PluginItemViewModel("dev.example.my-plugin", "1.3.0-beta", "MyPlugin.dll", PluginState.Running));
        LogEntries.Add(new LogEntry(DateTimeOffset.UtcNow, Microsoft.Extensions.Logging.LogLevel.Information, "PluginHost", "Started", null));
    }

    internal PluginManagerViewModel(PluginHostLoader loader, IErrorReporter errorReporter)
    {
        _loader = loader;
        _errorReporter = errorReporter;

        foreach (var plugin in loader.Plugins)
            Plugins.Add(new PluginItemViewModel(plugin, loader, errorReporter));

        _loader.StateChanged += OnStateChanged;

        _logRefreshTimer = new DispatcherTimer { Interval = LogRefreshInterval };
        _logRefreshTimer.Tick += (_, _) => AddNewLogEntries();
        _logRefreshTimer.Start();
    }

    // The loader raises the event on the UI thread. A change to one plugin can change if the plugins with the same ID
    // can start, thus refresh all the plugins.
    void OnStateChanged(object sender, EventArgs e)
    {
        foreach (var plugin in Plugins)
            plugin.Refresh();
    }

    partial void OnSelectedPluginChanged(PluginItemViewModel? value)
    {
        LogEntries.Clear();
        AddNewLogEntries();
    }

    void AddNewLogEntries()
    {
        if (SelectedPlugin is null)
            return;

        foreach (var entry in SelectedPlugin.Plugin.Log.GetEntries(LogEntries.Count))
            LogEntries.Add(entry);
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

            var newPlugins = _loader.Load(dialog.FileName)
                .Select(plugin => new PluginItemViewModel(plugin, _loader, _errorReporter))
                .ToList();

            foreach (var plugin in newPlugins)
                Plugins.Add(plugin);

            SelectedPlugin = newPlugins.First();
        }
        catch (Exception ex)
        {
            _errorReporter.ReportError(ex, "Cannot add the plugin");
        }
    }

    public void Dispose()
    {
        _loader.StateChanged -= OnStateChanged;
        _logRefreshTimer.Stop();
    }
}
