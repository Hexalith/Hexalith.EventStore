using System.Text.Json;

using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the read-only Compaction page.
/// </summary>
public class CompactionPageTests : AdminUITestContext {
    private readonly AdminCompactionApiClient _mockCompactionApi;

    public CompactionPageTests() {
        _mockCompactionApi = Substitute.For<AdminCompactionApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminCompactionApiClient>.Instance);
        _ = Services.AddScoped(_ => _mockCompactionApi);

        _ = Services.AddScoped(_ => Substitute.For<AdminStorageApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminStorageApiClient>.Instance));
        _ = Services.AddScoped(_ => Substitute.For<AdminSnapshotApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminSnapshotApiClient>.Instance));
    }

    [Fact]
    public void CompactionPage_RendersStatCardsAndDeferredBanner() {
        SetupJobs([
            new CompactionJob("op-1", "tenant-a", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                5000, 1_048_576, null),
            new CompactionJob("op-2", "tenant-b", "orders", CompactionJobStatus.Running,
                DateTimeOffset.UtcNow.AddMinutes(-5), null, null, null, null),
        ]);

        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Active Jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Active Jobs");
        cut.Markup.ShouldContain("Completed (30d)");
        cut.Markup.ShouldContain("Space Reclaimed");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("NFR15");
        cut.Markup.ShouldContain("/deferred");
    }

    [Fact]
    public void CompactionPage_HidesTriggerCompactionControlsForAllRoles() {
        SetupJobs([]);

        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No compaction jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldNotContain("Trigger Compaction");
        cut.Markup.ShouldNotContain("Submit Deferred Request");
        cut.Markup.ShouldNotContain("Deferred by backend");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
    }

    [Fact]
    public void CompactionPage_ShowsSkeletonCards_DuringLoading() {
        TaskCompletionSource<IReadOnlyList<CompactionJob>> tcs = new();
        _ = _mockCompactionApi.GetCompactionJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(tcs.Task);

        IRenderedComponent<Compaction> cut = Render<Compaction>();

        cut.Markup.ShouldContain("aria-hidden=\"true\"");
    }

    [Fact]
    public void CompactionPage_JobGrid_RendersAllJobsAndStatuses() {
        SetupJobs([
            new CompactionJob("op-1", "tenant-a", null, CompactionJobStatus.Pending,
                DateTimeOffset.UtcNow.AddMinutes(-10), null, null, null, null),
            new CompactionJob("op-2", "tenant-b", "orders", CompactionJobStatus.Running,
                DateTimeOffset.UtcNow.AddMinutes(-5), null, null, null, null),
            new CompactionJob("op-3", "tenant-c", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                1000, 512_000, null),
            new CompactionJob("op-4", "tenant-d", null, CompactionJobStatus.Failed,
                DateTimeOffset.UtcNow.AddHours(-3), DateTimeOffset.UtcNow.AddHours(-2),
                null, null, "Error occurred"),
        ]);

        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("tenant-a");
        cut.Markup.ShouldContain("tenant-b");
        cut.Markup.ShouldContain("orders");
        cut.Markup.ShouldContain("All");
        cut.Markup.ShouldContain("Status: Pending");
        cut.Markup.ShouldContain("Status: Running");
        cut.Markup.ShouldContain("Status: Completed");
        cut.Markup.ShouldContain("Status: Failed");
    }

    [Fact]
    public void CompactionPage_ShowsHonestEmptyState_WhenNoJobs() {
        SetupJobs([]);

        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("No compaction jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("No compaction jobs");
        cut.Markup.ShouldNotContain("Trigger a compaction to reclaim storage space");
    }

    [Theory]
    [InlineData("503")]
    [InlineData("401")]
    [InlineData("403")]
    [InlineData("timeout")]
    [InlineData("json")]
    public void CompactionPage_ShowsIssueBanner_OnAllErrorCategories(string errorKind) {
        Exception ex = errorKind switch {
            "401" => new UnauthorizedAccessException("auth"),
            "403" => new ForbiddenAccessException("forbidden"),
            "timeout" => new TimeoutException("timed out"),
            "json" => new JsonException("bad json"),
            _ => new ServiceUnavailableException("test"),
        };
        _ = _mockCompactionApi.GetCompactionJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(ex);

        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load compaction jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Unable to load compaction jobs");
        cut.Markup.ShouldNotContain("No compaction jobs");
    }

    [Fact]
    public void CompactionPage_UrlParameters_FilterJobsByTenant() {
        SetupJobs([
            new CompactionJob("op-1", "alpha-tenant", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                1000, 512_000, null),
            new CompactionJob("op-2", "beta-tenant", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-3), DateTimeOffset.UtcNow.AddHours(-2),
                500, 256_000, null),
        ]);

        NavManager.NavigateTo("/compaction?tenant=alpha");
        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("alpha-tenant"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("alpha-tenant");
        cut.Markup.ShouldNotContain("beta-tenant");
    }

    [Fact]
    public void CompactionPage_HasH1Heading() {
        SetupJobs([]);

        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Compaction"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("<h1");
        cut.Markup.ShouldContain("Compaction");
    }

    private void SetupJobs(IReadOnlyList<CompactionJob> jobs)
        => _ = _mockCompactionApi.GetCompactionJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(jobs));

    private Microsoft.AspNetCore.Components.NavigationManager NavManager =>
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
}
