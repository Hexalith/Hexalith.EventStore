using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>Security checks for the gateway's short-lived human authority handoff.</summary>
public class HumanAuthorityReceiptCodecTests
{
    private static readonly string _key = Convert.ToBase64String(Enumerable.Repeat((byte)17, 32).ToArray());
    private static readonly DateTimeOffset _now = new(2026, 10, 12, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ValidReceiptBindsAuthenticatedClaimsAndExactCommand()
    {
        CommandEnvelope command = Command();
        string receipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", ["folders:write"], _key, _now);

        HumanAuthorityReceiptCodec.TryVerify(receipt, command, _key, _now.AddSeconds(60), out HumanAuthorityReceiptClaims? claims).ShouldBeTrue();
        claims.ShouldNotBeNull();
        claims.Tenant.ShouldBe("tenant-a");
        claims.Subject.ShouldBe("human-a");
        claims.Permissions.ShouldBe(["folders:write"]);
        claims.InvocationId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void TamperedOrMismatchedReceiptsFailClosed()
    {
        CommandEnvelope command = Command();
        string receipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", ["folders:write"], _key, _now);
        string wrongKey = Convert.ToBase64String(Enumerable.Repeat((byte)18, 32).ToArray());
        string tampered = (receipt[0] == 'A' ? "B" : "A") + receipt[1..];

        HumanAuthorityReceiptCodec.TryVerify(tampered, command, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command, wrongKey, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { TenantId = "tenant-b" }, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { UserId = "human-b" }, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { CommandType = "DeleteFolder" }, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { Domain = "orders" }, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { Payload = Encoding.UTF8.GetBytes("different") }, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { MessageId = "another-message" }, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command with { Extensions = new Dictionary<string, string> { ["taskId"] = "another-task" } }, _key, _now, out _).ShouldBeFalse();
    }

    [Fact]
    public void ExpiredOrPrematureReceiptsFailClosed()
    {
        CommandEnvelope command = Command();
        string receipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [], _key, _now);

        HumanAuthorityReceiptCodec.TryVerify(receipt, command, _key, _now.AddSeconds(-1), out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(receipt, command, _key, _now.AddSeconds(120), out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(null, command, _key, _now, out _).ShouldBeFalse();
    }

    [Fact]
    public void ReceiptNeverEntersArchivedCommandOrExtensions()
    {
        SubmitCommand submit = new("message-a", "tenant-a", "folders", "folder-a", "CreateFolder",
            Encoding.UTF8.GetBytes("{}"), "correlation-a", "human-a")
        {
            HumanAuthority = new HumanAuthoritySource("tenant-a", "human-a", ["folders:write"]),
            HumanAuthorityReceipt = "secret-receipt-marker",
        };
        string archived = JsonSerializer.Serialize(submit.ToArchivedCommand());

        archived.ShouldNotContain("secret-receipt-marker");
        archived.ShouldNotContain("folders:write");
        submit.ToCommandEnvelope().Extensions.ShouldBeNull();
        JsonSerializer.Serialize(submit).ShouldNotContain("secret-receipt-marker");
    }

    [Fact]
    public void IssueAndVerifyAgreeOnExactMaxReceiptLengthBoundaryForSubject()
    {
        HumanAuthorityReceiptCodec.MaxReceiptLength.ShouldBe(16_384);

        string baselineReceipt = HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", [], _key, _now);
        int baselinePayloadBytes = DecodePayloadByteLength(baselineReceipt);
        int maxPayloadBytes = (HumanAuthorityReceiptCodec.MaxReceiptLength - 44) / 4 * 3;
        int exactSubjectLength = "human-a".Length + (maxPayloadBytes - baselinePayloadBytes);

        string maxSubject = new('u', exactSubjectLength);
        CommandEnvelope maxCommand = Command() with { UserId = maxSubject };

        string maxReceipt = HumanAuthorityReceiptCodec.Issue(maxCommand, "tenant-a", maxSubject, [], _key, _now);
        maxReceipt.Length.ShouldBe(HumanAuthorityReceiptCodec.MaxReceiptLength);
        HumanAuthorityReceiptCodec.TryVerify(maxReceipt, maxCommand, _key, _now, out HumanAuthorityReceiptClaims? claims).ShouldBeTrue();
        claims.ShouldNotBeNull();
        claims.Subject.ShouldBe(maxSubject);

        string oversizedSubject = new('u', exactSubjectLength + 1);
        CommandEnvelope oversizedCommand = Command() with { UserId = oversizedSubject };

        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(oversizedCommand, "tenant-a", oversizedSubject, [], _key, _now));
    }

    [Fact]
    public void IssueAndVerifyAgreeOnExactMaxReceiptLengthBoundaryForPermissions()
    {
        string baselineReceipt = HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", ["x"], _key, _now);
        int baselinePayloadBytes = DecodePayloadByteLength(baselineReceipt);
        int maxPayloadBytes = (HumanAuthorityReceiptCodec.MaxReceiptLength - 44) / 4 * 3;
        int exactPermissionLength = 1 + (maxPayloadBytes - baselinePayloadBytes);

        string maxPermission = new('p', exactPermissionLength);
        CommandEnvelope command = Command();

        // Duplicate and whitespace entries normalize away while keeping the issued receipt at the exact ceiling.
        string maxReceipt = HumanAuthorityReceiptCodec.Issue(
            command,
            "tenant-a",
            "human-a",
            [maxPermission, maxPermission, "   ", string.Empty],
            _key,
            _now);
        maxReceipt.Length.ShouldBe(HumanAuthorityReceiptCodec.MaxReceiptLength);
        HumanAuthorityReceiptCodec.TryVerify(maxReceipt, command, _key, _now, out HumanAuthorityReceiptClaims? claims).ShouldBeTrue();
        claims.ShouldNotBeNull();
        claims.Permissions.ShouldBe([maxPermission]);

        string oversizedPermission = new('p', exactPermissionLength + 1);
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [oversizedPermission], _key, _now));
    }

    [Fact]
    public void IssueAndVerifyAgreeAcrossMultiplePermissionsAtBoundary()
    {
        CommandEnvelope command = Command();
        string baselineReceipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [], _key, _now);
        int baselinePayloadBytes = DecodePayloadByteLength(baselineReceipt);
        int maxPayloadBytes = (HumanAuthorityReceiptCodec.MaxReceiptLength - 44) / 4 * 3;
        const int entryBytes = 20; // "\"folders:perm:0000\","
        int maxFittingCount = (maxPayloadBytes - baselinePayloadBytes + 1) / entryBytes;

        string[] fittingPermissions = [.. Enumerable.Range(0, maxFittingCount).Select(index => $"folders:perm:{index:D4}")];
        string receipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", fittingPermissions, _key, _now);
        receipt.Length.ShouldBeLessThanOrEqualTo(HumanAuthorityReceiptCodec.MaxReceiptLength);
        HumanAuthorityReceiptCodec.TryVerify(receipt, command, _key, _now, out HumanAuthorityReceiptClaims? claims).ShouldBeTrue();
        claims.ShouldNotBeNull();
        claims.Permissions.Length.ShouldBe(maxFittingCount);

        string[] overflowingPermissions = [.. Enumerable.Range(0, maxFittingCount + 1).Select(index => $"folders:perm:{index:D4}")];
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", overflowingPermissions, _key, _now));
    }

    [Fact]
    public void IssueRejectsJsonEscapingExpansionOverMaxReceiptLength()
    {
        // 3,000 non-ASCII characters fit under the raw character pre-check, but JSON-escape to 18,000 UTF-8 bytes.
        string escapedSubject = new('\u00E9', 3_000);
        CommandEnvelope command = Command() with { UserId = escapedSubject };

        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", escapedSubject, [], _key, _now));

        string escapedPermission = new('"', 3_000);
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", [escapedPermission], _key, _now));
    }

    [Fact]
    public void IssueRejectsOversizedSubjectTenantAndPermissionsBeforeSerialization()
    {
        string hugeSubject = new('s', 100_000);
        CommandEnvelope hugeSubjectCommand = Command() with { UserId = hugeSubject };
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(hugeSubjectCommand, "tenant-a", hugeSubject, [], _key, _now));

        string hugeTenant = new('t', 100_000);
        CommandEnvelope hugeTenantCommand = Command() with { TenantId = hugeTenant };
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(hugeTenantCommand, hugeTenant, "human-a", [], _key, _now));

        string largeTenant = new('t', 7_000);
        string largeSubject = new('s', 7_000);
        CommandEnvelope combinedCommand = Command() with { TenantId = largeTenant, UserId = largeSubject };
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(combinedCommand, largeTenant, largeSubject, [], _key, _now));

        // Huge duplicate/blank collections fail immediately in O(1) via Count without enumerating.
        var duplicateFlood = new MisleadingCountPermissionCollection(10_000, 10_000, static _ => "folders:write");
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", duplicateFlood, _key, _now));
        duplicateFlood.EnumeratedCount.ShouldBe(0);

        var blankFlood = new MisleadingCountPermissionCollection(10_000, 10_000, static _ => "   ");
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", blankFlood, _key, _now));
        blankFlood.EnumeratedCount.ShouldBe(0);

        // Huge whitespace permission string is rejected in O(1) before whitespace scanning.
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", [new string(' ', 100_000)], _key, _now));

        // Negative or lying Count cannot bypass bounded enumeration.
        var negativeCount = new MisleadingCountPermissionCollection(-1, 1, static _ => "folders:write");
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", negativeCount, _key, _now));
        negativeCount.EnumeratedCount.ShouldBe(0);

        var lyingCount = new MisleadingCountPermissionCollection(1, 10_000, static _ => "folders:write");
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", lyingCount, _key, _now));
        lyingCount.EnumeratedCount.ShouldBeLessThan(10_000);

        // Many distinct medium permissions stop enumerating as soon as the running payload budget is exceeded.
        var distinctOverflow = new MisleadingCountPermissionCollection(
            2_000,
            2_000,
            static index => $"perm-{index:D4}-{new string('x', 200)}");
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(Command(), "tenant-a", "human-a", distinctOverflow, _key, _now));
        distinctOverflow.EnumeratedCount.ShouldBeLessThan(100);
    }

    [Fact]
    public void TryVerifyRejectsReceiptsExceedingMaxReceiptLength()
    {
        CommandEnvelope command = Command();
        string oversizedReceipt = new('a', HumanAuthorityReceiptCodec.MaxReceiptLength + 1);
        string oversizedWhitespace = new(' ', HumanAuthorityReceiptCodec.MaxReceiptLength + 1);

        HumanAuthorityReceiptCodec.TryVerify(oversizedReceipt, command, _key, _now, out _).ShouldBeFalse();
        HumanAuthorityReceiptCodec.TryVerify(oversizedWhitespace, command, _key, _now, out _).ShouldBeFalse();
    }

    [Fact]
    public void IssueZeroesDecodedSigningKeyBufferOnSuccess()
    {
        CommandEnvelope command = Command();
        string paddedKey = Convert.ToBase64String(Enumerable.Range(1, 32).Select(static value => (byte)value).ToArray());
        string unpaddedKey = Convert.ToBase64String(Enumerable.Range(1, 48).Select(static value => (byte)value).ToArray());
        string whitespaceWrappedKey = $" {paddedKey}\r\n";

        foreach (string signingKey in new[] { paddedKey, unpaddedKey, whitespaceWrappedKey })
        {
            Func<int, byte[]> allocator = CreateTrackingKeyBufferAllocator(out List<byte[]> allocatedBuffers);
            string receipt = HumanAuthorityReceiptCodec.Issue(
                command,
                "tenant-a",
                "human-a",
                ["folders:write"],
                signingKey,
                _now,
                allocator);

            allocatedBuffers.Count.ShouldBe(1);
            allocatedBuffers[0].Length.ShouldBeGreaterThanOrEqualTo(32);
            allocatedBuffers[0].ShouldAllBe(static value => value == 0);

            HumanAuthorityReceiptCodec.TryVerify(receipt, command, signingKey.Trim(), _now, out HumanAuthorityReceiptClaims? claims).ShouldBeTrue();
            claims.ShouldNotBeNull();
        }
    }

    [Fact]
    public void IssueZeroesDecodedSigningKeyBufferOnKeyFailureAndSkipsKeyDecodeOnPreSigningFailure()
    {
        CommandEnvelope command = Command();
        string shortKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x3C, 31).ToArray());
        string malformedKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x5A, 24).ToArray()) + "!invalid";

        Func<int, byte[]> shortKeyAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> shortKeyBuffers);
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [], shortKey, _now, shortKeyAllocator));
        shortKeyBuffers.Count.ShouldBe(1);
        shortKeyBuffers[0].ShouldAllBe(static value => value == 0);

        Func<int, byte[]> malformedKeyAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> malformedKeyBuffers);
        _ = Should.Throw<FormatException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [], malformedKey, _now, malformedKeyAllocator));
        malformedKeyBuffers.Count.ShouldBe(1);
        malformedKeyBuffers[0].ShouldAllBe(static value => value == 0);

        Func<int, byte[]> whitespaceKeyAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> whitespaceKeyBuffers);
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [], "    ", _now, whitespaceKeyAllocator));
        whitespaceKeyBuffers.Count.ShouldBe(1);
        whitespaceKeyBuffers[0].ShouldAllBe(static value => value == 0);

        Func<int, byte[]> nullKeyAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> nullKeyBuffers);
        _ = Should.Throw<ArgumentNullException>(
            () => HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", [], null!, _now, nullKeyAllocator));
        nullKeyBuffers.ShouldBeEmpty();

        string escapedSubject = new('\u00E9', 3_000);
        CommandEnvelope escapedOversizedCommand = Command() with { UserId = escapedSubject };
        Func<int, byte[]> escapedOversizedAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> escapedOversizedBuffers);
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(escapedOversizedCommand, "tenant-a", escapedSubject, [], _key, _now, escapedOversizedAllocator));
        escapedOversizedBuffers.ShouldBeEmpty();

        string hugeSubject = new('s', 100_000);
        CommandEnvelope hugeSubjectCommand = Command() with { UserId = hugeSubject };
        Func<int, byte[]> hugeSubjectAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> hugeSubjectBuffers);
        _ = Should.Throw<InvalidOperationException>(
            () => HumanAuthorityReceiptCodec.Issue(hugeSubjectCommand, "tenant-a", hugeSubject, [], _key, _now, hugeSubjectAllocator));
        hugeSubjectBuffers.ShouldBeEmpty();
    }

    [Fact]
    public void TryVerifyZeroesDecodedSigningKeyBufferOnSuccess()
    {
        CommandEnvelope command = Command();
        string receipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", ["folders:write"], _key, _now);

        Func<int, byte[]> allocator = CreateTrackingKeyBufferAllocator(out List<byte[]> allocatedBuffers);
        HumanAuthorityReceiptCodec.TryVerify(receipt, command, _key, _now.AddSeconds(30), out HumanAuthorityReceiptClaims? claims, allocator).ShouldBeTrue();
        claims.ShouldNotBeNull();
        allocatedBuffers.Count.ShouldBe(1);
        allocatedBuffers[0].Length.ShouldBeGreaterThanOrEqualTo(32);
        allocatedBuffers[0].ShouldAllBe(static value => value == 0);
    }

    [Fact]
    public void TryVerifyZeroesDecodedSigningKeyBufferOnVerificationFailures()
    {
        CommandEnvelope command = Command();
        string receipt = HumanAuthorityReceiptCodec.Issue(command, "tenant-a", "human-a", ["folders:write"], _key, _now);
        int dot = receipt.IndexOf('.');
        string badSignatureSegment = (receipt[dot + 1] == 'A' ? "B" : "A") + receipt[(dot + 2)..];
        string badSignatureReceipt = $"{receipt[..dot]}.{badSignatureSegment}";
        string wrongKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x24, 32).ToArray());
        string shortKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x3C, 31).ToArray());
        string malformedKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x5A, 24).ToArray()) + "!invalid";

        byte[] malformedJsonPayload = Encoding.UTF8.GetBytes("{not-json");
        byte[] validSignatureForMalformedJson = HMACSHA256.HashData(Convert.FromBase64String(_key), malformedJsonPayload);
        string malformedJsonReceipt = $"{EncodeBase64Url(malformedJsonPayload)}.{EncodeBase64Url(validSignatureForMalformedJson)}";

        (string Receipt, string Key, DateTimeOffset Timestamp)[] keyDecodedFailureCases =
        [
            (badSignatureReceipt, _key, _now),
            (receipt, wrongKey, _now),
            (malformedJsonReceipt, _key, _now),
            (receipt, _key, _now.AddSeconds(HumanAuthorityReceiptCodec.LifetimeSeconds)),
            (receipt, shortKey, _now),
            (receipt, malformedKey, _now),
        ];

        foreach ((string candidateReceipt, string candidateKey, DateTimeOffset timestamp) in keyDecodedFailureCases)
        {
            Func<int, byte[]> allocator = CreateTrackingKeyBufferAllocator(out List<byte[]> allocatedBuffers);
            HumanAuthorityReceiptCodec.TryVerify(candidateReceipt, command, candidateKey, timestamp, out HumanAuthorityReceiptClaims? claims, allocator).ShouldBeFalse();
            claims.ShouldBeNull();
            allocatedBuffers.Count.ShouldBe(1);
            allocatedBuffers[0].ShouldAllBe(static value => value == 0);
        }

        Func<int, byte[]> nullKeyAllocator = CreateTrackingKeyBufferAllocator(out List<byte[]> nullKeyBuffers);
        HumanAuthorityReceiptCodec.TryVerify(receipt, command, null!, _now, out HumanAuthorityReceiptClaims? nullKeyClaims, nullKeyAllocator).ShouldBeFalse();
        nullKeyClaims.ShouldBeNull();
        nullKeyBuffers.ShouldBeEmpty();
    }

    [Fact]
    public void TryVerifySkipsKeyDecodeAndFailsClosedForMalformedReceiptsAndInvalidSignatureLength()
    {
        CommandEnvelope command = Command();
        string validPayloadSegment = EncodeBase64Url(Encoding.UTF8.GetBytes("{}"));
        string validLengthSignatureSegment = EncodeBase64Url(new byte[32]);
        string shortSignatureSegment = EncodeBase64Url(new byte[16]);
        string longSignatureSegment = EncodeBase64Url(new byte[33]);

        string[] malformedReceipts =
        [
            $"!!!.{validLengthSignatureSegment}",
            $"{validPayloadSegment}.!!!",
            $"{validPayloadSegment}.{shortSignatureSegment}",
            $"{validPayloadSegment}.{longSignatureSegment}",
            "missing-separator",
            "too.many.separators",
            new string('a', HumanAuthorityReceiptCodec.MaxReceiptLength + 1),
        ];

        foreach (string malformedReceipt in malformedReceipts)
        {
            Func<int, byte[]> allocator = CreateTrackingKeyBufferAllocator(out List<byte[]> allocatedBuffers);
            HumanAuthorityReceiptCodec.TryVerify(malformedReceipt, command, _key, _now, out HumanAuthorityReceiptClaims? claims, allocator).ShouldBeFalse();
            claims.ShouldBeNull();
            allocatedBuffers.ShouldBeEmpty();
        }
    }

    [Fact]
    public void ComputeHmacZeroesDecodedSigningKeyBufferWhenHmacOperationThrows()
    {
        Func<int, byte[]> allocator = CreateTrackingKeyBufferAllocator(out List<byte[]> allocatedBuffers);

        _ = Should.Throw<ArgumentException>(() =>
            HumanAuthorityReceiptCodec.ComputeHmac(_key, "payload"u8, new byte[1], allocator));

        allocatedBuffers.Count.ShouldBe(1);
        allocatedBuffers[0].Length.ShouldBeGreaterThanOrEqualTo(32);
        allocatedBuffers[0].ShouldAllBe(static value => value == 0);
    }

    private static Func<int, byte[]> CreateTrackingKeyBufferAllocator(out List<byte[]> allocatedBuffers)
    {
        List<byte[]> buffers = [];
        allocatedBuffers = buffers;
        return length =>
        {
            byte[] buffer = new byte[length];
            Array.Fill(buffer, (byte)0xA5);
            buffers.Add(buffer);
            return buffer;
        };
    }

    private static string EncodeBase64Url(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static int DecodePayloadByteLength(string receipt)
    {
        string payloadPart = receipt[..receipt.IndexOf('.')];
        string padded = payloadPart.Replace('-', '+').Replace('_', '/');
        padded = padded.PadRight((padded.Length + 3) / 4 * 4, '=');
        return Convert.FromBase64String(padded).Length;
    }

    private static CommandEnvelope Command() => new(
        "message-a", "tenant-a", "folders", "folder-a", "CreateFolder",
        Encoding.UTF8.GetBytes("{}"), "correlation-a", "message-a", "human-a", null);
}
