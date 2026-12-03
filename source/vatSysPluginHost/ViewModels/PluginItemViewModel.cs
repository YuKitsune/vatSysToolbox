using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using vatSysToolbox;

namespace vatSysPluginHost.ViewModels;

/// <summary>
/// A plugin in the list of the Plugin Manager.
/// </summary>
public partial class PluginItemViewModel : ObservableObject
{
    readonly PluginHostLoader _loader = null!;
    readonly IErrorReporter _errorReporter = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartOrStopText))]
    PluginState state;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartOrStopCommand))]
    bool canStartOrStop;

    // Example data for the XAML designer. Do not use at runtime.
    public PluginItemViewModel(string id, string version, string fileName, PluginState state)
    {
        Id = id;
        Version = version;
        FileName = fileName;
        AssemblyPath = fileName;
        State = state;
    }

    internal PluginItemViewModel(LoadedPlugin plugin, PluginHostLoader loader, IErrorReporter errorReporter)
    {
        Plugin = plugin;
        _loader = loader;
        _errorReporter = errorReporter;

        Id = plugin.Id;
        Version = plugin.Version ?? string.Empty;
        FileName = Path.GetFileName(plugin.AssemblyPath);
        AssemblyPath = plugin.AssemblyPath;
        Refresh();
    }

    internal LoadedPlugin Plugin { get; } = null!;

    public string Id { get; }

    public string Version { get; }

    public string FileName { get; }

    public string AssemblyPath { get; }

    public string StartOrStopText => State == PluginState.Stopped ? "Start" : "Stop";

    /// <summary>
    /// Gets the state from the plugin. The state of the other plugins with the same ID also changes
    /// <see cref="CanStartOrStop"/>.
    /// </summary>
    public void Refresh()
    {
        State = Plugin.State;
        CanStartOrStop = State == PluginState.Running || _loader.CanStart(Plugin);
    }

    [RelayCommand(CanExecute = nameof(CanStartOrStop))]
    async Task StartOrStop()
    {
        // An exception that is not caught on the UI thread stops vatSys.
        try
        {
            if (State == PluginState.Stopped)
            {
                await _loader.Start(Plugin);
            }
            else
            {
                await _loader.Stop(Plugin);
            }
        }
        catch (Exception ex)
        {
            _errorReporter.ReportError(ex);
        }
    }
}
