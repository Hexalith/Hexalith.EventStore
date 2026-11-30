using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>Reads durable recovery coverage and bounded reason counts for readiness.</summary>
public sealed class ProcessReadinessHealthCheck(
    ProcessSweepStore sweeps,
    IOptions<EventStoreProcessOptions> options,
    TimeProvider time,
    ProcessReconciler? reconciler = null) : IHealthCheck
{
    private readonly ProcessSweepStore _sweeps = sweeps ?? throw new ArgumentNullException(nameof(sweeps));
    private readonly EventStoreProcessOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly ProcessReconciler? _reconciler = reconciler;
    private readonly ProcessRecoveryDiagnostics? _diagnostics;

    /// <summary>Creates the hosted health check with recovery diagnostics.</summary>
    internal ProcessReadinessHealthCheck(
        ProcessSweepStore sweeps,
        IOptions<EventStoreProcessOptions> options,
        TimeProvider time,
        ProcessReconciler reconciler,
        ProcessRecoveryDiagnostics diagnostics) : this(sweeps, options, time, reconciler)
        => _diagnostics = diagnostics;

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(_options.OperationTimeout);
            ProcessSweepState state = await _sweeps.GetAsync(deadline.Token).WaitAsync(_options.OperationTimeout, cancellationToken).ConfigureAwait(false);
            bool capacityExceeded = state.RetainedCandidates > _options.SupportedCandidateCount;
            var reasons = new Dictionary<string, int>(state.Reasons, StringComparer.Ordinal);
            bool reconcilerRunning = _reconciler?.IsRunning ?? true;
            string? localFailure = AddLocalReasons(reasons, reconcilerRunning);
            var data = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cycle"] = state.Cycle,
                ["complete"] = state.Complete,
                ["unresolved"] = state.Unresolved,
                ["pendingDispositions"] = state.Pending.Count,
                ["pendingPublications"] = state.PendingPublications.Count,
                ["pendingTransitions"] = state.PendingTransitions.Count,
                ["pendingObservations"] = state.PendingObservations.Count,
                ["retainedCandidates"] = state.RetainedCandidates,
                ["capacityExceeded"] = capacityExceeded,
                ["reasonCounts"] = reasons,
            };
            bool fresh = state.LastCompleteAt is { } completed && completed <= _time.GetUtcNow()
                && _time.GetUtcNow() - completed <= _options.ReadinessMaxAge;
            return state.Complete && state.Unresolved == 0 && state.Pending.Count == 0 && state.PendingPublications.Count == 0
                && state.PendingTransitions.Count == 0
                && !capacityExceeded && fresh && localFailure is null && _options.ReconciliationEnabled && reconcilerRunning
                ? HealthCheckResult.Healthy("Process recovery is complete.", data)
                : HealthCheckResult.Degraded("Process recovery is incomplete, unresolved, or overdue.", data: data);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _diagnostics?.RecordFailure("read-readiness", exception);
            var reasons = new Dictionary<string, int>(StringComparer.Ordinal);
            _ = AddLocalReasons(reasons, _reconciler?.IsRunning ?? true);
            return HealthCheckResult.Degraded("Process recovery state is unavailable.", data: new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["stateAvailable"] = false,
                ["reasonCounts"] = reasons,
            });
        }
    }

    private string? AddLocalReasons(Dictionary<string, int> reasons, bool reconcilerRunning)
    {
        string? failure = _reconciler?.LocalFailureReason;
        if (failure is not null) reasons[failure] = Math.Max(1, reasons.GetValueOrDefault(failure));
        if (!_options.ReconciliationEnabled) reasons["reconciliation-disabled"] = Math.Max(1, reasons.GetValueOrDefault("reconciliation-disabled"));
        else if (!reconcilerRunning) reasons["reconciler-stopped"] = Math.Max(1, reasons.GetValueOrDefault("reconciler-stopped"));
        return failure;
    }
}
