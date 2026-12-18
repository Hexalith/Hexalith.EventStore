using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Models.Streams;

/// <summary>A committed position. The activity index supplies no retention or lifecycle evidence.</summary>
/// <param name="TenantId">Canonical public tenant.</param>
/// <param name="Domain">Canonical domain.</param>
/// <param name="AggregateId">Case-sensitive identifier.</param>
/// <param name="CommittedPosition">Last committed sequence number.</param>
/// <param name="LastActivityUtc">Producer observation.</param>
/// <param name="RetainedEventCount">Unknown.</param>
/// <param name="HasSnapshot">Unknown.</param>
/// <param name="LifecycleStatus">Unknown.</param>
public sealed record StreamActivity(
    string TenantId, string Domain, string AggregateId, long CommittedPosition, DateTimeOffset LastActivityUtc,
    long? RetainedEventCount, bool? HasSnapshot, string? LifecycleStatus)
{
    /// <summary>Checks producer identity and position without changing the aggregate's casing.</summary>
    public bool IsValid(DateTimeOffset watermark)
    {
        if (CommittedPosition <= 0 || LastActivityUtc == default || LastActivityUtc.Offset != TimeSpan.Zero
            || LastActivityUtc > watermark || RetainedEventCount is not null || HasSnapshot is not null
            || LifecycleStatus is not null)
        {
            return false;
        }

        try
        {
            var identity = new AggregateIdentity(TenantId, Domain, AggregateId);
            return identity.TenantId == TenantId && identity.Domain == Domain;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Orders newest first, then breaks ties by ordinal domain and aggregate within a tenant.</summary>
    public static int Compare(StreamActivity left, StreamActivity right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        int activity = right.LastActivityUtc.CompareTo(left.LastActivityUtc);
        if (activity != 0)
        {
            return activity;
        }

        int domain = string.CompareOrdinal(left.Domain, right.Domain);
        return domain != 0 ? domain : string.CompareOrdinal(left.AggregateId, right.AggregateId);
    }
}
