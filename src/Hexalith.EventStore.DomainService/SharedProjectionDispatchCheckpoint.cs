using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;

namespace Hexalith.EventStore.DomainService;

/// <summary>Original named dispatch carried inside the coordinator's digest-bound checkpoint.</summary>
/// <param name="DispatchId">Stable identity of the complete dispatch, including on retry.</param>
/// <param name="CatalogFingerprint">Admitted route catalog for this delivery.</param>
/// <param name="NativeProof">Native proof of the complete input cut, not of an individual event.</param>
/// <param name="Sequence">Sequence of the individual journal entry.</param>
/// <param name="Position">Envelope position of the individual journal entry.</param>
public sealed record SharedProjectionDispatchCheckpoint(string DispatchId, string CatalogFingerprint,
    NativeSourceProof NativeProof, long Sequence, long Position)
{
    /// <summary>
    /// Reads an SDK-restored delivery in a verified-dispatch fold. This checks the event
    /// binding only. Never use it to authenticate an inbound request or issue native admission.
    /// </summary>
    public static SharedProjectionDispatchCheckpoint Read(SharedProjectionDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        var checkpoint = Parse(delivery.Checkpoint);
        var request = JsonSerializer.Deserialize<ProjectionRequest>(delivery.CanonicalPayload, JsonSerializerOptions.Web);
        if (checkpoint is null || request?.Events is not [var item] || item is null
            || request.TenantId != checkpoint.NativeProof.TenantId || request.Domain != checkpoint.NativeProof.Domain
            || request.AggregateId != checkpoint.NativeProof.AggregateId
            || delivery.OwnerSequenceNumber != checkpoint.Sequence || delivery.EnvelopePosition != checkpoint.Position
            || item.SequenceNumber != checkpoint.Sequence || item.GlobalPosition != checkpoint.Position
            || (checkpoint.Sequence == checkpoint.NativeProof.HeadSequence && item.MessageId != checkpoint.DispatchId))
            throw new InvalidOperationException("The journaled event differs from its admitted dispatch.");
        return checkpoint;
    }

    /// <summary>Rejects legacy or malformed checkpoint tokens on a verified route.</summary>
    internal static SharedProjectionDispatchCheckpoint? Parse(byte[] bytes)
    {
        try
        {
            var value = JsonSerializer.Deserialize<SharedProjectionDispatchCheckpoint>(bytes, JsonSerializerOptions.Web);
            return value is { Position: > 0, Sequence: > 0, NativeProof: { Erased: false, RetainedFloor: 1 } }
                && value.Sequence <= value.NativeProof.HeadSequence && !string.IsNullOrWhiteSpace(value.DispatchId)
                && value.DispatchId == value.NativeProof.HeadMessageId && !string.IsNullOrWhiteSpace(value.CatalogFingerprint)
                ? value : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
