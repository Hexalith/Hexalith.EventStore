using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;

using Microsoft.AspNetCore.DataProtection;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Encodes and decodes opaque, scope-bound, Data-Protection-sealed pagination cursors for Admin audit queries.
/// </summary>
internal sealed class AdminAuditCursorCodec {
    private const int CurrentVersion = 1;
    private const int MaxCursorLength = 1_024;
    private const string ProtectorPurpose = "Hexalith.EventStore.Admin.Audit.Cursor.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IDataProtector _protector;

    /// <summary>Initializes a new instance of the <see cref="AdminAuditCursorCodec"/> class.</summary>
    /// <param name="dataProtectionProvider">The Data Protection provider.</param>
    public AdminAuditCursorCodec(IDataProtectionProvider dataProtectionProvider) {
        ArgumentNullException.ThrowIfNull(dataProtectionProvider);
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    /// <summary>Builds a deterministic scope binding string for cursor isolation.</summary>
    /// <param name="tenantId">Canonical tenant identifier, or <see langword="null"/> for global platform scope.</param>
    /// <returns>The scope binding token.</returns>
    internal static string BuildScopeBinding(string? tenantId)
        => tenantId is null ? "platform:global" : $"tenant:{tenantId}";

    /// <summary>Computes a deterministic hash of all active query filters so cursors cannot cross filter sets.</summary>
    /// <param name="filter">The audit query filter.</param>
    /// <returns>A 64-character lowercase SHA-256 hex digest.</returns>
    internal static string ComputeFilterHash(AdminAuditQueryFilter filter) {
        ArgumentNullException.ThrowIfNull(filter);
        string canonical = JsonSerializer.Serialize(new string?[] {
            filter.Action,
            filter.State?.ToString(),
            filter.ActorSubject,
            filter.CorrelationId,
            filter.OperationId,
            filter.FromUtc?.ToUniversalTime().ToString("O"),
            filter.ToUtc?.ToUniversalTime().ToString("O"),
        }, JsonOptions);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    /// <summary>Encodes the trailing page boundary into an opaque protected cursor.</summary>
    /// <param name="scope">Scope binding produced by <see cref="BuildScopeBinding"/>.</param>
    /// <param name="filterHash">Filter hash produced by <see cref="ComputeFilterHash"/>.</param>
    /// <param name="lastRequestedAtUtc">Timestamp of the final returned item.</param>
    /// <param name="lastAuditId">Audit identifier of the final returned item.</param>
    /// <returns>An opaque protected pagination cursor.</returns>
    internal string Encode(string scope, string filterHash, DateTimeOffset lastRequestedAtUtc, string lastAuditId) {
        AdminAuditCursorPayload payload = new(CurrentVersion, scope, filterHash, lastRequestedAtUtc, lastAuditId);
        return _protector.Protect(JsonSerializer.Serialize(payload, JsonOptions));
    }

    /// <summary>Validates and decodes an opaque pagination cursor for the exact expected scope and filter hash.</summary>
    /// <param name="cursor">The caller-supplied cursor.</param>
    /// <param name="expectedScope">The expected scope binding.</param>
    /// <param name="expectedFilterHash">The expected filter hash.</param>
    /// <param name="lastRequestedAtUtc">Receives the decoded timestamp boundary.</param>
    /// <param name="lastAuditId">Receives the decoded audit identifier tiebreaker.</param>
    /// <returns><see langword="true"/> when valid and scope/filter-matched; otherwise <see langword="false"/>.</returns>
    internal bool TryDecode(
        string? cursor,
        string expectedScope,
        string expectedFilterHash,
        out DateTimeOffset lastRequestedAtUtc,
        out string lastAuditId) {
        lastRequestedAtUtc = default;
        lastAuditId = string.Empty;

        if (string.IsNullOrWhiteSpace(cursor) || cursor.Length > MaxCursorLength) {
            return false;
        }

        try {
            string json = _protector.Unprotect(cursor);
            AdminAuditCursorPayload? payload = JsonSerializer.Deserialize<AdminAuditCursorPayload>(json, JsonOptions);
            if (payload is null
                || payload.Version != CurrentVersion
                || !string.Equals(payload.Scope, expectedScope, StringComparison.Ordinal)
                || !string.Equals(payload.FilterHash, expectedFilterHash, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(payload.LastAuditId)) {
                return false;
            }

            lastRequestedAtUtc = payload.LastRequestedAtUtc;
            lastAuditId = payload.LastAuditId;
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException) {
            return false;
        }
    }
}
