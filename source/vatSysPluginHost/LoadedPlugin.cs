using System.Reflection;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;

namespace vatSysPluginHost;

public enum PluginState
{
    Stopped,
    Starting,
    Running,
    Stopping,

    /// <summary>
    /// The last start failed. The plugin host stopped the plugin, so that the stop can undo the part of the start that
    /// was done.
    /// </summary>
    Failed
}

/// <summary>
/// A hosted plugin that the plugin host loaded. <see cref="PluginHostLoader"/> starts and stops it.
/// </summary>
/// <remarks>
/// Each plugin merges its own copy of the toolbox. In .NET, the identity of a type includes the assembly that contains
/// it, thus the plugin host cannot cast to the types of the plugin. This class calls the
/// <c>vatSysToolbox.Hosting.HostedPluginRunner</c> of the plugin with reflection. The runner uses only .NET Framework
/// types (<see cref="Task"/>, <see cref="CancellationToken"/>, <see cref="Type"/>, <see cref="Action"/>), and vatSys
/// loads these one time for all the plugins.
/// </remarks>
sealed class LoadedPlugin
{
    // Do not change these names. They are the contract with all the copies of vatSysToolbox.Hosting.
    public const string AttributeTypeName = "vatSysToolbox.Hosting.HostedPluginAttribute";
    public const string InterfaceTypeName = "vatSysToolbox.Hosting.IHostedPlugin";
    const string RunnerTypeName = "vatSysToolbox.Hosting.HostedPluginRunner";
    const string StartMethodName = "StartAsync";
    const string StopMethodName = "StopAsync";

    readonly object _runner;
    readonly MethodInfo _startMethod;
    readonly MethodInfo _stopMethod;

    /// <param name="pluginType">The class that has the attribute.</param>
    /// <param name="id">The ID from the attribute.</param>
    /// <param name="name">The name from the attribute, or <c>null</c> if the attribute has no name.</param>
    /// <param name="developer">The developer from the attribute, or <c>null</c> if the attribute has no developer.</param>
    /// <param name="assemblyPath">The full path of the plugin assembly.</param>
    /// <param name="version">The version of the plugin, or <c>null</c> if it is not known.</param>
    /// <exception cref="InvalidOperationException">The class does not implement the interface, or the runner is not found.</exception>
    public LoadedPlugin(Type pluginType, string id, string? name, string? developer, string assemblyPath, string? version)
    {
        Id = id;
        Name = string.IsNullOrWhiteSpace(name) ? id : name!;
        Developer = developer;
        TypeName = pluginType.FullName;
        AssemblyPath = assemblyPath;
        Version = version;

        var pluginInterface = pluginType.GetInterfaces().FirstOrDefault(i => i.FullName == InterfaceTypeName)
            ?? throw new InvalidOperationException(
                $"The class {pluginType.FullName} has the attribute {AttributeTypeName}, but it does not implement {InterfaceTypeName}");

        // The runner is in the same assembly as the interface. This is the plugin assembly if the plugin merges
        // vatSysToolbox.Hosting, or vatSysToolbox.Hosting.dll if it does not.
        var runnerType = pluginInterface.Assembly.GetType(RunnerTypeName)
            ?? throw new InvalidOperationException($"Cannot find {RunnerTypeName} in {pluginInterface.Assembly.FullName}");

        Action<int, string, string, Exception?> log = (level, category, message, exception) =>
            Log.Add((LogLevel)level, category, message, exception);

        _runner = Invoke(() => Activator.CreateInstance(runnerType, pluginType, id, assemblyPath, log));
        _startMethod = GetMethod(runnerType, StartMethodName);
        _stopMethod = GetMethod(runnerType, StopMethodName);
    }

    /// <summary>
    /// The ID from the attribute. Only one plugin with the same ID can run at a time.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// The name from the attribute, or the ID if the attribute has no name.
    /// </summary>
    public string Name { get; }

    public string? Developer { get; }

    /// <summary>
    /// The full name of the class that has the attribute. A reload finds the same class in the new build with it.
    /// </summary>
    public string TypeName { get; }

    public string AssemblyPath { get; }

    public string? Version { get; }

    public PluginLog Log { get; } = new();

    /// <summary>
    /// Only <see cref="PluginHostLoader"/> changes the state, on the UI thread.
    /// </summary>
    public PluginState State { get; set; } = PluginState.Stopped;

    /// <summary>
    /// <c>true</c> if the plugin runs, starts, or stops.
    /// </summary>
    public bool IsActive => State is PluginState.Starting or PluginState.Running or PluginState.Stopping;

    public Task StartAsync(CancellationToken cancellationToken) =>
        Invoke(() => (Task)_startMethod.Invoke(_runner, [cancellationToken]));

    public Task StopAsync(CancellationToken cancellationToken) =>
        Invoke(() => (Task)_stopMethod.Invoke(_runner, [cancellationToken]));

    static MethodInfo GetMethod(Type runnerType, string methodName)
    {
        var method = runnerType.GetMethod(methodName, [typeof(CancellationToken)]);
        if (method is null || method.ReturnType != typeof(Task))
        {
            throw new InvalidOperationException(
                $"The class {runnerType.AssemblyQualifiedName} does not have the method Task {methodName}(CancellationToken)");
        }

        return method;
    }

    static T Invoke<T>(Func<T> invoke)
    {
        try
        {
            return invoke();
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            // Show the exception from the plugin, and not the exception from reflection
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}
