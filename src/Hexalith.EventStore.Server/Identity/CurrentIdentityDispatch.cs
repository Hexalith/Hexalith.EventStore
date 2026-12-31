using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Security;
using Hexalith.EventStore.Contracts.Serialization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Server.Identity;

/// <summary>Conditional identity dispatch. No archive, status cache or ordinary command retry.
/// The authority owner must order invalidation under the same fence as append and result release.</summary>
public sealed class CurrentIdentityDispatch(IIdentityAdmissionProof verifier, TimeProvider clock)
{
    private const string Prefix = "Hexalith.Parties.Contracts.Commands.";

    /// <summary>Check admission before source access. Send only a sealed event and a fresh opaque
    /// delivery reference to persistence. A lookup never invokes the append callback.</summary>
    public async Task<string?> ExecuteAsync(CommandEnvelope delivery, Lock fence,
        Func<IdentityAdmissionEvidence, string, bool> current,
        Func<EventEnvelope[]> read,
        Func<EventEnvelope[], bool> confirmed,
        Func<CommandEnvelope, EventEnvelope[], CancellationToken, Task<DomainResult>> process,
        Func<CommandEnvelope, int, IEventPayload, bool> append,
        Func<CancellationToken, Task> beforeCommit,
        Func<CancellationToken, Task> beforeRelease,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        if (fence is null) throw new ArgumentNullException(nameof(fence));
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(confirmed);
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(append);
        ArgumentNullException.ThrowIfNull(beforeCommit);
        ArgumentNullException.ThrowIfNull(beforeRelease);
        var command = delivery with { Payload = delivery.Payload.ToArray(), Extensions = new(delivery.Extensions ?? []) };
        if (command.Domain != "party" || command.CommandType is not (Prefix + "EstablishHumanActorBinding"
            or Prefix + "RebindHumanActorBinding" or Prefix + "RevokeHumanActorBinding")
            || command.Extensions.GetValueOrDefault("identity:current-v1") is not { Length: > 0 and <= 8192 } conditions
            || command.Extensions.GetValueOrDefault(IdentityAdmissionProof.ExtensionKey) is not { } proof) return null;
        bool lookup;
        IdentityAdmissionScope scope;
        try
        {
            using var doc = JsonDocument.Parse(command.Payload, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var body = doc.RootElement;
            string? purpose = body.GetProperty("bindingPurpose").GetString();
            if (body.GetProperty("tenantId").GetString() != command.TenantId
                || body.GetProperty("partyId").GetString() != command.AggregateId
                || body.GetProperty("policyId").GetString() != "party-actor-current-v1"
                || purpose is not ("write-v1" or "receipt-v1" or "cleanup-v1" or "cleanup-receipt-v1")) return null;
            lookup = purpose is "receipt-v1" or "cleanup-receipt-v1";
            scope = new(command.TenantId, command.Domain, command.AggregateId, command.CommandType,
                command.MessageId, body.GetProperty("logicalId").GetString()!,
                IdentityAdmissionProof.Digest(command.Payload) + "." + IdentityAdmissionProof.Digest(Encoding.UTF8.GetBytes(conditions)));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException) { return null; }

        var evidence = verifier.Verify(proof, scope);
        if (evidence is null) return null;
        var last = evidence.IssuedAt;
        EventEnvelope[] source;
        byte[] prefix;
        lock (fence)
        {
            if (!Valid()) return null;
            source = read();
            if (!confirmed(source)) return null;
            prefix = JsonSerializer.SerializeToUtf8Bytes(source);
        }
        DomainResult result = await process(command, source, cancellationToken).ConfigureAwait(false);
        if (result.IsRejection || result.ResultPayload is not { } receipt || lookup && !result.IsNoOp) return null;
        int head = source.Length;
        if (!result.IsNoOp)
        {
            if (result.Events.Count != 1 || result.Events[0].GetType().FullName !=
                "Hexalith.Parties.Contracts.Events.CurrentHumanBindingChanged") return null;
            await beforeCommit(cancellationToken).ConfigureAwait(false);
            lock (fence)
            {
                if (!Valid() || !Matches(read())) return null;
                string reference = UniqueIdHelper.GenerateSortableUniqueStringId();
                var safe = new CommandEnvelope(reference, command.TenantId, command.Domain, command.AggregateId,
                    command.CommandType, [], reference, null, "current-binding", null);
                var item = result.Events[0];
                byte[] expected = JsonSerializer.SerializeToUtf8Bytes(item, item.GetType(), EventStorePayloadSerialization.Options);
                if (!Valid() || !append(safe, head, item)) return null;
                var committed = read();
                if (committed.Length != head + 1 || !confirmed(committed)
                    || !prefix.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(committed[..head]))
                    || committed[head].Metadata.SequenceNumber != head + 1
                    || committed[head].Metadata.EventTypeName != item.GetType().FullName
                    || !committed[head].Payload.AsSpan().SequenceEqual(expected)) return null;
                prefix = JsonSerializer.SerializeToUtf8Bytes(committed);
            }
        }

        await beforeRelease(cancellationToken).ConfigureAwait(false);
        lock (fence)
        {
            return Valid() && Matches(read()) && Valid() ? receipt : null;
        }

        bool Matches(EventEnvelope[] events)
            => confirmed(events) && prefix.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(events));

        bool Valid()
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateTimeOffset now = clock.GetUtcNow();
            if (now < last || now >= evidence.ExpiresAt || verifier.Verify(proof, scope) != evidence
                || !current(evidence, conditions)) return false;
            last = now;
            return !cancellationToken.IsCancellationRequested && clock.GetUtcNow() >= now && clock.GetUtcNow() < evidence.ExpiresAt;
        }
    }
}
