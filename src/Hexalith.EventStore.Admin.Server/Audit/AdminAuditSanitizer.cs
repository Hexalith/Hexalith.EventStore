using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Security;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Sanitizes and validates support-safe fields persisted in durable Admin audit records
/// so raw claims, tokens, payloads, secrets, hidden identifiers, and stack traces never enter audit storage.
/// </summary>
internal static class AdminAuditSanitizer {
    /// <summary>Maximum length of a caller-supplied stable operation identifier.</summary>
    internal const int MaxOperationIdLength = 128;

    /// <summary>Maximum length of a single safe target identity segment.</summary>
    internal const int MaxSegmentLength = 128;

    /// <summary>Maximum length of a support-safe operator message stored in cached outcomes.</summary>
    internal const int MaxSafeMessageLength = 256;

    /// <summary>Redacted target marker used for denied/unscoped requests where hidden scope must not be recorded.</summary>
    internal const string RedactedTarget = "[redacted-scope]";

    /// <summary>
    /// Validates a caller-supplied operation/idempotency identifier using strict bounded ASCII/ULID-safe grammar
    /// without invoking <c>Guid.TryParse</c>.
    /// </summary>
    /// <param name="raw">The raw caller value.</param>
    /// <param name="validOperationId">Receives the validated value when valid.</param>
    /// <returns><see langword="true"/> when valid; otherwise <see langword="false"/>.</returns>
    internal static bool TryValidateOperationId(string? raw, out string validOperationId) {
        validOperationId = string.Empty;
        if (string.IsNullOrEmpty(raw) || raw.Length > MaxOperationIdLength) {
            return false;
        }

        if (!char.IsAsciiLetterOrDigit(raw[0])) {
            return false;
        }

        foreach (char character in raw) {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_' or '.' or ':')) {
                return false;
            }
        }

        if (UnsafeMarkerDetection.ContainsUnsafeMarker(raw)) {
            return false;
        }

        validOperationId = raw;
        return true;
    }

    /// <summary>
    /// Sanitizes an individual target segment into bounded safe ASCII/Unicode text free of control characters
    /// and credential/protected-data markers.
    /// </summary>
    /// <param name="value">The input segment.</param>
    /// <param name="fallback">Fallback placeholder when empty or unsafe.</param>
    /// <param name="maxLength">Maximum character length.</param>
    /// <returns>A safe bounded segment string.</returns>
    internal static string SanitizeSegment(string? value, string fallback = "unknown", int maxLength = MaxSegmentLength) {
        if (string.IsNullOrWhiteSpace(value)) {
            return fallback;
        }

        string trimmed = value.Trim();
        if (UnsafeMarkerDetection.ContainsUnsafeMarker(trimmed)) {
            return "[redacted]";
        }

        var builder = new StringBuilder(Math.Min(trimmed.Length, maxLength));
        foreach (char character in trimmed) {
            if (builder.Length >= maxLength) {
                break;
            }

            if (char.IsControl(character) || character is '\r' or '\n' or '\t') {
                return "[redacted]";
            }

            _ = builder.Append(character);
        }

        string result = builder.ToString();
        return string.IsNullOrWhiteSpace(result) || UnsafeMarkerDetection.ContainsUnsafeMarker(result)
            ? "[redacted]"
            : result;
    }

    /// <summary>
    /// Builds a bounded support-safe target identity string from a prefix and safe segments.
    /// </summary>
    /// <param name="prefix">The target category prefix.</param>
    /// <param name="segments">Safe identity segments.</param>
    /// <returns>A bounded target identity guaranteed to pass <see cref="AdminAuditRecord"/> safety rules.</returns>
    internal static string BuildTargetIdentity(string prefix, params string?[] segments) {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        if (segments.Length == 0) {
            return SanitizeSegment(prefix, "target", AdminAuditRecord.MaxSafeTextLength);
        }

        string joined = $"{prefix}:{string.Join('/', segments.Select(static s => SanitizeSegment(s, "unknown")))}";
        return joined.Length <= AdminAuditRecord.MaxSafeTextLength
            ? joined
            : joined[..AdminAuditRecord.MaxSafeTextLength];
    }

    /// <summary>
    /// Computes a deterministic SHA-256 hex digest binding canonical action, scope, tenant, target identity,
    /// and optional mutating parameters for stable operation-identity conflict detection without storing raw request payloads.
    /// </summary>
    /// <param name="action">Canonical Admin action name.</param>
    /// <param name="scopeKind">Scope kind.</param>
    /// <param name="tenantId">Canonical tenant ID or <see langword="null"/>.</param>
    /// <param name="targetIdentity">Safe target identity.</param>
    /// <param name="parameterDiscriminator">Optional canonical mutating parameter discriminator (hashed only).</param>
    /// <returns>A 64-character lowercase hex SHA-256 digest.</returns>
    internal static string ComputeRequestFingerprint(
        string action,
        AdminAuditScopeKind scopeKind,
        string? tenantId,
        string targetIdentity,
        string? parameterDiscriminator = null) {
        string canonical = System.Text.Json.JsonSerializer.Serialize(new string?[] {
            "v2",
            action,
            scopeKind.ToString(),
            tenantId,
            targetIdentity,
            parameterDiscriminator,
        });
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>
    /// Filters an operator-facing message so arbitrary exception text, stack traces, secrets,
    /// or control characters never enter persisted audit records or responses.
    /// </summary>
    /// <param name="candidate">The candidate message.</param>
    /// <param name="fallback">The support-safe fallback message.</param>
    /// <returns>A validated support-safe message.</returns>
    internal static string SanitizeSafeMessage(string? candidate, string fallback) {
        if (string.IsNullOrWhiteSpace(candidate)) {
            return fallback;
        }

        string trimmed = candidate.Trim();
        if (trimmed.Length > MaxSafeMessageLength
            || UnsafeMarkerDetection.ContainsUnsafeMarker(trimmed)
            || ContainsExceptionOrStackMarkers(trimmed)) {
            return fallback;
        }

        foreach (char character in trimmed) {
            if (char.IsControl(character)) {
                return fallback;
            }
        }

        return trimmed;
    }

    /// <summary>
    /// Sanitizes an optional bounded evidence reference string.
    /// </summary>
    /// <param name="evidenceReference">The candidate evidence reference.</param>
    /// <returns>A safe evidence reference, or <see langword="null"/> when empty or unsafe.</returns>
    internal static string? SanitizeEvidenceReference(string? evidenceReference) {
        if (string.IsNullOrWhiteSpace(evidenceReference)) {
            return null;
        }

        string trimmed = evidenceReference.Trim();
        if (trimmed.Length > AdminAuditRecord.MaxSafeTextLength
            || UnsafeMarkerDetection.ContainsUnsafeMarker(trimmed)
            || ContainsExceptionOrStackMarkers(trimmed)) {
            return null;
        }

        foreach (char character in trimmed) {
            if (char.IsControl(character)) {
                return null;
            }
        }

        return trimmed;
    }

    private static bool ContainsExceptionOrStackMarkers(string value)
        => value.Contains("Exception:", StringComparison.OrdinalIgnoreCase)
            || value.Contains("System.", StringComparison.Ordinal)
            || value.Contains("Microsoft.", StringComparison.Ordinal)
            || value.Contains("   at ", StringComparison.Ordinal)
            || value.Contains("StackTrace", StringComparison.OrdinalIgnoreCase)
            || value.Contains("admin:audit:", StringComparison.OrdinalIgnoreCase)
            || value.Contains("ETag", StringComparison.OrdinalIgnoreCase);
}
