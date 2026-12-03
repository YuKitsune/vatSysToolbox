using Microsoft.Extensions.Logging;

namespace vatSysPluginHost;

/// <summary>
/// One entry in the log of a hosted plugin.
/// </summary>
/// <param name="Time">The time in UTC.</param>
/// <param name="Level">The level of the entry.</param>
/// <param name="Category">The category. Usually the full name of the class that wrote the entry.</param>
/// <param name="Message">The message.</param>
/// <param name="Exception">The exception, or <c>null</c> if the entry has no exception.</param>
public record LogEntry(DateTimeOffset Time, LogLevel Level, string Category, string Message, Exception? Exception)
{
    public string Text
    {
        get
        {
            // The short name of the class is sufficient, and it keeps the lines short
            var shortCategory = Category.Substring(Category.LastIndexOf('.') + 1);
            var text = $"{Time:HH:mm:ss} {Level} {shortCategory}: {Message}";
            return Exception is null ? text : $"{text}{Environment.NewLine}{Exception}";
        }
    }
}

/// <summary>
/// The log of a hosted plugin. You can add entries from all threads.
/// </summary>
sealed class PluginLog
{
    readonly List<LogEntry> _entries = new();

    public void Add(LogLevel level, string category, string message, Exception? exception = null)
    {
        lock (_entries)
        {
            _entries.Add(new LogEntry(DateTimeOffset.UtcNow, level, category, message, exception));
        }
    }

    /// <summary>
    /// Gets the entries after the first <paramref name="skip"/> entries.
    /// </summary>
    public IReadOnlyList<LogEntry> GetEntries(int skip)
    {
        lock (_entries)
        {
            return skip >= _entries.Count ? [] : _entries.GetRange(skip, _entries.Count - skip);
        }
    }
}
