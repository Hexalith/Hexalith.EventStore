namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Describes the outcome of definitively observing a command status record in the state store.
/// </summary>
public enum CommandStatusObservationOutcome
{
    /// <summary>The status could not be definitively observed because the state store read failed.</summary>
    ReadFailed = 0,

    /// <summary>The state store definitively confirmed that no status record exists for the key.</summary>
    NotFound = 1,

    /// <summary>The state store returned an existing status record.</summary>
    Found = 2,
}
