using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;

namespace Hexalith.EventStore.Client.Gateway;

/// <summary>Extends signed bound workload transport with separate governed submit and lookup audiences.</summary>
public static class BoundGovernedCommandProof
{
    /// <summary>The header carrying an action-bound governed proof.</summary>
    public const string HeaderName = "X-Hexalith-Bound-Governed-Command-Proof";

    /// <summary>Signs the whole request with a distinct submit or receipt lookup scope.</summary>
    public static string Issue(GovernedCommandRequest request, string caller, string privateKeyPkcs8Base64,
        DateTimeOffset now, bool lookup = false)
        => BoundStreamReadProof.Issue(Scope(request, lookup), caller, privateKeyPkcs8Base64, now);

    /// <summary>Verifies the exact action, request, evidence and authenticated workload.</summary>
    public static bool Verify(GovernedCommandRequest request, string? proof, string caller,
        string? publicKeySpkiBase64, DateTimeOffset now, bool lookup = false)
    {
        try
        {
            return BoundStreamReadProof.Verify(proof, Scope(request, lookup), caller, publicKeySpkiBase64, now);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or JsonException)
        {
            return false;
        }
    }

    private static StreamReadRequest Scope(GovernedCommandRequest request, bool lookup)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        byte[] exact = JsonSerializer.SerializeToUtf8Bytes(request, JsonSerializerOptions.Web);
        return new StreamReadRequest(request.Command.Tenant, request.Command.Domain,
            $"governed-v1-{(lookup ? "lookup" : "submit")}-{Convert.ToHexString(SHA256.HashData(exact))}");
    }
}
