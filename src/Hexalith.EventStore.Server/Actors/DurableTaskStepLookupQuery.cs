using System.Runtime.Serialization;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Actor query looking up the authoritative four-state outcome of a canonical Durable Task step.</summary>
/// <param name="TenantId">The target tenant identifier.</param>
/// <param name="Domain">The target domain name.</param>
/// <param name="AggregateId">The target aggregate identifier.</param>
/// <param name="TaskId">The committed Durable Task identifier.</param>
/// <param name="StepNumber">The one-based Durable Task step number.</param>
/// <param name="StepKey">The canonical step key <c>{taskId}/step/{number}</c>.</param>
/// <param name="ExpectedVersion">The expected pre-commit stream version bound to the step.</param>
/// <param name="RequestSha256">The canonical lowercase SHA-256 digest of the admitted request.</param>
[DataContract]
public sealed record DurableTaskStepLookupQuery(
    [property: DataMember] string TenantId,
    [property: DataMember] string Domain,
    [property: DataMember] string AggregateId,
    [property: DataMember] string TaskId,
    [property: DataMember] int StepNumber,
    [property: DataMember] string StepKey,
    [property: DataMember] long ExpectedVersion,
    [property: DataMember] string RequestSha256);
