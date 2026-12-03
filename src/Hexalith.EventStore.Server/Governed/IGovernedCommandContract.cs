using System.Text.Json;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>Owner-enrolled pure command contract pinned to one domain and command type.</summary>
public interface IGovernedCommandContract
{
    /// <summary>Gets the exact lifetime contract namespace, including its semantic version.</summary>
    string Id { get; }

    /// <summary>Gets the exact owner-exclusive domain.</summary>
    string Domain { get; }

    /// <summary>Gets the exact command type.</summary>
    string CommandType { get; }

    /// <summary>Validates and normalizes all accepted inputs. Unknown or invalid input must refuse.</summary>
    JsonElement Normalize(JsonElement input);

    /// <summary>
    /// Evaluates a candidate against the exact committed stream without external mutation.
    /// Null refuses. Rejection events and ordinary command handlers are not accepted.
    /// </summary>
    ValueTask<GovernedCommandEffect?> EvaluateAsync(AggregateIdentity target, JsonElement normalizedInput,
        long currentDomainRevision, IReadOnlyList<EventEnvelope> stream, CancellationToken cancellationToken);

    /// <summary>Validates the proposed typed events, new domain revision and exact application result.</summary>
    bool VerifyEffect(GovernedCommandEffect effect, long currentDomainRevision);
}
