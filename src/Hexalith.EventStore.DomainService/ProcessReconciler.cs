using Hexalith.EventStore.Client.Effects;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Processes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>Periodic, persisted, fair source and candidate discovery.</summary>
public sealed class ProcessReconciler(
    IServiceScopeFactory scopes,
    ProcessSweepStore sweeps,
    ProcessCheckpointStore checkpoints,
    IOptions<EventStoreProcessOptions> options,
    TimeProvider time) : BackgroundService
{
    private const int LinkedPageFallbackProbes = 4;

    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly ProcessSweepStore _sweeps = sweeps ?? throw new ArgumentNullException(nameof(sweeps));
    private readonly ProcessCheckpointStore _checkpoints = checkpoints ?? throw new ArgumentNullException(nameof(checkpoints));
    private readonly EventStoreProcessOptions _options = (options ?? throw new ArgumentNullException(nameof(options))).Value;
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly ProcessRecoveryDiagnostics? _diagnostics;
    private int _running;
    private string? _localFailureReason;

    /// <summary>Creates the hosted reconciler with recovery diagnostics.</summary>
    internal ProcessReconciler(
        IServiceScopeFactory scopes,
        ProcessSweepStore sweeps,
        ProcessCheckpointStore checkpoints,
        IOptions<EventStoreProcessOptions> options,
        TimeProvider time,
        ProcessRecoveryDiagnostics diagnostics) : this(scopes, sweeps, checkpoints, options, time)
        => _diagnostics = diagnostics;

    /// <summary>Whether the hosted recovery loop is currently live on this replica.</summary>
    public bool IsRunning => Volatile.Read(ref _running) == 1;

    /// <summary>Bounded local evidence from the latest failed hosted pass.</summary>
    public string? LocalFailureReason => Volatile.Read(ref _localFailureReason);

    /// <inheritdoc/>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        AsyncServiceScope scope = _scopes.CreateAsyncScope();
        await using var disposal = scope.ConfigureAwait(false);
        IServiceProvider provider = scope.ServiceProvider;
        if (provider.GetService<ProcessRegistration>() is not null)
        {
            _ = provider.GetRequiredService<IProcessSourceCatalog>();
            _ = provider.GetRequiredService<IProcessTranslator>();
            _ = provider.GetRequiredService<IProcessDelegationProvider>();
            _ = provider.GetRequiredService<ITrustedEffectSubmitter>();
            _ = provider.GetRequiredService<IEventStoreGatewayClient>();
            _ = provider.GetRequiredService<IProcessDispositionAuthorizer>();
            _ = provider.GetRequiredService<IProcessDispositionAuditSink>();
            _ = provider.GetRequiredService<ProcessDispositionService>();
        }
        await base.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        Volatile.Write(ref _running, 0);
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Runs a bounded pass; all cursor and reason progress survives a restart.</summary>
    public async Task<ProcessReconciliationPass> RunPassAsync(CancellationToken cancellationToken = default)
    {
        // Repair consumes the same finite pass budget as scanning. A one-source
        // pass reserves every third turn for repair so a stuck intent cannot
        // prevent catalog and candidate progress.
        ProcessSweepState beforeRepair = await WithDeadline(ct => _sweeps.GetAsync(ct), cancellationToken).ConfigureAwait(false);
        bool repairTurn = _options.SourcesPerPass > 1 || beforeRepair.Fence % 3 == 0;
        bool repaired = false;
        if (repairTurn)
        {
            if (beforeRepair.NextPublicationRepair)
                repaired = await RecoverOnePublicationAsync(cancellationToken).ConfigureAwait(false)
                    || await RecoverOneDispositionAsync(cancellationToken).ConfigureAwait(false)
                    || await RecoverOneTransitionAsync(beforeRepair, cancellationToken).ConfigureAwait(false);
            else
                repaired = await RecoverOneDispositionAsync(cancellationToken).ConfigureAwait(false)
                    || await RecoverOnePublicationAsync(cancellationToken).ConfigureAwait(false)
                    || await RecoverOneTransitionAsync(beforeRepair, cancellationToken).ConfigureAwait(false);
        }
        ProcessSweepState? state = await WithDeadline(ct => _sweeps.AcquireAsync(ct), cancellationToken).ConfigureAwait(false);
        if (state is null)
        {
            ProcessSweepState current = await WithDeadline(ct => _sweeps.GetAsync(ct), cancellationToken).ConfigureAwait(false);
            return new ProcessReconciliationPass(0, current.Complete, current.Unresolved);
        }

        int examined = 0;
        try
        {
            ProcessPendingObservation[] pendingObservations = [.. state.PendingObservations.Values];
            int pendingStart = pendingObservations.Length == 0 ? 0 : (int)(state.Fence % pendingObservations.Length);
            int budget = _options.SourcesPerPass - (repaired ? 1 : 0);
            int observationBudget = Math.Min(pendingObservations.Length,
                budget > 1 || state.Fence % 2 == 0 ? Math.Min(1, budget) : 0);
            foreach (ProcessPendingObservation pending in pendingObservations.Skip(pendingStart)
                .Concat(pendingObservations.Take(pendingStart)).Take(observationBudget))
            {
                state = await FinishObservationAsync(state, pending, cancellationToken).ConfigureAwait(false);
            }

            AsyncServiceScope scope = _scopes.CreateAsyncScope();
            await using var disposal = scope.ConfigureAwait(false);
            IProcessSourceCatalog catalog = scope.ServiceProvider.GetRequiredService<IProcessSourceCatalog>();
            CheckpointedProcessRunner runner = scope.ServiceProvider.GetRequiredService<CheckpointedProcessRunner>();
            int work = observationBudget;
            ProcessSourcePage? catalogPage = null;
            int catalogOffset = 0;
            while (work < budget && state.PendingObservations.Count < 4096
                && state.SerializedSize() < ProcessSweepState.MaxSerializedBytes - 8192
                && (!state.CatalogComplete || !state.CandidatesComplete))
            {
                bool catalogTurn = state.NextCatalog && !state.CatalogComplete || state.CandidatesComplete;
                if (catalogTurn)
                {
                    (state, bool observed, catalogPage, catalogOffset, bool refused) = await ScanCatalogAsync(
                        state, catalog, runner, catalogPage, catalogOffset, budget - work, cancellationToken).ConfigureAwait(false);
                    if (observed) examined++;
                    if (refused) break;
                }
                else
                {
                    (state, bool observed, bool refused) = await ScanCandidateAsync(state, runner, cancellationToken).ConfigureAwait(false);
                    if (observed) examined++;
                    if (refused) break;
                }

                work++;
            }

            if (state.SerializedSize() >= ProcessSweepState.MaxSerializedBytes - 8192
                && !state.Reasons.ContainsKey("sweep-record-budget"))
                state = await _sweeps.UpdateOwnedAsync(state, current => current.AddReason("sweep-record-budget"), cancellationToken).ConfigureAwait(false);

            if (state.CatalogComplete && state.CandidatesComplete && state.CapacityExceeded
                && !state.Reasons.ContainsKey("capacity-exceeded"))
            {
                state = await _sweeps.UpdateOwnedAsync(state, current => current.AddReason("capacity-exceeded"), cancellationToken).ConfigureAwait(false);
            }

            if (CanComplete(state))
            {
                state = await _sweeps.UpdateOwnedAsync(state, current => CanComplete(current) ? current with
                {
                    Complete = true,
                    LastCompleteAt = _time.GetUtcNow(),
                    CatalogAfterKey = null,
                    TenantPage = 0,
                    TenantOffset = 0,
                    CandidatePage = 0,
                    CandidateOffset = 0,
                    ExpectedTenantPage = false,
                    ExpectedCandidatePage = false,
                    TenantProbeMisses = 0,
                    CandidateProbeMisses = 0,
                } : current, cancellationToken).ConfigureAwait(false);
            }

            return new ProcessReconciliationPass(examined, state.Complete, state.Unresolved);
        }
        finally
        {
            try
            {
                await _sweeps.ReleaseAsync(state, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The durable lease expires; a later pass may take over.
            }
        }
    }

    private static bool CanComplete(ProcessSweepState state) => state.CatalogComplete && state.CandidatesComplete
        && state.Pending.Count == 0 && state.PendingObservations.Count == 0
        && state.PendingPublications.Count == 0 && state.PendingTransitions.Count == 0;

    private async Task<(ProcessSweepState State, bool Observed, ProcessSourcePage? Page, int Offset, bool Refused)> ScanCatalogAsync(
        ProcessSweepState state, IProcessSourceCatalog catalog, CheckpointedProcessRunner runner,
        ProcessSourcePage? page, int offset, int remainingBudget, CancellationToken cancellationToken)
    {
        try
        {
            if (page is null)
            {
                int requestSize = Math.Min(_options.DiscoveryPageSize, remainingBudget);
                page = await WithReadDeadline(ct => catalog.ListAsync(state.CatalogAfterKey, requestSize, ct), cancellationToken).ConfigureAwait(false);
                if (page is null || page.Sources is null || page.Sources.Count > requestSize
                    || page.Sources.Count == 0 && page.NextKey is not null)
                    throw new InvalidOperationException("Process catalog page is invalid.");
                string? previousKey = state.CatalogAfterKey;
                foreach (ProcessSource entry in page.Sources)
                {
                    entry.Validate();
                    if (previousKey is not null && string.CompareOrdinal(entry.CatalogKey, previousKey) <= 0)
                        throw new InvalidOperationException("Process catalog continuation is not a strict keyset.");
                    previousKey = entry.CatalogKey;
                }
                if (page.NextKey is not null && page.NextKey != previousKey)
                    throw new InvalidOperationException("Process catalog continuation is not a strict keyset.");
                offset = 0;
                if (page.IsIncomplete)
                    state = await RecordScanFailureAsync(state, "catalog-unavailable", static current => current, cancellationToken).ConfigureAwait(false);
            }

            if (offset < page.Sources.Count)
            {
                ProcessSource source = page.Sources[offset];
                try
                {
                    if (!await _checkpoints.EnsureCandidateAsync(source, state, cancellationToken).ConfigureAwait(false))
                    {
                        state = await RecordSourceFailureAsync(state, source, "candidate-publication", cancellationToken).ConfigureAwait(false);
                        return await ContinueAfterPublicationFailureAsync(state, source, page, offset, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
                {
                    // A publication intent remains durable; do not move past its catalog key.
                    state = await RecordSourceFailureAsync(state, source, "candidate-publication", cancellationToken).ConfigureAwait(false);
                    return await ContinueAfterPublicationFailureAsync(state, source, page, offset, cancellationToken).ConfigureAwait(false);
                }
                try
                {
                    state = await ObserveAsync(state, source, runner, cancellationToken).ConfigureAwait(false);
                }
                catch (ProcessReadAdmissionException)
                {
                    // A refused source read is worker pressure, not unavailable state.
                    // Keep this catalog key for the next pass and count the refusal once.
                    state = await RecordSourceFailureAsync(state, source, "read-worker-exhausted", cancellationToken, recordScanAdmission: true).ConfigureAwait(false);
                    return (state, false, page, offset, true);
                }
                catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
                {
                    state = await RecordSourceFailureAsync(state, source, "source-state-unavailable", cancellationToken).ConfigureAwait(false);
                }
                bool pageExhausted = offset + 1 == page.Sources.Count;
                string? afterKey = pageExhausted ? page.NextKey : source.CatalogKey;
                state = await _sweeps.UpdateOwnedAsync(state, current =>
                    AdvanceCatalog(current, afterKey, pageExhausted && page.NextKey is null), cancellationToken).ConfigureAwait(false);
                offset++;
                return (state, true, offset == page.Sources.Count ? null : page, offset, false);
            }

            state = await _sweeps.UpdateOwnedAsync(state, static current =>
                AdvanceCatalog(current, current.CatalogAfterKey, complete: true), cancellationToken).ConfigureAwait(false);
            return (state, false, null, 0, false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            // The candidate scan can finish this degraded cycle. Its next cycle
            // starts fresh while catalog discovery retries the last accepted key.
            bool admissionRefused = exception is ProcessReadAdmissionException;
            string reason = admissionRefused ? "read-worker-exhausted" : "catalog-unavailable";
            state = await _sweeps.UpdateOwnedAsync(state, current =>
            {
                ProcessSweepState counted = admissionRefused && current.ScanReadAdmissionRecorded
                    ? current
                    : current.AddReason(reason);
                return WithScanAdmission(counted, admissionRefused) with
                {
                    CatalogComplete = true,
                    CatalogResumeAfterKey = current.CatalogAfterKey,
                    NextCatalog = false,
                };
            }, cancellationToken).ConfigureAwait(false);
            return (state, false, null, 0, false);
        }
    }

    private async Task<(ProcessSweepState State, bool Observed, ProcessSourcePage? Page, int Offset, bool Refused)> ContinueAfterPublicationFailureAsync(
        ProcessSweepState state, ProcessSource source, ProcessSourcePage page, int offset, CancellationToken cancellationToken)
    {
        // The durable intent owns recovery after catalog removal, so this entry may yield
        // to later catalog keys. A failed admission has no intent and must stay at this key.
        bool retained = await _sweeps.HasPendingPublicationAsync(source, cancellationToken).ConfigureAwait(false);
        state = await _sweeps.UpdateOwnedAsync(state, current => AdvanceCatalog(
            current,
            retained ? source.CatalogKey : current.CatalogAfterKey,
            retained && offset + 1 == page.Sources.Count && page.NextKey is null), cancellationToken).ConfigureAwait(false);
        int nextOffset = retained ? offset + 1 : offset;
        return (state, false, retained && nextOffset == page.Sources.Count ? null : page, nextOffset, false);
    }

    private static ProcessSweepState AdvanceCatalog(ProcessSweepState state, string? afterKey, bool complete)
        => state with
        {
            CatalogAfterKey = afterKey,
            CatalogComplete = complete,
            CatalogResumeAfterKey = !complete && state.CatalogResumeAfterKey is not null ? afterKey : null,
            NextCatalog = false,
        };

    private async Task<(ProcessSweepState State, bool Observed, bool Refused)> ScanCandidateAsync(ProcessSweepState state, CheckpointedProcessRunner runner, CancellationToken cancellationToken)
    {
        try
        {
            (ProcessSweepState next, bool observed) = await ScanCandidatePageAsync(state, runner, cancellationToken).ConfigureAwait(false);
            return (next, observed, false);
        }
        catch (ProcessReadAdmissionException)
        {
            // Worker pressure is not evidence about this page. Retain its exact
            // cursor so the next pass must read it before completing coverage.
            // A source failure recorded before this rethrow already set the
            // once-per-cycle marker, including when its category folded to other.
            try
            {
                state = await _sweeps.UpdateOwnedAsync(state, current =>
                    (current.ScanReadAdmissionRecorded ? current : current.AddReason("read-worker-exhausted"))
                        with { NextCatalog = true, ScanReadAdmissionRecorded = true }, cancellationToken).ConfigureAwait(false);
            }
            catch (ProcessReadAdmissionException)
            {
                try
                {
                    state = await WithDeadline(ct => _sweeps.GetAsync(ct), cancellationToken).ConfigureAwait(false);
                }
                catch (ProcessReadAdmissionException)
                {
                    throw;
                }
            }

            return (state, false, true);
        }
    }

    private async Task<(ProcessSweepState State, bool Observed)> ScanCandidatePageAsync(ProcessSweepState state, CheckpointedProcessRunner runner, CancellationToken cancellationToken)
    {
        ProcessIndexPage<string>? tenants;
        try
        {
            tenants = await WithDeadline(ct => _checkpoints.ReadTenantPageAsync(state.TenantPage, ct), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
        {
            int? tail = null;
            try
            {
                tail = await WithDeadline(ct => _checkpoints.ReadTenantTailAsync(ct), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception tailException) when (tailException is not ProcessReadAdmissionException && IsRecoverable(tailException, cancellationToken))
            {
                // The page failure remains unresolved; a finite probe yields to other work.
            }
            bool probe = tail is { } lastPage && state.TenantPage < lastPage
                || state.TenantProbeMisses < LinkedPageFallbackProbes;
            state = await RecordScanFailureAsync(state, "tenant-page-unreadable", current => AdvanceTenantProbe(current, probe), cancellationToken).ConfigureAwait(false);
            return (state, false);
        }

        if (tenants is null)
        {
            int? tail;
            try
            {
                tail = await WithDeadline(ct => _checkpoints.ReadTenantTailAsync(ct), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
            {
                bool probe = state.TenantProbeMisses < LinkedPageFallbackProbes;
                state = await RecordScanFailureAsync(state, "tenant-tail-unreadable", current => AdvanceTenantProbe(current, probe), cancellationToken).ConfigureAwait(false);
                return (state, false);
            }
            bool missing = state.TenantPage <= tail || state.ExpectedTenantPage
                || state.TenantPage == 0 && state.RetainedCandidates > state.PendingPublications.Count;
            bool later = tail is { } lastTenantPage && state.TenantPage < lastTenantPage
                || state.ExpectedTenantPage && state.TenantProbeMisses < LinkedPageFallbackProbes;
            if (missing)
            {
                state = await RecordScanFailureAsync(state, "tenant-page-missing", current => AdvanceTenantProbe(current, later), cancellationToken).ConfigureAwait(false);
            }
            else
            {
                state = await _sweeps.UpdateOwnedAsync(state, CompleteCandidateScan, cancellationToken).ConfigureAwait(false);
            }
            return (state, false);
        }

        if (state.TenantOffset > tenants.Entries.Count)
        {
            state = await RecordScanFailureAsync(state, "tenant-offset-invalid", current => current with
            {
                TenantOffset = tenants.Entries.Count, CandidatePage = 0, CandidateOffset = 0, CandidateRecoveryProbes = 0, NextCatalog = true,
            }, cancellationToken).ConfigureAwait(false);
            return (state, false);
        }

        if (state.TenantOffset >= tenants.Entries.Count)
        {
            if (tenants.NextPage is null)
            {
                int? tail;
                try
                {
                    tail = await WithDeadline(ct => _checkpoints.ReadTenantTailAsync(ct), cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
                {
                    state = await RecordScanFailureAsync(state, "tenant-tail-unreadable",
                        static current => AdvanceTenantProbe(current, probe: true, followsReadablePage: true), cancellationToken).ConfigureAwait(false);
                    return (state, false);
                }
                if (tail > state.TenantPage)
                {
                    state = await RecordScanFailureAsync(state, "tenant-tail-unlinked",
                        static current => AdvanceTenantProbe(current, probe: true, followsReadablePage: true), cancellationToken).ConfigureAwait(false);
                    return (state, false);
                }
            }
            state = await _sweeps.UpdateOwnedAsync(state, current => tenants.NextPage is null
                ? CompleteCandidateScan(current)
                : current with { TenantPage = tenants.NextPage.Value, TenantOffset = 0, CandidatePage = 0, CandidateOffset = 0,
                    ExpectedTenantPage = true, ExpectedCandidatePage = false, TenantProbeMisses = 0, CandidateProbeMisses = 0, CandidateRecoveryProbes = 0, NextCatalog = true }, cancellationToken).ConfigureAwait(false);
            return (state, false);
        }

        string tenant = tenants.Entries[state.TenantOffset];
        ProcessIndexPage<ProcessSource>? candidates;
        try
        {
            candidates = await WithDeadline(ct => _checkpoints.ReadCandidatePageAsync(tenant, state.CandidatePage, ct), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
        {
            // Sequential page keys let the next page be probed even when this page cannot be decoded.
            int? tail = null;
            try
            {
                tail = await WithDeadline(ct => _checkpoints.ReadCandidateTailAsync(tenant, ct), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception tailException) when (tailException is not ProcessReadAdmissionException && IsRecoverable(tailException, cancellationToken))
            {
                // The unreadable page remains unresolved while the finite fallback advances.
            }
            bool probe = tail is { } lastPage && state.CandidatePage < lastPage
                || state.CandidateProbeMisses < LinkedPageFallbackProbes;
            state = await RecordScanFailureAsync(state, "candidate-page-unreadable", current => AdvanceCandidateProbe(current, probe), cancellationToken).ConfigureAwait(false);
            return (state, false);
        }

        if (candidates is null)
        {
            int? tail;
            try
            {
                tail = await WithDeadline(ct => _checkpoints.ReadCandidateTailAsync(tenant, ct), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
            {
                bool probe = state.CandidateProbeMisses < LinkedPageFallbackProbes;
                state = await RecordScanFailureAsync(state, "candidate-tail-unreadable", current => AdvanceCandidateProbe(current, probe), cancellationToken).ConfigureAwait(false);
                return (state, false);
            }
            bool missing = state.CandidatePage <= tail || state.ExpectedCandidatePage || state.CandidatePage == 0;
            bool later = tail is { } lastCandidatePage && state.CandidatePage < lastCandidatePage
                || state.ExpectedCandidatePage && state.CandidateProbeMisses < LinkedPageFallbackProbes;
            if (missing)
            {
                state = await RecordScanFailureAsync(state, "candidate-page-missing", current => AdvanceCandidateProbe(current, later), cancellationToken).ConfigureAwait(false);
            }
            else
            {
                state = await _sweeps.UpdateOwnedAsync(state, static current => AdvanceCandidateProbe(current, probe: false), cancellationToken).ConfigureAwait(false);
            }
            return (state, false);
        }

        if (state.CandidateOffset > candidates.Entries.Count)
        {
            state = await RecordScanFailureAsync(state, "candidate-offset-invalid", current => current with
            {
                CandidateOffset = candidates.Entries.Count, NextCatalog = true,
            }, cancellationToken).ConfigureAwait(false);
            return (state, false);
        }

        if (state.CandidateOffset >= candidates.Entries.Count)
        {
            if (candidates.NextPage is null)
            {
                int? tail;
                try
                {
                    tail = await WithDeadline(ct => _checkpoints.ReadCandidateTailAsync(tenant, ct), cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
                {
                    state = await RecordScanFailureAsync(state, "candidate-tail-unreadable",
                        static current => AdvanceCandidateProbe(current, probe: true, followsReadablePage: true), cancellationToken).ConfigureAwait(false);
                    return (state, false);
                }
                if (tail > state.CandidatePage)
                {
                    state = await RecordScanFailureAsync(state, "candidate-tail-unlinked",
                        static current => AdvanceCandidateProbe(current, probe: true, followsReadablePage: true), cancellationToken).ConfigureAwait(false);
                    return (state, false);
                }
            }
            state = await _sweeps.UpdateOwnedAsync(state, current => candidates.NextPage is null
                ? AdvanceCandidateProbe(current, probe: false)
                : current with { CandidatePage = candidates.NextPage.Value, CandidateOffset = 0,
                    ExpectedCandidatePage = true, CandidateProbeMisses = 0, NextCatalog = true }, cancellationToken).ConfigureAwait(false);
            return (state, false);
        }

        ProcessSource candidate = candidates.Entries[state.CandidateOffset];
        try
        {
            state = await ObserveAsync(state, candidate, runner, cancellationToken).ConfigureAwait(false);
        }
        catch (ProcessReadAdmissionException)
        {
            // Keep both the candidate cursor and its once-per-cycle source marker
            // when admission is lost after the runner has already completed.
            state = await RecordSourceFailureAsync(state, candidate, "read-worker-exhausted", cancellationToken, recordScanAdmission: true).ConfigureAwait(false);
            throw;
        }
        catch (Exception exception) when (exception is not ProcessReadAdmissionException && IsRecoverable(exception, cancellationToken))
        {
            state = await RecordSourceFailureAsync(state, candidate, "source-state-unavailable", cancellationToken).ConfigureAwait(false);
        }
        state = await _sweeps.UpdateOwnedAsync(state, current => current with { CandidateOffset = current.CandidateOffset + 1, NextCatalog = true }, cancellationToken).ConfigureAwait(false);
        return (state, true);
    }

    private static ProcessSweepState AdvanceTenantProbe(ProcessSweepState state, bool probe, bool followsReadablePage = false)
        => probe && state.TenantPage + 1 < ProcessStateKeys.IndexPageLimit
            ? state with
            {
                TenantPage = state.TenantPage + 1, TenantOffset = 0, CandidatePage = 0, CandidateOffset = 0,
                ExpectedTenantPage = true, ExpectedCandidatePage = false,
                TenantProbeMisses = followsReadablePage ? 0 : checked(state.TenantProbeMisses + 1),
                CandidateProbeMisses = 0, CandidateRecoveryProbes = 0, NextCatalog = true,
            }
            : CompleteCandidateScan(state);

    private static ProcessSweepState AdvanceCandidateProbe(ProcessSweepState state, bool probe, bool followsReadablePage = false)
    {
        // Readable pages restart the missing-page fallback. Sparse readable islands
        // still consume the tenant's fairness budget if the next link is missing.
        probe = probe && state.CandidatePage + 1 < ProcessStateKeys.IndexPageLimit;
        int misses = followsReadablePage ? 0 : checked(state.CandidateProbeMisses + 1);
        if (probe && (state.CandidateRecoveryProbes < ProcessSweepState.CandidateRecoveryProbeBudget
            || state.DeferredCandidateScan is { Replaying: true }))
        {
            return state with
            {
                CandidatePage = state.CandidatePage + 1, CandidateOffset = 0,
                ExpectedCandidatePage = true, CandidateProbeMisses = misses,
                CandidateRecoveryProbes = Math.Min(state.CandidateRecoveryProbes + 1, ProcessSweepState.CandidateRecoveryProbeBudget),
                NextCatalog = true,
            };
        }

        // The first long chain reserves the exact resume point for all skipped work.
        // Finish scanning later tenants before revisiting this suffix to preserve their progress.
        ProcessDeferredCandidateScan? deferred = state.DeferredCandidateScan;
        if (probe && deferred is null)
        {
            deferred = new ProcessDeferredCandidateScan(
                state.TenantPage, state.TenantOffset, state.CandidatePage + 1, state.ExpectedTenantPage,
                state.TenantProbeMisses, misses, Replaying: false);
        }

        return state with
        {
            TenantOffset = state.TenantOffset + 1, CandidatePage = 0, CandidateOffset = 0,
            ExpectedCandidatePage = false, CandidateProbeMisses = 0, NextCatalog = true,
            CandidateRecoveryProbes = 0, DeferredCandidateScan = deferred,
        };
    }

    private static ProcessSweepState CompleteCandidateScan(ProcessSweepState state)
    {
        if (state.DeferredCandidateScan is { Replaying: false } deferred)
        {
            return state with
            {
                TenantPage = deferred.TenantPage, TenantOffset = deferred.TenantOffset,
                CandidatePage = deferred.CandidatePage, CandidateOffset = 0,
                ExpectedTenantPage = deferred.ExpectedTenantPage, ExpectedCandidatePage = true,
                TenantProbeMisses = deferred.TenantProbeMisses, CandidateProbeMisses = deferred.CandidateProbeMisses,
                CandidateRecoveryProbes = 0, NextCatalog = true, DeferredCandidateScan = deferred with { Replaying = true },
            };
        }

        return state with
        {
            CandidatesComplete = true, TenantPage = 0, TenantOffset = 0, CandidatePage = 0, CandidateOffset = 0,
            ExpectedTenantPage = false, ExpectedCandidatePage = false, TenantProbeMisses = 0, CandidateProbeMisses = 0,
            CandidateRecoveryProbes = 0, NextCatalog = true, DeferredCandidateScan = null,
        };
    }

    private async Task<ProcessSweepState> ObserveAsync(ProcessSweepState state, ProcessSource source, CheckpointedProcessRunner runner, CancellationToken cancellationToken)
    {
        string key = ProcessStateKeys.SourceId(source);
        if (state.PendingObservations.TryGetValue(key, out ProcessPendingObservation? pending))
            return await FinishObservationAsync(state, pending, cancellationToken).ConfigureAwait(false);

        ProcessSourceState before = await WithDeadline(ct => _checkpoints.GetAsync(source, ct), cancellationToken).ConfigureAwait(false);
        bool transitionNeedsCoverage = state.PendingTransitions.TryGetValue(key, out ProcessPendingTransition? transition)
            && (before.LastTransitionToken == transition.Token
                || before.Owner is null
                || before.LeaseUntil <= _time.GetUtcNow());
        if (before.ObservedCycle == state.Cycle && !transitionNeedsCoverage)
            return await _sweeps.CoverAsync(state, source, cancellationToken).ConfigureAwait(false);

        ProcessRunResult result;
        try
        {
            result = await RunWithSweepRenewalAsync(state, source, runner, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            return await RecordSourceFailureAsync(state, source,
                exception is ProcessReadAdmissionException ? "read-worker-exhausted" : "source-operation", cancellationToken).ConfigureAwait(false);
        }

        ProcessSourceState observation = await WithDeadline(ct => _checkpoints.GetAsync(source, ct), cancellationToken).ConfigureAwait(false);
        bool unresolved = result.Unresolved || observation.Status != ProcessSourceStatus.Active;
        bool alreadyUnresolvedThisCycle = observation.ObservedCycle == state.Cycle && observation.ObservedUnresolved;
        state = await _sweeps.UpdateOwnedAsync(state, current =>
        {
            bool needsMarker = observation.ObservedCycle < current.Cycle
                || unresolved && !alreadyUnresolvedThisCycle
                || current.PendingTransitions.TryGetValue(key, out ProcessPendingTransition? currentTransition)
                    && observation.LastTransitionToken == currentTransition.Token
                || current.PendingObservations.ContainsKey(key);
            if (!needsMarker) return current;
            current.PendingObservations.TryGetValue(key, out ProcessPendingObservation? pending);
            if (pending is null && current.PendingObservations.Count >= 4096)
                throw new InvalidOperationException("Process pending-observation budget exhausted.");
            bool countUnresolved = unresolved && !alreadyUnresolvedThisCycle && pending?.Unresolved != true;
            string reason = result.Status == ProcessSourceStatus.Incomplete && observation.Status == ProcessSourceStatus.Active
                ? result.ReasonCode ?? "source-incomplete"
                : observation.ReasonCode is { Length: > 0 } value && value.Length <= 64 ? value : observation.Status.ToString();
            ProcessSweepState counted = countUnresolved ? current.AddReason(reason) : current;
            return counted with
            {
                PendingObservations = new Dictionary<string, ProcessPendingObservation>(current.PendingObservations, StringComparer.Ordinal)
                {
                    [key] = new ProcessPendingObservation(source, current.Cycle,
                        unresolved || alreadyUnresolvedThisCycle || pending?.Unresolved == true)
                    {
                        ObservedTransitionToken = observation.LastTransitionToken,
                    },
                },
            };
        }, cancellationToken).ConfigureAwait(false);
        if (state.PendingObservations.TryGetValue(key, out ProcessPendingObservation? recorded))
            return await FinishObservationAsync(state, recorded, cancellationToken).ConfigureAwait(false);
        return await _sweeps.CoverAsync(state, source, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ProcessSweepState> RecordSourceFailureAsync(ProcessSweepState state, ProcessSource source, string reason, CancellationToken cancellationToken, bool recordScanAdmission = false)
    {
        string key = ProcessStateKeys.SourceId(source);
        if (state.PendingObservations.TryGetValue(key, out ProcessPendingObservation? pending))
        {
            state = await FinishObservationAsync(state, pending, cancellationToken).ConfigureAwait(false);
            return await RememberScanAdmissionAsync(state, recordScanAdmission, cancellationToken).ConfigureAwait(false);
        }
        string? observedTransitionToken = null;
        try
        {
            ProcessSourceState observed = await WithDeadline(ct => _checkpoints.GetAsync(source, ct), cancellationToken).ConfigureAwait(false);
            observedTransitionToken = observed.LastTransitionToken;
            if (observed.ObservedCycle == state.Cycle && observed.ObservedUnresolved)
            {
                state = await _sweeps.CoverAsync(state, source, cancellationToken).ConfigureAwait(false);
                return await RememberScanAdmissionAsync(state, recordScanAdmission, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            // Corrupt source state cannot provide a usable cycle marker. The pending
            // observation below keeps the reason durable until its marker is repaired.
        }
        state = await _sweeps.UpdateOwnedAsync(state, current =>
        {
            if (current.PendingObservations.ContainsKey(key)) return WithScanAdmission(current, recordScanAdmission);
            if (current.PendingObservations.Count >= 4096)
                throw new InvalidOperationException("Process pending-observation budget exhausted.");
            ProcessSweepState counted = current.AddReason(reason);
            return WithScanAdmission(counted with
            {
                PendingObservations = new Dictionary<string, ProcessPendingObservation>(current.PendingObservations, StringComparer.Ordinal)
                {
                    [key] = new ProcessPendingObservation(source, current.Cycle, true)
                    {
                        ObservedTransitionToken = observedTransitionToken,
                    },
                },
            }, recordScanAdmission);
        }, cancellationToken).ConfigureAwait(false);
        return await FinishObservationAsync(state, state.PendingObservations[key], cancellationToken).ConfigureAwait(false);
    }

    private static ProcessSweepState WithScanAdmission(ProcessSweepState state, bool record)
        => record ? state with { ScanReadAdmissionRecorded = true } : state;

    private Task<ProcessSweepState> RememberScanAdmissionAsync(ProcessSweepState state, bool record, CancellationToken cancellationToken)
    {
        if (!record || state.ScanReadAdmissionRecorded) return Task.FromResult(state);
        return _sweeps.UpdateOwnedAsync(state, static current =>
            current.ScanReadAdmissionRecorded ? current : current with { ScanReadAdmissionRecorded = true }, cancellationToken);
    }

    private async Task<ProcessRunResult> RunWithSweepRenewalAsync(ProcessSweepState state, ProcessSource source, CheckpointedProcessRunner runner, CancellationToken cancellationToken)
    {
        using var work = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task renewal = RenewSweepWhileRunningAsync(state, work);
        try
        {
            return await runner.RunWithSweepAsync(source, state, work.Token).ConfigureAwait(false);
        }
        finally
        {
            work.Cancel();
            try
            {
                await renewal.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Preserve a completed source result. The observation and every
                // later coverage write still verify the durable sweep owner.
            }
        }
    }

    private async Task RenewSweepWhileRunningAsync(ProcessSweepState state, CancellationTokenSource work)
    {
        try
        {
            TimeSpan interval = TimeSpan.FromTicks(Math.Max(TimeSpan.FromMilliseconds(10).Ticks, _options.LeaseDuration.Ticks / 3));
            while (!work.IsCancellationRequested)
            {
                await Task.Delay(interval, _time, work.Token).ConfigureAwait(false);
                _ = await _sweeps.UpdateOwnedAsync(state, static current => current, work.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (work.IsCancellationRequested)
        {
        }
        catch
        {
            work.Cancel();
            throw;
        }
    }

    private async Task<ProcessSweepState> FinishObservationAsync(ProcessSweepState state, ProcessPendingObservation pending, CancellationToken cancellationToken)
    {
        try
        {
            _ = await WithDeadline(ct => _checkpoints.MarkObservedAsync(pending.Source, pending.Cycle, pending.Unresolved, ct), cancellationToken).ConfigureAwait(false);
            return await _sweeps.FinishObservationAsync(state, pending, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            // The sweep already counted this source. Retain the handoff for the next pass.
            _diagnostics?.RecordFailure("finish-observation", exception);
            return state;
        }
    }

    private Task<ProcessSweepState> RecordScanFailureAsync(ProcessSweepState state, string reason, Func<ProcessSweepState, ProcessSweepState> move, CancellationToken cancellationToken)
        => _sweeps.UpdateOwnedAsync(state, current => move(current.AddReason(reason)), cancellationToken);

    private async Task<bool> RecoverOneDispositionAsync(CancellationToken cancellationToken)
    {
        ProcessSweepState current = await WithDeadline(ct => _sweeps.GetAsync(ct), cancellationToken).ConfigureAwait(false);
        string[] keys = [.. current.Pending.Where(static pair => !pair.Value.Applied && pair.Value.MutationCycle == 0)
            .Select(static pair => pair.Key).OrderBy(static key => key, StringComparer.Ordinal)];
        if (keys.Length == 0) return false;
        string key = keys.FirstOrDefault(candidate => string.CompareOrdinal(candidate, current.DispositionRepairAfterKey) > 0) ?? keys[0];
        ProcessPendingDisposition pending = current.Pending[key];
        await _sweeps.AdvanceRepairAsync(key, false, cancellationToken).ConfigureAwait(false);
        try
        {
            _ = await WithRepairDeadline(async ct =>
            {
                ProcessPendingDisposition? claim = await _sweeps.ClaimDispositionAsync(pending.Source, pending.PreparedGeneration, ct).ConfigureAwait(false);
                if (claim is not null)
                {
                    if (await _checkpoints.RevalidateAsync(claim, ct).ConfigureAwait(false))
                        _ = await _sweeps.MarkDispositionAppliedAsync(claim, ct).ConfigureAwait(false);
                    else
                        await _sweeps.ReleaseDispositionClaimAsync(claim, ct).ConfigureAwait(false);
                }
                return true;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            // Prepared evidence stays durable and readiness stays degraded for the next pass.
            _diagnostics?.RecordFailure("repair-disposition", exception);
        }
        return true;
    }

    private async Task<bool> RecoverOnePublicationAsync(CancellationToken cancellationToken)
    {
        ProcessSweepState current = await WithDeadline(ct => _sweeps.GetAsync(ct), cancellationToken).ConfigureAwait(false);
        string[] keys = [.. current.PendingPublications.Keys.OrderBy(static key => key, StringComparer.Ordinal)];
        if (keys.Length == 0) return false;
        string key = keys.FirstOrDefault(candidate => string.CompareOrdinal(candidate, current.PublicationRepairAfterKey) > 0) ?? keys[0];
        ProcessSource source = current.PendingPublications[key];
        await _sweeps.AdvanceRepairAsync(key, true, cancellationToken).ConfigureAwait(false);
        try
        {
            _ = await WithRepairDeadline(ct => _checkpoints.EnsureCandidateAsync(source, current, ct), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            // The exact source identity stays in the sweep for a later retry.
            _diagnostics?.RecordFailure("repair-publication", exception);
        }
        return true;
    }

    private async Task<bool> RecoverOneTransitionAsync(ProcessSweepState beforeRepair, CancellationToken cancellationToken)
    {
        if (beforeRepair.PendingTransitions.Count == 0) return false;
        DateTimeOffset now = _time.GetUtcNow();
        DateTimeOffset legalLeaseEnd = now + EventStoreProcessOptions.MaximumLeaseDuration + TimeSpan.FromMinutes(1);
        if (beforeRepair.Owner is not null && beforeRepair.LeaseUntil is { } leaseUntil && leaseUntil > now && leaseUntil <= legalLeaseEnd)
            return false;
        string[] keys = [.. beforeRepair.PendingTransitions.Keys.OrderBy(static key => key, StringComparer.Ordinal)];
        string key = keys[(int)(beforeRepair.Fence % keys.Length)];
        ProcessPendingTransition pending = beforeRepair.PendingTransitions[key];
        try
        {
            return await WithRepairDeadline(async ct =>
            {
                bool repaired = await _checkpoints.FenceAbandonedTransitionAsync(pending, ct).ConfigureAwait(false);
                if (!beforeRepair.PendingPublications.ContainsKey(key)
                    && !await _checkpoints.ContainsCandidateAsync(pending.Source, ct).ConfigureAwait(false))
                {
                    _ = await _checkpoints.EnsureCandidateAsync(pending.Source, null, ct).ConfigureAwait(false);
                    repaired = true;
                }
                return repaired;
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            // Prepared transition evidence stays durable and readiness stays degraded for the next pass.
            _diagnostics?.RecordFailure("repair-transition", exception);
            return false;
        }
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.ReconciliationEnabled) return;
        Volatile.Write(ref _running, 1);
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    ProcessReconciliationPass pass = await RunPassAsync(stoppingToken).ConfigureAwait(false);
                    Volatile.Write(ref _localFailureReason, null);
                    _diagnostics?.RecordPass(pass);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    Volatile.Write(ref _localFailureReason,
                        exception is ProcessReadAdmissionException ? "read-worker-exhausted" : "hosted-pass-failed");
                    _diagnostics?.RecordFailure("hosted-pass", exception);
                    _diagnostics?.RecordPass(null);
                }

                try
                {
                    await Task.Delay(_options.ReconciliationInterval, _time, stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
        finally
        {
            Volatile.Write(ref _running, 0);
        }
    }

    private Task<T> WithDeadline<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunDeadlineAsync(operation, _options.OperationTimeout, cancellationToken);

    private Task<T> WithRepairDeadline<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunDeadlineAsync(operation, _options.OperationTimeout * 16, cancellationToken);

    private Task WithDeadline(Func<CancellationToken, Task> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunDeadlineAsync(operation, _options.OperationTimeout, cancellationToken);

    private Task<T> WithReadDeadline<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
        => ProcessReadDeadline.RunAsync(operation, _options.OperationTimeout, cancellationToken);

    private static bool IsRecoverable(Exception exception, CancellationToken cancellationToken)
        => exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;
}
