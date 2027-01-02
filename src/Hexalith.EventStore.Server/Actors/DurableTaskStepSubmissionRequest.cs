using System.Runtime.Serialization;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Actor request submitting one Durable Task step command at an exact expected aggregate stream version.</summary>
/// <param name="Command">The command envelope targeting this aggregate actor.</param>
/// <param name="TaskId">The committed Durable Task identifier.</param>
/// <param name="StepNumber">The one-based Durable Task step number.</param>
/// <param name="StepKey">The canonical step key <c>{taskId}/step/{number}</c>.</param>
/// <param name="Fence">The active worker lease generation.</param>
/// <param name="LeaseExpiresAt">The exclusive UTC expiry of the active worker lease.</param>
/// <param name="ExpectedVersion">The expected current aggregate stream version before this step commits.</param>
/// <param name="RequestSha256">The canonical lowercase SHA-256 digest of the admitted request.</param>
[DataContract]
public sealed record DurableTaskStepSubmissionRequest(
    [property: DataMember] CommandEnvelope Command,
    [property: DataMember] string TaskId,
    [property: DataMember] int StepNumber,
    [property: DataMember] string StepKey,
    [property: DataMember] long Fence,
    [property: DataMember] DateTimeOffset LeaseExpiresAt,
    [property: DataMember] long ExpectedVersion,
    [property: DataMember] string RequestSha256)
{
    /// <summary>Gets the optional EventStore-generated lease owner identifier verified against the active task lease.</summary>
    [DataMember(EmitDefaultValue = false)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LeaseOwner { get; init; }

    /// <summary>Gets the optional authenticated worker identifier bound to the active task lease.</summary>
    [DataMember(EmitDefaultValue = false)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WorkerId { get; init; }
}
