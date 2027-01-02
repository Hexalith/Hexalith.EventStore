using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>A worker's lease for an exact admitted task and fence.</summary>
/// <param name="Task">The task and its original admitted bindings.</param>
/// <param name="Owner">The worker lease identity.</param>
/// <param name="Fence">The lease generation.</param>
public sealed record DurableTaskLease(CommittedDurableTaskAdmission Task, string Owner, long Fence)
{
    /// <summary>Gets the exclusive UTC expiry of this worker lease, when known.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Gets the authenticated worker identity bound to this lease under the lease CAS, when worker-bound.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WorkerId { get; init; }
}
