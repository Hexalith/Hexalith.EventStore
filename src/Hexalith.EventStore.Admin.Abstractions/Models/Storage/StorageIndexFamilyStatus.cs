namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Outcome status for an individual storage index family during a rebuild run.
/// </summary>
public enum StorageIndexFamilyStatus
{
    /// <summary>The family has not yet completed rebuilding.</summary>
    Pending = 0,

    /// <summary>The family was deterministically rebuilt from authoritative tenant-scoped sources.</summary>
    Rebuilt = 1,

    /// <summary>The family was partially rebuilt; at least one tenant or global union lacked an authoritative source and remains withheld.</summary>
    PartiallyRebuilt = 2,

    /// <summary>The family has no authoritative source; legacy ambiguous buckets were withheld and never copied.</summary>
    UnavailableNoAuthoritativeSource = 3,
}
