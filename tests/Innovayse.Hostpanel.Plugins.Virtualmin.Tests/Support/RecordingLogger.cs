using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>
/// A logger that writes each line, with its exception, into a list a test can search for a leaked secret.
/// </summary>
internal sealed class RecordingLogger : ILogger
{
    /// <summary>The list every logger of one factory writes to.</summary>
    private readonly List<string> _lines;

    /// <summary>Initializes the logger.</summary>
    /// <param name="lines">The list to write to.</param>
    public RecordingLogger(List<string> lines)
    {
        _lines = lines;
    }

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        _lines.Add($"{logLevel}: {formatter(state, exception)} {exception}");
    }
}
