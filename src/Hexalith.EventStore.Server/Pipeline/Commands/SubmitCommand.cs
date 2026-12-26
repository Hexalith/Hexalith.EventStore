
using Hexalith.EventStore.Server.Pipeline;

namespace Hexalith.EventStore.Server.Pipeline.Commands;
/// <summary>
/// Pipeline command for submitting a domain command through the request pipeline.
/// </summary>
public record SubmitCommand(
    string MessageId,
    string Tenant,
    string Domain,
    string AggregateId,
    string CommandType,
    byte[] Payload,
    string CorrelationId,
    string UserId,
    Dictionary<string, string>? Extensions = null,
    bool IsGlobalAdmin = false,
    string? IdempotencyKey = null) : IRequest<SubmitCommandResult>
{
    /// <summary>Server-selected status address that accompanies this execution to its actor.</summary>
    internal string? StatusVersion { get; init; }

    /// <summary>Gateway enrollment for the status archive only. Never supplied by a caller or replay.</summary>
    [System.Runtime.Serialization.IgnoreDataMember]
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid? StatusEnrollment { get; init; }

    /// <summary>Authenticated acting subject captured by the gateway; never bound from command JSON or extensions.</summary>
    [System.Runtime.Serialization.IgnoreDataMember]
    [System.Text.Json.Serialization.JsonIgnore]
    public string? AuthenticatedSubject { get; init; }

    /// <summary>Gateway-only authenticated human claims; excluded from command persistence and client JSON.</summary>
    [System.Runtime.Serialization.IgnoreDataMember]
    [System.Text.Json.Serialization.JsonIgnore]
    public HumanAuthoritySource? HumanAuthority { get; init; }

    /// <summary>Ephemeral signed human receipt, assigned only after idempotency admission fixes the execution identity.</summary>
    [System.Runtime.Serialization.IgnoreDataMember]
    [System.Text.Json.Serialization.JsonIgnore]
    public string? HumanAuthorityReceipt { get; init; }

    /// <summary>Redacts gateway-only claims and payload from diagnostics.</summary>
    public override string ToString() => $"SubmitCommand {{ MessageId = {MessageId}, Tenant = {Tenant}, Domain = {Domain}, AggregateId = {AggregateId}, CommandType = {CommandType}, Payload = [REDACTED], HumanAuthority = [REDACTED] }}";
}
