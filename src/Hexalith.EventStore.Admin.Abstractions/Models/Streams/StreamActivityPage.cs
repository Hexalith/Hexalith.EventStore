namespace Hexalith.EventStore.Admin.Abstractions.Models.Streams;

/// <summary>A partial view of the bounded verified activity window.</summary>
/// <param name="Items">Authorized positions.</param>
/// <param name="TotalCount">Authorized matches in the window before paging.</param>
/// <param name="ContinuationToken">Protected keyset or null at the end.</param>
/// <param name="PartialCoverage">Always true for a bounded window.</param>
/// <param name="ObservedAtUtc">Owner observation time.</param>
/// <param name="WatermarkUtc">Latest producer observation across the window.</param>
/// <param name="SourceStatus">Current or Stale.</param>
/// <param name="SourceAge">Age at observation.</param>
public sealed record StreamActivityPage(
    IReadOnlyList<StreamActivity> Items, int TotalCount, string? ContinuationToken, bool PartialCoverage,
    DateTimeOffset ObservedAtUtc, DateTimeOffset WatermarkUtc, string SourceStatus, TimeSpan SourceAge)
{
    /// <summary>Classifies an available source or returns null when evidence is unusable.</summary>
    public static string? Classify(TimeSpan age)
        => age < TimeSpan.Zero || age > TimeSpan.FromDays(1) ? null
            : age > TimeSpan.FromMinutes(5) ? "Stale" : "Current";
}
