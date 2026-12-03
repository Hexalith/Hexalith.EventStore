namespace Hexalith.EventStore.Server.Governed;

/// <summary>A strongly read provider value and the exact ETag to be conditionally rewritten.</summary>
internal readonly record struct GovernedStoreValue<T>(T? Value, string? ETag) where T : class;
