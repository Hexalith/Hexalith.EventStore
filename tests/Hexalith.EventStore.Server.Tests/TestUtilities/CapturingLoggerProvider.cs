using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Server.Tests.TestUtilities;

/// <summary>
/// Captures formatted messages and structured log entries emitted by an in-process host.
/// </summary>
public sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<(EventId EventId, string Message, KeyValuePair<string, object?>[] Properties, Exception? Exception)> _entries = new();

    /// <summary>Gets the captured messages.</summary>
    public IReadOnlyCollection<string> Messages => [.. _entries.Select(entry => entry.Message)];

    /// <summary>Gets the captured messages, event IDs, structured log properties, and exceptions.</summary>
    public IReadOnlyCollection<(EventId EventId, string Message, KeyValuePair<string, object?>[] Properties, Exception? Exception)> Entries
        => [.. _entries];

    /// <summary>Clears the captured messages.</summary>
    public void Clear() => _entries.Clear();

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new CapturingLogger(_entries);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    private sealed class CapturingLogger(
        ConcurrentQueue<(EventId EventId, string Message, KeyValuePair<string, object?>[] Properties, Exception? Exception)> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            entries.Enqueue((
                eventId,
                formatter(state, exception) + (exception is null ? string.Empty : " | " + exception),
                state is IEnumerable<KeyValuePair<string, object?>> properties ? [.. properties] : [],
                exception));
        }
    }
}
