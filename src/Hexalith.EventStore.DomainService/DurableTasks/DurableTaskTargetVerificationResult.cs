using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>The narrow, private-intent-free result of verifying one candidate target against a committed Durable Task pending step.</summary>
/// <param name="Matched"><see langword="true"/> when authoritative task, step, lease, worker, fence, deadline, and host membership checks all passed; otherwise <see langword="false"/>.</param>
/// <param name="TenantId">The verified tenant identifier when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="OriginalActorId">The verified original actor identifier when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="AdmissionOperation">The verified versioned admission operation when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="TaskId">The verified task identifier when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="StepNumber">The verified one-based pending step number when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="StepKey">The verified canonical step key when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="Fence">The verified active lease generation when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="LeaseExpiresAt">The authoritative exclusive UTC lease expiry when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="TargetDomain">The verified target domain when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="TargetId">The verified candidate target identifier when <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="Action">The verified opaque owner action when supplied and <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <param name="Phase">The verified opaque workflow phase when supplied and <paramref name="Matched"/> is <see langword="true"/>.</param>
/// <remarks>This contract structurally omits private workflow intent, delegation provenance, lease owner secrets, request digests, prior step receipts, and failure-reason oracles.</remarks>
public sealed record DurableTaskTargetVerificationResult(
    bool Matched,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TenantId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OriginalActorId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AdmissionOperation = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TaskId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? StepNumber = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StepKey = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Fence = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? LeaseExpiresAt = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TargetDomain = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? TargetId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Action = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Phase = null)
{
    /// <summary>The canonical non-disclosing refusal result returned whenever verification fails.</summary>
    public static DurableTaskTargetVerificationResult NotMatched { get; } = new(false);
}
