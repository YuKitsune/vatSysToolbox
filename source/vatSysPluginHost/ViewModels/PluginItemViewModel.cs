using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using vatSysToolbox;

namespace vatSysPluginHost.ViewModels;

/// <summary>
/// A plugin in the list of the Plugin Manager, and its details and controls.
/// </summary>
public partial class PluginItemViewModel : ObservableObject
{
    readonly PluginHostLoader _loader = null!;
    readonly IErrorWindow _errorWindow = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StateText))]
    [NotifyPropertyChangedFor(nameof(EnableOrDisableText))]
    PluginState state;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EnableOrDisableCommand))]
    bool canEnableOrDisable;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UnloadCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReloadCommand))]
    bool canUnloadOrReload;

    // Tells the user why the plugin cannot be enabled, or null if it can be enabled
    [ObservableProperty] string? enableBlockedReason;

    // Example data for the XAML designer. Do not use at runtime.
    public PluginItemViewModel(string name, string developer, string id, string version, string assemblyPath, PluginState state)
    {
        Name = name;
        Developer = developer;
        Id = id;
        Version = version;
        AssemblyPath = assemblyPath;
        State = state;
    }

    internal PluginItemViewModel(LoadedPlugin plugin, PluginHostLoader loader, IErrorWindow errorWindow)
    {
        Plugin = plugin;
        _loader = loader;
        _errorWindow = errorWindow;

        Name = plugin.Name;
        Developer = plugin.Developer ?? "Unknown";
        Id = plugin.Id;
        Version = plugin.Version ?? "Unknown";
        AssemblyPath = plugin.AssemblyPath;
        Refresh();
    }

    internal LoadedPlugin Plugin { get; } = null!;

    public string Name { get; }

    public string Developer { get; }

    public string Id { get; }

    public string Version { get; }

    public string AssemblyPath { get; }

    public string StateText => State switch
    {
        PluginState.Stopped => "Disabled",
        PluginState.Starting => "Enabling...",
        PluginState.Running => "Enabled",
        PluginState.Stopping => "Disabling...",
        PluginState.Failed => "Failed",
        _ => State.ToString()
    };

    public string EnableOrDisableText => State is PluginState.Running or PluginState.Stopping ? "Disable" : "Enable";

    /// <summary>
    /// Gets the state from the plugin. The state of the other plugins with the same ID also changes
    /// <see cref="CanEnableOrDisable"/>.
    /// </summary>
    public void Refresh()
    {
        State = Plugin.State;
        CanEnableOrDisable = State == PluginState.Running || _loader.CanStart(Plugin);
        CanUnloadOrReload = State is PluginState.Stopped or PluginState.Running or PluginState.Failed;
        EnableBlockedReason = State is PluginState.Stopped or PluginState.Failed && _loader.IsAnotherBuildActive(Plugin)
            ? "Another build of this plugin is enabled. Disable it first."
            : null;
    }

    [RelayCommand(CanExecute = nameof(CanEnableOrDisable))]
    async Task EnableOrDisable()
    {
        // An exception that is not caught on the UI thread stops vatSys.
        try
        {
            if (State == PluginState.Running)
            {
                await _loader.Stop(Plugin);
            }
            else
            {
                await _loader.Start(Plugin);
            }
        }
        catch (Exception ex)
        {
            _errorWindow.Show(ex.Message);
        }
    }

    // The loader removes the plugin from the list. The Plugin Manager then removes this item.
    [RelayCommand(CanExecute = nameof(CanUnloadOrReload))]
    async Task Unload()
    {
        try
        {
            await _loader.Unload(Plugin);
        }
        catch (Exception ex)
        {
            _errorWindow.Show($"Cannot unload {Name}: {ex.Message}");
        }
    }

    // The loader puts the new build in the place of this plugin. The Plugin Manager then replaces this item.
    [RelayCommand(CanExecute = nameof(CanUnloadOrReload))]
    async Task Reload()
    {
        try
        {
            await _loader.Reload(Plugin);
        }
        catch (Exception ex)
        {
            _errorWindow.Show($"Cannot reload {Name}: {ex.Message}");
        }
    }
}
