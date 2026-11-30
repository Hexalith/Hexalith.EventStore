using System.Text.Json.Serialization;

using Hexalith.EventStore.Client.Processes;

namespace Hexalith.EventStore.DomainService;

/// <summary>A counted observation awaiting its source marker and fresh-coverage acknowledgement.</summary>
public sealed record ProcessPendingObservation(ProcessSource Source, long Cycle, bool Unresolved)
{
    /// <summary>The exact source transition examined when this observation was counted.</summary>
    [JsonInclude]
    [JsonPropertyName("observedTransitionToken")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal string? ObservedTransitionToken { get; init; }
}
