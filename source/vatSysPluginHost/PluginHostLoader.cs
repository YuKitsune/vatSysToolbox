using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Extensions.Logging;
using vatSysToolbox;

namespace vatSysPluginHost;

/// <summary>
/// Loads the hosted plugins, and starts and stops them.
/// </summary>
/// <remarks>
/// <para>
/// The loader can load many builds of a plugin with the same ID (for example, to compare a change with the old build),
/// but only one of them can run at a time.
/// </para>
/// <para>
/// Call all the methods on the vatSys UI thread. The plugins start and stop on the UI thread, and the state does not
/// need a lock.
/// </para>
/// </remarks>
sealed class PluginHostLoader(IErrorWindow errorWindow)
{
    // The file beside the plugin assembly that contains the version of the plugin
    const string VersionFileName = "version.txt";

    // The category of the log entries that the loader writes to the log of a plugin
    const string LogCategory = "PluginHost";

    static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(30);
    static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(30);

    readonly List<LoadedPlugin> _plugins = new();

    /// <summary>
    /// The loaded plugins, in the sequence that they were loaded.
    /// </summary>
    public IReadOnlyList<LoadedPlugin> Plugins => _plugins;

    /// <summary>
    /// Occurs on the UI thread when a plugin is loaded or unloaded, or when the state of a plugin changes.
    /// </summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Loads the plugins in the assembly. The plugins do not start.
    /// </summary>
    /// <param name="assemblyPath">The full path of the plugin assembly.</param>
    /// <returns>A plugin for each class in the assembly that has the attribute.</returns>
    public IReadOnlyList<LoadedPlugin> Load(string assemblyPath)
    {
        var plugins = LoadAssembly(assemblyPath);
        _plugins.AddRange(plugins);
        RaiseChanged();
        return plugins;
    }

    /// <summary>
    /// Disables the plugin if it runs, and removes it from the list. The assembly stays in memory until vatSys closes.
    /// </summary>
    /// <exception cref="InvalidOperationException">The plugin starts or stops.</exception>
    public async Task Unload(LoadedPlugin plugin)
    {
        if (plugin.State is PluginState.Starting or PluginState.Stopping)
            throw new InvalidOperationException($"Cannot unload {plugin.Name} while it starts or stops");

        if (plugin.State == PluginState.Running)
            await StopPlugin(plugin);

        _plugins.Remove(plugin);
        RaiseChanged();
    }

    /// <summary>
    /// Loads the assembly of the plugin again, and puts the new build in the place of the old build. If the old build
    /// runs, the loader stops it, and then starts the new build.
    /// </summary>
    /// <returns>The new build of the plugin.</returns>
    /// <exception cref="InvalidOperationException">
    /// The plugin starts or stops, or the new build does not have the class of the plugin.
    /// </exception>
    public async Task<LoadedPlugin> Reload(LoadedPlugin plugin)
    {
        if (plugin.State is PluginState.Starting or PluginState.Stopping)
            throw new InvalidOperationException($"Cannot reload {plugin.Name} while it starts or stops");

        // Load the new build first. If it cannot load, the old build continues to run.
        var newPlugin = LoadAssembly(plugin.AssemblyPath).FirstOrDefault(p => p.TypeName == plugin.TypeName)
            ?? throw new InvalidOperationException($"{plugin.AssemblyPath} does not have the class {plugin.TypeName}");

        var wasRunning = plugin.State == PluginState.Running;
        if (wasRunning)
            await StopPlugin(plugin);

        _plugins[_plugins.IndexOf(plugin)] = newPlugin;
        RaiseChanged();

        if (wasRunning)
            await Start(newPlugin);

        return newPlugin;
    }

    // Loads the plugins in the assembly, but does not add them to the list
    List<LoadedPlugin> LoadAssembly(string assemblyPath)
    {
        var assembly = new PluginLoadContext(assemblyPath).LoadMainAssembly();
        var version = ReadVersion(assemblyPath);

        var plugins = new List<LoadedPlugin>();
        foreach (var type in assembly.GetTypes())
        {
            // Use CustomAttributeData, and not GetCustomAttribute<T>, because the attribute is a different type in
            // each copy of the toolbox
            var attribute = type.GetCustomAttributesData()
                .FirstOrDefault(a => a.AttributeType.FullName == LoadedPlugin.AttributeTypeName);
            if (attribute is null)
                continue;

            var id = (string)attribute.ConstructorArguments[0].Value;
            var name = GetNamedArgument(attribute, "Name");
            var developer = GetNamedArgument(attribute, "Developer");
            var plugin = new LoadedPlugin(type, id, name, developer, assemblyPath, version);
            plugin.Log.Add(LogLevel.Information, LogCategory, $"Loaded {type.FullName} from {assemblyPath}");
            plugins.Add(plugin);
        }

        if (plugins.Count == 0)
            throw new InvalidOperationException($"{assemblyPath} has no class with the attribute {LoadedPlugin.AttributeTypeName}");

        return plugins;
    }

    /// <summary>
    /// <c>true</c> if the plugin is stopped or failed, and no other plugin with the same ID runs.
    /// </summary>
    public bool CanStart(LoadedPlugin plugin)
    {
        return plugin.State is PluginState.Stopped or PluginState.Failed && !IsAnotherBuildActive(plugin);
    }

    /// <summary>
    /// <c>true</c> if another plugin with the same ID runs, starts, or stops.
    /// </summary>
    public bool IsAnotherBuildActive(LoadedPlugin plugin)
    {
        return _plugins.Any(p => p != plugin && p.Id == plugin.Id && p.IsActive);
    }

    /// <summary>
    /// Starts the plugin. If the start fails, the loader stops the plugin, so that the stop can undo the part of the
    /// start that was done. Then the state is <see cref="PluginState.Failed"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The plugin cannot start. See <see cref="CanStart"/>.</exception>
    public async Task Start(LoadedPlugin plugin)
    {
        if (!CanStart(plugin))
            throw new InvalidOperationException($"Cannot start {plugin.Name}. It already runs, or another build of it runs.");

        SetState(plugin, PluginState.Starting);
        try
        {
            using var timeout = new CancellationTokenSource(StartTimeout);
            await plugin.StartAsync(timeout.Token);
            plugin.Log.Add(LogLevel.Information, LogCategory, "Started");
            SetState(plugin, PluginState.Running);
        }
        catch (Exception ex)
        {
            plugin.Log.Add(LogLevel.Error, LogCategory, "Cannot start", ex);
            errorWindow.Show($"Cannot start the hosted plugin {plugin.Name}: {ex.Message}");
            await StopPlugin(plugin);
            SetState(plugin, PluginState.Failed);
        }
    }

    /// <summary>
    /// Stops the plugin. If the plugin does not run, this method does nothing.
    /// </summary>
    public async Task Stop(LoadedPlugin plugin)
    {
        if (plugin.State != PluginState.Running)
            return;

        await StopPlugin(plugin);
    }

    /// <summary>
    /// Stops all the plugins that run. This method does not wait for the plugins to stop, because vatSys closes after
    /// it.
    /// </summary>
    public void StopAll()
    {
        foreach (var plugin in _plugins.Where(p => p.State == PluginState.Running))
        {
            try
            {
                _ = plugin.StopAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                errorWindow.Show($"Cannot stop the hosted plugin {plugin.Name}: {ex.Message}");
            }
        }
    }

    async Task StopPlugin(LoadedPlugin plugin)
    {
        SetState(plugin, PluginState.Stopping);
        try
        {
            using var timeout = new CancellationTokenSource(StopTimeout);
            await plugin.StopAsync(timeout.Token);
            plugin.Log.Add(LogLevel.Information, LogCategory, "Stopped");
        }
        catch (Exception ex)
        {
            plugin.Log.Add(LogLevel.Error, LogCategory, "Cannot stop", ex);
            errorWindow.Show($"Cannot stop the hosted plugin {plugin.Name}: {ex.Message}");
        }
        finally
        {
            SetState(plugin, PluginState.Stopped);
        }
    }

    void SetState(LoadedPlugin plugin, PluginState state)
    {
        plugin.State = state;
        RaiseChanged();
    }

    void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    static string? GetNamedArgument(CustomAttributeData attribute, string name)
    {
        return attribute.NamedArguments
            .Where(a => a.MemberName == name)
            .Select(a => a.TypedValue.Value as string)
            .FirstOrDefault();
    }

    // The version is the text in version.txt beside the assembly, or the file version of the assembly
    static string? ReadVersion(string assemblyPath)
    {
        var versionFilePath = Path.Combine(Path.GetDirectoryName(assemblyPath), VersionFileName);
        if (File.Exists(versionFilePath))
        {
            var version = File.ReadAllText(versionFilePath).Trim();
            if (version.Length > 0)
                return version;
        }

        var fileVersion = FileVersionInfo.GetVersionInfo(assemblyPath).FileVersion;
        return string.IsNullOrWhiteSpace(fileVersion) ? null : fileVersion;
    }
}
