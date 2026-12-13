using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Represents the result of a definitive command status observation from a state store.
/// </summary>
/// <param name="Outcome">The observation outcome distinguishing present, absent, and failed reads.</param>
/// <param name="Record">The observed status record when <paramref name="Outcome"/> is <see cref="CommandStatusObservationOutcome.Found"/>.</param>
/// <param name="ETag">The opaque entity tag observed alongside <paramref name="Record"/> when available.</param>
public sealed record CommandStatusObservation(
    CommandStatusObservationOutcome Outcome,
    CommandStatusRecord? Record = null,
    string? ETag = null)
{
    /// <summary>
    /// Gets a value indicating whether the store produced a definitive observation
    /// (<see cref="CommandStatusObservationOutcome.Found"/> with a non-null record, or
    /// <see cref="CommandStatusObservationOutcome.NotFound"/> with no record and no entity tag).
    /// </summary>
    public bool IsDefinitive
        => (Outcome == CommandStatusObservationOutcome.Found && Record is not null)
            || (Outcome == CommandStatusObservationOutcome.NotFound && Record is null && string.IsNullOrEmpty(ETag));

    /// <summary>Creates an observation representing a definitively present status record.</summary>
    /// <param name="record">The observed status record.</param>
    /// <param name="etag">The opaque entity tag associated with the observed record, if supplied by the state store.</param>
    /// <returns>A <see cref="CommandStatusObservationOutcome.Found"/> observation.</returns>
    public static CommandStatusObservation Found(CommandStatusRecord record, string? etag = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(
            CommandStatusObservationOutcome.Found,
            record,
            string.IsNullOrWhiteSpace(etag) ? null : etag);
    }

    /// <summary>Creates an observation representing a definitively absent status key.</summary>
    /// <returns>A <see cref="CommandStatusObservationOutcome.NotFound"/> observation.</returns>
    public static CommandStatusObservation NotFound()
        => new(CommandStatusObservationOutcome.NotFound);

    /// <summary>Creates an observation representing a non-definitive failed read.</summary>
    /// <returns>A <see cref="CommandStatusObservationOutcome.ReadFailed"/> observation.</returns>
    public static CommandStatusObservation ReadFailed()
        => new(CommandStatusObservationOutcome.ReadFailed);
}
