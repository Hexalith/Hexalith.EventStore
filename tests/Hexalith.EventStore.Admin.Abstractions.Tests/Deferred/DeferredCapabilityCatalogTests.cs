using Hexalith.EventStore.Admin.Abstractions.Deferred;

namespace Hexalith.EventStore.Admin.Abstractions.Tests.Deferred;

public class DeferredCapabilityCatalogTests {
    [Fact]
    public void Entries_ContainsAllRequiredClosedMatrixCapabilitiesWithUniqueIds() {
        string[] expectedIds = [
            DeferredCapabilityCatalog.BackupCreate,
            DeferredCapabilityCatalog.BackupValidate,
            DeferredCapabilityCatalog.BackupRestore,
            DeferredCapabilityCatalog.CliBackupList,
            DeferredCapabilityCatalog.StreamImport,
            DeferredCapabilityCatalog.StreamExportStreaming,
            DeferredCapabilityCatalog.CompactionTrigger,
            DeferredCapabilityCatalog.HealthHistory,
            DeferredCapabilityCatalog.BackupAdmission,
            DeferredCapabilityCatalog.DashboardSettings,
            DeferredCapabilityCatalog.StreamExportBounded,
            DeferredCapabilityCatalog.ManualSnapshot,
            DeferredCapabilityCatalog.Gdpr1,
            DeferredCapabilityCatalog.Iam1,
            DeferredCapabilityCatalog.Kit1,
            DeferredCapabilityCatalog.RestGenHardening,
        ];

        string[] actualIds = DeferredCapabilityCatalog.Entries.Select(e => e.CapabilityId).ToArray();
        actualIds.Distinct(StringComparer.Ordinal).Count().ShouldBe(actualIds.Length);
        actualIds.OrderBy(id => id, StringComparer.Ordinal).ShouldBe(expectedIds.OrderBy(id => id, StringComparer.Ordinal));

        foreach (DeferredCapabilityEntry entry in DeferredCapabilityCatalog.Entries) {
            entry.DisplayName.ShouldNotBeNullOrWhiteSpace();
            entry.UiControl.ShouldNotBeNullOrWhiteSpace();
            entry.CanonicalDestination.ShouldStartWith("/");
            entry.ReasonCode.ShouldNotBeNullOrWhiteSpace();
            entry.TrackingArtifact.ShouldNotBeNullOrWhiteSpace();
            entry.TrackingStory.ShouldNotBeNullOrWhiteSpace();
            entry.TrackingStory.ShouldNotBe("7.4", $"Entry '{entry.CapabilityId}' must identify a future owner, not Story 7.4.");
            entry.Summary.ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public void AlwaysDeferredServerEndpoints_DeclaresExactFive501RoutesWithPolicies() {
        DeferredCapabilityCatalog.AlwaysDeferredServerEndpoints.Count.ShouldBe(5);

        foreach (DeferredCapabilityEntry entry in DeferredCapabilityCatalog.AlwaysDeferredServerEndpoints) {
            entry.HttpMethod.ShouldBe("POST");
            entry.ServerRoute.ShouldNotBeNullOrWhiteSpace();
            entry.ControllerAction.ShouldNotBeNullOrWhiteSpace();
            entry.RequiredPolicy.ShouldNotBeNullOrWhiteSpace();
            entry.UiDisposition.ShouldBe(DeferredUiDisposition.Hidden);
            entry.ServerDisposition.ShouldBe(DeferredServerDisposition.NotImplemented501);
            entry.ReasonCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
            DeferredCapabilityCatalog.IsDeferredServerEndpoint(entry.CapabilityId).ShouldBeTrue();
        }
    }

    [Fact]
    public void HealthHistory_DeclaresConditional501WithDisabledReasonCode() {
        DeferredCapabilityEntry entry = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.HealthHistory);

        entry.HttpMethod.ShouldBe("GET");
        entry.ServerRoute.ShouldBe("/api/v1/admin/health/dapr/history");
        entry.RequiredPolicy.ShouldBe("AdminReadOnly");
        entry.ServerDisposition.ShouldBe(DeferredServerDisposition.ConditionalNotImplemented501);
        entry.UiDisposition.ShouldBe(DeferredUiDisposition.ReadOnly);
        entry.ReasonCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeHealthHistoryDisabled);
        DeferredCapabilityCatalog.IsDeferredServerEndpoint(entry.CapabilityId).ShouldBeFalse();
    }

    [Fact]
    public void PreservedAndImplementedEntries_HaveExpectedDispositions() {
        DeferredCapabilityEntry admission = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupAdmission);
        admission.ServerDisposition.ShouldBe(DeferredServerDisposition.DeferredValidation503);
        admission.TrackingStory.ShouldBe("22.7c");

        DeferredCapabilityEntry export = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.StreamExportBounded);
        export.IsImplemented.ShouldBeTrue();
        export.ServerRoute.ShouldBe("/api/v1/admin/backups/export-stream");

        DeferredCapabilityEntry snapshot = DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.ManualSnapshot);
        snapshot.IsImplemented.ShouldBeTrue();
        snapshot.ServerRoute.ShouldBe("/api/v1/admin/storage/{tenantId}/{domain}/{aggregateId}/snapshot");
    }

    [Fact]
    public void PlanningOnlyArtifacts_ContainsStories715Through718() {
        DeferredCapabilityCatalog.PlanningOnlyArtifacts.Select(e => (e.TrackingArtifact, e.TrackingStory)).ShouldBe([
            ("GDPR-1", "7.15"),
            ("IAM-1", "7.16"),
            ("KIT-1", "7.17"),
            ("REST-GEN-HARDENING", "7.18"),
        ]);

        DeferredCapabilityCatalog.PlanningOnlyArtifacts.ShouldAllBe(e =>
            e.UiDisposition == DeferredUiDisposition.PlanningOnly
            && e.ServerDisposition == DeferredServerDisposition.NoServerRoute
            && e.CanonicalDestination == "/deferred"
            && !string.IsNullOrWhiteSpace(e.DependenciesAndRisks));
    }

    [Theory]
    [InlineData("/backups/restore", true)]
    [InlineData("backups/restore?tenant=a", true)]
    [InlineData("/backups/import", true)]
    [InlineData("/restore", true)]
    [InlineData("/import/", true)]
    [InlineData("/backups/create", true)]
    [InlineData("/backups/validate", true)]
    [InlineData("/compaction/trigger", true)]
    [InlineData("/deferred", false)]
    [InlineData("/backups", false)]
    [InlineData("/compaction", false)]
    [InlineData("", false)]
    public void IsLegacyDeferredRoute_MatchesExpectedPaths(string path, bool expected)
        => DeferredCapabilityCatalog.IsLegacyDeferredRoute(path).ShouldBe(expected);

    [Fact]
    public void AdminDeferredOperationProblem_HasExactCanonicalConstantsAndFormatting() {
        AdminDeferredOperationProblem.TypeUri.ShouldBe("https://hexalith.io/problems/not-implemented");
        AdminDeferredOperationProblem.DefaultTitle.ShouldBe("Not Implemented");
        AdminDeferredOperationProblem.UnavailableDetail.ShouldBe("Unavailable in this release.");
        AdminDeferredOperationProblem.StatusCode.ShouldBe(501);

        AdminDeferredOperationProblem.FormatUnavailableWithTracking("NFR15", "7.22")
            .ShouldBe("Unavailable in this release. (Tracking: NFR15, Story: 7.22)");
        AdminDeferredOperationProblem.FormatUnavailableWithTracking(null, null)
            .ShouldBe("Unavailable in this release.");
    }
}
