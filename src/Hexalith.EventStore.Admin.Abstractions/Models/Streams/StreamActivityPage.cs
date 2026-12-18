namespace Hexalith.EventStore.Admin.Abstractions.Models.Streams;

/// <summary>A partial view of the bounded verified activity window.</summary>
/// <param name="Items">Authorized positions.</param>
/// <param name="TotalCount">Authorized matches in the window before paging.</param>
/// <param name="ContinuationToken">Protected keyset or null at the end.</param>
/// <param name="PartialCoverage">Always true for a bounded window.</param>
/// <param name="ObservedAtUtc">Owner observation time.</param>
/// <param name="SourceStatus">Freshness of the verified index, independent of the selected streams.</param>
/// <param name="SourceAgeUpperBound">Five minutes when current. When stale, age measured from the
/// start of the source UTC hour, capped at the 24-hour availability limit.</param>
public sealed record StreamActivityPage(
    IReadOnlyList<StreamActivity> Items, int TotalCount, string? ContinuationToken, bool PartialCoverage,
    DateTimeOffset ObservedAtUtc, string SourceStatus, TimeSpan SourceAgeUpperBound)
{
    private static readonly TimeSpan CurrentLimit = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan AvailableLimit = TimeSpan.FromDays(1);

    /// <summary>Classifies an available source or returns null when evidence is unusable.</summary>
    public static string? Classify(TimeSpan age)
        => age < TimeSpan.Zero || age > AvailableLimit ? null
            : age > CurrentLimit ? "Stale" : "Current";

    /// <summary>Measures stale age from the start of the source UTC hour to avoid reporting the exact timestamp.</summary>
    public static TimeSpan AgeUpperBound(DateTimeOffset observed, DateTimeOffset latest)
    {
        if (observed - latest <= CurrentLimit)
        {
            return CurrentLimit;
        }

        long startOfHour = latest.UtcTicks - latest.UtcTicks % TimeSpan.TicksPerHour;
        return TimeSpan.FromTicks(Math.Min(AvailableLimit.Ticks, observed.UtcTicks - startOfHour));
    }

    /// <summary>Verifies the age bound and status at the forwarding boundary.</summary>
    public bool HasValidFreshness()
        => SourceStatus == Classify(SourceAgeUpperBound) && SourceStatus is not null
            && (SourceAgeUpperBound == CurrentLimit || SourceAgeUpperBound == AvailableLimit
                || (SourceStatus == "Stale" && (ObservedAtUtc.UtcTicks - SourceAgeUpperBound.Ticks) % TimeSpan.TicksPerHour == 0));
}
