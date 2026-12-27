namespace Hexalith.EventStore.Server.Actors;

/// <summary>
/// Distinguishable outcomes from <see cref="IAggregateActor.CreateManualSnapshotAsync"/>.
/// </summary>
public enum ManualSnapshotOutcome {
    /// <summary>A fresh snapshot was staged and committed at the current stream sequence.</summary>
    Created,

    /// <summary>A snapshot already exists at the current stream sequence; no rewrite occurred.</summary>
    AlreadyCurrent,

    /// <summary>The aggregate stream does not exist.</summary>
    NotFound,

    /// <summary>An existing snapshot or rehydrated event tail could not be safely read (fail-closed).</summary>
    UnreadableProtected,

    /// <summary>An infrastructure failure occurred (state-store unavailable, etc.).</summary>
    InfrastructureFailure,
}
