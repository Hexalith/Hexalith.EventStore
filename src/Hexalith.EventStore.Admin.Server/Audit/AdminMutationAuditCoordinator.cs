using System.Net.Sockets;

using Dapr;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Tenants.Contracts.Identity;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Default implementation of <see cref="IAdminMutationAuditCoordinator"/> and <see cref="IAdminMutationAuditExecutor"/>
/// coordinating fail-closed durable audit admission, fencing, crash recovery, reconciliation, terminalization,
/// and bounded denial audits.
/// </summary>
internal sealed class AdminMutationAuditCoordinator : IAdminMutationAuditCoordinator, IAdminMutationAuditExecutor {
    private readonly IAdminAuditEvidenceResolver _evidenceResolver;
    private readonly ILogger<AdminMutationAuditCoordinator> _logger;
    private readonly AdminServerOptions _options;
    private readonly IAdminAuditStore _store;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="AdminMutationAuditCoordinator"/> class.</summary>
    /// <param name="store">Durable audit state store.</param>
    /// <param name="evidenceResolver">Authoritative business evidence resolver.</param>
    /// <param name="options">Admin server options.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="timeProvider">Optional time provider for deterministic testing.</param>
    public AdminMutationAuditCoordinator(
        IAdminAuditStore store,
        IAdminAuditEvidenceResolver evidenceResolver,
        IOptions<AdminServerOptions> options,
        ILogger<AdminMutationAuditCoordinator> logger,
        TimeProvider? timeProvider = null) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(evidenceResolver);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _store = store;
        _evidenceResolver = evidenceResolver;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<IActionResult> ExecuteAsync(
        HttpContext httpContext,
        AdminMutationAuditContext mutationContext,
        Func<string, AdminAuditRecord?, CancellationToken, Task<AdminMutationExecutionOutcome>> executeMutationAsync,
        Func<AdminAuditRecord, CancellationToken, Task<IActionResult>>? mapConvergedResultAsync = null,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(mutationContext);
        ArgumentNullException.ThrowIfNull(executeMutationAsync);

        AdminMutationAuditCatalogEntry catalogEntry = AdminMutationAuditCatalog.GetRequired(mutationContext.ActionName);
        if (catalogEntry.OperationKind != AdminAuditOperationKind.StateMutating) {
            throw new InvalidOperationException($"Action '{mutationContext.ActionName}' is not classified as StateMutating.");
        }

        // 1. Re-verify current authenticated human authority (AD-10).
        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(httpContext.User);
        if (!authority.IsValid || !authority.IsHumanBearer || string.IsNullOrWhiteSpace(authority.Subject)) {
            await RecordDenialCoreAsync(
                httpContext,
                catalogEntry,
                StatusCodes.Status403Forbidden,
                AdminAuditReasonCodes.ForbiddenPolicy,
                validatedAuthorizedTenantId: null,
                ct).ConfigureAwait(false);
            return AdminAuthorizationDenial.Forbidden(httpContext);
        }

        string? canonicalTenant = null;
        if (mutationContext.ScopeKind == AdminAuditScopeKind.Tenant) {
            if (!TenantCanonicalizer.TryCanonicalize(mutationContext.TenantId, out string normalized)
                || (!authority.IsGlobalAdministrator && !authority.Tenants.Contains(normalized))) {
                await RecordDenialCoreAsync(
                    httpContext,
                    catalogEntry,
                    StatusCodes.Status403Forbidden,
                    AdminAuditReasonCodes.ForbiddenTenantScope,
                    validatedAuthorizedTenantId: null,
                    ct).ConfigureAwait(false);
                return AdminAuthorizationDenial.Forbidden(httpContext);
            }

            canonicalTenant = normalized;
        }

        // 2. Resolve and validate stable OperationId (never accepting raw or conflicting idempotency keys).
        if (!TryResolveOperationId(httpContext, mutationContext.DomainOperationId, out string operationId, out string? operationIdError)) {
            await RecordDenialCoreAsync(
                httpContext,
                catalogEntry,
                StatusCodes.Status400BadRequest,
                AdminAuditReasonCodes.ValidationFailed,
                canonicalTenant,
                ct).ConfigureAwait(false);
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                httpContext,
                operationIdError ?? "Invalid operation identity.");
        }

        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(httpContext);
        string safeActor = AdminAuditSanitizer.SanitizeSegment(authority.Subject, "authenticated", AdminAuditRecord.MaxIdentifierLength);
        string permissionContext = BuildPermissionContext(httpContext, authority, catalogEntry);
        string safeTarget = AdminAuditSanitizer.SanitizeSegment(mutationContext.TargetIdentity, "target", AdminAuditRecord.MaxSafeTextLength);
        string fingerprint = AdminAuditSanitizer.ComputeRequestFingerprint(
            mutationContext.ActionName,
            mutationContext.ScopeKind,
            canonicalTenant,
            safeTarget,
            mutationContext.RequestParameterDiscriminator);
        string? safeEvidenceHint = AdminAuditSanitizer.SanitizeEvidenceReference(mutationContext.EvidenceReferenceHint);

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        int retentionDays = Math.Clamp(_options.AuditRetentionDays, 30, 3_650);
        int leaseSeconds = Math.Clamp(_options.AuditExecutionLeaseSeconds, 5, 300);
        string leaseOwner = UniqueIdHelper.GenerateSortableUniqueStringId();
        DateTimeOffset leaseExpiresAtUtc = nowUtc.AddSeconds(leaseSeconds);
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();

        // A crash after sending a tenant command must leave its status key discoverable.
        bool isTenantCommand = catalogEntry.ControllerType == nameof(AdminTenantsController);
        if (isTenantCommand) {
            safeEvidenceHint = $"command:{TenantIdentity.DefaultTenantId}:{auditId}";
        }

        AdminAuditRecord intent = new(
            AuditId: auditId,
            OperationId: operationId,
            Action: mutationContext.ActionName,
            State: AdminAuditState.Accepted,
            ActorSubject: safeActor,
            PermissionContext: permissionContext,
            ScopeKind: mutationContext.ScopeKind,
            TenantId: canonicalTenant,
            TargetIdentity: safeTarget,
            CorrelationId: correlationId,
            RequestFingerprint: fingerprint,
            RequestedAtUtc: nowUtc,
            UpdatedAtUtc: nowUtc,
            CompletedAtUtc: null,
            ReasonCode: AdminAuditReasonCodes.Accepted,
            EvidenceReference: safeEvidenceHint,
            RetentionExpiresAtUtc: nowUtc.AddDays(retentionDays),
            LeaseOwner: leaseOwner,
            LeaseExpiresAtUtc: leaseExpiresAtUtc,
            ReconciliationAttempts: 0,
            LastReconciledAtUtc: null,
            CachedOutcome: null,
            History: [
                new AdminAuditTransition(
                    FromState: null,
                    ToState: AdminAuditState.Accepted,
                    OccurredAtUtc: nowUtc,
                    ReasonCode: AdminAuditReasonCodes.Accepted,
                    EvidenceReference: safeEvidenceHint),
            ]);

        // 3. Preflight durable admission + strong read-back BEFORE any business side effect.
        AdminAuditAdmissionOutcome admission;
        try {
            admission = await _store.TryAdmitAsync(intent, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (AdminAuditStoreCorruptException ex) {
            _logger.LogError(
                "Durable audit preflight failed due to corrupt state. Action={Action} CorrelationId={CorrelationId} FailureType={FailureType}",
                mutationContext.ActionName,
                correlationId,
                ex.GetType().Name);
            return AdminAuditHttpResultFactory.CreateAuditUnavailableResult(
                httpContext,
                mutationContext.ActionName,
                AdminAuditReasonCodes.CorruptAuditState);
        }
        catch (AdminAuditStoreUnavailableException ex) {
            _logger.LogError(
                "Durable audit preflight unavailable; failing closed with zero side effects. Action={Action} CorrelationId={CorrelationId} FailureType={FailureType}",
                mutationContext.ActionName,
                correlationId,
                ex.GetType().Name);
            return AdminAuditHttpResultFactory.CreateAuditUnavailableResult(
                httpContext,
                mutationContext.ActionName,
                AdminAuditReasonCodes.AuditUnavailable);
        }

        AdminAuditRecord activeRecord;
        string activeEtag;

        if (admission.IsNewAdmission) {
            activeRecord = admission.Record;
            activeEtag = admission.ETag;
        }
        else {
            // Existing record owns (scope, operationId): handle conflict, terminal convergence, active race, or crash resume.
            AdminAuditRecord existing = admission.Record;
            string existingEtag = admission.ETag;

            bool sameOperation = string.Equals(existing.Action, mutationContext.ActionName, StringComparison.Ordinal)
                && existing.ScopeKind == mutationContext.ScopeKind
                && string.Equals(existing.TenantId, canonicalTenant, StringComparison.Ordinal)
                && string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal)
                // A pending replay dispatches again under the caller's subject, part of the actor operation key.
                && (existing.State != AdminAuditState.Pending || !mutationContext.AllowIdempotentPendingReplay
                    || string.Equals(existing.ActorSubject, authority.Subject, StringComparison.Ordinal));

            if (!sameOperation) {
                string? conflictAuditId = await BestEffortRecordConflictAuditAsync(
                    catalogEntry,
                    operationId,
                    safeActor,
                    permissionContext,
                    mutationContext.ScopeKind,
                    canonicalTenant,
                    safeTarget,
                    correlationId,
                    fingerprint,
                    nowUtc,
                    retentionDays,
                    ct).ConfigureAwait(false);
                return AdminAuditHttpResultFactory.CreateOperationConflictResult(httpContext, operationId, conflictAuditId);
            }

            if (AdminAuditStateTransitions.IsTerminal(existing.State)
                || (existing.State == AdminAuditState.Accepted && existing.LeaseExpiresAtUtc > nowUtc)) {
                return await ConvergeAsync(httpContext, existing, mapConvergedResultAsync, ct).ConfigureAwait(false);
            }

            // Probe authoritative business evidence for open Accepted/Pending/Indeterminate records.
            AdminAuditEvidenceResolution evidence = await _evidenceResolver.ResolveAsync(existing, ct).ConfigureAwait(false);
            if (evidence.Disposition is AdminAuditEvidenceDisposition.Succeeded
                or AdminAuditEvidenceDisposition.Failed
                or AdminAuditEvidenceDisposition.Cancelled
                or AdminAuditEvidenceDisposition.Pending) {
                AdminAuditRecord? reconciled = await TryApplyEvidenceTransitionAsync(existing, existingEtag, evidence, ct).ConfigureAwait(false);
                if (reconciled is null) {
                    return AdminAuditHttpResultFactory.CreateIndeterminateResult(
                        httpContext,
                        existing.AuditId,
                        existing.OperationId,
                        AdminAuditReasonCodes.AuditTerminalizationAmbiguous);
                }

                return await ConvergeAsync(httpContext, reconciled, mapConvergedResultAsync, ct).ConfigureAwait(false);
            }

            // Idempotent Pending poll/re-arm path (e.g., DeadLetterDrainActor.RetryAsync) where re-invoking
            // with the same stable OperationId polls terminal status without duplicating work.
            if (existing.State == AdminAuditState.Pending && mutationContext.AllowIdempotentPendingReplay) {
                activeRecord = existing;
                activeEtag = existingEtag;
            }
            else {
                bool leaseExpired = !existing.LeaseExpiresAtUtc.HasValue || existing.LeaseExpiresAtUtc.Value <= nowUtc;
                if (existing.State == AdminAuditState.Accepted
                    && leaseExpired
                    && mutationContext.SafeOnCrashResume
                    && evidence.Disposition == AdminAuditEvidenceDisposition.NoEffectObserved) {
                    // Fenced crash-recovery takeover: only the single CAS winner executes missing safe work.
                    try {
                        AdminAuditTransitionOutcome takeover = await _store.TryAcquireRecoveryLeaseAsync(
                            existing.AuditId,
                            existingEtag,
                            leaseOwner,
                            leaseExpiresAtUtc,
                            nowUtc,
                            ct).ConfigureAwait(false);
                        if (!takeover.Committed) {
                            return await ConvergeAsync(httpContext, takeover.Record, mapConvergedResultAsync, ct).ConfigureAwait(false);
                        }

                        activeRecord = takeover.Record;
                        activeEtag = takeover.ETag;
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                        throw;
                    }
                    catch (Exception ex) when (ex is AdminAuditStoreUnavailableException or AdminAuditStoreCorruptException) {
                        return AdminAuditHttpResultFactory.CreateAuditUnavailableResult(
                            httpContext,
                            mutationContext.ActionName,
                            AdminAuditReasonCodes.AuditUnavailable);
                    }
                }
                else if (existing.State == AdminAuditState.Accepted && leaseExpired) {
                    // Expired Accepted record whose effect cannot be proven absent: advance to Indeterminate
                    // rather than falsely reporting active progress or Success=true.
                    AdminAuditRecord indeterminate = BuildAdvancedRecord(
                        existing,
                        AdminAuditState.Indeterminate,
                        AdminAuditReasonCodes.AbandonedUnresolved,
                        existing.EvidenceReference,
                        new AdminAuditCachedOutcome(
                            Success: false,
                            OperationId: existing.OperationId,
                            State: "indeterminate",
                            ErrorCode: AdminAuditReasonCodes.AbandonedUnresolved,
                            SafeMessage: AdminAuditProblem.IndeterminateDetail,
                            HttpStatusCode: StatusCodes.Status202Accepted),
                        nowUtc >= existing.UpdatedAtUtc ? nowUtc : existing.UpdatedAtUtc,
                        incrementReconciliationAttempt: true);
                    try {
                        AdminAuditTransitionOutcome advanced = await _store.TryAdvanceAsync(existing.AuditId, existingEtag, indeterminate, ct).ConfigureAwait(false);
                        return await ConvergeAsync(httpContext, advanced.Record, mapConvergedResultAsync, ct).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is AdminAuditStoreUnavailableException or AdminAuditStoreCorruptException) {
                        return AdminAuditHttpResultFactory.CreateIndeterminateResult(
                            httpContext,
                            existing.AuditId,
                            existing.OperationId,
                            AdminAuditReasonCodes.AbandonedUnresolved);
                    }
                }
                else {
                    // Active concurrent race OR unresolved Pending/Indeterminate where absence of effect is unproven.
                    return await ConvergeAsync(httpContext, existing, mapConvergedResultAsync, ct).ConfigureAwait(false);
                }
            }
        }

        // 4. Execute the business mutation ONLY after read-back-proven admission, fenced crash takeover,
        //    or explicitly approved idempotent Pending poll.
        if (isTenantCommand) {
            httpContext.Features.Set(activeRecord);
        }

        AdminMutationExecutionOutcome executionOutcome;
        try {
            executionOutcome = await executeMutationAsync(activeRecord.OperationId, activeRecord, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            await BestEffortAdvanceAfterExceptionAsync(
                activeRecord,
                activeEtag,
                AdminAuditState.Cancelled,
                AdminAuditReasonCodes.Cancelled,
                safeMessage: "The operation was cancelled by the caller.",
                httpStatusCode: StatusCodes.Status499ClientClosedRequest).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex) when (IsAmbiguousPostSideEffectException(ex, ct)) {
            _logger.LogWarning(
                "Post-admission mutation outcome is ambiguous. AuditId={AuditId} Action={Action} FailureType={FailureType}",
                activeRecord.AuditId,
                activeRecord.Action,
                ex.GetType().Name);
            await BestEffortAdvanceAfterExceptionAsync(
                activeRecord,
                activeEtag,
                AdminAuditState.Indeterminate,
                AdminAuditReasonCodes.UpstreamAmbiguous,
                safeMessage: AdminAuditProblem.IndeterminateDetail,
                httpStatusCode: StatusCodes.Status202Accepted).ConfigureAwait(false);
            return AdminAuditHttpResultFactory.CreateIndeterminateResult(
                httpContext,
                activeRecord.AuditId,
                activeRecord.OperationId,
                AdminAuditReasonCodes.UpstreamAmbiguous);
        }
        catch (Exception ex) {
            _logger.LogError(
                "Admin mutation failed unexpectedly after admission. AuditId={AuditId} Action={Action} FailureType={FailureType}",
                activeRecord.AuditId,
                activeRecord.Action,
                ex.GetType().Name);
            AdminAuditRecord? failedRecord = await BestEffortAdvanceAfterExceptionAsync(
                activeRecord,
                activeEtag,
                AdminAuditState.Failed,
                AdminAuditReasonCodes.UpstreamUnavailable,
                safeMessage: "An unexpected error occurred.",
                httpStatusCode: StatusCodes.Status500InternalServerError).ConfigureAwait(false);
            if (failedRecord is null) {
                return AdminAuditHttpResultFactory.CreateIndeterminateResult(
                    httpContext,
                    activeRecord.AuditId,
                    activeRecord.OperationId,
                    AdminAuditReasonCodes.AuditTerminalizationAmbiguous);
            }

            return AdminAuditHttpResultFactory.CreateConvergedResult(httpContext, failedRecord);
        }

        // 5. Conditionally advance and read back the terminal or pending audit state.
        DateTimeOffset completedOrUpdatedAt = _timeProvider.GetUtcNow();
        if (completedOrUpdatedAt < activeRecord.UpdatedAtUtc) {
            completedOrUpdatedAt = activeRecord.UpdatedAtUtc;
        }

        string? safeEvidence = AdminAuditSanitizer.SanitizeEvidenceReference(executionOutcome.EvidenceReference)
            ?? activeRecord.EvidenceReference;
        string safeReason = AdminAuditSanitizer.SanitizeSegment(executionOutcome.ReasonCode, AdminAuditReasonCodes.Completed, AdminAuditRecord.MaxIdentifierLength);
        AdminAuditCachedOutcome safeCachedOutcome = SanitizeCachedOutcome(
            executionOutcome.CachedOutcome,
            activeRecord.OperationId,
            executionOutcome.TargetState,
            safeReason);

        AdminAuditRecord nextRecord = BuildAdvancedRecord(
            activeRecord,
            executionOutcome.TargetState,
            safeReason,
            safeEvidence,
            safeCachedOutcome,
            completedOrUpdatedAt,
            incrementReconciliationAttempt: false);

        AdminAuditTransitionOutcome transition;
        try {
            transition = await _store.TryAdvanceAsync(activeRecord.AuditId, activeEtag, nextRecord, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is AdminAuditStoreUnavailableException or AdminAuditStoreCorruptException) {
            // Post-side-effect audit ambiguity: NEVER falsely report Succeeded and NEVER retry as fresh work.
            _logger.LogError(
                "Post-side-effect audit terminalization could not be proven. AuditId={AuditId} Action={Action} FailureType={FailureType}",
                activeRecord.AuditId,
                activeRecord.Action,
                ex.GetType().Name);
            return AdminAuditHttpResultFactory.CreateIndeterminateResult(
                httpContext,
                activeRecord.AuditId,
                activeRecord.OperationId,
                AdminAuditReasonCodes.AuditTerminalizationAmbiguous);
        }

        if (!transition.Committed) {
            // Another host won terminalization first; never overwrite newer state, converge on authoritative winner.
            return await ConvergeAsync(httpContext, transition.Record, mapConvergedResultAsync, ct).ConfigureAwait(false);
        }

        if (transition.Record.State == AdminAuditState.Indeterminate) {
            return AdminAuditHttpResultFactory.CreateIndeterminateResult(
                httpContext,
                transition.Record.AuditId,
                transition.Record.OperationId,
                transition.Record.ReasonCode);
        }

        return AdminAuditHttpResultFactory.EnrichResult(httpContext, transition.Record, executionOutcome.ActionResult);
    }

    /// <inheritdoc/>
    public Task RecordDenialAsync(
        HttpContext httpContext,
        string controllerType,
        string controllerAction,
        int statusCode,
        string reasonCode,
        string? validatedAuthorizedTenantId = null,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (!AdminMutationAuditCatalog.TryGetByControllerAction(controllerType, controllerAction, out AdminMutationAuditCatalogEntry? entry)
            || entry!.OperationKind != AdminAuditOperationKind.StateMutating) {
            return Task.CompletedTask;
        }

        return RecordDenialCoreAsync(httpContext, entry, statusCode, reasonCode, validatedAuthorizedTenantId, ct);
    }

    /// <inheritdoc/>
    public async Task<AdminAuditRecord?> TryReconcileAsync(string auditId, CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(auditId);

        (AdminAuditRecord Record, string ETag)? currentTuple = await _store.GetRecordAsync(auditId, ct).ConfigureAwait(false);
        if (currentTuple is null) {
            return null;
        }

        AdminAuditRecord current = currentTuple.Value.Record;
        string currentEtag = currentTuple.Value.ETag;
        // Even a same-state refresh changes the ETag held by the executing host.
        if (AdminAuditStateTransitions.IsTerminal(current.State)
            || (current.State == AdminAuditState.Accepted && current.LeaseExpiresAtUtc > _timeProvider.GetUtcNow())) {
            return current;
        }

        AdminAuditEvidenceResolution evidence = await _evidenceResolver.ResolveAsync(current, ct).ConfigureAwait(false);
        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        if (nowUtc < current.UpdatedAtUtc) {
            nowUtc = current.UpdatedAtUtc;
        }

        if (evidence.Disposition is AdminAuditEvidenceDisposition.Succeeded
            or AdminAuditEvidenceDisposition.Failed
            or AdminAuditEvidenceDisposition.Cancelled
            or AdminAuditEvidenceDisposition.Pending) {
            AdminAuditRecord? advanced = await TryApplyEvidenceTransitionAsync(current, currentEtag, evidence, ct).ConfigureAwait(false);
            return advanced ?? current;
        }

        // Preserve the expired lease so a safe, fenced retry can still acquire it.
        if (current.State == AdminAuditState.Accepted && evidence.Disposition == AdminAuditEvidenceDisposition.NoEffectObserved) {
            return current;
        }

        // Unresolved record remains discoverable with updated reconciliation attempt count and age/reason evidence.
        AdminAuditState targetState = current.State == AdminAuditState.Accepted
            && current.LeaseExpiresAtUtc.HasValue
            && current.LeaseExpiresAtUtc.Value <= nowUtc
            ? AdminAuditState.Indeterminate
            : current.State;
        string targetReason = targetState == AdminAuditState.Indeterminate
            ? AdminAuditReasonCodes.AbandonedUnresolved
            : current.ReasonCode;

        AdminAuditRecord refreshed = BuildAdvancedRecord(
            current,
            targetState,
            targetReason,
            current.EvidenceReference,
            current.CachedOutcome,
            nowUtc,
            incrementReconciliationAttempt: true);

        try {
            AdminAuditTransitionOutcome outcome = await _store.TryAdvanceAsync(current.AuditId, currentEtag, refreshed, ct).ConfigureAwait(false);
            return outcome.Record;
        }
        catch (Exception ex) when (ex is AdminAuditStoreUnavailableException or AdminAuditStoreCorruptException) {
            _logger.LogWarning(
                "Audit reconciliation update deferred due to store outage. AuditId={AuditId} FailureType={FailureType}",
                current.AuditId,
                ex.GetType().Name);
            return current;
        }
    }

    private async Task RecordDenialCoreAsync(
        HttpContext httpContext,
        AdminMutationAuditCatalogEntry entry,
        int statusCode,
        string reasonCode,
        string? validatedAuthorizedTenantId,
        CancellationToken ct) {
        try {
            string correlationId = statusCode != StatusCodes.Status400BadRequest
                && httpContext.Items["CorrelationId"] is string existingCorrelation
                && CorrelationIdGrammar.IsValid(existingCorrelation)
                ? existingCorrelation
                : AdminAuthorizationDenial.EnsureUlidCorrelationId(httpContext);
            HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(httpContext.User);
            bool isAuthenticatedHuman = statusCode != StatusCodes.Status401Unauthorized
                && authority.IsValid
                && authority.IsHumanBearer
                && !string.IsNullOrWhiteSpace(authority.Subject);

            string actorSubject = isAuthenticatedHuman
                ? AdminAuditSanitizer.SanitizeSegment(authority.Subject, "authenticated", AdminAuditRecord.MaxIdentifierLength)
                : "unauthenticated";

            string permissionContext = statusCode == StatusCodes.Status401Unauthorized
                ? "Unauthenticated"
                : isAuthenticatedHuman
                    ? BuildPermissionContext(httpContext, authority, entry)
                    : "Denied";

            // Only retain tenant scope when the tenant is already canonical AND authorized for this caller;
            // never record hidden, cross-tenant, malformed, or unauthenticated tenant identifiers.
            AdminAuditScopeKind scopeKind = AdminAuditScopeKind.Unscoped;
            string? safeTenant = null;
            if (isAuthenticatedHuman
                && !string.IsNullOrWhiteSpace(validatedAuthorizedTenantId)
                && TenantCanonicalizer.TryCanonicalize(validatedAuthorizedTenantId, out string canonical)
                && (authority.IsGlobalAdministrator || authority.Tenants.Contains(canonical))) {
                scopeKind = AdminAuditScopeKind.Tenant;
                safeTenant = canonical;
            }

            string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
            string denialOpId = $"denied-{auditId}";
            DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
            int retentionDays = Math.Clamp(_options.AuditRetentionDays, 30, 3_650);
            string safeReason = AdminAuditSanitizer.SanitizeSegment(reasonCode, AdminAuditReasonCodes.ForbiddenPolicy, AdminAuditRecord.MaxIdentifierLength);
            string fingerprint = AdminAuditSanitizer.ComputeRequestFingerprint(
                entry.ActionName,
                scopeKind,
                safeTenant,
                AdminAuditSanitizer.RedactedTarget);

            AdminAuditRecord denial = new(
                AuditId: auditId,
                OperationId: denialOpId,
                Action: entry.ActionName,
                State: AdminAuditState.Denied,
                ActorSubject: actorSubject,
                PermissionContext: permissionContext,
                ScopeKind: scopeKind,
                TenantId: safeTenant,
                TargetIdentity: AdminAuditSanitizer.RedactedTarget,
                CorrelationId: correlationId,
                RequestFingerprint: fingerprint,
                RequestedAtUtc: nowUtc,
                UpdatedAtUtc: nowUtc,
                CompletedAtUtc: nowUtc,
                ReasonCode: safeReason,
                EvidenceReference: null,
                RetentionExpiresAtUtc: nowUtc.AddDays(retentionDays),
                LeaseOwner: null,
                LeaseExpiresAtUtc: null,
                ReconciliationAttempts: 0,
                LastReconciledAtUtc: null,
                CachedOutcome: null,
                History: [
                    new AdminAuditTransition(
                        FromState: null,
                        ToState: AdminAuditState.Denied,
                        OccurredAtUtc: nowUtc,
                        ReasonCode: safeReason,
                        EvidenceReference: null),
                ]);

            await _store.RecordDenialAsync(denial, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            // Bounded denial auditing is best-effort when the trusted audit boundary is unavailable:
            // never block or weaken the ordinary 400/401/403/413 denial response.
            _logger.LogWarning(
                "Bounded denial audit could not be persisted while audit store was unavailable. Action={Action} FailureType={FailureType}",
                entry.ActionName,
                ex.GetType().Name);
        }
    }

    private async Task<string?> BestEffortRecordConflictAuditAsync(
        AdminMutationAuditCatalogEntry entry,
        string operationId,
        string actorSubject,
        string permissionContext,
        AdminAuditScopeKind scopeKind,
        string? canonicalTenant,
        string targetIdentity,
        string correlationId,
        string fingerprint,
        DateTimeOffset nowUtc,
        int retentionDays,
        CancellationToken ct) {
        try {
            string conflictAuditId = UniqueIdHelper.GenerateSortableUniqueStringId();
            AdminAuditRecord conflict = new(
                AuditId: conflictAuditId,
                OperationId: operationId,
                Action: entry.ActionName,
                State: AdminAuditState.Denied,
                ActorSubject: actorSubject,
                PermissionContext: permissionContext,
                ScopeKind: scopeKind,
                TenantId: canonicalTenant,
                TargetIdentity: targetIdentity,
                CorrelationId: correlationId,
                RequestFingerprint: fingerprint,
                RequestedAtUtc: nowUtc,
                UpdatedAtUtc: nowUtc,
                CompletedAtUtc: nowUtc,
                ReasonCode: AdminAuditReasonCodes.OperationIdentityConflict,
                EvidenceReference: null,
                RetentionExpiresAtUtc: nowUtc.AddDays(retentionDays),
                LeaseOwner: null,
                LeaseExpiresAtUtc: null,
                ReconciliationAttempts: 0,
                LastReconciledAtUtc: null,
                CachedOutcome: null,
                History: [
                    new AdminAuditTransition(
                        FromState: null,
                        ToState: AdminAuditState.Denied,
                        OccurredAtUtc: nowUtc,
                        ReasonCode: AdminAuditReasonCodes.OperationIdentityConflict,
                        EvidenceReference: null),
                ]);
            await _store.RecordDenialAsync(conflict, ct).ConfigureAwait(false);
            return conflictAuditId;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            _logger.LogWarning(
                "Conflict audit persistence skipped while store unavailable. Action={Action} FailureType={FailureType}",
                entry.ActionName,
                ex.GetType().Name);
            return null;
        }
    }

    private async Task<AdminAuditRecord?> TryApplyEvidenceTransitionAsync(
        AdminAuditRecord current,
        string currentEtag,
        AdminAuditEvidenceResolution evidence,
        CancellationToken ct) {
        AdminAuditState targetState = evidence.Disposition switch {
            AdminAuditEvidenceDisposition.Succeeded => AdminAuditState.Succeeded,
            AdminAuditEvidenceDisposition.Failed => AdminAuditState.Failed,
            AdminAuditEvidenceDisposition.Cancelled => AdminAuditState.Cancelled,
            AdminAuditEvidenceDisposition.Pending => AdminAuditState.Pending,
            _ => current.State,
        };

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        if (nowUtc < current.UpdatedAtUtc) {
            nowUtc = current.UpdatedAtUtc;
        }

        string safeReason = AdminAuditSanitizer.SanitizeSegment(evidence.ReasonCode, AdminAuditReasonCodes.ReconciledSucceeded, AdminAuditRecord.MaxIdentifierLength);
        string? safeEvidence = AdminAuditSanitizer.SanitizeEvidenceReference(evidence.EvidenceReference) ?? current.EvidenceReference;
        AdminAuditCachedOutcome? safeCached = evidence.CachedOutcome is null
            ? (current.State == targetState ? current.CachedOutcome : null)
            : SanitizeCachedOutcome(evidence.CachedOutcome, current.OperationId, targetState, safeReason);

        AdminAuditRecord next = BuildAdvancedRecord(
            current,
            targetState,
            safeReason,
            safeEvidence,
            safeCached,
            nowUtc,
            incrementReconciliationAttempt: true);

        try {
            AdminAuditTransitionOutcome outcome = await _store.TryAdvanceAsync(current.AuditId, currentEtag, next, ct).ConfigureAwait(false);
            return outcome.Record;
        }
        catch (Exception ex) when (ex is AdminAuditStoreUnavailableException or AdminAuditStoreCorruptException) {
            return null;
        }
    }

    private async Task<AdminAuditRecord?> BestEffortAdvanceAfterExceptionAsync(
        AdminAuditRecord activeRecord,
        string activeEtag,
        AdminAuditState targetState,
        string reasonCode,
        string safeMessage,
        int httpStatusCode) {
        try {
            DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
            if (nowUtc < activeRecord.UpdatedAtUtc) {
                nowUtc = activeRecord.UpdatedAtUtc;
            }

            AdminAuditCachedOutcome cached = new(
                Success: false,
                OperationId: activeRecord.OperationId,
                State: AdminAuditHttpResultFactory.ToStateLabel(targetState),
                ErrorCode: reasonCode,
                SafeMessage: AdminAuditSanitizer.SanitizeSafeMessage(safeMessage, "Operation did not complete."),
                HttpStatusCode: httpStatusCode);

            AdminAuditRecord updated = BuildAdvancedRecord(
                activeRecord,
                targetState,
                reasonCode,
                activeRecord.EvidenceReference,
                cached,
                nowUtc,
                incrementReconciliationAttempt: false);

            AdminAuditTransitionOutcome outcome = await _store.TryAdvanceAsync(
                activeRecord.AuditId,
                activeEtag,
                updated,
                CancellationToken.None).ConfigureAwait(false);
            return outcome.Record;
        }
        catch (Exception ex) {
            _logger.LogWarning(
                "Could not persist post-exception audit state. AuditId={AuditId} TargetState={TargetState} FailureType={FailureType}",
                activeRecord.AuditId,
                targetState,
                ex.GetType().Name);
            return null;
        }
    }

    private static AdminAuditCachedOutcome SanitizeCachedOutcome(
        AdminAuditCachedOutcome outcome,
        string fallbackOperationId,
        AdminAuditState targetState,
        string fallbackReason) {
        string safeOpId = AdminAuditSanitizer.SanitizeSegment(outcome.OperationId, fallbackOperationId, AdminAuditRecord.MaxIdentifierLength);
        string safeState = outcome.State is null
            ? AdminAuditHttpResultFactory.ToStateLabel(targetState)
            : AdminAuditSanitizer.SanitizeSegment(outcome.State, AdminAuditHttpResultFactory.ToStateLabel(targetState), AdminAuditRecord.MaxIdentifierLength);
        string? safeErrorCode = string.IsNullOrWhiteSpace(outcome.ErrorCode)
            ? (targetState == AdminAuditState.Failed || targetState == AdminAuditState.Indeterminate ? fallbackReason : null)
            : AdminAuditSanitizer.SanitizeSegment(outcome.ErrorCode, fallbackReason, AdminAuditRecord.MaxIdentifierLength);
        string? safeMessage = outcome.SafeMessage is null
            ? null
            : AdminAuditSanitizer.SanitizeSafeMessage(outcome.SafeMessage, "Operation recorded.");

        return outcome with {
            OperationId = safeOpId,
            State = safeState,
            ErrorCode = safeErrorCode,
            SafeMessage = safeMessage,
        };
    }

    private static AdminAuditRecord BuildAdvancedRecord(
        AdminAuditRecord current,
        AdminAuditState targetState,
        string reasonCode,
        string? evidenceReference,
        AdminAuditCachedOutcome? cachedOutcome,
        DateTimeOffset nowUtc,
        bool incrementReconciliationAttempt) {
        List<AdminAuditTransition> history = current.History.ToList();
        bool stateChanged = current.State != targetState
            || !string.Equals(current.ReasonCode, reasonCode, StringComparison.Ordinal)
            || !string.Equals(current.EvidenceReference, evidenceReference, StringComparison.Ordinal);

        if (stateChanged && history.Count < AdminAuditRecord.MaxHistoryEntries) {
            history.Add(new AdminAuditTransition(
                FromState: current.State,
                ToState: targetState,
                OccurredAtUtc: nowUtc,
                ReasonCode: reasonCode,
                EvidenceReference: evidenceReference));
        }

        bool isTerminal = AdminAuditStateTransitions.IsTerminal(targetState);
        return current with {
            State = targetState,
            UpdatedAtUtc = nowUtc,
            CompletedAtUtc = isTerminal ? (current.CompletedAtUtc ?? nowUtc) : null,
            ReasonCode = reasonCode,
            EvidenceReference = evidenceReference,
            LeaseOwner = isTerminal || targetState is AdminAuditState.Pending or AdminAuditState.Indeterminate ? null : current.LeaseOwner,
            LeaseExpiresAtUtc = isTerminal || targetState is AdminAuditState.Pending or AdminAuditState.Indeterminate ? null : current.LeaseExpiresAtUtc,
            ReconciliationAttempts = incrementReconciliationAttempt ? current.ReconciliationAttempts + 1 : current.ReconciliationAttempts,
            LastReconciledAtUtc = incrementReconciliationAttempt ? nowUtc : current.LastReconciledAtUtc,
            CachedOutcome = cachedOutcome,
            History = history,
        };
    }

    private static async Task<IActionResult> ConvergeAsync(
        HttpContext httpContext,
        AdminAuditRecord record,
        Func<AdminAuditRecord, CancellationToken, Task<IActionResult>>? mapConvergedResultAsync,
        CancellationToken ct) {
        if (mapConvergedResultAsync is not null && record.State != AdminAuditState.Indeterminate) {
            AdminAuditHttpResultFactory.AttachAuditHeaders(httpContext, record.AuditId, record.OperationId, record.State);
            return await mapConvergedResultAsync(record, ct).ConfigureAwait(false);
        }

        return AdminAuditHttpResultFactory.CreateConvergedResult(httpContext, record);
    }

    private static bool TryResolveOperationId(
        HttpContext httpContext,
        string? domainOperationId,
        out string operationId,
        out string? errorDetail) {
        operationId = string.Empty;
        errorDetail = null;

        bool hasCustomHeader = httpContext.Request.Headers.TryGetValue(AdminAuditHeaders.IdempotencyKey, out StringValues customValues);
        bool hasStandardHeader = httpContext.Request.Headers.TryGetValue(AdminAuditHeaders.StandardIdempotencyKey, out StringValues standardValues);

        string? headerKey = null;
        if (hasCustomHeader) {
            if (customValues.Count != 1 || !AdminAuditSanitizer.TryValidateOperationId(customValues[0], out string validCustom)) {
                errorDetail = "X-Idempotency-Key must be specified once using 1 to 128 safe ASCII identifier characters.";
                return false;
            }

            headerKey = validCustom;
        }

        if (hasStandardHeader) {
            if (standardValues.Count != 1 || !AdminAuditSanitizer.TryValidateOperationId(standardValues[0], out string validStandard)) {
                errorDetail = "Idempotency-Key must be specified once using 1 to 128 safe ASCII identifier characters.";
                return false;
            }

            if (headerKey is not null && !string.Equals(headerKey, validStandard, StringComparison.Ordinal)) {
                errorDetail = "Conflicting X-Idempotency-Key and Idempotency-Key headers were supplied.";
                return false;
            }

            headerKey ??= validStandard;
        }

        string? validatedDomainId = null;
        if (!string.IsNullOrEmpty(domainOperationId)) {
            if (!AdminAuditSanitizer.TryValidateOperationId(domainOperationId, out string validDomain)) {
                errorDetail = "Operation identifier must use 1 to 128 safe ASCII identifier characters.";
                return false;
            }

            validatedDomainId = validDomain;
        }

        if (headerKey is not null && validatedDomainId is not null
            && !string.Equals(headerKey, validatedDomainId, StringComparison.Ordinal)) {
            errorDetail = "Idempotency header does not match the request operation identifier.";
            return false;
        }

        operationId = headerKey ?? validatedDomainId ?? UniqueIdHelper.GenerateSortableUniqueStringId();
        return true;
    }

    private static string BuildPermissionContext(
        HttpContext httpContext,
        HumanClaimsAuthority authority,
        AdminMutationAuditCatalogEntry entry) {
        if (authority.IsGlobalAdministrator) {
            return "AdminFull:global_admin";
        }

        string? role = HumanAdminPolicyRequirement.GetRole(httpContext.User);
        return role is not null
            ? $"{role}:{entry.RequiredPermission.Split(' ', 2)[0]}"
            : AdminAuditSanitizer.SanitizeSegment(entry.RequiredPermission, "Authorized", AdminAuditRecord.MaxIdentifierLength);
    }

    private static bool IsAmbiguousPostSideEffectException(Exception ex, CancellationToken callerCt) {
        for (Exception? current = ex; current is not null; current = current.InnerException) {
            if (current is TimeoutException or HttpRequestException or IOException or SocketException) {
                return true;
            }

            if (current is OperationCanceledException && !callerCt.IsCancellationRequested) {
                return true;
            }

            if (current is Grpc.Core.RpcException rpc && rpc.StatusCode is
                Grpc.Core.StatusCode.Unavailable
                or Grpc.Core.StatusCode.DeadlineExceeded
                or Grpc.Core.StatusCode.Aborted
                or Grpc.Core.StatusCode.ResourceExhausted) {
                return true;
            }

            if (current is DaprException && current.InnerException is null) {
                return true;
            }
        }

        return false;
    }
}
