using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Server.Configuration;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Bounded background service that inspects open (<see cref="AdminAuditState.Accepted"/>,
/// <see cref="AdminAuditState.Pending"/>, <see cref="AdminAuditState.Indeterminate"/>) Admin audit
/// records and reconciles them against authoritative business evidence without re-executing mutations.
/// </summary>
public sealed class AdminAuditReconciliationService : BackgroundService {
    private const int MaxRecordsPerSweep = 50;

    private readonly ILogger<AdminAuditReconciliationService> _logger;
    private readonly AdminServerOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private int _sweepCursor;

    /// <summary>Initializes a new instance of the <see cref="AdminAuditReconciliationService"/> class.</summary>
    /// <param name="scopeFactory">Service scope factory for per-sweep scoped dependencies.</param>
    /// <param name="options">Admin server options.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="timeProvider">Optional <see cref="TimeProvider"/> seam for deterministic testing.</param>
    public AdminAuditReconciliationService(
        IServiceScopeFactory scopeFactory,
        IOptions<AdminServerOptions> options,
        ILogger<AdminAuditReconciliationService> logger,
        TimeProvider? timeProvider = null) {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Executes one bounded reconciliation pass over open audit records whose age exceeds the configured minimum age.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of open records inspected during this sweep.</returns>
    public async Task<int> RunSweepOnceAsync(CancellationToken ct = default) {
        using IServiceScope scope = _scopeFactory.CreateScope();
        IAdminAuditStore store = scope.ServiceProvider.GetRequiredService<IAdminAuditStore>();
        IAdminMutationAuditCoordinator coordinator = scope.ServiceProvider.GetRequiredService<IAdminMutationAuditCoordinator>();

        IReadOnlyList<string> openIds = await store.GetOpenAuditIdsAsync(ct).ConfigureAwait(false);
        if (openIds.Count == 0) {
            return 0;
        }

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        TimeSpan minAge = TimeSpan.FromSeconds(Math.Max(0, _options.AuditReconciliationMinAgeSeconds));
        int processed = 0;

        // Rotate across the open index so permanently unresolved Indeterminate records at the front
        // can never starve newer reconcilable open records beyond MaxRecordsPerSweep.
        int startIndex = _sweepCursor % openIds.Count;
        int batchCount = Math.Min(MaxRecordsPerSweep, openIds.Count);
        _sweepCursor = (startIndex + batchCount) % openIds.Count;

        for (int offset = 0; offset < batchCount; offset++) {
            string auditId = openIds[(startIndex + offset) % openIds.Count];
            ct.ThrowIfCancellationRequested();
            try {
                (AdminAuditRecord Record, string ETag)? loaded = await store.GetRecordAsync(auditId, ct).ConfigureAwait(false);
                if (loaded is null || AdminAuditStateTransitions.IsTerminal(loaded.Value.Record.State)) {
                    // Prune stale terminal or missing IDs so open-index capacity cannot leak or starve active work.
                    await store.RemoveFromOpenIndexAsync(auditId, ct).ConfigureAwait(false);
                    continue;
                }

                if ((nowUtc - loaded.Value.Record.RequestedAtUtc) < minAge) {
                    continue;
                }

                _ = await coordinator.TryReconcileAsync(auditId, ct).ConfigureAwait(false);
                processed++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                throw;
            }
            catch (Exception ex) {
                _logger.LogWarning(
                    "Audit reconciliation probe failed for open record. AuditId={AuditId} FailureType={FailureType}",
                    auditId,
                    ex.GetType().Name);
            }
        }

        return processed;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        if (!_options.AuditReconciliationEnabled) {
            _logger.LogInformation("Admin audit reconciliation background service is disabled.");
            return;
        }

        int intervalSeconds = Math.Clamp(_options.AuditReconciliationIntervalSeconds, 5, 3_600);
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(intervalSeconds), _timeProvider);

        try {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false)) {
                try {
                    _ = await RunSweepOnceAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
                    return;
                }
                catch (Exception ex) {
                    _logger.LogWarning(
                        "Admin audit reconciliation sweep failed; will retry next cycle. FailureType={FailureType}",
                        ex.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            // Normal graceful host shutdown.
        }
    }
}
