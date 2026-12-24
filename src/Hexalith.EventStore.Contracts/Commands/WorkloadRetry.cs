using Hexalith.EventStore.Contracts.Results;

namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>Opt-in workload protocol for one fresh decision after proven temporary loss of authority.</summary>
public static class WorkloadRetry
{
    /// <summary>Reserved for the authenticated workload submit route.</summary>
    public const string ExtensionKey = "eventstore:workload-retry";

    /// <summary>Resolve the original receipt and execute only its designated successor.</summary>
    public const string Retry = "retry-v1";

    /// <summary>Receiver-only no-effect signal. The optional suffix names a top-level UTC audit instant.</summary>
    public const string NoEffectPrefix = "\"eventstore:authority-unavailable-v1:";

    /// <summary>Advisory returned on exact replay of an eligible no-op. It grants no authority.</summary>
    public const string Retained = """{"workloadRetry":"retained-v1"}""";

    /// <summary>Declare that authority was temporarily unavailable before any domain effect.</summary>
    /// <param name="auditInstant">Optional audit field regenerated at each attempt. Never exclude business input.</param>
    public static DomainResult AuthorityUnavailable(string? auditInstant = null)
        => new UnavailableResult(auditInstant);

    /// <summary>Create an explicit retry request. The actor owns the successor ID and checks the original intent.</summary>
    public static SubmitCommandRequest Request(SubmitCommandRequest original)
    {
        ArgumentNullException.ThrowIfNull(original);
        if (original.Extensions is { Count: > 0 } || original.IdempotencyKey is not null
            || original.CorrelationId is not null && original.CorrelationId != original.MessageId)
        {
            throw new ArgumentException("Expected an unkeyed workload request with its original identity.", nameof(original));
        }

        return original with { Extensions = new(StringComparer.Ordinal) { [ExtensionKey] = Retry } };
    }

    private sealed record UnavailableResult(string? AuditInstant) : DomainResult([])
    {
        public override string ResultPayload => NoEffectPrefix + AuditInstant + '"';
    }
}
