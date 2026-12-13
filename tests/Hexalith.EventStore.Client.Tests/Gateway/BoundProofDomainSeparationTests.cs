using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Gateway;

/// <summary>Verifies cryptographic domain separation across all bound gateway proof types.</summary>
public sealed class BoundProofDomainSeparationTests
{
    private const string Caller = "projects";
    private const string Tenant = "tenant-a";
    private const string Domain = "orders";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Verifies that a valid stream-read proof forged for another proof type's exact request digest is rejected by every other verifier.</summary>
    [Fact]
    public void StreamReadProofWithExactTargetDigestIsRejectedByQueryAndCommandVerifiers()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        DateTimeOffset now = DateTimeOffset.UtcNow;

        BoundOwnerQueryRequest ownerQuery = CreateOwnerQueryRequest();
        BoundWorkloadCommandRequest workloadCommand = CreateWorkloadCommandRequest();
        GovernedCommandRequest governedCommand = CreateGovernedCommandRequest();
        const string statusMessageId = "msg-1";

        StreamReadRequest ownerQueryDigestScope = new(Tenant, Domain, ComputeDigest(ownerQuery));
        StreamReadRequest workloadCommandDigestScope = new(Tenant, Domain, ComputeDigest(workloadCommand));
        StreamReadRequest workloadStatusScope = new(Tenant, BoundWorkloadCommandProof.StatusLookupDomainScope, statusMessageId);
        StreamReadRequest governedSubmitDigestScope = new(Tenant, Domain, $"governed-v1-submit-{ComputeDigest(governedCommand)}");
        StreamReadRequest governedLookupDigestScope = new(Tenant, Domain, $"governed-v1-lookup-{ComputeDigest(governedCommand)}");

        string forgedOwnerQueryProof = BoundStreamReadProof.Issue(ownerQueryDigestScope, Caller, privateKey, now);
        string forgedWorkloadCommandProof = BoundStreamReadProof.Issue(workloadCommandDigestScope, Caller, privateKey, now);
        string forgedWorkloadStatusProof = BoundStreamReadProof.Issue(workloadStatusScope, Caller, privateKey, now);
        string forgedGovernedSubmitProof = BoundStreamReadProof.Issue(governedSubmitDigestScope, Caller, privateKey, now);
        string forgedGovernedLookupProof = BoundStreamReadProof.Issue(governedLookupDigestScope, Caller, privateKey, now);

        // Confirm each forged token is a genuinely valid stream-read proof for that digest scope.
        BoundStreamReadProof.Verify(forgedOwnerQueryProof, ownerQueryDigestScope, Caller, publicKey, now).ShouldBeTrue();
        BoundStreamReadProof.Verify(forgedWorkloadCommandProof, workloadCommandDigestScope, Caller, publicKey, now).ShouldBeTrue();
        BoundStreamReadProof.Verify(forgedWorkloadStatusProof, workloadStatusScope, Caller, publicKey, now).ShouldBeTrue();
        BoundStreamReadProof.Verify(forgedGovernedSubmitProof, governedSubmitDigestScope, Caller, publicKey, now).ShouldBeTrue();
        BoundStreamReadProof.Verify(forgedGovernedLookupProof, governedLookupDigestScope, Caller, publicKey, now).ShouldBeTrue();

        // Confirm every non-stream-read verifier rejects the forged stream-read proof.
        BoundOwnerQueryProof.Verify(ownerQuery, forgedOwnerQueryProof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.Verify(workloadCommand, forgedWorkloadCommandProof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, statusMessageId, forgedWorkloadStatusProof, Caller, publicKey, now).ShouldBeFalse();
        BoundGovernedCommandProof.Verify(governedCommand, forgedGovernedSubmitProof, Caller, publicKey, now, lookup: false).ShouldBeFalse();
        BoundGovernedCommandProof.Verify(governedCommand, forgedGovernedLookupProof, Caller, publicKey, now, lookup: true).ShouldBeFalse();
    }

    /// <summary>Verifies full pairwise cross-protocol isolation across all bound proof issuers and verifiers.</summary>
    [Fact]
    public void EveryBoundProofVerifiesOnlyUnderItsOwnVerifierAndRejectsAllOtherProofTypes()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        DateTimeOffset now = DateTimeOffset.UtcNow;

        StreamReadRequest streamRead = new(Tenant, Domain, "order-1");
        StreamReadRequest nativeScan = new(Tenant, Domain, "order-1", 0, 5, PageSize: 2) { RequireNativeProof = true };
        BoundOwnerQueryRequest ownerQuery = CreateOwnerQueryRequest();
        BoundWorkloadCommandRequest workloadCommand = CreateWorkloadCommandRequest();
        GovernedCommandRequest governedCommand = CreateGovernedCommandRequest();
        const string statusMessageId = "msg-1";

        string ownerQueryDigest = ComputeDigest(ownerQuery);
        string workloadCommandDigest = ComputeDigest(workloadCommand);
        string governedSubmitDigest = $"governed-v1-submit-{ComputeDigest(governedCommand)}";
        string governedLookupDigest = $"governed-v1-lookup-{ComputeDigest(governedCommand)}";

        (string Name, string Proof, StreamReadRequest MatchingStreamScope)[] proofs =
        [
            ("stream-read", BoundStreamReadProof.Issue(streamRead, Caller, privateKey, now), streamRead),
            ("owner-query", BoundOwnerQueryProof.Issue(ownerQuery, Caller, privateKey, now), new StreamReadRequest(Tenant, Domain, ownerQueryDigest)),
            ("workload-command", BoundWorkloadCommandProof.Issue(workloadCommand, Caller, privateKey, now), new StreamReadRequest(Tenant, Domain, workloadCommandDigest)),
            ("workload-command-lookup", BoundWorkloadCommandProof.IssueStatusLookup(Tenant, statusMessageId, Caller, privateKey, now), new StreamReadRequest(Tenant, BoundWorkloadCommandProof.StatusLookupDomainScope, statusMessageId)),
            ("governed-submit", BoundGovernedCommandProof.Issue(governedCommand, Caller, privateKey, now, lookup: false), new StreamReadRequest(Tenant, Domain, governedSubmitDigest)),
            ("governed-lookup", BoundGovernedCommandProof.Issue(governedCommand, Caller, privateKey, now, lookup: true), new StreamReadRequest(Tenant, Domain, governedLookupDigest)),
            ("native-scan", BoundNativeSourceScanProof.Issue(nativeScan, Caller, privateKey, now), nativeScan),
        ];

        foreach ((string name, string proof, StreamReadRequest matchingStreamScope) in proofs)
        {
            BoundStreamReadProof.Verify(proof, matchingStreamScope, Caller, publicKey, now)
                .ShouldBe(name == "stream-read", $"stream-read verifier mismatch for {name}");
            BoundStreamReadProof.Verify(proof, streamRead, Caller, publicKey, now)
                .ShouldBe(name == "stream-read", $"stream-read fixed-scope verifier mismatch for {name}");
            BoundOwnerQueryProof.Verify(ownerQuery, proof, Caller, publicKey, now)
                .ShouldBe(name == "owner-query", $"owner-query verifier mismatch for {name}");
            BoundWorkloadCommandProof.Verify(workloadCommand, proof, Caller, publicKey, now)
                .ShouldBe(name == "workload-command", $"workload-command verifier mismatch for {name}");
            BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, statusMessageId, proof, Caller, publicKey, now)
                .ShouldBe(name == "workload-command-lookup", $"workload-command-lookup verifier mismatch for {name}");
            BoundGovernedCommandProof.Verify(governedCommand, proof, Caller, publicKey, now, lookup: false)
                .ShouldBe(name == "governed-submit", $"governed-submit verifier mismatch for {name}");
            BoundGovernedCommandProof.Verify(governedCommand, proof, Caller, publicKey, now, lookup: true)
                .ShouldBe(name == "governed-lookup", $"governed-lookup verifier mismatch for {name}");
            BoundNativeSourceScanProof.Verify(proof, nativeScan, Caller, publicKey, now)
                .ShouldBe(name == "native-scan", $"native-scan verifier mismatch for {name}");
        }
    }

    /// <summary>Verifies that validly signed tokens with missing, null, empty, whitespace, unknown, or wrong-case purpose fail closed across every verifier.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("empty")]
    [InlineData("whitespace")]
    [InlineData("unknown")]
    [InlineData("wrong-case")]
    public void SignedTokenWithInvalidOrMissingPurposeIsRejectedByEveryVerifier(string scenario)
    {
        using RSA key = RSA.Create(2048);
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        DateTimeOffset now = DateTimeOffset.UtcNow;

        StreamReadRequest streamRead = new(Tenant, Domain, "order-1");
        BoundOwnerQueryRequest ownerQuery = CreateOwnerQueryRequest();
        BoundWorkloadCommandRequest workloadCommand = CreateWorkloadCommandRequest();
        GovernedCommandRequest governedCommand = CreateGovernedCommandRequest();
        const string statusMessageId = "msg-1";

        string streamToken = SignCraftedToken(key, streamRead.AggregateId!, scenario, BoundStreamReadProof.Purpose, now);
        string ownerQueryToken = SignCraftedToken(key, ComputeDigest(ownerQuery), scenario, BoundOwnerQueryProof.Purpose, now);
        string workloadCommandToken = SignCraftedToken(key, ComputeDigest(workloadCommand), scenario, BoundWorkloadCommandProof.Purpose, now);
        string workloadStatusToken = SignCraftedToken(
            key,
            statusMessageId,
            scenario,
            BoundWorkloadCommandProof.StatusLookupPurpose,
            now,
            domain: BoundWorkloadCommandProof.StatusLookupDomainScope);
        string governedSubmitToken = SignCraftedToken(key, $"governed-v1-submit-{ComputeDigest(governedCommand)}", scenario, BoundGovernedCommandProof.SubmitPurpose, now);
        string governedLookupToken = SignCraftedToken(key, $"governed-v1-lookup-{ComputeDigest(governedCommand)}", scenario, BoundGovernedCommandProof.LookupPurpose, now);

        BoundStreamReadProof.Verify(streamToken, streamRead, Caller, publicKey, now).ShouldBeFalse();
        BoundOwnerQueryProof.Verify(ownerQuery, ownerQueryToken, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.Verify(workloadCommand, workloadCommandToken, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, statusMessageId, workloadStatusToken, Caller, publicKey, now).ShouldBeFalse();
        BoundGovernedCommandProof.Verify(governedCommand, governedSubmitToken, Caller, publicKey, now, lookup: false).ShouldBeFalse();
        BoundGovernedCommandProof.Verify(governedCommand, governedLookupToken, Caller, publicKey, now, lookup: true).ShouldBeFalse();
    }

    /// <summary>Verifies that blank purpose arguments fail closed on both issuance and verification helpers.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankPurposeArgumentsFailClosed(string blankPurpose)
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        DateTimeOffset now = DateTimeOffset.UtcNow;
        StreamReadRequest streamRead = new(Tenant, Domain, "order-1");
        string validProof = BoundStreamReadProof.Issue(streamRead, Caller, privateKey, now);

        Should.Throw<ArgumentException>(() => BoundStreamReadProof.IssueForPurpose(streamRead, blankPurpose, Caller, privateKey, now));
        Should.Throw<ArgumentNullException>(() => BoundStreamReadProof.IssueForPurpose(streamRead, null!, Caller, privateKey, now));
        BoundStreamReadProof.VerifyForPurpose(validProof, streamRead, blankPurpose, Caller, publicKey, now).ShouldBeFalse();
        BoundStreamReadProof.VerifyForPurpose(validProof, streamRead, null!, Caller, publicKey, now).ShouldBeFalse();
    }

    /// <summary>Verifies that signed extreme lifetime timestamps cannot bypass the 30-second window through integer overflow.</summary>
    [Theory]
    [InlineData(long.MinValue, long.MaxValue)]
    [InlineData(long.MinValue, 253402300799L)]
    [InlineData(-62135596800L, long.MaxValue)]
    [InlineData(long.MaxValue - 1, long.MaxValue)]
    public void SignedExtremeLifetimeIsRefusedByStreamReadVerifier(long issuedAt, long expiresAt)
    {
        using RSA key = RSA.Create(2048);
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        StreamReadRequest streamRead = new(Tenant, Domain, "order-1");
        var payload = new BoundProofPayload(
            1,
            BoundStreamReadProof.Purpose,
            Caller,
            Tenant,
            Domain,
            streamRead.AggregateId!,
            issuedAt,
            expiresAt,
            new string('a', 32));
        string body = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions));
        string proof = $"{body}.{Base64UrlEncode(key.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))}";

        BoundStreamReadProof.Verify(proof, streamRead, Caller, publicKey, DateTimeOffset.UtcNow).ShouldBeFalse();
    }

    /// <summary>Verifies that status lookup proofs enforce canonical tenant, valid message ID, caller, lifetime, and exact bindings.</summary>
    [Fact]
    public void StatusLookupProofValidatesCanonicalScopeAndRejectsTampering()
    {
        using RSA key = RSA.Create(2048);
        using RSA otherKey = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        string otherPublicKey = Convert.ToBase64String(otherKey.ExportSubjectPublicKeyInfo());
        DateTimeOffset now = DateTimeOffset.UtcNow;
        const string messageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";

        string proof = BoundWorkloadCommandProof.IssueStatusLookup(Tenant, messageId, Caller, privateKey, now);

        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, messageId, proof, Caller, publicKey, now).ShouldBeTrue();
        BoundWorkloadCommandProof.VerifyStatusLookup("tenant-b", messageId, proof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, "01ARZ3NDEKTSV4RRFFQ69G5FAW", proof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, messageId, proof, "other-caller", publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, messageId, proof, Caller, otherPublicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, messageId, proof, Caller, publicKey, now.AddSeconds(31)).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, messageId, proof, Caller, publicKey, now.AddSeconds(-6)).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, messageId, proof + "x", Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup("TENANT-A", messageId, proof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup("system", messageId, proof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup("platform:tenants", messageId, proof, Caller, publicKey, now).ShouldBeFalse();
        BoundWorkloadCommandProof.VerifyStatusLookup(Tenant, "!", proof, Caller, publicKey, now).ShouldBeFalse();

        foreach (string invalidTenant in new[] { "", " ", "TENANT-A", "system", "platform:tenants", "-bad" })
        {
            Should.Throw<ArgumentException>(() =>
                BoundWorkloadCommandProof.IssueStatusLookup(invalidTenant, messageId, Caller, privateKey, now));
        }

        foreach (string invalidMessageId in new[] { "", " ", "!", "-edge-", "bad\nline" })
        {
            Should.Throw<ArgumentException>(() =>
                BoundWorkloadCommandProof.IssueStatusLookup(Tenant, invalidMessageId, Caller, privateKey, now));
        }
    }

    private static BoundOwnerQueryRequest CreateOwnerQueryRequest()
        => new(
            new(Tenant, Domain, "order-1", "GetOrderSummary", Payload: JsonSerializer.SerializeToElement(new { includeItems = true })),
            "actor-1");

    private static BoundWorkloadCommandRequest CreateWorkloadCommandRequest()
        => new(
            new("msg-1", Tenant, Domain, "order-1", "CreateOrder", JsonSerializer.SerializeToElement(new { quantity = 1 }), "corr-1"),
            "actor-1");

    private static GovernedCommandRequest CreateGovernedCommandRequest()
        => new(
            new("msg-1", Tenant, Domain, "order-1", "ApproveOrder", JsonSerializer.SerializeToElement(new { approved = true }), "corr-1"),
            "actor-1",
            "human",
            "contract-v1",
            "op-1",
            0,
            JsonSerializer.SerializeToElement(new { ticket = "t-1" }));

    private static string ComputeDigest<T>(T request)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request, JsonOptions)));

    private static string SignCraftedToken(
        RSA key,
        string aggregateId,
        string scenario,
        string expectedPurpose,
        DateTimeOffset now,
        string domain = Domain)
    {
        long issuedAt = now.ToUnixTimeSeconds();
        long expiresAt = now.AddSeconds(30).ToUnixTimeSeconds();
        string nonce = new('a', 32);

        byte[] json = scenario switch
        {
            "missing" => JsonSerializer.SerializeToUtf8Bytes(
                new
                {
                    version = 1,
                    caller = Caller,
                    tenant = Tenant,
                    domain,
                    aggregateId,
                    issuedAt,
                    expiresAt,
                    nonce,
                },
                JsonOptions),
            "null" => JsonSerializer.SerializeToUtf8Bytes(
                new
                {
                    version = 1,
                    purpose = (string?)null,
                    caller = Caller,
                    tenant = Tenant,
                    domain,
                    aggregateId,
                    issuedAt,
                    expiresAt,
                    nonce,
                },
                JsonOptions),
            "empty" => JsonSerializer.SerializeToUtf8Bytes(
                new BoundProofPayload(1, string.Empty, Caller, Tenant, domain, aggregateId, issuedAt, expiresAt, nonce),
                JsonOptions),
            "whitespace" => JsonSerializer.SerializeToUtf8Bytes(
                new BoundProofPayload(1, "   ", Caller, Tenant, domain, aggregateId, issuedAt, expiresAt, nonce),
                JsonOptions),
            "unknown" => JsonSerializer.SerializeToUtf8Bytes(
                new BoundProofPayload(1, "bound-other-operation", Caller, Tenant, domain, aggregateId, issuedAt, expiresAt, nonce),
                JsonOptions),
            "wrong-case" => JsonSerializer.SerializeToUtf8Bytes(
                new BoundProofPayload(1, expectedPurpose.ToUpperInvariant(), Caller, Tenant, domain, aggregateId, issuedAt, expiresAt, nonce),
                JsonOptions),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        string body = Base64UrlEncode(json);
        string signature = Base64UrlEncode(key.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
        return $"{body}.{signature}";
    }

    private static string Base64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
