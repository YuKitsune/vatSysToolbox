namespace vatSysToolbox.Hosting;

/// <summary>
/// Information about the hosted plugin. Get it from the service provider.
/// </summary>
/// <remarks>
/// The plugin host loads the assembly from bytes. Thus, <c>Assembly.Location</c> is empty. Use
/// <see cref="AssemblyPath"/> to find the files beside the assembly.
/// </remarks>
/// <param name="Id">The ID from <see cref="HostedPluginAttribute"/>.</param>
/// <param name="AssemblyPath">The full path of the file that the plugin host loaded the assembly from.</param>
public record HostedPluginContext(string Id, string AssemblyPath);
