using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Security;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// Shared bounded RFC 9457 ProblemDetails parser for Admin UI HTTP API clients.
/// </summary>
internal static class AdminProblemResponseParser {
    private const int MaxProblemBodyBytes = 65_536;
    private const int MaxTextLength = 512;

    private static readonly ISet<string> SafeProblemExtensions = new HashSet<string>(StringComparer.Ordinal) {
        AdminDeferredOperationProblem.ExtensionCorrelationId,
        AdminDeferredOperationProblem.ExtensionReasonCode,
        AdminDeferredOperationProblem.ExtensionCapabilityId,
        AdminDeferredOperationProblem.ExtensionTrackingArtifact,
        AdminDeferredOperationProblem.ExtensionTrackingStory,
        "reasonCategory",
        "stage",
        "tenantId",
        "domain",
        "aggregateId",
        "sequenceNumber",
        "checkpointId",
        "metadataVersion",
        "retryable",
        "permanent",
        "workflowId",
        "workflowState",
        "nextAction",
        "fromSequence",
        "toSequence",
        "auditId",
        "irreversibleDecisionRecorded",
        "admissionId",
        "admissionState",
        "backupManifestId",
        "watermarkConflict",
    };

    /// <summary>
    /// Validates an HTTP response status code and throws a typed, bounded exception on error.
    /// </summary>
    internal static async Task ThrowIfErrorAsync(
        HttpResponseMessage response,
        CancellationToken ct,
        bool allowAccepted = false) {
        if (response.IsSuccessStatusCode || (allowAccepted && response.StatusCode == HttpStatusCode.Accepted)) {
            return;
        }

        HttpStatusCode statusCode = response.StatusCode;
        string? reasonPhrase = response.ReasonPhrase;

        if (statusCode == HttpStatusCode.Unauthorized) {
            throw new UnauthorizedAccessException("Authentication required. Please sign in again.");
        }

        if (statusCode == HttpStatusCode.Forbidden) {
            throw new ForbiddenAccessException("Access denied. Insufficient permissions to access this resource.");
        }

        if (statusCode == HttpStatusCode.ServiceUnavailable) {
            throw new ServiceUnavailableException("The admin backend service is temporarily unavailable.");
        }

        (string? Type, string? Title, string? Detail, IReadOnlyDictionary<string, object?> Extensions) problem =
            await ReadBoundedProblemAsync(response, ct).ConfigureAwait(false);
        string? reasonCode = GetExtensionString(problem.Extensions, AdminDeferredOperationProblem.ExtensionReasonCode);
        string? correlationId = GetExtensionString(problem.Extensions, AdminDeferredOperationProblem.ExtensionCorrelationId);

        if (statusCode == HttpStatusCode.NotImplemented) {
            string detail = problem.Detail ?? AdminDeferredOperationProblem.UnavailableDetail;
            string title = problem.Title ?? AdminDeferredOperationProblem.DefaultTitle;
            throw new AdminApiProblemException(
                message: detail,
                statusCode: statusCode,
                title: title,
                detail: detail,
                errorCode: reasonCode ?? AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
                traceId: correlationId,
                operationId: null,
                problemType: problem.Type ?? AdminDeferredOperationProblem.TypeUri,
                extensions: problem.Extensions);
        }

        if (statusCode is HttpStatusCode.BadRequest
            or HttpStatusCode.NotFound
            or HttpStatusCode.Conflict
            or HttpStatusCode.RequestEntityTooLarge
            or HttpStatusCode.UnprocessableEntity) {
            string fallback = statusCode switch {
                HttpStatusCode.BadRequest => "The request was rejected because its parameters are invalid.",
                HttpStatusCode.NotFound => "The requested resource was not found.",
                HttpStatusCode.Conflict => "The request conflicted with the current state of the resource.",
                HttpStatusCode.RequestEntityTooLarge => "The request payload exceeded the maximum allowed size.",
                HttpStatusCode.UnprocessableEntity => "The operation was rejected by the server.",
                _ => "The Admin API rejected the request.",
            };
            string detail = problem.Detail ?? fallback;
            string title = problem.Title ?? reasonPhrase ?? fallback;
            throw new AdminApiProblemException(
                message: detail,
                statusCode: statusCode,
                title: title,
                detail: detail,
                errorCode: reasonCode,
                traceId: correlationId,
                operationId: null,
                problemType: problem.Type,
                extensions: problem.Extensions);
        }

        throw new HttpRequestException(
            $"Admin API returned {(int)statusCode}: {reasonPhrase}",
            null,
            statusCode);
    }

    /// <summary>
    /// Creates a canonical HTTP 501 problem exception for a matrix-deferred capability,
    /// used to reject spoofed success responses on deferred endpoints.
    /// </summary>
    internal static AdminApiProblemException CreateDeferredCapabilityException(DeferredCapabilityEntry capability) {
        ArgumentNullException.ThrowIfNull(capability);
        Dictionary<string, object?> extensions = new(StringComparer.Ordinal) {
            [AdminDeferredOperationProblem.ExtensionReasonCode] = capability.ReasonCode,
            [AdminDeferredOperationProblem.ExtensionCapabilityId] = capability.CapabilityId,
            [AdminDeferredOperationProblem.ExtensionTrackingArtifact] = capability.TrackingArtifact,
            [AdminDeferredOperationProblem.ExtensionTrackingStory] = capability.TrackingStory,
        };

        return new AdminApiProblemException(
            message: AdminDeferredOperationProblem.UnavailableDetail,
            statusCode: HttpStatusCode.NotImplemented,
            title: AdminDeferredOperationProblem.DefaultTitle,
            detail: AdminDeferredOperationProblem.UnavailableDetail,
            errorCode: capability.ReasonCode,
            traceId: null,
            operationId: null,
            problemType: AdminDeferredOperationProblem.TypeUri,
            extensions: extensions);
    }

    private static readonly IReadOnlyDictionary<string, object?> EmptyExtensions = new Dictionary<string, object?>();

    private static async Task<(string? Type, string? Title, string? Detail, IReadOnlyDictionary<string, object?> Extensions)> ReadBoundedProblemAsync(
        HttpResponseMessage response,
        CancellationToken ct) {
        try {
            if (response.Content.Headers.ContentLength > MaxProblemBodyBytes) {
                return (null, null, null, EmptyExtensions);
            }

            byte[]? bytes = await ReadBoundedBytesAsync(response, MaxProblemBodyBytes, ct).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0) {
                return (null, null, null, EmptyExtensions);
            }

            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) {
                return (null, null, null, EmptyExtensions);
            }

            Dictionary<string, object?> extensions = new(StringComparer.Ordinal);
            foreach (JsonProperty property in root.EnumerateObject()) {
                if (property.Name is "type" or "title" or "status" or "detail" or "instance"
                    || !SafeProblemExtensions.Contains(property.Name)) {
                    continue;
                }

                if (TryConvertSafeJsonValue(property.Value, out object? safeValue)) {
                    extensions[property.Name] = safeValue;
                }
            }

            return (
                TryGetSafeString(root, "type"),
                TryGetSafeString(root, "title"),
                TryGetSafeString(root, "detail"),
                extensions);
        }
        catch (JsonException) {
            return (null, null, null, EmptyExtensions);
        }
        catch (NotSupportedException) {
            return (null, null, null, EmptyExtensions);
        }
    }

    private static async Task<byte[]?> ReadBoundedBytesAsync(
        HttpResponseMessage response,
        int maxBytes,
        CancellationToken ct) {
        using Stream stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using MemoryStream buffer = new();
        byte[] chunk = new byte[4096];
        int total = 0;
        while (true) {
            int read = await stream.ReadAsync(chunk.AsMemory(0, chunk.Length), ct).ConfigureAwait(false);
            if (read == 0) {
                break;
            }

            total += read;
            if (total > maxBytes) {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), ct).ConfigureAwait(false);
        }

        return buffer.ToArray();
    }

    private static string? TryGetSafeString(JsonElement root, string propertyName) {
        if (!root.TryGetProperty(propertyName, out JsonElement value) || value.ValueKind != JsonValueKind.String) {
            return null;
        }

        return SanitizeString(value.GetString());
    }

    private static bool TryConvertSafeJsonValue(JsonElement value, out object? safeValue) {
        switch (value.ValueKind) {
            case JsonValueKind.String:
                string? sanitized = SanitizeString(value.GetString());
                safeValue = sanitized;
                return sanitized is not null;
            case JsonValueKind.Number when value.TryGetInt64(out long longValue):
                safeValue = longValue;
                return true;
            case JsonValueKind.Number when value.TryGetDouble(out double doubleValue):
                safeValue = doubleValue;
                return true;
            case JsonValueKind.True:
                safeValue = true;
                return true;
            case JsonValueKind.False:
                safeValue = false;
                return true;
            case JsonValueKind.Null:
                safeValue = null;
                return true;
            default:
                safeValue = null;
                return false;
        }
    }

    private static string? SanitizeString(string? text) {
        if (string.IsNullOrWhiteSpace(text) || UnsafeMarkerDetection.ContainsUnsafeMarker(text)) {
            return null;
        }

        string trimmed = text.Trim();
        return trimmed.Length <= MaxTextLength ? trimmed : trimmed[..(MaxTextLength - 1)] + "\u2026";
    }

    private static string? GetExtensionString(IReadOnlyDictionary<string, object?> extensions, string key)
        => extensions.TryGetValue(key, out object? value) && value is string text && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;
}
