using Microsoft.Extensions.Logging;

namespace EventTicket.Tests.TestSupport;

/// <summary>
/// Records every log line's level and formatted text, so a test can assert both that a call
/// happened and - the part that matters for anything touching attendee data - that a
/// particular string never appears in what was logged.
/// </summary>
public sealed class FakeLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, formatter(state, exception)));
    }
}
