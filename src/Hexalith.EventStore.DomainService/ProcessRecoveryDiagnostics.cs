using System.Diagnostics.Metrics;

using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.DomainService;

/// <summary>Records bounded process recovery diagnostics without source or exception details.</summary>
internal sealed partial class ProcessRecoveryDiagnostics : IDisposable
{
    /// <summary>The meter subscribed by a host that registers checkpointed processes.</summary>
    internal const string MeterName = "Hexalith.EventStore.DomainService.Processes";

    private readonly ILogger<ProcessRecoveryDiagnostics> _logger;
    private readonly Counter<long>? _passes;
    private readonly Counter<long>? _failures;

    /// <summary>Creates process recovery instruments for one host.</summary>
    internal ProcessRecoveryDiagnostics(ILogger<ProcessRecoveryDiagnostics> logger)
    {
        _logger = logger;
        Meter = new Meter(MeterName);
        _passes = TryCreateCounter("eventstore.process.reconciliation.passes", "Hosted process reconciliation passes by outcome.");
        _failures = TryCreateCounter("eventstore.process.recovery.failures", "Process recovery failures by stage and kind.");
    }

    /// <summary>Gets the meter for the host's checkpointed process runtime.</summary>
    internal Meter Meter { get; }

    /// <summary>Records a hosted attempt. A null result indicates a pass failure.</summary>
    internal void RecordPass(ProcessReconciliationPass? pass)
    {
        string outcome = pass switch
        {
            null => "failed",
            { Unresolved: > 0 } => "unresolved",
            { CycleComplete: true } => "cycle-complete",
            _ => "cycle-incomplete",
        };
        try
        {
            _passes?.Add(1, new KeyValuePair<string, object?>("process.outcome", outcome));
        }
        catch (Exception)
        {
            // A listener failure must not change recovery behavior.
        }
    }

    /// <summary>Records a failure at a fixed runtime stage using only a bounded exception classification.</summary>
    internal void RecordFailure(string stage, Exception exception)
    {
        string kind = exception switch
        {
            ProcessReadAdmissionException => "read-worker-exhausted",
            TimeoutException or OperationCanceledException => "deadline",
            _ => "operation-failed",
        };

        try
        {
            _failures?.Add(1,
                new KeyValuePair<string, object?>("process.stage", stage),
                new KeyValuePair<string, object?>("process.failure.kind", kind));
        }
        catch (Exception)
        {
            // A listener failure must not change recovery behavior.
        }

        try
        {
            LogRecoveryFailure(_logger, stage, kind);
        }
        catch (Exception)
        {
            // A log provider failure must not change recovery behavior.
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Meter.Dispose();
        }
        catch (Exception)
        {
            // A listener can throw while an instrument is being unpublished.
        }
    }

    private Counter<long>? TryCreateCounter(string name, string description)
    {
        try
        {
            return Meter.CreateCounter<long>(name, description: description);
        }
        catch (Exception)
        {
            // Keep the host and the remaining diagnostics available when a listener rejects publication.
            return null;
        }
    }

    [LoggerMessage(EventId = 200500, Level = LogLevel.Warning,
        Message = "Process recovery failed at {Stage} with {FailureKind}.")]
    private static partial void LogRecoveryFailure(ILogger logger, string stage, string failureKind);
}
