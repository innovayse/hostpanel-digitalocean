using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// A logger that keeps every formatted line with its level, so a test can prove what was logged and that a secret never
/// reached a log.
/// </summary>
/// <typeparam name="T">The category type.</typeparam>
internal sealed class RecordingLogger<T> : ILogger<T>
{
    /// <summary>
    /// Gets every formatted log line, with the text of any exception appended.
    /// </summary>
    public List<string> Lines { get; } = [];

    /// <summary>
    /// Gets the formatted lines of the warnings only.
    /// </summary>
    public List<string> Warnings { get; } = [];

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
        var line = formatter(state, exception) + exception;
        Lines.Add(line);
        if (logLevel == LogLevel.Warning)
        {
            Warnings.Add(line);
        }
    }
}
