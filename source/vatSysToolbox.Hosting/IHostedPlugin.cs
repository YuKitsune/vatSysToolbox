using Microsoft.Extensions.DependencyInjection;

namespace vatSysToolbox.Hosting;

/// <summary>
/// A plugin that the vatSys Plugin Host starts and stops while vatSys runs. Mark the class with
/// <see cref="HostedPluginAttribute"/>. The class must have a public constructor that has no parameters.
/// </summary>
/// <remarks>
/// <para>
/// Each start uses a new instance of the class and a new service collection. The plugin host calls the methods in this
/// sequence: <see cref="ConfigurePlugin"/>, <see cref="StartAsync"/>, and then <see cref="StopAsync"/>. After the
/// stop, the plugin host disposes the service provider.
/// </para>
/// <para>
/// The old assembly stays in memory until vatSys closes. Thus, <see cref="StopAsync"/> must undo all that
/// <see cref="StartAsync"/> did: close the windows, remove the menu items, remove the Harmony patches, and unsubscribe
/// from the static events. If it does not, the old build continues to run at the same time as the new build.
/// </para>
/// <para>
/// The plugin host calls the methods on the vatSys UI thread. The continuations after <c>await</c> also run on the UI
/// thread, unless you use <c>ConfigureAwait(false)</c>.
/// </para>
/// </remarks>
public interface IHostedPlugin
{
    /// <summary>
    /// Adds the services of the plugin. The service collection already contains the logging services (the logs show
    /// in the Plugin Manager), <see cref="IErrorReporter"/>, and <see cref="HostedPluginContext"/>.
    /// </summary>
    /// <param name="services">The service collection to add the services to.</param>
    void ConfigurePlugin(IServiceCollection services);

    /// <summary>
    /// Starts the plugin.
    /// </summary>
    /// <param name="serviceProvider">The services from <see cref="ConfigurePlugin"/>.</param>
    /// <param name="cancellationToken">Cancelled when the start takes too long.</param>
    Task StartAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken);

    /// <summary>
    /// Stops the plugin, and undoes all that <see cref="StartAsync"/> did.
    /// </summary>
    /// <param name="serviceProvider">The services from <see cref="ConfigurePlugin"/>.</param>
    /// <param name="cancellationToken">Cancelled when the stop takes too long.</param>
    Task StopAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken);
}
