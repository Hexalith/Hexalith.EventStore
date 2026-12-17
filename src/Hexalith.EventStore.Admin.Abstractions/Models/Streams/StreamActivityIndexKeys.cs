namespace Hexalith.EventStore.Admin.Abstractions.Models.Streams;

/// <summary>State keys that identify the verified stream activity generation.</summary>
public static class StreamActivityIndexKeys
{
    /// <summary>The bounded recent list derived from attributable committed observations.</summary>
    public const string VerifiedRecent = "admin:stream-activity:v2:all";

    /// <summary>Gets the producer-owned storage payload key for a scope.</summary>
    /// <param name="scope">The existing storage scope suffix.</param>
    /// <returns>The scope's verified generation key.</returns>
    public static string VerifiedStorageScope(string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        return $"admin:storage-activity:v2:scope:{scope}";
    }
}
