namespace Hexalith.EventStore.Admin.Abstractions.Deferred;

/// <summary>
/// Shared RFC 9457 ProblemDetails contract constants for deferred Admin API operations.
/// </summary>
public static class AdminDeferredOperationProblem {
    /// <summary>The canonical problem type URI for unimplemented and deferred operations.</summary>
    public const string TypeUri = "https://hexalith.io/problems/not-implemented";

    /// <summary>The canonical ProblemDetails title for HTTP 501 responses.</summary>
    public const string DefaultTitle = "Not Implemented";

    /// <summary>The exact canonical operator-facing unavailable copy.</summary>
    public const string UnavailableDetail = "Unavailable in this release.";

    /// <summary>The HTTP status code returned for deferred operations.</summary>
    public const int StatusCode = 501;

    /// <summary>The reason code for retained deferred Admin write routes.</summary>
    public const string ReasonCodeOperationDeferred = "operation-deferred";

    /// <summary>The reason code when DAPR health history collection is disabled.</summary>
    public const string ReasonCodeHealthHistoryDisabled = "health-history-disabled";

    /// <summary>The ProblemDetails extension key for the ULID correlation identifier.</summary>
    public const string ExtensionCorrelationId = "correlationId";

    /// <summary>The ProblemDetails extension key for the machine-readable reason code.</summary>
    public const string ExtensionReasonCode = "reasonCode";

    /// <summary>The ProblemDetails extension key for the cataloged capability identifier.</summary>
    public const string ExtensionCapabilityId = "capabilityId";

    /// <summary>The ProblemDetails extension key for the approved tracking artifact identifier.</summary>
    public const string ExtensionTrackingArtifact = "trackingArtifact";

    /// <summary>The ProblemDetails extension key for the owning tracking story identifier.</summary>
    public const string ExtensionTrackingStory = "trackingStory";

    /// <summary>
    /// Formats the canonical unavailable message with approved tracking context for non-UI channels.
    /// </summary>
    /// <param name="trackingArtifact">The approved tracking artifact identifier.</param>
    /// <param name="trackingStory">The owning tracking story identifier.</param>
    /// <returns>A support-safe unavailable message carrying the canonical text and tracking context.</returns>
    public static string FormatUnavailableWithTracking(string? trackingArtifact, string? trackingStory) {
        bool hasArtifact = !string.IsNullOrWhiteSpace(trackingArtifact);
        bool hasStory = !string.IsNullOrWhiteSpace(trackingStory);
        if (!hasArtifact && !hasStory) {
            return UnavailableDetail;
        }

        if (hasArtifact && hasStory) {
            return $"{UnavailableDetail} (Tracking: {trackingArtifact}, Story: {trackingStory})";
        }

        return hasArtifact
            ? $"{UnavailableDetail} (Tracking: {trackingArtifact})"
            : $"{UnavailableDetail} (Story: {trackingStory})";
    }
}
