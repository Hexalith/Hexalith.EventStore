using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>Verifies bounded UTF-8 buffering and exact limit enforcement.</summary>
public sealed class BoundedUtf8StreamTests
{
    /// <summary>Writes up to the exact inclusive limit succeed and expose the buffered bytes.</summary>
    [Fact]
    public void WritesUpToExactLimitSucceedAndExposeWrittenBytes()
    {
        using var stream = new BoundedUtf8Stream(16);
        stream.Write("hello "u8);
        stream.Write("world!"u8.ToArray(), 0, 6);
        stream.WriteByte((byte)'1');
        stream.WriteByte((byte)'2');
        stream.WriteByte((byte)'3');
        stream.WriteByte((byte)'4');
        stream.Write(ReadOnlySpan<byte>.Empty);

        stream.Length.ShouldBe(16);
        stream.Position.ShouldBe(16);
        Encoding.UTF8.GetString(stream.WrittenSpan).ShouldBe("hello world!1234");
    }

    /// <summary>Writes exceeding the limit throw immediately without mutating written length.</summary>
    [Fact]
    public void WriteExceedingLimitThrowsBeforeMutatingLength()
    {
        using var stream = new BoundedUtf8Stream(8);
        stream.Write("12345"u8);

        BoundedUtf8StreamLimitExceededException spanEx = Should.Throw<BoundedUtf8StreamLimitExceededException>(
            () => stream.Write("6789"u8));
        spanEx.MaxBytes.ShouldBe(8);
        stream.Length.ShouldBe(5);

        byte[] arrayPayload = "6789"u8.ToArray();
        _ = Should.Throw<BoundedUtf8StreamLimitExceededException>(() => stream.Write(arrayPayload, 0, arrayPayload.Length));
        stream.Length.ShouldBe(5);

        stream.Write("678"u8);
        stream.Length.ShouldBe(8);

        _ = Should.Throw<BoundedUtf8StreamLimitExceededException>(() => stream.WriteByte((byte)'9'));
        stream.Length.ShouldBe(8);
        Encoding.UTF8.GetString(stream.WrittenSpan).ShouldBe("12345678");
    }

    /// <summary>A zero-byte limit permits empty writes and rejects any non-empty write.</summary>
    [Fact]
    public void ZeroLimitAcceptsEmptyWriteAndRejectsNonEmptyWrite()
    {
        using var stream = new BoundedUtf8Stream(0);
        stream.Write(ReadOnlySpan<byte>.Empty);
        stream.Length.ShouldBe(0);
        stream.WrittenSpan.Length.ShouldBe(0);

        _ = Should.Throw<BoundedUtf8StreamLimitExceededException>(() => stream.Write("a"u8));
        _ = Should.Throw<BoundedUtf8StreamLimitExceededException>(() => stream.WriteByte((byte)'a'));
    }

    /// <summary>Disposing the stream prevents subsequent buffer access or writes.</summary>
    [Fact]
    public void DisposedStreamRejectsSubsequentAccess()
    {
        var stream = new BoundedUtf8Stream(16);
        stream.Write("abc"u8);
        stream.Dispose();

        stream.CanWrite.ShouldBeFalse();
        _ = Should.Throw<ObjectDisposedException>(() => stream.Write("d"u8));
        _ = Should.Throw<ObjectDisposedException>(() => stream.WriteByte((byte)'d'));
        _ = Should.Throw<ObjectDisposedException>(() => _ = stream.Length);
        _ = Should.Throw<ObjectDisposedException>(() => _ = stream.WrittenSpan.Length);
    }

    /// <summary>Serializing JSON into the bounded stream matches SerializeToUtf8Bytes at the exact cap and fails one byte over.</summary>
    [Fact]
    public void JsonSerializerMatchesSerializeToUtf8BytesAtExactLimitAndFailsOneByteOver()
    {
        string payload = new('x', 8192);
        byte[] expected = JsonSerializer.SerializeToUtf8Bytes(payload);

        using (var exact = new BoundedUtf8Stream(expected.Length))
        {
            JsonSerializer.Serialize(exact, payload);
            exact.WrittenSpan.ToArray().ShouldBe(expected);
        }

        using var oneShort = new BoundedUtf8Stream(expected.Length - 1);
        _ = Should.Throw<BoundedUtf8StreamLimitExceededException>(() => JsonSerializer.Serialize(oneShort, payload));
    }

    /// <summary>Default System.Text.Json escaping never emits fewer UTF-8 bytes than the early lower-bound estimate for any UTF-16 char.</summary>
    [Fact]
    public void DefaultJsonEscapingNeverEmitsFewerBytesThanLowerBoundForAnyUtf16Char()
    {
        for (int codeUnit = 0; codeUnit <= char.MaxValue; codeUnit++)
        {
            char c = (char)codeUnit;
            int lowerBound = c switch
            {
                '"' or '\\' or '\b' or '\f' or '\n' or '\r' or '\t' => 2,
                >= (char)0x80 => 6,
                _ => JavaScriptEncoder.Default.WillEncode(c) ? 6 : 1,
            };

            byte[] serialized = JsonSerializer.SerializeToUtf8Bytes(c.ToString());
            int actualPayloadBytes = serialized.Length - 2; // Strip surrounding JSON quotes.
            actualPayloadBytes.ShouldBeGreaterThanOrEqualTo(lowerBound, $"Mismatch for U+{codeUnit:X4}");
        }

        byte[] surrogatePairBytes = JsonSerializer.SerializeToUtf8Bytes("\U0001F600");
        (surrogatePairBytes.Length - 2).ShouldBeGreaterThanOrEqualTo(12);
    }
}
