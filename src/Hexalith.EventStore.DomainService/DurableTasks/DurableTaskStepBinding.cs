using System.Text;
using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>The committed admission bound to one started owner step.</summary>
/// <param name="Task">The admitted task with its original Tenant, actor, operation and request hash.</param>
/// <param name="Number">The one-based step number.</param>
/// <param name="Key">The stable step key.</param>
/// <param name="Fence">The task's current lease generation.</param>
/// <param name="Status">The committed lifecycle state.</param>
/// <param name="Receipt">The committed owner receipt, absent while the step is pending.</param>
/// <remarks>An owner verifying a delegated step checks the target it derives from the step, then re-evaluates the original
/// actor's current authority for the operation. The binding grants no authority. An owner refuses a binding that does not
/// accept the presented fence or active lease by failing the call, without reporting <see cref="DurableTaskEffectLookup.Rejected"/>.</remarks>
public sealed record DurableTaskStepBinding(
    CommittedDurableTaskAdmission Task,
    int Number,
    string Key,
    long Fence,
    DurableTaskStatus Status,
    string? Receipt)
{
    /// <summary>Gets the exclusive UTC expiry of the active worker lease, when leased.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? LeaseExpiresAt { get; init; }

    /// <summary>Gets the bounded private workflow intent persisted atomically with the task admission, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PrivateIntent { get; init; }

    /// <summary>Gets the UTC clock used to evaluate exclusive lease expiry when no explicit timestamp is supplied.</summary>
    [JsonIgnore]
    internal TimeProvider? Clock { get; init; }

    /// <summary>Whether a call presenting this fence may invoke the pending step at the supplied UTC instant.</summary>
    /// <param name="fence">The lease generation presented with the owner call.</param>
    /// <param name="now">The current UTC instant used to enforce exclusive lease expiry.</param>
    /// <returns>True when the step has no receipt, the task is Running or WaitingForDependency, the fence is current and the lease has not expired.</returns>
    public bool AcceptsExecution(long fence, DateTimeOffset now)
        => Receipt is null
            && Fence == fence
            && DurableTaskExecutionState.IsLeased(Status)
            && LeaseExpiresAt is { } expiresAt
            && expiresAt > now;

    /// <summary>Whether a call presenting this fence may invoke the pending step.</summary>
    /// <param name="fence">The lease generation presented with the owner call.</param>
    /// <returns>True when the step has no receipt, the task is Running or WaitingForDependency, the fence is current and the lease has not expired.</returns>
    public bool AcceptsExecution(long fence)
        => AcceptsExecution(fence, (Clock ?? TimeProvider.System).GetUtcNow());

    /// <inheritdoc/>
    public bool Equals(DurableTaskStepBinding? other)
        => other is not null
            && EqualityComparer<CommittedDurableTaskAdmission>.Default.Equals(Task, other.Task)
            && Number == other.Number
            && string.Equals(Key, other.Key, StringComparison.Ordinal)
            && Fence == other.Fence
            && Status == other.Status
            && string.Equals(Receipt, other.Receipt, StringComparison.Ordinal)
            && LeaseExpiresAt == other.LeaseExpiresAt
            && string.Equals(PrivateIntent, other.PrivateIntent, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(Task, Number, Key, Fence, Status, Receipt, LeaseExpiresAt, PrivateIntent);

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Task = ");
        builder.Append(Task);
        builder.Append(", Number = ");
        builder.Append(Number);
        builder.Append(", Key = ");
        builder.Append(Key);
        builder.Append(", Fence = ");
        builder.Append(Fence);
        builder.Append(", Status = ");
        builder.Append(Status);
        builder.Append(", Receipt = ");
        builder.Append(Receipt);
        builder.Append(", LeaseExpiresAt = ");
        builder.Append(LeaseExpiresAt);
        builder.Append(", HasPrivateIntent = ");
        builder.Append(PrivateIntent is not null);
        return true;
    }
}
