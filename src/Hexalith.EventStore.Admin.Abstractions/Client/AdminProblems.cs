using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Extracts approved diagnostics without trusting server prose.</summary>
internal static class AdminProblems
{
    private static readonly HashSet<string> Reasons = new(StringComparer.Ordinal)
    {
        AdminAuditReasonCodes.Accepted,
        AdminAuditReasonCodes.Completed,
        AdminAuditReasonCodes.PendingEvidence,
        AdminAuditReasonCodes.DomainRejected,
        AdminAuditReasonCodes.ValidationFailed,
        AdminAuditReasonCodes.Unauthenticated,
        AdminAuditReasonCodes.ForbiddenPolicy,
        AdminAuditReasonCodes.ForbiddenTenantScope,
        AdminAuditReasonCodes.PayloadTooLarge,
        AdminAuditReasonCodes.Cancelled,
        AdminAuditReasonCodes.AuditUnavailable,
        AdminAuditReasonCodes.AuditTerminalizationAmbiguous,
        AdminAuditReasonCodes.UpstreamAmbiguous,
        AdminAuditReasonCodes.UpstreamUnavailable,
        AdminAuditReasonCodes.OperationIdentityConflict,
        AdminAuditReasonCodes.OperationInProgress,
        AdminAuditReasonCodes.ReconciledSucceeded,
        AdminAuditReasonCodes.ReconciledFailed,
        AdminAuditReasonCodes.ReconciledCancelled,
        AdminAuditReasonCodes.ReconciledPending,
        AdminAuditReasonCodes.AbandonedUnresolved,
        AdminAuditReasonCodes.CorruptAuditState,
        AdminAuditReasonCodes.InvalidCursor,
        AdminAuditReasonCodes.TargetNotFound,
        AdminAuditReasonCodes.TargetConflict,
        "DLQ_INVALID_STATE", "Deferred", "NotFound", "invalid-request",
        AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
        AdminDeferredOperationProblem.ReasonCodeHealthHistoryDisabled,
    };

    static AdminProblems()
    {
        Reasons.UnionWith(Enum.GetValues<UnreadableProtectedDataReason>().Select(UnreadableProtectedDataReasonCodes.From));
        Reasons.UnionWith(Enum.GetValues<RestoredBackupAdmissionState>().Select(RestoredBackupAdmissionResult.ReasonCodeFor));
        Reasons.UnionWith(Enum.GetValues<CryptoShreddingWorkflowState>().Select(CryptoShreddingWorkflowDecision.ReasonCodeFor));
    }

    /// <summary>Returns a known machine reason, never arbitrary operator text.</summary>
    internal static string? Reason(string? value) => value is not null && Reasons.Contains(value) ? value : null;

    /// <summary>Reads a bounded prefix. Invalid data cannot replace the HTTP category.</summary>
    internal static async Task<Dictionary<string, string>> ReadAsync(HttpContent content, int status, CancellationToken ct)
    {
        const int max = 65_536;
        string? media = content.Headers.ContentType?.MediaType;
        if (content.Headers.ContentLength is 0 or > max || media is null
            || !(media.Equals("application/json", StringComparison.OrdinalIgnoreCase) || media.EndsWith("+json", StringComparison.OrdinalIgnoreCase)))
        {
            return [];
        }

        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using Stream stream = await content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            byte[] buffer = new byte[max + 1];
            int length = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, deadline.Token).ConfigureAwait(false);
            if (length is 0 or > max)
            {
                return [];
            }

            using JsonDocument doc = JsonDocument.Parse(buffer.AsMemory(0, length), new() { MaxDepth = 12 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || doc.RootElement.TryGetProperty("status", out JsonElement code)
                    && (code.ValueKind != JsonValueKind.Number || !code.TryGetInt32(out int actual) || actual != status))
            {
                return [];
            }

            Dictionary<string, string> fields = new(StringComparer.Ordinal);
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (JsonProperty property in doc.RootElement.EnumerateObject())
            {
                if (seen.Count == 32 || !seen.Add(property.Name))
                {
                    return [];
                }

                JsonElement element = property.Value;
                string? value = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
                string? safe = property.Name switch
                {
                    "reasonCode" or "errorCode" => Reason(value),
                    "auditId" or "operationId" or "correlationId" or "traceId" when AdminInput.Identifier(value) => value,
                    "type" when value == AdminDeferredOperationProblem.TypeUri && status == 501 => value,
                    "capabilityId" when status == 501 && value == DeferredCapabilityCatalog.HealthHistory => value,
                    "type" when value is UnreadableProtectedDataProblem.TypeUri or AdminAuditProblem.TypeUriConflict
                        or AdminAuditProblem.TypeUriUnavailable or AdminAuditProblem.TypeUriValidation => value,
                    "action" when AdminMutationAuditCatalog.TryGetByActionName(value, out _) => value,
                    "state" when status == 422 && value == "failed" => value,
                    "success" when status == 422 && element.ValueKind == JsonValueKind.False => "false",
                    "auditState" when value is "succeeded" or "accepted" or "pending" or "indeterminate" or "failed" or "denied" or "cancelled" => value,
                    "retryable" or "permanent" when element.ValueKind is JsonValueKind.True or JsonValueKind.False => element.GetRawText(),
                    "metadataVersion" or "retryAfter" when element.ValueKind == JsonValueKind.Number
                        && element.TryGetInt32(out int number) && number is >= 0 and <= 86400 => element.GetRawText(),
                    "stage" when value is "admin-inspection" or "event-replay" => value,
                    "field" when value is "tenantId" or "domain" or "aggregateId" or "count" or "cursor" or "operationId" => value,
                    _ => null,
                };
                if (safe is not null)
                {
                    fields.Add(property.Name, safe);
                }
            }

            return fields;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException or HttpRequestException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return [];
        }
    }

    /// <summary>Supplies tracking exclusively from the local capability catalog.</summary>
    internal static void Deferred(AdminMutationAuditCatalogEntry? route, Dictionary<string, string> fields)
    {
        if (route is null)
        {
            return;
        }

        DeferredCapabilityEntry? capability = DeferredCapabilityCatalog.Entries.FirstOrDefault(e =>
            e.ControllerAction == route.ControllerType + "." + route.ControllerAction);
        if (capability is not null && (capability.IsAlwaysDeferred501 || capability.CapabilityId == DeferredCapabilityCatalog.HealthHistory))
        {
            if (capability.CapabilityId == DeferredCapabilityCatalog.HealthHistory
                && (fields.GetValueOrDefault("type") != AdminDeferredOperationProblem.TypeUri
                    || fields.GetValueOrDefault("reasonCode") != capability.ReasonCode
                    || fields.GetValueOrDefault("capabilityId") != capability.CapabilityId))
            {
                fields.Remove("type");
                fields.Remove("capabilityId");
                return;
            }

            fields["type"] = AdminDeferredOperationProblem.TypeUri;
            fields["reasonCode"] = capability.ReasonCode;
            fields["capabilityId"] = capability.CapabilityId;
            fields["trackingArtifact"] = capability.TrackingArtifact;
            fields["trackingStory"] = capability.TrackingStory;
        }
    }
}
