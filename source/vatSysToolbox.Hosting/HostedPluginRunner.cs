using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace vatSysToolbox.Hosting;

/// <summary>
/// Starts and stops one <see cref="IHostedPlugin"/> for the vatSys Plugin Host. Do not use this class in a plugin.
/// </summary>
/// <remarks>
/// <para>
/// Each plugin merges its own copy of the toolbox and of <c>Microsoft.Extensions.DependencyInjection</c>. In .NET,
/// the identity of a type includes the assembly that contains it. Thus, the plugin host cannot give its own
/// <c>IServiceCollection</c> to the plugin. The plugin host makes this class from the copy of the toolbox that the
/// plugin uses, and gives it only .NET Framework types. This class then prepares the service collection with the types
/// of the plugin.
/// </para>
/// <para>
/// The plugin host finds this class, its constructor, and its methods by their names. Do not change the full name of
/// this class, the parameters of its constructor, or the names and the parameters of its methods.
/// </para>
/// </remarks>
public sealed class HostedPluginRunner
{
    readonly Type _pluginType;
    readonly string _id;
    readonly string _assemblyPath;
    readonly Action<int, string, string, Exception?> _log;

    IHostedPlugin? _plugin;
    ServiceProvider? _serviceProvider;

    /// <param name="pluginType">The class that implements <see cref="IHostedPlugin"/>.</param>
    /// <param name="id">The ID from <see cref="HostedPluginAttribute"/>.</param>
    /// <param name="assemblyPath">The full path of the file that the plugin host loaded the assembly from.</param>
    /// <param name="log">
    /// Gets the logs of the plugin: the <c>LogLevel</c> as an integer, the category, the message, and the exception.
    /// </param>
    public HostedPluginRunner(Type pluginType, string id, string assemblyPath, Action<int, string, string, Exception?> log)
    {
        _pluginType = pluginType;
        _id = id;
        _assemblyPath = assemblyPath;
        _log = log;
    }

    /// <summary>
    /// Makes a new instance of the plugin and its services, and starts the plugin.
    /// </summary>
    /// <exception cref="InvalidOperationException">The plugin is already started.</exception>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_plugin is not null)
            throw new InvalidOperationException($"The plugin {_id} is already started");

        var plugin = (IHostedPlugin)Activator.CreateInstance(_pluginType);

        var services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(new HostLoggerProvider(_log)))
            .AddErrorReporter(_id)
            .AddSingleton(new HostedPluginContext(_id, _assemblyPath));

        plugin.ConfigurePlugin(services);

        // Keep the plugin before the start, so that a stop after a failed start can undo the part that was done
        _plugin = plugin;
        _serviceProvider = services.BuildServiceProvider();

        await plugin.StartAsync(_serviceProvider, cancellationToken);
    }

    /// <summary>
    /// Stops the plugin, and disposes its services. If the plugin is not started, this method does nothing.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_plugin is null || _serviceProvider is null)
            return;

        try
        {
            await _plugin.StopAsync(_serviceProvider, cancellationToken);
        }
        finally
        {
            // This also disposes the services that the plugin added (for example, the plugin messenger closes its
            // mailbox)
            await _serviceProvider.DisposeAsync();
            _plugin = null;
            _serviceProvider = null;
        }
    }
}
