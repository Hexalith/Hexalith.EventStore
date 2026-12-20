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
    /// <summary>Keeps the named client's deadline active through streamed content reads.</summary>
    internal static CancellationTokenSource StartDeadline(HttpClient client, CancellationToken ct)
    {
        CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(client.Timeout == Timeout.InfiniteTimeSpan ? TimeSpan.FromSeconds(30) : client.Timeout);
        return deadline;
    }

    private const int MaxProblemBodyBytes = 65_536;
    private const int MaxTextLength = 512;
    private static readonly TimeSpan ProblemBodyReadTimeout = TimeSpan.FromSeconds(5);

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
        if (response.StatusCode == HttpStatusCode.OK
            || (allowAccepted && response.StatusCode == HttpStatusCode.Accepted)) {
            return;
        }

        HttpStatusCode statusCode = response.StatusCode;

        if (statusCode == HttpStatusCode.Unauthorized) {
            throw new UnauthorizedAccessException("Authentication required. Please sign in again.");
        }

        if (statusCode == HttpStatusCode.Forbidden) {
            throw new ForbiddenAccessException("Access denied. Insufficient permissions to access this resource.");
        }

        if (statusCode == HttpStatusCode.ServiceUnavailable) {
            throw new ServiceUnavailableException("The admin backend service is temporarily unavailable.");
        }

        (string? Type, IReadOnlyDictionary<string, object?> Extensions) problem =
            await ReadBoundedProblemAsync(response, ct).ConfigureAwait(false);
        string? reasonCode = GetExtensionString(problem.Extensions, AdminDeferredOperationProblem.ExtensionReasonCode);
        string? correlationId = GetExtensionString(problem.Extensions, AdminDeferredOperationProblem.ExtensionCorrelationId);

        if (statusCode == HttpStatusCode.NotImplemented) {
            throw new AdminApiProblemException(
                message: AdminDeferredOperationProblem.UnavailableDetail,
                statusCode: statusCode,
                title: AdminDeferredOperationProblem.DefaultTitle,
                detail: AdminDeferredOperationProblem.UnavailableDetail,
                errorCode: reasonCode,
                traceId: correlationId,
                operationId: null,
                problemType: problem.Type,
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
            throw new AdminApiProblemException(
                message: fallback,
                statusCode: statusCode,
                title: fallback,
                detail: fallback,
                errorCode: reasonCode,
                traceId: correlationId,
                operationId: null,
                problemType: problem.Type,
                extensions: problem.Extensions);
        }

        throw new HttpRequestException(
            $"Admin API returned HTTP {(int)statusCode}.",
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

    private static async Task<(string? Type, IReadOnlyDictionary<string, object?> Extensions)> ReadBoundedProblemAsync(
        HttpResponseMessage response,
        CancellationToken ct) {
        using CancellationTokenSource readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        readCts.CancelAfter(ProblemBodyReadTimeout);
        try {
            if (response.Content.Headers.ContentLength > MaxProblemBodyBytes) {
                return (null, EmptyExtensions);
            }

            byte[]? bytes = await ReadBoundedBytesAsync(response, MaxProblemBodyBytes, readCts.Token).ConfigureAwait(false);
            if (bytes is null || bytes.Length == 0) {
                return (null, EmptyExtensions);
            }

            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || (root.TryGetProperty("status", out JsonElement status)
                    && (status.ValueKind != JsonValueKind.Number || !status.TryGetInt32(out int code) || code != (int)response.StatusCode))) {
                return (null, EmptyExtensions);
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
                extensions);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) {
            return (null, EmptyExtensions);
        }
        catch (JsonException) {
            return (null, EmptyExtensions);
        }
        catch (InvalidOperationException) {
            return (null, EmptyExtensions);
        }
        catch (NotSupportedException) {
            return (null, EmptyExtensions);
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

        return SanitizeString(TryExtractString(value));
    }

    private static bool TryConvertSafeJsonValue(JsonElement value, out object? safeValue) {
        switch (value.ValueKind) {
            case JsonValueKind.String:
                string? sanitized = SanitizeString(TryExtractString(value));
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

    private static string? TryExtractString(JsonElement value) {
        try {
            return value.GetString();
        }
        catch (InvalidOperationException) {
            return null;
        }
        catch (JsonException) {
            return null;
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
