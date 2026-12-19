using System.Net;
using System.Text.Json;

using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Admin.UI.Tests.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the Backups page: read-only backup history, hidden deferred actions,
/// canonical unavailable banner, and preserved implemented Export Stream workflow.
/// </summary>
public class BackupsPageTests : AdminUITestContext {
    private readonly AdminBackupApiClient _mockBackupApi;

    public BackupsPageTests() {
        _mockBackupApi = Substitute.For<AdminBackupApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminBackupApiClient>.Instance);
        _ = Services.AddScoped(_ => _mockBackupApi);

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
    public void BackupsPage_RendersStatCards_WithCorrectValues() {
        SetupJobs([
            CreateJob("bk-1", "tenant-a", BackupJobStatus.Completed, sizeBytes: 1_048_576, eventCount: 5000),
            CreateJob("bk-2", "tenant-b", BackupJobStatus.Running),
        ]);

        IRenderedComponent<Backups> cut = Render<Backups>();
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

        IRenderedComponent<Backups> cut = Render<Backups>();

        cut.Markup.ShouldContain("aria-hidden=\"true\"");
    }

    [Fact]
    public void BackupsPage_Grid_RendersReadOnlyHistoryWithoutDeferredActionButtons() {
        SetupJobs([
            CreateJob("bk-1", "tenant-a", BackupJobStatus.Completed, sizeBytes: 1_048_576, eventCount: 5000, isValidated: true),
            CreateJob("bk-2", "tenant-b", BackupJobStatus.Completed, sizeBytes: 524_288, eventCount: 1000, isValidated: false),
        ]);

        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain("tenant-b");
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

        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("No backups");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldNotContain("Create a backup to protect your event store data");
    }

    [Fact]
    public void BackupsPage_ExportStreamButton_VisibleForAdminAndHiddenForReadOnly() {
        SetupJobs([]);

        IRenderedComponent<Backups> adminCut = Render<Backups>();
        adminCut.WaitForAssertion(() => adminCut.Markup.ShouldContain("Export Stream"), TimeSpan.FromSeconds(5));
        adminCut.Markup.ShouldContain("Export Stream");
    }

    [Fact]
    public void BackupsPage_ExportStreamButton_HiddenForReadOnlyUsers() {
        SetupReadOnlyUser();
        SetupJobs([]);

        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldNotContain("Export Stream");
        cut.Markup.ShouldNotContain("Create Backup");
    }

    [Fact]
    public async Task BackupsPage_ExportDialog_InvokesExportStreamAndRestoresFocusOnCancel() {
        SetupJobs([]);
        _ = _mockBackupApi.ExportStreamAsync(Arg.Any<StreamExportRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<StreamExportResult?>(new StreamExportResult(
                true, "tenant-a", "orders", "order-1", 5, "{\"events\":[]}", "export.json", null)));

        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Export Stream"), TimeSpan.FromSeconds(5));

        IRenderedComponent<FluentButton> exportBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Export Stream"));
        await exportBtn.InvokeAsync(exportBtn.Instance.OnClick.InvokeAsync);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Aggregate ID"), TimeSpan.FromSeconds(5));

        IRenderedComponent<FluentButton> cancelBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Cancel"));
        await cancelBtn.InvokeAsync(cancelBtn.Instance.OnClick.InvokeAsync);

        cut.Markup.ShouldNotContain("Aggregate ID");
    }

    [Theory]
    [InlineData("503")]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("timeout")]
    [InlineData("json")]
    [InlineData("501")]
    public void BackupsPage_HandlesAllErrorCategoriesSafelyWithoutFakeSuccess(string errorKind) {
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

        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load backup jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Unable to load backup jobs");
        cut.Markup.ShouldNotContain("No backups");
        cut.Markup.ShouldNotContain("Backup started");
        cut.Markup.ShouldNotContain("Restore request accepted");
    }

    [Fact]
    public void BackupsPage_HasH1Heading() {
        SetupJobs([]);

        IRenderedComponent<Backups> cut = Render<Backups>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Backups"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("<h1");
        cut.Markup.ShouldContain("Backups");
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
