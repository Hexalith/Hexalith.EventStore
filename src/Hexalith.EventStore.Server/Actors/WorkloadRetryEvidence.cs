using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Written once with the no-op. Never obtained from transport metadata or advisory status.</summary>
internal sealed record WorkloadRetryEvidence(int Version, string SuccessorId, long Sequence, string AuditInstant, string Digest)
{
    internal string ReservationKey => "workload-retry:" + SuccessorId;

    internal static WorkloadRetryEvidence? Create(CommandEnvelope command, string signal, long sequence)
    {
        if (signal.Length <= WorkloadRetry.NoEffectPrefix.Length || signal[^1] != '"') return null;
        string auditInstant = signal[WorkloadRetry.NoEffectPrefix.Length..^1];
        if (auditInstant.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')) return null;
        var evidence = new WorkloadRetryEvidence(1, UniqueIdHelper.GenerateSortableUniqueStringId(), sequence, auditInstant, "");
        return evidence.ComputeDigest(command) is string digest ? evidence with { Digest = digest } : null;
    }

    internal bool Matches(CommandEnvelope command, CommandProcessingResult result)
        => Version == 1 && Sequence >= 0 && MessageIdGrammar.IsValid(SuccessorId, 2) && SuccessorId != command.MessageId
            && result is { Accepted: true, EventCount: 0, ErrorMessage: null, ResultPayload: null,
                RejectionEventType: null, FailureReason: null, ResultPayloadWithheld: false, StatusVersion: null,
                BackpressureExceeded: false, BackpressurePendingCount: null, BackpressureThreshold: null }
            && result.CorrelationId == command.MessageId
            && Digest is { Length: 64 } && Digest == ComputeDigest(command);

    private string? ComputeDigest(CommandEnvelope command)
    {
        if (!MessageIdGrammar.IsValid(command.MessageId, 2) || command.StatusVersion is not null || command.CausationId != command.MessageId
            || command.CorrelationId != command.MessageId || command.Extensions is not { } extensions
            || !extensions.TryGetValue(EventStoreGatewayVerifiedOrigin.ExtensionKey, out string? origin)
            || string.IsNullOrWhiteSpace(origin)
            || !extensions.TryGetValue(EventStoreGatewayVerifiedOrigin.ActorExtensionKey, out string? actor)
            || actor != command.UserId || string.IsNullOrWhiteSpace(actor)
            || extensions.Keys.Any(key => key is not (EventStoreGatewayVerifiedOrigin.ExtensionKey
                or EventStoreGatewayVerifiedOrigin.ActorExtensionKey or "traceparent" or "tracestate"))
            || AuditInstant is null or { Length: > 128 })
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(command.Payload, new JsonDocumentOptions { AllowDuplicateProperties = false });
            JsonElement payload = document.RootElement;
            if (payload.ValueKind != JsonValueKind.Object
                || AuditInstant.Length > 0 && (!payload.TryGetProperty(AuditInstant, out JsonElement value)
                    || value.ValueKind != JsonValueKind.String || !value.TryGetDateTimeOffset(out DateTimeOffset instant)
                    || instant == default || instant.Offset != TimeSpan.Zero))
            {
                return null;
            }

            // Preserve every business field, including nested values. Only the trusted receiver
            // can designate a regenerated UTC audit instant. Reject case aliases at the root.
            var intent = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty property in payload.EnumerateObject())
            {
                if (!names.Add(property.Name)) return null;
                if (property.Name != AuditInstant) intent.Add(property.Name, property.Value);
            }

            byte[] binding = JsonSerializer.SerializeToUtf8Bytes(new
            {
                Version, SuccessorId, Sequence, AuditInstant, origin, actor, command.TenantId, command.Domain,
                command.AggregateId, command.CommandType, command.MessageId, intent,
            });
            return Convert.ToHexString(SHA256.HashData(binding));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
