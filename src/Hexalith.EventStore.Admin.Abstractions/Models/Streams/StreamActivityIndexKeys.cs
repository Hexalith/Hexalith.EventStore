namespace Hexalith.EventStore.Admin.Abstractions.Models.Streams;

/// <summary>State keys that identify the verified stream activity generation.</summary>
public static class StreamActivityIndexKeys
{
    /// <summary>The bounded recent list derived from attributable committed observations.</summary>
    public const string VerifiedRecent = "admin:stream-activity:v2:all";

    /// <summary>Gets the legacy Story 7.23 storage payload key for a scope suffix. Use <see cref="Storage.StorageIndexKeys.VerifiedStorageScope(string?)"/> for disjoint global and tenant storage keys.</summary>
    /// <param name="scope">The legacy storage scope suffix.</param>
    /// <returns>The legacy scope key.</returns>
    public static string VerifiedStorageScope(string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        return $"admin:storage-activity:v2:scope:{scope}";
    }
}
