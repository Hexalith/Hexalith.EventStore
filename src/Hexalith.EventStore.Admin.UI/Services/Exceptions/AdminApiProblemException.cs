using System.Net;

using Hexalith.EventStore.Admin.Abstractions.Deferred;

namespace Hexalith.EventStore.Admin.UI.Services.Exceptions;

/// <summary>
/// Carries sanitized Admin API problem details without exposing the raw response body.
/// </summary>
public sealed class AdminApiProblemException(
    string message,
    HttpStatusCode? statusCode,
    string? title = null,
    string? detail = null,
    string? errorCode = null,
    string? traceId = null,
    string? operationId = null,
    string? problemType = null,
    IReadOnlyDictionary<string, object?>? extensions = null,
    Exception? innerException = null) : Exception(message, innerException) {
    /// <summary>Gets the HTTP status code returned by the Admin API.</summary>
    public HttpStatusCode? StatusCode { get; } = statusCode;

    /// <summary>Gets the sanitized ProblemDetails title.</summary>
    public string? Title { get; } = title;

    /// <summary>Gets the sanitized ProblemDetails detail.</summary>
    public string? Detail { get; } = detail;

    /// <summary>Gets the machine-readable error or reason code.</summary>
    public string? ErrorCode { get; } = errorCode;

    /// <summary>Gets the correlation or trace identifier.</summary>
    public string? TraceId { get; } = traceId;

    /// <summary>Gets the optional operation identifier.</summary>
    public string? OperationId { get; } = operationId;

    /// <summary>Gets the ProblemDetails type URI.</summary>
    public string? ProblemType { get; } = problemType;

    /// <summary>Gets the allow-listed safe ProblemDetails extensions.</summary>
    public IReadOnlyDictionary<string, object?> Extensions { get; } = extensions ?? new Dictionary<string, object?>();

    /// <summary>Gets a value indicating whether the response represents an unimplemented or deferred operation (HTTP 501).</summary>
    public bool IsNotImplemented => StatusCode == HttpStatusCode.NotImplemented
        || string.Equals(ProblemType, AdminDeferredOperationProblem.TypeUri, StringComparison.Ordinal);

    /// <summary>Gets the deferred capability identifier extension, when supplied.</summary>
    public string? CapabilityId => GetExtensionString(AdminDeferredOperationProblem.ExtensionCapabilityId);

    /// <summary>Gets the approved tracking artifact extension, when supplied.</summary>
    public string? TrackingArtifact => GetExtensionString(AdminDeferredOperationProblem.ExtensionTrackingArtifact);

    /// <summary>Gets the owning tracking story extension, when supplied.</summary>
    public string? TrackingStory => GetExtensionString(AdminDeferredOperationProblem.ExtensionTrackingStory);

    /// <summary>Gets the correlation identifier from <see cref="TraceId"/> or the <c>correlationId</c> extension.</summary>
    public string? CorrelationId => TraceId ?? GetExtensionString(AdminDeferredOperationProblem.ExtensionCorrelationId);

    private string? GetExtensionString(string key)
        => Extensions.TryGetValue(key, out object? value) && value is string text && !string.IsNullOrWhiteSpace(text)
            ? text
            : null;
}
