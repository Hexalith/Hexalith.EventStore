using System.Globalization;
using System.Text;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Server.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// Builds typed RFC 9457 ProblemDetails responses and bounded parameter checks for deferred Admin endpoints.
/// </summary>
internal static class AdminDeferredOperationResult {
    internal const string ValidationProblemTypeUri = "https://hexalith.io/problems/validation-error";
    internal const int MaxBackupIdLength = 128;
    internal const int MaxDescriptionLength = 256;
    internal const int MaxDomainLength = 128;
    internal const int MaxComponentNameLength = 128;

    /// <summary>
    /// Creates a typed HTTP 501 Not Implemented ProblemDetails response with ULID correlation and tracking context.
    /// </summary>
    internal static ObjectResult Create(HttpContext context, DeferredCapabilityEntry capability) {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(capability);

        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        ProblemDetails problem = new() {
            Type = AdminDeferredOperationProblem.TypeUri,
            Title = AdminDeferredOperationProblem.DefaultTitle,
            Status = AdminDeferredOperationProblem.StatusCode,
            Detail = AdminDeferredOperationProblem.UnavailableDetail,
            Instance = context.Request.Path,
            Extensions = {
                [AdminDeferredOperationProblem.ExtensionCorrelationId] = correlationId,
                [AdminDeferredOperationProblem.ExtensionReasonCode] = capability.ReasonCode,
                [AdminDeferredOperationProblem.ExtensionCapabilityId] = capability.CapabilityId,
                [AdminDeferredOperationProblem.ExtensionTrackingArtifact] = capability.TrackingArtifact,
                [AdminDeferredOperationProblem.ExtensionTrackingStory] = capability.TrackingStory,
            },
        };

        return new ObjectResult(problem) {
            StatusCode = AdminDeferredOperationProblem.StatusCode,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>
    /// Creates a bounded HTTP 400 Bad Request ProblemDetails response without echoing caller input.
    /// </summary>
    internal static BadRequestObjectResult BadRequest(HttpContext context, string title, string detail) {
        ArgumentNullException.ThrowIfNull(context);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        ProblemDetails problem = new() {
            Type = ValidationProblemTypeUri,
            Title = title,
            Status = StatusCodes.Status400BadRequest,
            Detail = detail,
            Extensions = {
                [AdminDeferredOperationProblem.ExtensionCorrelationId] = correlationId,
            },
        };

        BadRequestObjectResult result = new(problem);
        result.ContentTypes.Add("application/problem+json");
        return result;
    }

    /// <summary>
    /// Creates a bounded HTTP 413 Payload Too Large ProblemDetails response without echoing caller input.
    /// </summary>
    internal static ObjectResult PayloadTooLarge(HttpContext context, string detail) {
        ArgumentNullException.ThrowIfNull(context);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        ProblemDetails problem = new() {
            Status = StatusCodes.Status413PayloadTooLarge,
            Title = "Payload Too Large",
            Detail = detail,
            Extensions = {
                [AdminDeferredOperationProblem.ExtensionCorrelationId] = correlationId,
            },
        };

        return new ObjectResult(problem) {
            StatusCode = StatusCodes.Status413PayloadTooLarge,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>
    /// Validates a bounded backup identifier without echoing it on failure.
    /// </summary>
    internal static bool IsValidBackupId(string? backupId) {
        if (string.IsNullOrEmpty(backupId) || backupId.Length > MaxBackupIdLength) {
            return false;
        }

        if (!char.IsAsciiLetterOrDigit(backupId[0])) {
            return false;
        }

        foreach (char character in backupId) {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')) {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Reads an optional query parameter before MVC whitespace-to-null conversion,
    /// rejecting duplicate, empty, or whitespace-only supplied values.
    /// </summary>
    internal static bool TryReadOptionalQueryParameter(
        HttpContext? context,
        string queryKey,
        string? boundValue,
        out string? resolvedValue) {
        if (context?.Request.Query is { } query && query.TryGetValue(queryKey, out StringValues rawValues)) {
            if (rawValues.Count != 1) {
                resolvedValue = null;
                return false;
            }

            string? raw = rawValues[0];
            if (string.IsNullOrWhiteSpace(raw)) {
                resolvedValue = null;
                return false;
            }

            resolvedValue = raw;
            return true;
        }

        if (boundValue is not null && string.IsNullOrWhiteSpace(boundValue)) {
            resolvedValue = null;
            return false;
        }

        resolvedValue = boundValue;
        return true;
    }

    /// <summary>
    /// Validates an optional backup description for bounded length and safe display characters.
    /// </summary>
    internal static bool IsValidOptionalDescription(string? description) {
        if (description is null) {
            return true;
        }

        if (string.IsNullOrWhiteSpace(description)
            || description.Length > MaxDescriptionLength
            || !IsWellFormedSafeText(description)) {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Validates an optional domain identifier for compaction requests.
    /// </summary>
    internal static bool IsValidOptionalDomain(string? domain)
        => domain is null || IsBoundedIdentifier(domain, MaxDomainLength);

    /// <summary>
    /// Validates an optional DAPR component name filter for health history requests.
    /// </summary>
    internal static bool IsValidOptionalComponentName(string? componentName)
        => componentName is null || IsBoundedIdentifier(componentName, MaxComponentNameLength);

    private static bool IsBoundedIdentifier(string value, int maxLength) {
        if (string.IsNullOrEmpty(value) || value.Length > maxLength) {
            return false;
        }

        if (!char.IsAsciiLetterOrDigit(value[0])) {
            return false;
        }

        foreach (char character in value) {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_' or '.')) {
                return false;
            }
        }

        return true;
    }

    private static bool IsWellFormedSafeText(string value) {
        for (int index = 0; index < value.Length; index++) {
            if (!char.IsSurrogate(value[index])) {
                continue;
            }

            if (!char.IsHighSurrogate(value[index])
                || index + 1 >= value.Length
                || !char.IsLowSurrogate(value[index + 1])) {
                return false;
            }

            index++;
        }

        foreach (Rune rune in value.EnumerateRunes()) {
            UnicodeCategory category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.Control
                or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator) {
                return false;
            }
        }

        return true;
    }
}
