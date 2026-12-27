using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>Original admission outcome committed atomically with the business row and any decision event.</summary>
/// <param name="AuditId">Unique admitted request.</param>
/// <param name="OperationId">Caller operation identity.</param>
/// <param name="Action">Submission or decision.</param>
/// <param name="RequestFingerprint">Original canonical request digest.</param>
/// <param name="FromState">Observed predecessor for a decision, absent on submission.</param>
/// <param name="Result">Original business outcome including tenant, actor and correlation.</param>
internal sealed record BackupAdmissionReceipt(
    string AuditId,
    string OperationId,
    string Action,
    string RequestFingerprint,
    RestoredBackupAdmissionState? FromState,
    RestoredBackupAdmissionResult Result)
{
    /// <summary>Addresses one immutable receipt independently of the mutable admission row.</summary>
    internal static string Key(AdminAuditRecord intent)
        => $"admin:restore-admission-receipts:v1:{intent.TenantId}:{intent.AuditId}";

    /// <summary>Reads the exact original result, requiring a matching event for operator decisions.</summary>
    internal static async Task<RestoredBackupAdmissionResult?> ReadAsync(
        DaprClient client, string store, AdminAuditRecord intent, CancellationToken ct)
    {
        var receipt = await RouteCatalogRemoteExecution.InvokeAsync(
            () => client.GetStateAsync<BackupAdmissionReceipt>(store, Key(intent), ConsistencyMode.Strong, cancellationToken: ct),
            ct).ConfigureAwait(false);
        if (receipt is null)
        {
            return null;
        }

        if (!receipt.Matches(intent))
        {
            throw new IOException("Backup admission receipt does not match the admitted request.");
        }

        if (receipt.FromState is { } from)
        {
            var audit = await RouteCatalogRemoteExecution.InvokeAsync(
                () => client.GetStateAsync<CryptoShreddingAuditEvent>(store, DaprBackupCommandService.AuditKey(intent.AuditId),
                    ConsistencyMode.Strong, cancellationToken: ct), ct).ConfigureAwait(false);
            if (audit != DecisionEvent(receipt.Result, from) || !audit.TryValidate(out _))
            {
                throw new IOException("Backup admission event does not match the receipt.");
            }
        }

        return receipt.Result;
    }

    /// <summary>Builds the transition event from the exact business result.</summary>
    internal static CryptoShreddingAuditEvent DecisionEvent(RestoredBackupAdmissionResult result, RestoredBackupAdmissionState from)
        => new(result.AuditId!, null, result.AdmissionId, result.TenantId, result.Domain, result.AggregateId,
            result.FromSequence, result.ToSequence, result.ProtectionMetadataVersion, result.KeyReferencePolicy,
            result.KeyAliasFingerprint, null, null, from, result.State, result.DecisionActorId, result.CorrelationId,
            result.DecidedAtUtc, result.ReasonCode);

    /// <summary>Rejects unrelated, inconsistent or partially written operation evidence.</summary>
    internal bool Matches(AdminAuditRecord intent)
    {
        if (AuditId != intent.AuditId || OperationId != intent.OperationId || Action != intent.Action
            || RequestFingerprint != intent.RequestFingerprint || Result is null || Result.IdempotentReplay
            || intent.ScopeKind != AdminAuditScopeKind.Tenant || intent.TenantId is null || Result.TenantId != intent.TenantId
            || Result.CorrelationId != intent.CorrelationId || Result.DecisionActorId != intent.ActorSubject
            || !Enum.IsDefined(Result.State) || Result.ReasonCode != RestoredBackupAdmissionResult.ReasonCodeFor(Result.State)
            || Result.NextAction != RestoredBackupAdmissionResult.NextActionFor(Result.State))
        {
            return false;
        }

        return Action switch
        {
            AdminMutationAuditCatalog.BackupsAdmissionSubmit => FromState is null && Result.AuditId is null
                && Result.AdmissionId == OperationId && intent.TargetIdentity == $"admission:{Result.AdmissionId}",
            AdminMutationAuditCatalog.BackupsAdmissionDecision => FromState is { } from && Enum.IsDefined(from)
                && RestoredBackupAdmissionTransitions.IsAllowed(from, Result.State) && Result.AuditId == intent.AuditId
                && intent.TargetIdentity == $"admission:{Result.AdmissionId}/{Result.State}",
            _ => false,
        };
    }
}
