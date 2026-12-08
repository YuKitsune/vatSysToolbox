namespace vatSysToolbox.Hosting;

/// <summary>
/// Tells the vatSys Plugin Host to load this class. The class must implement <see cref="IHostedPlugin"/>, and it must
/// have a public constructor that has no parameters.
/// </summary>
/// <remarks>
/// The plugin host finds this attribute by its full name, and reads the ID from the constructor argument and the other
/// values from the named arguments. Do not change the full name of this attribute, the parameters of its constructor,
/// or the names of its properties.
/// </remarks>
/// <param name="id">
/// Identifies the plugin. Use a reverse DNS name (for example, <c>dev.example.my-plugin</c>). The plugin host can load
/// many builds of a plugin with the same ID, but only one of them can run at a time.
/// </param>
// TODO: Replace the named arguments with a plugin manifest. The format of the manifest is not decided yet.
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class HostedPluginAttribute(string id) : Attribute
{
    /// <summary>
    /// Identifies the plugin.
    /// </summary>
    public string Id { get; } = id;

    /// <summary>
    /// The name that the Plugin Manager shows. If <c>null</c>, the Plugin Manager shows the ID.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The person or the organisation that makes the plugin, or <c>null</c> if it is not known.
    /// </summary>
    public string? Developer { get; set; }
}
