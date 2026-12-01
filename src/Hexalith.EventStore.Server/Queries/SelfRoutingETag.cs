
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Hexalith.EventStore.Server.Queries;

/// <summary>
/// Utility for encoding and decoding self-routing ETags.
/// The format is {base64url(projectionType)}.{suffix}. Actor-cache stamps use a
/// base64url GUID suffix, and replay query validators use a base64url content digest suffix.
/// The query endpoint uses the embedded type to check for mixed projections in a conditional request.
/// </summary>
internal static class SelfRoutingETag {
    /// <summary>
    /// Encodes a projection type and suffix into a self-routing ETag.
    /// </summary>
    /// <param name="projectionType">The projection type name.</param>
    /// <param name="suffix">The base64url-encoded GUID or digest suffix.</param>
    /// <returns>A self-routing ETag string containing the encoded type and supplied suffix.</returns>
    public static string Encode(string projectionType, string suffix) {
        string encodedType = EncodeProjectionType(projectionType);
        return $"{encodedType}.{suffix}";
    }

    /// <summary>
    /// Generates a new self-routing ETag with a fresh GUID for the given projection type.
    /// </summary>
    /// <param name="projectionType">The projection type name.</param>
    /// <returns>A self-routing ETag string.</returns>
    public static string GenerateNew(string projectionType) {
        byte[] bytes = Guid.NewGuid().ToByteArray();
        string guid = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        return Encode(projectionType, guid);
    }

    /// <summary>
    /// Attempts to decode the projection type in a self-routing ETag and return the nonempty suffix.
    /// </summary>
    /// <param name="etag">The ETag string to decode.</param>
    /// <param name="projectionType">The decoded projection type, or null if decode fails.</param>
    /// <param name="suffix">The opaque suffix, or null if decode fails.</param>
    /// <returns>True if the ETag was successfully decoded; false otherwise.</returns>
    public static bool TryDecode(string? etag, out string? projectionType, out string? suffix) {
        projectionType = null;
        suffix = null;

        if (string.IsNullOrEmpty(etag)) {
            return false;
        }

        int dotIndex = etag.IndexOf('.');
        if (dotIndex <= 0 || dotIndex >= etag.Length - 1) {
            return false;
        }

        string encodedPrefix = etag[..dotIndex];
        suffix = etag[(dotIndex + 1)..];

        if (string.IsNullOrEmpty(suffix)) {
            return false;
        }

        try {
            string decoded = DecodeProjectionType(encodedPrefix);
            if (string.IsNullOrEmpty(decoded) || decoded.Contains(':')) {
                suffix = null;
                return false;
            }

            projectionType = decoded;
            return true;
        }
        catch (FormatException) {
            suffix = null;
            return false;
        }
    }

    /// <summary>
    /// Validates projection type names used by actor caching and producer validators.
    /// </summary>
    /// <param name="projectionType">The projection type name to validate.</param>
    /// <returns>True when the name contains a non-whitespace character, is at most 100 characters long, and contains no colon.</returns>
    internal static bool IsValidProjectionType([NotNullWhen(true)] string? projectionType)
        => !string.IsNullOrWhiteSpace(projectionType) && projectionType.Length <= 100 && !projectionType.Contains(':');

    private static string EncodeProjectionType(string projectionType) {
        byte[] bytes = Encoding.UTF8.GetBytes(projectionType);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string DecodeProjectionType(string encoded) {
        string padded = encoded.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4) {
            case 2:
                padded += "==";
                break;
            case 3:
                padded += "=";
                break;
            case 1:
                // length % 4 == 1 is always invalid base64
                throw new FormatException("Invalid base64 length.");
        }

        byte[] bytes = Convert.FromBase64String(padded);
        return Encoding.UTF8.GetString(bytes);
    }
}
