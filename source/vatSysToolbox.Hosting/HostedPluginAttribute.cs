namespace vatSysToolbox.Hosting;

/// <summary>
/// Tells the vatSys Plugin Host to load this class. The class must implement <see cref="IHostedPlugin"/>, and it must
/// have a public constructor that has no parameters.
/// </summary>
/// <remarks>
/// The plugin host finds this attribute by its full name, and reads the ID from the constructor argument. Do not
/// change the full name of this attribute, or the parameters of its constructor.
/// </remarks>
/// <param name="id">
/// Identifies the plugin. Use a reverse DNS name (for example, <c>dev.example.my-plugin</c>). The plugin host can load
/// many builds of a plugin with the same ID, but only one of them can run at a time.
/// </param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class HostedPluginAttribute(string id) : Attribute
{
    /// <summary>
    /// Identifies the plugin.
    /// </summary>
    public string Id { get; } = id;
}
