using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Signs and verifies short-lived, command-bound human authority receipts.</summary>
public static class HumanAuthorityReceiptCodec
{
    /// <summary>The only accepted receipt issuer.</summary>
    public const string Issuer = "hexalith-eventstore";

    /// <summary>The Folders domain-service audience.</summary>
    public const string Audience = "folders";

    /// <summary>The maximum receipt lifetime.</summary>
    public const int LifetimeSeconds = 120;

    /// <summary>The maximum length of an encoded human authority receipt, in characters.</summary>
    public const int MaxReceiptLength = 16_384;

    private const int MinKeyBytes = 32;
    private const int SignatureBytes = 32;
    private const int SignatureSegmentLength = 44;
    private const int MaxPayloadBytes = (MaxReceiptLength - SignatureSegmentLength) / 4 * 3;
    private const int MinFixedPayloadBytes = 289;
    private const int MaxPermissionsInputCount = 4_096;

    /// <summary>Signs a receipt after the gateway has authenticated the human caller and assigned the execution message ID.</summary>
    public static string Issue(
        CommandEnvelope command,
        string tenant,
        string subject,
        IReadOnlyCollection<string> permissions,
        string base64SigningKey,
        DateTimeOffset now) =>
        Issue(command, tenant, subject, permissions, base64SigningKey, now, static length => new byte[length]);

    /// <summary>Signs a receipt using a caller-supplied signing-key buffer allocator.</summary>
    /// <param name="command">The command envelope bound to the receipt.</param>
    /// <param name="tenant">The authenticated tenant identifier.</param>
    /// <param name="subject">The authenticated human subject identifier.</param>
    /// <param name="permissions">The authenticated human permissions.</param>
    /// <param name="base64SigningKey">The Base64-encoded HMAC signing key.</param>
    /// <param name="now">The issuance timestamp.</param>
    /// <param name="allocateKeyBuffer">Allocates the temporary buffer that holds the decoded signing key.</param>
    /// <returns>The signed receipt string.</returns>
    internal static string Issue(
        CommandEnvelope command,
        string tenant,
        string subject,
        IReadOnlyCollection<string> permissions,
        string base64SigningKey,
        DateTimeOffset now,
        Func<int, byte[]> allocateKeyBuffer)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(permissions);
        ArgumentNullException.ThrowIfNull(allocateKeyBuffer);
        if (!string.Equals(command.Domain, Audience, StringComparison.OrdinalIgnoreCase)
            || tenant is null
            || subject is null)
        {
            throw new InvalidOperationException("Human authority cannot be issued for this command.");
        }

        int remainingBudget = MaxPayloadBytes - MinFixedPayloadBytes;
        if (tenant.Length > remainingBudget
            || subject.Length > remainingBudget
            || tenant.Length + subject.Length > remainingBudget)
        {
            throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
        }

        if (string.IsNullOrWhiteSpace(tenant)
            || string.IsNullOrWhiteSpace(subject)
            || !string.Equals(command.TenantId, tenant, StringComparison.Ordinal)
            || !string.Equals(command.UserId, subject, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Human authority cannot be issued for this command.");
        }

        remainingBudget -= tenant.Length + subject.Length;
        string[] normalizedPermissions = NormalizePermissions(permissions, remainingBudget);

        var claims = new HumanAuthorityReceiptClaims(
            1,
            Issuer,
            Audience,
            now.ToUnixTimeSeconds(),
            now.AddSeconds(LifetimeSeconds).ToUnixTimeSeconds(),
            Guid.NewGuid().ToString("N"),
            tenant,
            subject,
            normalizedPermissions,
            Digest(command));
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(claims);
        if (payload.Length > MaxPayloadBytes)
        {
            throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
        }

        Span<byte> signature = stackalloc byte[SignatureBytes];
        string receipt;
        try
        {
            ComputeHmac(base64SigningKey, payload, signature, allocateKeyBuffer);
            receipt = $"{Base64Url(payload)}.{Base64Url(signature)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(signature);
        }

        if (receipt.Length > MaxReceiptLength)
        {
            throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
        }

        return receipt;
    }

    /// <summary>Verifies signature, scope, lifetime and exact command binding without trusting the command as identity evidence.</summary>
    public static bool TryVerify(
        string? receipt,
        CommandEnvelope command,
        string base64SigningKey,
        DateTimeOffset now,
        out HumanAuthorityReceiptClaims? claims) =>
        TryVerify(receipt, command, base64SigningKey, now, out claims, static length => new byte[length]);

    /// <summary>Verifies a receipt using a caller-supplied signing-key buffer allocator.</summary>
    /// <param name="receipt">The encoded receipt string.</param>
    /// <param name="command">The command envelope expected to match the receipt.</param>
    /// <param name="base64SigningKey">The Base64-encoded HMAC signing key.</param>
    /// <param name="now">The verification timestamp.</param>
    /// <param name="claims">When this method returns <see langword="true"/>, contains the verified receipt claims.</param>
    /// <param name="allocateKeyBuffer">Allocates the temporary buffer that holds the decoded signing key.</param>
    /// <returns><see langword="true"/> if the receipt is authentic and bound to <paramref name="command"/>; otherwise, <see langword="false"/>.</returns>
    internal static bool TryVerify(
        string? receipt,
        CommandEnvelope command,
        string base64SigningKey,
        DateTimeOffset now,
        out HumanAuthorityReceiptClaims? claims,
        Func<int, byte[]> allocateKeyBuffer)
    {
        ArgumentNullException.ThrowIfNull(allocateKeyBuffer);
        claims = null;
        if (command is null || receipt is null || receipt.Length > MaxReceiptLength || string.IsNullOrWhiteSpace(receipt))
        {
            return false;
        }

        int separator = receipt.IndexOf('.');
        if (separator <= 0 || separator != receipt.LastIndexOf('.') || separator == receipt.Length - 1)
        {
            return false;
        }

        try
        {
            byte[] payload = FromBase64Url(receipt[..separator]);
            byte[] signature = FromBase64Url(receipt[(separator + 1)..]);
            if (signature.Length != SignatureBytes)
            {
                return false;
            }

            Span<byte> expectedSignature = stackalloc byte[SignatureBytes];
            bool signatureValid;
            try
            {
                ComputeHmac(base64SigningKey, payload, expectedSignature, allocateKeyBuffer);
                signatureValid = CryptographicOperations.FixedTimeEquals(signature, expectedSignature);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(expectedSignature);
            }

            if (!signatureValid)
            {
                return false;
            }

            HumanAuthorityReceiptClaims? candidate = JsonSerializer.Deserialize<HumanAuthorityReceiptClaims>(payload);
            long current = now.ToUnixTimeSeconds();
            if (candidate is null
                || candidate.Version != 1
                || !string.Equals(candidate.Issuer, Issuer, StringComparison.Ordinal)
                || !string.Equals(candidate.Audience, Audience, StringComparison.Ordinal)
                || !string.Equals(command.Domain, Audience, StringComparison.OrdinalIgnoreCase)
                || candidate.IssuedAtUnixSeconds > current
                || candidate.ExpiresAtUnixSeconds <= current
                || candidate.ExpiresAtUnixSeconds - candidate.IssuedAtUnixSeconds != LifetimeSeconds
                || string.IsNullOrWhiteSpace(candidate.InvocationId)
                || string.IsNullOrWhiteSpace(candidate.Subject)
                || candidate.Permissions is null
                || !string.Equals(candidate.Tenant, command.TenantId, StringComparison.Ordinal)
                || !string.Equals(candidate.Subject, command.UserId, StringComparison.Ordinal)
                || !string.Equals(candidate.CommandDigest, Digest(command), StringComparison.Ordinal))
            {
                return false;
            }

            claims = candidate;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Decodes the Base64 signing key into a temporary buffer, computes HMAC-SHA256, and zeroes the key buffer on every exit path.</summary>
    /// <param name="base64SigningKey">The Base64-encoded HMAC signing key.</param>
    /// <param name="payload">The UTF-8 receipt payload bytes.</param>
    /// <param name="destination">The destination span receiving the 32-byte HMAC digest.</param>
    /// <param name="allocateKeyBuffer">Allocates the temporary buffer that holds the decoded signing key.</param>
    internal static void ComputeHmac(
        string base64SigningKey,
        ReadOnlySpan<byte> payload,
        Span<byte> destination,
        Func<int, byte[]> allocateKeyBuffer)
    {
        ArgumentNullException.ThrowIfNull(base64SigningKey);
        ArgumentNullException.ThrowIfNull(allocateKeyBuffer);

        int maxDecodedLength = base64SigningKey.Length / 4 * 3;
        byte[] keyBuffer = allocateKeyBuffer(maxDecodedLength);
        ArgumentNullException.ThrowIfNull(keyBuffer);
        try
        {
            if (!Convert.TryFromBase64String(base64SigningKey, keyBuffer, out int bytesWritten))
            {
                throw new FormatException("Human authority receipt signing key is not valid Base64.");
            }

            if (bytesWritten < MinKeyBytes)
            {
                throw new InvalidOperationException("Human authority receipt signing key is too short.");
            }

            _ = HMACSHA256.HashData(keyBuffer.AsSpan(0, bytesWritten), payload, destination);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyBuffer);
        }
    }

    private static string[] NormalizePermissions(IReadOnlyCollection<string> permissions, int remainingBudget)
    {
        if (permissions.Count < 0 || permissions.Count > MaxPermissionsInputCount)
        {
            throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
        }

        int maxSinglePermissionLength = MaxPayloadBytes - MinFixedPayloadBytes;
        int seenCount = 0;
        int permissionBudgetRemaining = remainingBudget;
        HashSet<string>? distinctPermissions = null;

        foreach (string permission in permissions)
        {
            if (++seenCount > MaxPermissionsInputCount)
            {
                throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
            }

            if (string.IsNullOrEmpty(permission))
            {
                continue;
            }

            if (permission.Length > maxSinglePermissionLength)
            {
                throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
            }

            if (string.IsNullOrWhiteSpace(permission))
            {
                continue;
            }

            if (distinctPermissions is not null && distinctPermissions.Contains(permission))
            {
                continue;
            }

            int minEntryBytes = permission.Length + 2 + (distinctPermissions is { Count: > 0 } ? 1 : 0);
            if (minEntryBytes > permissionBudgetRemaining)
            {
                throw new InvalidOperationException("Human authority receipt exceeds the maximum allowed size.");
            }

            distinctPermissions ??= new HashSet<string>(StringComparer.Ordinal);
            _ = distinctPermissions.Add(permission);
            permissionBudgetRemaining -= minEntryBytes;
        }

        if (distinctPermissions is null)
        {
            return [];
        }

        string[] normalized = [.. distinctPermissions];
        Array.Sort(normalized, StringComparer.Ordinal);
        return normalized;
    }

    private static string Digest(CommandEnvelope command)
    {
        byte[] canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            command.MessageId,
            command.TenantId,
            command.Domain,
            command.AggregateId,
            command.CommandType,
            PayloadDigest = Convert.ToHexString(SHA256.HashData(command.Payload)),
            command.CorrelationId,
            command.CausationId,
            command.UserId,
            Extensions = command.Extensions?
                .OrderBy(static extension => extension.Key, StringComparer.Ordinal)
                .Select(static extension => new { extension.Key, extension.Value })
                .ToArray(),
        });
        return Convert.ToHexString(SHA256.HashData(canonical));
    }

    private static string Base64Url(ReadOnlySpan<byte> bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string value)
    {
        string padded = value.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight((padded.Length + 3) / 4 * 4, '=');
        return Convert.FromBase64String(padded);
    }
}
