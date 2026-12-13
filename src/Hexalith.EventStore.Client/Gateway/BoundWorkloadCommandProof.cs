using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;

namespace Hexalith.EventStore.Client.Gateway;

/// <summary>Signs the full workload command and represented principal as a second resource proof.</summary>
public static class BoundWorkloadCommandProof
{
    /// <summary>The request header carrying the signed command binding.</summary>
    public const string HeaderName = "X-Hexalith-Bound-Workload-Command-Proof";

    /// <summary>The signed purpose discriminator for bound workload-command proofs.</summary>
    internal const string Purpose = "bound-workload-command";

    /// <summary>The signed purpose discriminator for bound workload-command status lookup proofs.</summary>
    internal const string StatusLookupPurpose = "bound-workload-command-lookup";

    /// <summary>The fixed domain scope token signed in bound workload-command status lookup proofs.</summary>
    internal const string StatusLookupDomainScope = "command-status";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Issues a short-lived proof for one exact command and represented principal.</summary>
    public static string Issue(BoundWorkloadCommandRequest request, string caller,
        string privateKeyPkcs8Base64, DateTimeOffset now)
        => BoundStreamReadProof.IssueForPurpose(Scope(request), Purpose, caller, privateKeyPkcs8Base64, now);

    /// <summary>Verifies the exact command, principal, and authenticated caller.</summary>
    public static bool Verify(BoundWorkloadCommandRequest request, string? proof, string caller,
        string? publicKeySpkiBase64, DateTimeOffset now)
    {
        try
        {
            return BoundStreamReadProof.VerifyForPurpose(proof, Scope(request), Purpose, caller, publicKeySpkiBase64, now);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Issues a short-lived proof for polling one exact canonical tenant and command message status.</summary>
    /// <param name="tenant">The canonical public tenant identifier.</param>
    /// <param name="messageId">The exact command message identifier.</param>
    /// <param name="caller">The authenticated workload caller identifier.</param>
    /// <param name="privateKeyPkcs8Base64">The caller's base64-encoded PKCS#8 RSA private key.</param>
    /// <param name="now">The current UTC timestamp.</param>
    /// <returns>The signed status lookup proof token.</returns>
    public static string IssueStatusLookup(
        string tenant,
        string messageId,
        string caller,
        string privateKeyPkcs8Base64,
        DateTimeOffset now)
        => BoundStreamReadProof.IssueForPurpose(
            StatusLookupScope(tenant, messageId),
            StatusLookupPurpose,
            caller,
            privateKeyPkcs8Base64,
            now);

    /// <summary>Verifies the exact canonical tenant, message identifier, and authenticated caller for a status lookup.</summary>
    /// <param name="tenant">The canonical public tenant identifier.</param>
    /// <param name="messageId">The exact command message identifier.</param>
    /// <param name="proof">The signed proof token from the request header.</param>
    /// <param name="caller">The authenticated workload caller identifier.</param>
    /// <param name="publicKeySpkiBase64">The caller's base64-encoded SPKI RSA public key.</param>
    /// <param name="now">The current UTC timestamp.</param>
    /// <returns><see langword="true"/> when the proof is valid for the exact status lookup scope; otherwise <see langword="false"/>.</returns>
    public static bool VerifyStatusLookup(
        string tenant,
        string messageId,
        string? proof,
        string caller,
        string? publicKeySpkiBase64,
        DateTimeOffset now)
    {
        try
        {
            return BoundStreamReadProof.VerifyForPurpose(
                proof,
                StatusLookupScope(tenant, messageId),
                StatusLookupPurpose,
                caller,
                publicKeySpkiBase64,
                now);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static StreamReadRequest Scope(BoundWorkloadCommandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        if (string.IsNullOrWhiteSpace(request.PrincipalId) || request.PrincipalId.Length > 200 ||
            string.IsNullOrWhiteSpace(request.Command.MessageId) || request.Command.MessageId.Length > 200 ||
            string.IsNullOrWhiteSpace(request.Command.CommandType) || request.Command.CommandType.Length > 300 ||
            request.Command.Payload.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Invalid bound workload command.", nameof(request));
        }

        byte[] canonical = JsonSerializer.SerializeToUtf8Bytes(request, JsonOptions);
        return new StreamReadRequest(request.Command.Tenant, request.Command.Domain,
            Convert.ToHexString(SHA256.HashData(canonical)));
    }

    private static StreamReadRequest StatusLookupScope(string tenant, string messageId)
    {
        if (!TenantCanonicalizer.TryCanonicalize(tenant, out string canonicalTenant)
            || !string.Equals(canonicalTenant, tenant, StringComparison.Ordinal)
            || !MessageIdGrammar.IsValid(messageId, version: 1))
        {
            throw new ArgumentException("Invalid bound workload command status scope.", nameof(tenant));
        }

        return new StreamReadRequest(canonicalTenant, StatusLookupDomainScope, messageId);
    }
}
