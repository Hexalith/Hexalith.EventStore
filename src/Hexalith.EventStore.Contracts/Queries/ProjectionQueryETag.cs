using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Hexalith.EventStore.Contracts.Queries;

/// <summary>
/// Creates strong, self-routing validators for projection-backed query results.
/// </summary>
public static class ProjectionQueryETag
{
    private const int MaxProjectionTypeLength = 100;
    private const int DigestPrefixByteLength = 16;

    /// <summary>
    /// Creates an unquoted validator from a projection type and the exact bytes selected for the query result.
    /// </summary>
    /// <param name="projectionType">The projection type reported by the query result.</param>
    /// <param name="representation">The bytes of the representation returned by the query producer.</param>
    /// <returns>
    /// The base64url-encoded projection type, a period, and the base64url-encoded first 16 bytes of the
    /// representation's SHA-256 hash. Returns <see langword="null"/> when the projection type is missing,
    /// whitespace, longer than 100 characters, or contains a colon.
    /// </returns>
    /// <remarks>Assign the returned value to <see cref="QueryResponseMetadata.ETag"/> for the same representation.</remarks>
    public static string? Create(string? projectionType, ReadOnlySpan<byte> representation)
    {
        if (!IsValidProjectionType(projectionType))
        {
            return null;
        }

        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        _ = SHA256.HashData(representation, digest);
        string encodedType = EncodeProjectionType(projectionType);
        return $"{encodedType}.{Base64Url.EncodeToString(digest[..DigestPrefixByteLength])}";
    }

    /// <summary>
    /// Validates projection type names used by actor caching and producer validators.
    /// </summary>
    /// <param name="projectionType">The projection type name to validate.</param>
    /// <returns><see langword="true"/> when the name contains a non-whitespace character, is at most 100 characters long, and contains no colon.</returns>
    internal static bool IsValidProjectionType([NotNullWhen(true)] string? projectionType)
        => !string.IsNullOrWhiteSpace(projectionType)
            && projectionType.Length <= MaxProjectionTypeLength
            && !projectionType.Contains(':', StringComparison.Ordinal);

    /// <summary>
    /// Encodes a projection type name using unpadded base64url over UTF-8 bytes.
    /// </summary>
    /// <param name="projectionType">The projection type name to encode.</param>
    /// <returns>The base64url-encoded projection type name.</returns>
    internal static string EncodeProjectionType(string projectionType)
        => Base64Url.EncodeToString(Encoding.UTF8.GetBytes(projectionType));
}
