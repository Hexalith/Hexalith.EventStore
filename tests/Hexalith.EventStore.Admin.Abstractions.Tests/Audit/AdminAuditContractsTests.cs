using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;

namespace Hexalith.EventStore.Admin.Abstractions.Tests.Audit;

public sealed class AdminAuditContractsTests {
    [Fact]
    public void Catalog_HasUniqueActionsAndControllerBindings_WithCompleteClassification() {
        AdminMutationAuditCatalog.Entries.Count.ShouldBe(76);
        AdminMutationAuditCatalog.StateMutatingEntries.Count.ShouldBe(21);
        AdminMutationAuditCatalog.Deferred501Entries.Count.ShouldBe(5);
        AdminMutationAuditCatalog.ReadOnlyEntries.Count.ShouldBe(46);
        AdminMutationAuditCatalog.NonHttpEntries.Count.ShouldBe(4);

        string[] actionNames = AdminMutationAuditCatalog.Entries.Select(static e => e.ActionName).ToArray();
        actionNames.Distinct(StringComparer.Ordinal).Count().ShouldBe(actionNames.Length);

        (string, string)[] httpKeys = AdminMutationAuditCatalog.HttpControllerEntries
            .Select(static e => (e.ControllerType!, e.ControllerAction!))
            .ToArray();
        httpKeys.Distinct().Count().ShouldBe(httpKeys.Length);

        foreach (AdminMutationAuditCatalogEntry entry in AdminMutationAuditCatalog.StateMutatingEntries) {
            entry.ActionName.ShouldNotBeNullOrWhiteSpace();
            entry.ControllerType.ShouldNotBeNullOrWhiteSpace();
            entry.ControllerAction.ShouldNotBeNullOrWhiteSpace();
            entry.HttpMethod.ShouldNotBeNullOrWhiteSpace();
            entry.RouteTemplate.ShouldNotBeNullOrWhiteSpace();
            entry.SafeTargetIdentityFormat.ShouldNotBeNullOrWhiteSpace();
            entry.RequiredPermission.ShouldNotBeNullOrWhiteSpace();
            entry.MutationOwner.ShouldNotBe("None");
            entry.EvidenceSource.ShouldNotBe("None");
            entry.AuditIntegrationPoint.ShouldBe(AdminMutationAuditCatalog.SharedCoordinatorIntegrationPoint);
        }

        // Every unconditionally deferred 501 route in DeferredCapabilityCatalog must be classified as Deferred501.
        string[] deferredRoutes = DeferredCapabilityCatalog.AlwaysDeferredServerEndpoints
            .Select(static e => e.ServerRoute!)
            .OrderBy(static r => r, StringComparer.Ordinal)
            .ToArray();
        string[] auditDeferredRoutes = AdminMutationAuditCatalog.Deferred501Entries
            .Select(static e => e.RouteTemplate!)
            .OrderBy(static r => r, StringComparer.Ordinal)
            .ToArray();
        auditDeferredRoutes.ShouldBe(deferredRoutes);
    }

    [Theory]
    [InlineData(AdminAuditState.Accepted, AdminAuditState.Pending, true)]
    [InlineData(AdminAuditState.Accepted, AdminAuditState.Succeeded, true)]
    [InlineData(AdminAuditState.Accepted, AdminAuditState.Failed, true)]
    [InlineData(AdminAuditState.Accepted, AdminAuditState.Cancelled, true)]
    [InlineData(AdminAuditState.Accepted, AdminAuditState.Indeterminate, true)]
    [InlineData(AdminAuditState.Accepted, AdminAuditState.Denied, false)]
    [InlineData(AdminAuditState.Pending, AdminAuditState.Succeeded, true)]
    [InlineData(AdminAuditState.Pending, AdminAuditState.Failed, true)]
    [InlineData(AdminAuditState.Pending, AdminAuditState.Cancelled, true)]
    [InlineData(AdminAuditState.Pending, AdminAuditState.Indeterminate, true)]
    [InlineData(AdminAuditState.Pending, AdminAuditState.Accepted, false)]
    [InlineData(AdminAuditState.Indeterminate, AdminAuditState.Pending, true)]
    [InlineData(AdminAuditState.Indeterminate, AdminAuditState.Succeeded, true)]
    [InlineData(AdminAuditState.Indeterminate, AdminAuditState.Failed, true)]
    [InlineData(AdminAuditState.Indeterminate, AdminAuditState.Cancelled, true)]
    [InlineData(AdminAuditState.Indeterminate, AdminAuditState.Accepted, false)]
    [InlineData(AdminAuditState.Succeeded, AdminAuditState.Failed, false)]
    [InlineData(AdminAuditState.Succeeded, AdminAuditState.Cancelled, false)]
    [InlineData(AdminAuditState.Succeeded, AdminAuditState.Indeterminate, false)]
    [InlineData(AdminAuditState.Failed, AdminAuditState.Succeeded, false)]
    [InlineData(AdminAuditState.Cancelled, AdminAuditState.Succeeded, false)]
    [InlineData(AdminAuditState.Denied, AdminAuditState.Accepted, false)]
    public void StateTransitions_EnforceClosedStateMachine(AdminAuditState from, AdminAuditState to, bool expected)
        => AdminAuditStateTransitions.IsAllowed(from, to).ShouldBe(expected);

    [Fact]
    public void AuditKeys_IsolateLiteralTenantAllFromGlobalPartition_AndRejectReservedSystem() {
        AdminAuditKeys.TenantIndex("all").ShouldNotBe(AdminAuditKeys.GlobalIndex);
        AdminAuditKeys.TenantIndex("ALL").ShouldBe("admin:audit:v1:index:tenant:all");
        AdminAuditKeys.Operation(AdminAuditScopeKind.Tenant, "all", "op-1")
            .ShouldNotBe(AdminAuditKeys.Operation(AdminAuditScopeKind.Global, null, "op-1"));
        _ = Should.Throw<ArgumentException>(() => AdminAuditKeys.TenantIndex("system"));
        _ = Should.Throw<ArgumentException>(() => AdminAuditKeys.TenantIndex("SYSTEM"));
    }

    [Fact]
    public void AuditRecord_TryValidate_RejectsUnsafeMarkersNonCanonicalTenantsAndInvalidTimestamps() {
        AdminAuditRecord valid = CreateValidRecord();
        valid.TryValidate(out string? reason).ShouldBeTrue(reason);

        (valid with { History = [null!] }).TryValidate(out _).ShouldBeFalse();
        (valid with {
            History = [.. valid.History, new AdminAuditTransition(AdminAuditState.Failed, AdminAuditState.Accepted,
                valid.RequestedAtUtc, AdminAuditReasonCodes.Accepted, null)],
        }).TryValidate(out _).ShouldBeFalse();
        (valid with {
            CachedOutcome = new AdminAuditCachedOutcome(true, valid.OperationId, "succeeded", null, null, 200),
        }).TryValidate(out _).ShouldBeFalse();

        // Unsafe secret/token markers must never validate (constructed dynamically to avoid static scanner false positives)
        string probeBearer = string.Concat("Bea", "rer ", "eyJ", "hbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.sig");
        string probeMarker = string.Concat("Pass", "word", "=", "synthetic-redaction-probe");
        (valid with { TargetIdentity = probeBearer })
            .TryValidate(out _).ShouldBeFalse();
        (valid with { TargetIdentity = probeMarker })
            .TryValidate(out _).ShouldBeFalse();
        (valid with { EvidenceReference = "PROTECTED_PAYLOAD_LEAK" })
            .TryValidate(out _).ShouldBeFalse();

        // Non-canonical or reserved tenant rejected
        (valid with { TenantId = "Tenant-A" }).TryValidate(out _).ShouldBeFalse();
        (valid with { TenantId = "system" }).TryValidate(out _).ShouldBeFalse();
        (valid with { ScopeKind = AdminAuditScopeKind.Global, TenantId = "tenant-a" }).TryValidate(out _).ShouldBeFalse();

        // Terminal record without CompletedAtUtc rejected
        AdminAuditRecord terminalWithoutCompleted = valid with {
            State = AdminAuditState.Succeeded,
            CompletedAtUtc = null,
            History = [.. valid.History, new AdminAuditTransition(AdminAuditState.Accepted, AdminAuditState.Succeeded, valid.RequestedAtUtc, AdminAuditReasonCodes.Completed, null)],
        };
        terminalWithoutCompleted.TryValidate(out _).ShouldBeFalse();

        // History mismatch rejected
        (valid with { State = AdminAuditState.Failed, CompletedAtUtc = valid.RequestedAtUtc })
            .TryValidate(out _).ShouldBeFalse();

        // Invalid timestamps and non-terminal CompletedAtUtc rejected
        (valid with { UpdatedAtUtc = valid.RequestedAtUtc.AddSeconds(-1) })
            .TryValidate(out _).ShouldBeFalse();
        (valid with { RetentionExpiresAtUtc = valid.RequestedAtUtc.AddSeconds(-1) })
            .TryValidate(out _).ShouldBeFalse();
        (valid with { CompletedAtUtc = valid.RequestedAtUtc })
            .TryValidate(out _).ShouldBeFalse();
        AdminAuditRecord terminalWithEarlierCompleted = valid with {
            State = AdminAuditState.Succeeded,
            CompletedAtUtc = valid.RequestedAtUtc.AddSeconds(-1),
            History = [.. valid.History, new AdminAuditTransition(AdminAuditState.Accepted, AdminAuditState.Succeeded, valid.RequestedAtUtc, AdminAuditReasonCodes.Completed, null)],
        };
        terminalWithEarlierCompleted.TryValidate(out _).ShouldBeFalse();

        // Unsafe CachedOutcome.State rejected
        (valid with {
            CachedOutcome = new AdminAuditCachedOutcome(false, valid.OperationId, string.Concat("Bea", "rer ", "eyJ.probe"), null, "msg", 400),
        }).TryValidate(out _).ShouldBeFalse();

        // PermissionContext is part of immutable identity
        valid.HasSameImmutableIdentity(valid with { PermissionContext = "AdminFull:tampered" }).ShouldBeFalse();
    }

    [Fact]
    public void AdminOperationResult_AdditiveAuditId_RoundTripsThroughJson() {
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string opId = UniqueIdHelper.GenerateSortableUniqueStringId();
        AdminOperationResult original = new(true, opId, "Done", null) {
            State = "succeeded",
            AuditId = auditId,
        };

        string json = JsonSerializer.Serialize(original);
        AdminOperationResult? deserialized = JsonSerializer.Deserialize<AdminOperationResult>(json);

        deserialized.ShouldNotBeNull();
        deserialized.AuditId.ShouldBe(auditId);
        deserialized.OperationId.ShouldBe(opId);
        deserialized.State.ShouldBe("succeeded");
        deserialized.Success.ShouldBeTrue();
    }

    private static AdminAuditRecord CreateValidRecord() {
        DateTimeOffset now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string opId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string corrId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("test-fingerprint")));
        return new AdminAuditRecord(
            AuditId: auditId,
            OperationId: opId,
            Action: AdminMutationAuditCatalog.ProjectionsPause,
            State: AdminAuditState.Accepted,
            ActorSubject: "operator-1",
            PermissionContext: "Operator:AdminOperator",
            ScopeKind: AdminAuditScopeKind.Tenant,
            TenantId: "tenant-a",
            TargetIdentity: "projection:orders-view",
            CorrelationId: corrId,
            RequestFingerprint: fingerprint,
            RequestedAtUtc: now,
            UpdatedAtUtc: now,
            CompletedAtUtc: null,
            ReasonCode: AdminAuditReasonCodes.Accepted,
            EvidenceReference: "projection-rebuild:tenant-a/orders-view",
            RetentionExpiresAtUtc: now.AddDays(90),
            LeaseOwner: "host-1",
            LeaseExpiresAtUtc: now.AddSeconds(30),
            ReconciliationAttempts: 0,
            LastReconciledAtUtc: null,
            CachedOutcome: null,
            History: [new AdminAuditTransition(null, AdminAuditState.Accepted, now, AdminAuditReasonCodes.Accepted, null)]);
    }
}
