using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>A logger factory whose loggers all record into one list.</summary>
internal sealed class RecordingLoggerFactory : ILoggerFactory
{
    /// <summary>Gets every line any logger wrote, in order.</summary>
    public List<string> Lines { get; } = new();

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName)
    {
        return new RecordingLogger(Lines);
    }

    /// <inheritdoc/>
    public void AddProvider(ILoggerProvider provider)
    {
        // Providers are not used: the recording logger is the only sink.
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // Nothing to release.
    }
}
