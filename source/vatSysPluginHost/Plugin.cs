using System.ComponentModel.Composition;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using vatsys;
using vatsys.Plugin;
using vatSysPluginHost.ViewModels;
using vatSysPluginHost.Views;
using vatSysToolbox;
using vatSysToolbox.Windows;

namespace vatSysPluginHost;

/// <summary>
/// Loads other plugins while vatSys runs, and starts and stops them. The Plugin Manager window shows the loaded
/// plugins. See <see cref="PluginHostLoader"/>.
/// </summary>
[Export(typeof(IPlugin))]
public class Plugin : IPlugin
{
#if DEBUG
    public const string Name = "Plugin Host - Debug";
#else
    public const string Name = "Plugin Host";
#endif

    const string WindowKey = "PluginManager";
    const string WindowTitle = "Plugin Manager";

    readonly IErrorWindow _errorWindow;
    readonly WindowManager _windowManager;
    readonly PluginHostLoader _loader;

    string IPlugin.Name => Name;

    public Plugin()
    {
        DpiAwareness.EnsureDpiAwareness();

        var serviceProvider = new ServiceCollection()
            .AddLogging()
            .AddErrorWindow(Name)
            .AddWindowManager()
            .BuildServiceProvider();

        _errorWindow = serviceProvider.GetRequiredService<IErrorWindow>();
        _windowManager = serviceProvider.GetRequiredService<WindowManager>();
        _loader = new PluginHostLoader(_errorWindow);

        AddMenuItem(WindowTitle, TogglePluginManager);
        Application.ApplicationExit += OnApplicationExit;
    }

    // Adds an item to the vatSys Tools menu. The click occurs on the UI thread.
    void AddMenuItem(string text, Action click)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) =>
        {
            // An exception that is not caught on the UI thread stops vatSys.
            try
            {
                click();
            }
            catch (Exception ex)
            {
                _errorWindow.Show(ex.Message);
            }
        };

        MMI.AddCustomMenuItem(new CustomToolStripMenuItem(
            CustomToolStripMenuItemWindowType.Main,
            CustomToolStripMenuItemCategory.Tools,
            item));
    }

    // The window manager makes the view on the UI thread, thus the view model is made on the UI thread
    void TogglePluginManager()
    {
        _windowManager.Toggle(
            WindowKey,
            WindowTitle,
            _ => new PluginManager(new PluginManagerViewModel(_loader, _errorWindow)),
            new WindowOptions
            {
                Size = WindowSize.Absolute(800, 500),
                MinimumSize = new System.Windows.Size(500, 300),
                CanClose = true,
                CanMinimise = false
            });
    }

    void OnApplicationExit(object sender, EventArgs e)
    {
        // An exception that is not caught on the UI thread stops vatSys.
        try
        {
            _loader.StopAll();
        }
        catch (Exception ex)
        {
            _errorWindow.Show($"Cannot stop the hosted plugins: {ex.Message}");
        }
    }

    public void OnFDRUpdate(FDP2.FDR updated) { }

    public void OnRadarTrackUpdate(RDP.RadarTrack updated) { }
}
