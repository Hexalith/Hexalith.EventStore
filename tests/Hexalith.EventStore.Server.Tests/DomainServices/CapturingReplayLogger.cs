using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>Captures structured log entries emitted by a typed logger for assertions.</summary>
/// <typeparam name="T">The logger category type.</typeparam>
internal sealed class CapturingReplayLogger<T> : ILogger<T>
{
    private readonly List<(LogLevel Level, EventId EventId, string Message)> _entries = [];

    /// <summary>Gets captured log entries.</summary>
    internal IReadOnlyList<(LogLevel Level, EventId EventId, string Message)> Entries => _entries;

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc/>
    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
        => _entries.Add((logLevel, eventId, formatter(state, exception)));
}
