using System.Security.Cryptography;
using System.Text.Json;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>Domain-separated key derivation and authenticated lifetime-record protection.</summary>
internal static class GovernedRecordCodec
{
    internal static string Index(byte[] key, string purpose, params object?[] components)
        => Convert.ToHexString(HMACSHA256.HashData(key, JsonSerializer.SerializeToUtf8Bytes(
            new object?[] { "hexalith-governed-command-v1", purpose, components }, JsonSerializerOptions.Web)));

    internal static string Digest<T>(T value)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web)));

    internal static byte[] Seal(GovernedCommitRecord record, byte[] key, GovernedCommandInstallation target, string address)
    {
        byte[] clear = JsonSerializer.SerializeToUtf8Bytes(record, JsonSerializerOptions.Web);
        try
        {
            byte[] sealedRecord = new byte[checked(29 + clear.Length)];
            sealedRecord[0] = 1;
            RandomNumberGenerator.Fill(sealedRecord.AsSpan(1, 12));
            using var aes = new AesGcm(key, 16);
            aes.Encrypt(sealedRecord.AsSpan(1, 12), clear, sealedRecord.AsSpan(29),
                sealedRecord.AsSpan(13, 16), Scope(target, address));
            return sealedRecord;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
        }
    }

    internal static GovernedCommitRecord Open(byte[] sealedRecord, byte[] key, GovernedCommandInstallation target, string address)
    {
        if (sealedRecord.Length is < 30 or > 1_048_576 || sealedRecord[0] != 1)
            throw new InvalidOperationException("The governed record has an invalid protected representation.");
        byte[] clear = new byte[sealedRecord.Length - 29];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(sealedRecord.AsSpan(1, 12), sealedRecord.AsSpan(29), sealedRecord.AsSpan(13, 16),
                clear, Scope(target, address));
            return JsonSerializer.Deserialize<GovernedCommitRecord>(clear, JsonSerializerOptions.Web)
                ?? throw new InvalidOperationException("The governed record is unreadable.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
        }
    }

    private static byte[] Scope(GovernedCommandInstallation target, string address)
        => JsonSerializer.SerializeToUtf8Bytes(new[] { "hexalith-governed-command-record-v1", target.Tenant,
            target.InstallationId, target.Component, target.SidecarAppId, address });
}
