using System.Buffers;
using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

using Hexalith.EventStore.Contracts.Queries;

namespace Hexalith.EventStore.Server.Queries;

/// <summary>
/// Utility for encoding and decoding self-routing ETags.
/// The format is <c>{base64url(projectionType)}.{base64url(16-byte-suffix)}</c>. Actor-cache stamps use a
/// 16-byte base64url GUID suffix, and replay query validators use a 16-byte base64url content digest suffix.
/// The query endpoint uses the embedded type to check for mixed projections in a conditional request.
/// </summary>
internal static class SelfRoutingETag
{
    private const int MaxProjectionTypeLength = 100;
    private const int MaxProjectionTypeUtf8ByteLength = MaxProjectionTypeLength * 3;
    private const int MaxEncodedPrefixLength = ((MaxProjectionTypeUtf8ByteLength + 2) / 3) * 4;
    private const int RawSuffixByteLength = 16;
    private const int EncodedSuffixLength = 22;

    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Encodes a projection type and suffix into a self-routing ETag.
    /// </summary>
    /// <param name="projectionType">The projection type name.</param>
    /// <param name="suffix">The base64url-encoded GUID or digest suffix.</param>
    /// <returns>A self-routing ETag string containing the encoded type and supplied suffix.</returns>
    public static string Encode(string projectionType, string suffix)
    {
        string encodedType = EncodeProjectionType(projectionType);
        return $"{encodedType}.{suffix}";
    }

    /// <summary>
    /// Generates a new self-routing ETag with a fresh GUID for the given projection type.
    /// </summary>
    /// <param name="projectionType">The projection type name.</param>
    /// <returns>A self-routing ETag string.</returns>
    public static string GenerateNew(string projectionType)
    {
        Span<byte> bytes = stackalloc byte[RawSuffixByteLength];
        _ = Guid.NewGuid().TryWriteBytes(bytes);
        return Encode(projectionType, Base64Url.EncodeToString(bytes));
    }

    /// <summary>
    /// Attempts to decode a canonical self-routing ETag into its projection type and 16-byte base64url suffix.
    /// </summary>
    /// <param name="etag">The ETag string to decode.</param>
    /// <param name="projectionType">The decoded projection type, or <see langword="null"/> if decode fails.</param>
    /// <param name="suffix">The 22-character canonical base64url suffix, or <see langword="null"/> if decode fails.</param>
    /// <returns>
    /// <see langword="true"/> if <paramref name="etag"/> is a canonical self-routing ETag containing a valid
    /// projection type prefix and a 16-byte base64url suffix; otherwise <see langword="false"/>.
    /// </returns>
    public static bool TryDecode(
        string? etag,
        [NotNullWhen(true)] out string? projectionType,
        [NotNullWhen(true)] out string? suffix)
    {
        projectionType = null;
        suffix = null;

        if (string.IsNullOrEmpty(etag))
        {
            return false;
        }

        int dotIndex = etag.IndexOf('.');
        if (dotIndex <= 0 || dotIndex >= etag.Length - 1)
        {
            return false;
        }

        ReadOnlySpan<char> encodedPrefix = etag.AsSpan(0, dotIndex);
        ReadOnlySpan<char> encodedSuffix = etag.AsSpan(dotIndex + 1);

        if (encodedPrefix.Length > MaxEncodedPrefixLength || encodedSuffix.Length != EncodedSuffixLength)
        {
            return false;
        }

        Span<byte> suffixBytes = stackalloc byte[RawSuffixByteLength];
        if (!TryDecodeCanonicalBase64Url(encodedSuffix, suffixBytes, out int suffixByteCount)
            || suffixByteCount != RawSuffixByteLength)
        {
            return false;
        }

        Span<byte> prefixBytes = stackalloc byte[MaxProjectionTypeUtf8ByteLength];
        if (!TryDecodeCanonicalBase64Url(encodedPrefix, prefixBytes, out int prefixByteCount))
        {
            return false;
        }

        string decoded;
        try
        {
            decoded = _strictUtf8.GetString(prefixBytes[..prefixByteCount]);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        if (!IsValidProjectionType(decoded) || ContainsControlOrFormatCharacter(decoded))
        {
            return false;
        }

        projectionType = decoded;
        suffix = etag[(dotIndex + 1)..];
        return true;
    }

    /// <summary>
    /// Validates projection type names used by actor caching and producer validators.
    /// </summary>
    /// <param name="projectionType">The projection type name to validate.</param>
    /// <returns>True when the name contains a non-whitespace character, is at most 100 characters long, and contains no colon.</returns>
    internal static bool IsValidProjectionType([NotNullWhen(true)] string? projectionType)
        => ProjectionQueryETag.IsValidProjectionType(projectionType);

    private static string EncodeProjectionType(string projectionType)
        => ProjectionQueryETag.EncodeProjectionType(projectionType);

    private static bool TryDecodeCanonicalBase64Url(
        ReadOnlySpan<char> encoded,
        Span<byte> destination,
        out int bytesWritten)
    {
        bytesWritten = 0;
        if (encoded.IsEmpty || encoded.Length % 4 == 1)
        {
            return false;
        }

        if (Base64Url.DecodeFromChars(encoded, destination, out int charsConsumed, out int decodedLength) != OperationStatus.Done
            || charsConsumed != encoded.Length
            || decodedLength == 0)
        {
            return false;
        }

        Span<char> canonical = stackalloc char[encoded.Length];
        if (!Base64Url.TryEncodeToChars(destination[..decodedLength], canonical, out int canonicalLength)
            || canonicalLength != encoded.Length
            || !encoded.SequenceEqual(canonical))
        {
            return false;
        }

        bytesWritten = decodedLength;
        return true;
    }

    private static bool ContainsControlOrFormatCharacter(string value)
    {
        foreach (char character in value)
        {
            if (char.IsControl(character) || char.GetUnicodeCategory(character) == UnicodeCategory.Format)
            {
                return true;
            }
        }

        return false;
    }
}
