namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>Storage observations held by the verified stream activity producer for one scope.</summary>
/// <param name="Overview">The scope totals derived from observed committed positions.</param>
/// <param name="HotStreams">The bounded list of streams ranked by committed position.</param>
public sealed record VerifiedStreamStorageScope(StorageOverview Overview, IReadOnlyList<StreamStorageInfo> HotStreams);
