using System.Buffers.Text;
using System.Security.Cryptography;

using Hexalith.EventStore.Contracts.Queries;

namespace Hexalith.EventStore.Server.Queries;

/// <summary>
/// Creates strong, self-routing validators for projection-backed query results.
/// </summary>
public static class ProjectionQueryETag
{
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
        if (!SelfRoutingETag.IsValidProjectionType(projectionType))
        {
            return null;
        }

        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        _ = SHA256.HashData(representation, digest);
        return SelfRoutingETag.Encode(projectionType, Base64Url.EncodeToString(digest[..16]));
    }
}
