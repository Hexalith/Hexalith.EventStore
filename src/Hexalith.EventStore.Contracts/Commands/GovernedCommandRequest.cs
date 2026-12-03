using System.Text.Json;

namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>An exact workload-bound command for the governed owner, or the intent of its read-only receipt lookup.</summary>
/// <param name="Command">The exact addressed command and first-writer provenance.</param>
/// <param name="PrincipalId">The actor represented by the authenticated workload.</param>
/// <param name="PrincipalType">The exact enrolled actor type.</param>
/// <param name="Contract">The immutable owner-qualified command contract identifier.</param>
/// <param name="OperationKey">The opaque lifetime key, scoped to tenant and contract.</param>
/// <param name="ExpectedRevision">The declared domain revision. Zero addresses a new stream.</param>
/// <param name="Evidence">The evidence submitted to the current owner authority.</param>
public sealed record GovernedCommandRequest(SubmitCommandRequest Command, string PrincipalId, string PrincipalType,
    string Contract, string OperationKey, long ExpectedRevision, JsonElement Evidence)
{
    internal static readonly HttpRequestOptionsKey<bool> SingleAttempt = new("Hexalith.EventStore.GovernedCommand.SingleAttempt");
}
