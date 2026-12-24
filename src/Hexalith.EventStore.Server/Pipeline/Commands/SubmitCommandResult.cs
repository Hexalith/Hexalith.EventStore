using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Pipeline.Commands;

/// <summary>
/// Result of processing a <see cref="SubmitCommand"/>.
/// </summary>
public record SubmitCommandResult(
    string CorrelationId,
    string? ResultPayload = null,
    string? MessageId = null)
{
    /// <summary>Indicates affirmative acceptance by dispatch, replay or terminal reconciliation.</summary>
    internal bool AcceptanceConfirmed { get; init; }

    /// <summary>Exact current receipt observed alongside the accepted command and its status.</summary>
    internal Server.Commands.CommandStatusOwnership? Ownership { get; init; }

    /// <summary>Explains the absence of a result payload when command state is known.</summary>
    public ResultPayloadOmissionReason? ResultPayloadOmissionReason { get; init; }
}
