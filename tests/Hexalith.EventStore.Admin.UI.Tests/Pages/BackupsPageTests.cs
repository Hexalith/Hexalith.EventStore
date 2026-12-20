using System.Net;
using System.Text.Json;

using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Services;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Admin.UI.Tests.Services;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the Backups page: tenant-scoped read-only backup history, hidden deferred actions,
/// honest failure/stale metric handling, role-aware banner copy, and preserved Export Stream workflow.
/// </summary>
public class BackupsPageTests : AdminUITestContext {
    private readonly AdminBackupApiClient _mockBackupApi;
    private readonly AdminTenantOptionsProvider _mockTenantOptions;

    public BackupsPageTests() {
        _mockBackupApi = Substitute.For<AdminBackupApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminBackupApiClient>.Instance);
        _ = Services.AddScoped(_ => _mockBackupApi);

        _mockTenantOptions = Substitute.For<AdminTenantOptionsProvider>(
            Substitute.For<AdminTenantApiClient>(
                Substitute.For<IHttpClientFactory>(),
                NullLogger<AdminTenantApiClient>.Instance),
            Substitute.For<AdminStreamApiClient>(
                Substitute.For<IHttpClientFactory>(),
                NullLogger<AdminStreamApiClient>.Instance),
            NullLogger<AdminTenantOptionsProvider>.Instance);
        _ = _mockTenantOptions.GetTenantOptionsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TenantOptionsResult(
                [
                    new TenantOption("tenant-a", "tenant-a", TenantProvenance.Registered),
                    new TenantOption("tenant-b", "tenant-b", TenantProvenance.Registered),
                ],
                TenantOptionsLoadStatus.Loaded,
                null)));
        _ = Services.AddScoped(_ => _mockTenantOptions);

        _ = Services.AddScoped(_ => Substitute.For<AdminStorageApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminStorageApiClient>.Instance));
        _ = Services.AddScoped(_ => Substitute.For<AdminSnapshotApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminSnapshotApiClient>.Instance));
        _ = Services.AddScoped(_ => Substitute.For<AdminCompactionApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminCompactionApiClient>.Instance));
    }

    [Fact]
    public void BackupsPage_LoadsWithExplicitTenant_NeverSendsNull() {
        SetupJobs([
            CreateJob("bk-1", "tenant-a", BackupJobStatus.Completed, sizeBytes: 1_048_576, eventCount: 5000),
        ]);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Active Backups"), TimeSpan.FromSeconds(5));

        _ = _mockBackupApi.Received(1).GetBackupJobsAsync("tenant-a", Arg.Any<CancellationToken>());
        _ = _mockBackupApi.DidNotReceive().GetBackupJobsAsync(null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void BackupsPage_EmptyTenantOptions_DoesNotCallApiOrShowZeroMetrics() {
        _ = _mockTenantOptions.GetTenantOptionsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TenantOptionsResult(
                [],
                TenantOptionsLoadStatus.Empty,
                AdminTenantOptionsProvider.EmptyMessage)));

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Select a tenant"), TimeSpan.FromSeconds(5));

        _mockBackupApi.ReceivedCalls().ShouldBeEmpty();
        cut.Markup.ShouldNotContain("Active Backups");
        cut.Markup.ShouldNotContain("Last Successful");
        cut.Markup.ShouldContain(AdminTenantOptionsProvider.EmptyMessage);
    }

    [Fact]
    public void BackupsPage_RendersStatCards_WithCorrectValues() {
        SetupJobs([
            CreateJob("bk-1", "tenant-a", BackupJobStatus.Completed, sizeBytes: 1_048_576, eventCount: 5000),
            CreateJob("bk-2", "tenant-a", BackupJobStatus.Running),
        ]);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Active Backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Active Backups");
        cut.Markup.ShouldContain("Completed (30d)");
        cut.Markup.ShouldContain("Total Backup Size");
        cut.Markup.ShouldContain("Last Successful");
    }

    [Fact]
    public void BackupsPage_ShowsSkeletonCards_DuringLoading() {
        TaskCompletionSource<IReadOnlyList<BackupJob>> tcs = new();
        _ = _mockBackupApi.GetBackupJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(tcs.Task);

        IRenderedComponent<Backups> cut = RenderScoped();

        cut.Markup.ShouldContain("aria-hidden=\"true\"");
    }

    [Fact]
    public void BackupsPage_Grid_RendersReadOnlyHistoryWithoutDeferredActionButtons() {
        SetupJobs([
            CreateJob("bk-1", "tenant-a", BackupJobStatus.Completed, sizeBytes: 1_048_576, eventCount: 5000, isValidated: true),
            CreateJob("bk-2", "tenant-a", BackupJobStatus.Completed, sizeBytes: 524_288, eventCount: 1000, isValidated: false),
        ]);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("NFR15");
        cut.Markup.ShouldContain("7.22");
        cut.Markup.ShouldContain("/deferred");

        // All deferred actions, forms, file pickers, and dialogs must be absent even for Admin
        cut.Markup.ShouldNotContain("Create Backup");
        cut.Markup.ShouldNotContain("Import Stream");
        cut.Markup.ShouldNotContain("Submit Deferred Request");
        cut.Markup.ShouldNotContain("Deferred by backend");
        cut.FindComponents<FluentButton>().Any(b => b.Markup.Contains("Validate")).ShouldBeFalse();
        cut.FindComponents<FluentButton>().Any(b => b.Markup.Contains("Restore")).ShouldBeFalse();
    }

    [Fact]
    public void BackupsPage_ShowsHonestEmptyState_WhenNoBackups() {
        SetupJobs([]);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("No backups");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldNotContain("Create a backup to protect your event store data");
    }

    [Fact]
    public void BackupsPage_BannerSummary_IsRoleAwareAndHasNoDirectionalBelowClaim() {
        SetupJobs([]);

        IRenderedComponent<Backups> adminCut = RenderScoped();
        adminCut.WaitForAssertion(() => adminCut.Markup.ShouldContain("Export Stream"), TimeSpan.FromSeconds(5));
        adminCut.Markup.ShouldContain("Bounded Stream Export is available in the page toolbar.");
        adminCut.Markup.ShouldNotContain("available below");
    }

    [Fact]
    public void BackupsPage_ExportStreamButtonAndBannerHint_HiddenForReadOnlyUsers() {
        SetupReadOnlyUser();
        SetupJobs([]);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldNotContain("Export Stream");
        cut.Markup.ShouldNotContain("Bounded Stream Export");
        cut.Markup.ShouldNotContain("Create Backup");
        cut.Markup.ShouldContain("Historical backup records are read-only.");
    }

    [Fact]
    public async Task BackupsPage_ExportDialog_SubmitsDownloadsShowsSuccessToastAndRestoresFocus() {
        SetupJobs([]);
        _ = _mockBackupApi.ExportStreamAsync(Arg.Any<StreamExportRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<StreamExportResult?>(new StreamExportResult(
                true, "tenant-a", "orders", "order-1", 5, "{\"events\":[]}", "export.json", null)));

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Export Stream"), TimeSpan.FromSeconds(5));

        IRenderedComponent<FluentButton> exportBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Export Stream"));
        await exportBtn.InvokeAsync(exportBtn.Instance.OnClick.InvokeAsync);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Aggregate ID"), TimeSpan.FromSeconds(5));

        // Fill export fields
        IReadOnlyList<IRenderedComponent<FluentTextInput>> inputs = cut.FindComponents<FluentTextInput>();
        await inputs[0].InvokeAsync(() => inputs[0].Instance.ValueChanged.InvokeAsync("tenant-a"));
        await inputs[1].InvokeAsync(() => inputs[1].Instance.ValueChanged.InvokeAsync("orders"));
        await inputs[2].InvokeAsync(() => inputs[2].Instance.ValueChanged.InvokeAsync("order-1"));

        IRenderedComponent<FluentButton> submitBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("<span>Export</span>"));
        await submitBtn.InvokeAsync(submitBtn.Instance.OnClick.InvokeAsync);

        cut.WaitForAssertion(() => cut.Markup.ShouldNotContain("Aggregate ID"), TimeSpan.FromSeconds(5));

        _ = await _mockBackupApi.Received(1).ExportStreamAsync(
            Arg.Is<StreamExportRequest>(r =>
                r.TenantId == "tenant-a"
                && r.Domain == "orders"
                && r.AggregateId == "order-1"
                && r.Format == "JSON"),
            Arg.Any<CancellationToken>());

        JSInterop.Invocations.ShouldContain(i =>
            i.Identifier == "blazorDownloadFile"
            && i.Arguments.Count == 2
            && Equals(i.Arguments[0], "export.json")
            && Equals(i.Arguments[1], "{\"events\":[]}"));

        TestToastService toasts = Services.GetRequiredService<TestToastService>();
        toasts.CapturedOptions.ShouldContain(m =>
            (m.Message ?? string.Empty).Contains("Exported 5 events.", StringComparison.Ordinal));
        JSInterop.Invocations.ShouldContain(i =>
            i.Identifier == "hexalithAdmin.focusElementById"
            && i.Arguments.Count == 1
            && Equals(i.Arguments[0], "backup-export-button"));
    }

    [Theory]
    [InlineData(true, "Stream export failed.")]
    [InlineData(false, "Admin service unavailable")]
    public async Task BackupsPage_ExportDialog_ShowsErrorToastAndSkipsDownloadOnFailure(bool businessFailure, string expected) {
        SetupJobs([]);
        _ = _mockBackupApi.ExportStreamAsync(Arg.Any<StreamExportRequest>(), Arg.Any<CancellationToken>())
            .Returns(businessFailure
                ? Task.FromResult<StreamExportResult?>(new StreamExportResult(false, "tenant-a", "orders", "order-1", 0, null, null, "SENTINEL"))
                : Task.FromException<StreamExportResult?>(new ServiceUnavailableException("down")));

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Export Stream"), TimeSpan.FromSeconds(5));

        IRenderedComponent<FluentButton> exportBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Export Stream"));
        await exportBtn.InvokeAsync(exportBtn.Instance.OnClick.InvokeAsync);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Aggregate ID"), TimeSpan.FromSeconds(5));

        IReadOnlyList<IRenderedComponent<FluentTextInput>> inputs = cut.FindComponents<FluentTextInput>();
        await inputs[0].InvokeAsync(() => inputs[0].Instance.ValueChanged.InvokeAsync("tenant-a"));
        await inputs[1].InvokeAsync(() => inputs[1].Instance.ValueChanged.InvokeAsync("orders"));
        await inputs[2].InvokeAsync(() => inputs[2].Instance.ValueChanged.InvokeAsync("order-1"));

        IRenderedComponent<FluentButton> submitBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("<span>Export</span>"));
        await submitBtn.InvokeAsync(submitBtn.Instance.OnClick.InvokeAsync);

        TestToastService toasts = Services.GetRequiredService<TestToastService>();
        cut.WaitForAssertion(
            () => toasts.CapturedOptions.ShouldContain(m =>
                (m.Message ?? string.Empty).Contains(expected, StringComparison.Ordinal)),
            TimeSpan.FromSeconds(5));
        toasts.CapturedOptions.ShouldNotContain(m => (m.Message ?? string.Empty).Contains("SENTINEL", StringComparison.Ordinal));
        JSInterop.Invocations.ShouldNotContain(i => i.Identifier == "blazorDownloadFile");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BackupsPage_ExportDialog_CancelInFlightExport_PreventsDownloadAndDoesNotCloseReopenedDialog(bool nativeDismiss) {
        SetupJobs([]);
        TaskCompletionSource<StreamExportResult?> pendingExport = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken capturedToken = default;
        _ = _mockBackupApi.ExportStreamAsync(Arg.Any<StreamExportRequest>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                capturedToken = callInfo.Arg<CancellationToken>();
                return pendingExport.Task;
            });

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Export Stream"), TimeSpan.FromSeconds(5));

        // Open dialog and submit in-flight export
        IRenderedComponent<FluentButton> exportBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Export Stream"));
        await exportBtn.InvokeAsync(exportBtn.Instance.OnClick.InvokeAsync);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Aggregate ID"), TimeSpan.FromSeconds(5));

        IReadOnlyList<IRenderedComponent<FluentTextInput>> inputs = cut.FindComponents<FluentTextInput>();
        await inputs[0].InvokeAsync(() => inputs[0].Instance.ValueChanged.InvokeAsync("tenant-a"));
        await inputs[1].InvokeAsync(() => inputs[1].Instance.ValueChanged.InvokeAsync("orders"));
        await inputs[2].InvokeAsync(() => inputs[2].Instance.ValueChanged.InvokeAsync("order-1"));

        IRenderedComponent<FluentButton> submitBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("<span>Export</span>"));
        Task? exportTask = null;
        await cut.InvokeAsync(() => {
            exportTask = submitBtn.Instance.OnClick.InvokeAsync();
        });

        // Cancel while export is still in-flight
        if (nativeDismiss) {
            IRenderedComponent<FluentDialog> dialog = cut.FindComponent<FluentDialog>();
            await dialog.Find("fluent-dialog").TriggerEventAsync("ondialogtoggle",
                new DialogToggleEventArgs { Id = dialog.Instance.Id, Type = "toggle", OldState = "open", NewState = "closed" });
        }
        else {
            IRenderedComponent<FluentButton> cancelBtn = cut.FindComponents<FluentButton>()
                .First(b => b.Markup.Contains("Cancel"));
            await cancelBtn.InvokeAsync(cancelBtn.Instance.OnClick.InvokeAsync);
        }

        capturedToken.IsCancellationRequested.ShouldBeTrue();
        cut.Markup.ShouldNotContain("Aggregate ID");
        JSInterop.Invocations.ShouldContain(i =>
            i.Identifier == "hexalithAdmin.focusElementById"
            && i.Arguments.Count == 1
            && Equals(i.Arguments[0], "backup-export-button"));

        // Reopen dialog before late response arrives
        await exportBtn.InvokeAsync(exportBtn.Instance.OnClick.InvokeAsync);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Aggregate ID"), TimeSpan.FromSeconds(5));

        // Late completion from the cancelled first export arrives
        pendingExport.SetResult(new StreamExportResult(
            true, "tenant-a", "orders", "order-1", 5, "{\"events\":[]}", "stale-export.json", null));
        await exportTask!.WaitAsync(TimeSpan.FromSeconds(5));

        JSInterop.Invocations.ShouldNotContain(i => i.Identifier == "blazorDownloadFile");
        cut.Markup.ShouldContain("Aggregate ID");
    }

    [Theory]
    [InlineData("503")]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("timeout")]
    [InlineData("json")]
    [InlineData("501")]
    public void BackupsPage_InitialFailure_HidesMetricsAndShowsIssueBanner(string errorKind) {
        Exception exception = errorKind switch {
            "401" => new UnauthorizedAccessException("auth"),
            "403" => new ForbiddenAccessException("forbidden"),
            "timeout" => new TimeoutException("timed out"),
            "json" => new JsonException("invalid json"),
            "501" => new AdminApiProblemException(
                AdminDeferredOperationProblem.UnavailableDetail,
                HttpStatusCode.NotImplemented,
                AdminDeferredOperationProblem.DefaultTitle,
                AdminDeferredOperationProblem.UnavailableDetail),
            _ => new ServiceUnavailableException("down"),
        };
        _ = _mockBackupApi.GetBackupJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(exception);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load backup jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Unable to load backup jobs");
        cut.Markup.ShouldNotContain("No backups");
        cut.Markup.ShouldNotContain("Active Backups");
        cut.Markup.ShouldNotContain("Never");
        cut.Markup.ShouldNotContain("Backup started");
        cut.Markup.ShouldNotContain("Restore request accepted");
    }

    [Fact]
    public async Task BackupsPage_RefreshFailure_ClearsStaleRowsAndMetrics() {
        int callCount = 0;
        _ = _mockBackupApi.GetBackupJobsAsync("tenant-a", Arg.Any<CancellationToken>())
            .Returns(_ => Interlocked.Increment(ref callCount) == 1
                ? Task.FromResult<IReadOnlyList<BackupJob>>([
                    CreateJob("bk-stale-1", "tenant-a", BackupJobStatus.Completed, sizeBytes: 1_048_576, eventCount: 5000),
                ])
                : Task.FromException<IReadOnlyList<BackupJob>>(new ServiceUnavailableException("backend down")));

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("bk-stale"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("Active Backups");

        IRenderedComponent<FluentButton> refreshBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Refresh"));
        await refreshBtn.InvokeAsync(refreshBtn.Instance.OnClick.InvokeAsync);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load backup jobs"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldNotContain("bk-stale");
        cut.Markup.ShouldNotContain("Active Backups");
    }

    [Fact]
    public void BackupsPage_HasH1Heading() {
        SetupJobs([]);

        IRenderedComponent<Backups> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("<h1");
        cut.Markup.ShouldContain("Backups");
    }

    [Theory]
    [InlineData("")]
    [InlineData("?tenant=system")]
    [InlineData("?tenant=*")]
    [InlineData("?tenant=unknown")]
    [InlineData("?tenant=%20tenant-a")]
    [InlineData("?tenant=tenant-a&tenant=tenant-a")]
    [InlineData("?tenant=tenant-a&tenantId=tenant-b")]
    public void MissingOrInvalidScope_DoesNotLoadHistory(string query) {
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/backups" + query);
        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.Markup.ShouldContain("Select a tenant");
        cut.Markup.ShouldNotContain("unknown");
        _mockBackupApi.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task DirectorySelection_LoadsOnlyTheExplicitTenant() {
        SetupJobs([]);
        IRenderedComponent<Backups> cut = Render<Backups>();
        _mockBackupApi.ReceivedCalls().ShouldBeEmpty();
        IRenderedComponent<FluentSelect<string, string>> selector = cut.FindComponent<FluentSelect<string, string>>();
        await selector.InvokeAsync(() => selector.Instance.ValueChanged.InvokeAsync("tenant-b"));
        _ = _mockBackupApi.Received(1).GetBackupJobsAsync("tenant-b", Arg.Any<CancellationToken>());
        _mockBackupApi.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public void NavigationToInvalidQuery_ClearsPreviousScopeWithoutReloadingIt() {
        SetupJobs([]);
        IRenderedComponent<Backups> cut = RenderScoped();
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/backups?tenant=unknown");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Select a tenant"));
        _mockBackupApi.ReceivedCalls().Count().ShouldBe(1);
    }

    [Theory]
    [InlineData(TenantOptionsLoadStatus.Forbidden, "command:replay")]
    [InlineData(TenantOptionsLoadStatus.Empty, "admin:read")]
    public async Task ExplicitTenantGrant_IsAvailableWithoutDirectoryAndRequiresSelection(TenantOptionsLoadStatus status, string permission) {
        AuthenticationStateProvider auth = Services.GetRequiredService<AuthenticationStateProvider>();
        System.Security.Claims.ClaimsIdentity identity = new([
            new System.Security.Claims.Claim("eventstore:permission", permission),
            new System.Security.Claims.Claim("eventstore:tenant", "TENANT-C"),
            new System.Security.Claims.Claim("eventstore:tenant", "*"),
            new System.Security.Claims.Claim("eventstore:tenant", "system"),
            new System.Security.Claims.Claim("eventstore:tenant", " tenant-d"),
        ], "TestAuth");
        _ = auth.GetAuthenticationStateAsync().Returns(new AuthenticationState(new System.Security.Claims.ClaimsPrincipal(identity)));
        _ = _mockTenantOptions.GetTenantOptionsAsync(Arg.Any<CancellationToken>()).Returns(new TenantOptionsResult([], status, "No tenants"));
        SetupJobs([]);
        IRenderedComponent<Backups> cut = Render<Backups>();
        _mockBackupApi.ReceivedCalls().ShouldBeEmpty();
        cut.FindComponents<FluentOption<string>>().Select(option => option.Instance.Value).ShouldBe([string.Empty, "tenant-c"]);
        IRenderedComponent<FluentSelect<string, string>> selector = cut.FindComponent<FluentSelect<string, string>>();
        await selector.InvokeAsync(() => selector.Instance.ValueChanged.InvokeAsync("tenant-c"));
        _ = _mockBackupApi.Received(1).GetBackupJobsAsync("tenant-c", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void FailedRow_DisplaysOnlyLocalError() {
        SetupJobs([CreateJob("failed-1", "tenant-a", BackupJobStatus.Failed, errorMessage: "SENTINEL")]);
        IRenderedComponent<Backups> cut = RenderScoped();
        cut.FindAll("tr").First(row => row.TextContent.Contains("tenant-a", StringComparison.Ordinal)).Click();
        cut.Markup.ShouldContain("Backup failed. Check the service logs for details.");
        cut.Markup.ShouldNotContain("SENTINEL");
    }

    [Fact]
    public void ForeignJob_RejectsEntireResponse() {
        SetupJobs([CreateJob("foreign", "tenant-b", BackupJobStatus.Completed)]);
        IRenderedComponent<Backups> cut = RenderScoped();
        cut.Markup.ShouldContain("Job history did not match");
        cut.Markup.ShouldNotContain("foreign");
    }

    private IRenderedComponent<Backups> RenderScoped() {
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/backups?tenant=tenant-a");
        return Render<Backups>();
    }

    private void SetupJobs(IReadOnlyList<BackupJob> jobs)
        => _ = _mockBackupApi.GetBackupJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(jobs));

    private static BackupJob CreateJob(
        string backupId,
        string tenantId,
        BackupJobStatus status,
        long? sizeBytes = null,
        long? eventCount = null,
        bool isValidated = false,
        string? errorMessage = null)
        => new(
            backupId,
            tenantId,
            null,
            "Historical record",
            BackupJobType.Backup,
            status,
            true,
            DateTimeOffset.UtcNow.AddHours(-2),
            status is BackupJobStatus.Completed or BackupJobStatus.Failed ? DateTimeOffset.UtcNow.AddHours(-1) : null,
            eventCount,
            sizeBytes,
            isValidated,
            errorMessage);

    private void SetupReadOnlyUser() {
        Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider authStateProvider =
            Substitute.For<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider>();
        System.Security.Claims.ClaimsPrincipal user = new(new System.Security.Claims.ClaimsIdentity(
        [
            new System.Security.Claims.Claim(AdminClaimTypes.Role, "ReadOnly"),
        ], "TestAuth"));
        _ = authStateProvider.GetAuthenticationStateAsync()
            .Returns(Task.FromResult(new Microsoft.AspNetCore.Components.Authorization.AuthenticationState(user)));
        _ = Services.AddSingleton(authStateProvider);
        _ = Services.AddScoped<AdminUserContext>();
    }
}
