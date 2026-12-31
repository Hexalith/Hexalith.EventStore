using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Queries;

namespace Hexalith.EventStore.Server.Identity;

/// <summary>
/// Keeps current binding requests out of owners that can archive, replay, or return cached results.
/// A provider proof alone cannot qualify an ordinary append or result release.
/// </summary>
internal static class CurrentBindingGuard
{
    /// <summary>Stable refusal code shared by the gateway and storage owners.</summary>
    internal const string Refusal = "current_binding_unavailable";

    /// <summary>Recognizes reads requiring authorization through protected release.</summary>
    internal static bool IsCurrentRead(string operation)
        => IdentityOperationCatalog.ShortName(operation) is "VerifyPartyCaller" or "ResolvePredefinedApprover";

    /// <summary>Reserves the sealed transition for a conditional persistence owner.</summary>
    internal static bool IsCurrentEvent(string eventType)
        => IdentityOperationCatalog.ShortName(eventType) is "CurrentHumanBindingChanged";

    /// <summary>Reserves the conditions even if a transport would otherwise strip them.</summary>
    internal static bool HasConditions(Dictionary<string, string>? extensions)
        => extensions?.Keys.Any(key => key.Equals("identity:current-v1", StringComparison.OrdinalIgnoreCase)) == true;

    /// <summary>Inspect all properties, including unknown purposes, duplicate names and null values.</summary>
    internal static bool HasMarker(JsonElement payload)
        => payload.ValueKind == JsonValueKind.Object && payload.EnumerateObject().Any(property =>
            property.Name.Equals("bindingPurpose", StringComparison.OrdinalIgnoreCase)
            || property.Name.Equals("policyId", StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String && property.Value.ValueEquals("party-actor-current-v1"));

    /// <summary>Reject ambiguous protected bytes before retry, reconciliation or admission.</summary>
    internal static bool RequiresConditionalOwner(string operation, byte[] payload, Dictionary<string, string>? extensions)
    {
        if (HasConditions(extensions) || IsCurrentRead(operation)) return true;
        if (string.IsNullOrWhiteSpace(operation) || !IdentityOperationCatalog.RequiresAdmission(operation)) return false;
        try
        {
            using JsonDocument document = JsonDocument.Parse(payload);
            return HasMarker(document.RootElement);
        }
        catch (JsonException)
        {
            return true;
        }
    }

    /// <summary>Refuse before normal idempotency admission or dispatch.</summary>
    internal static void RefuseIfCurrent(SubmitCommand command)
    {
        if (RequiresConditionalOwner(command.CommandType, command.Payload, command.Extensions))
            throw new OwnerCommandRefusedException(Refusal, command.CorrelationId);
    }

    /// <summary>Never expose a protected archive as an ordinary command or a cache miss.</summary>
    internal static void RefuseIfCurrent(ArchivedCommand? command, string requestId)
    {
        if (command is not null && RequiresConditionalOwner(command.CommandType, command.Payload, command.Extensions))
            throw new OwnerCommandRefusedException(Refusal, requestId);
    }

    /// <summary>Protect actor entry points reached independently of the gateway.</summary>
    internal static void RefuseIfCurrent(CommandEnvelope command)
    {
        if (RequiresConditionalOwner(command.CommandType, command.Payload, command.Extensions))
            throw new OwnerCommandRefusedException(Refusal, command.CorrelationId);
    }

    /// <summary>Prevent direct projection routing of a protected read.</summary>
    internal static void RefuseIfCurrent(SubmitQuery query)
    {
        if (IsCurrentRead(query.QueryType))
            throw new QueryExecutionFailedException(query.CorrelationId, query.Tenant, query.Domain, query.AggregateId,
                query.QueryType, 403, "Protected identity read unavailable.", Refusal);
    }
}
