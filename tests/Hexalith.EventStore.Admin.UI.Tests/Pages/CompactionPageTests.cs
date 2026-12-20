using System.Text.Json;

using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Services;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FluentUI.AspNetCore.Components;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the read-only Compaction page.
/// </summary>
public class CompactionPageTests : AdminUITestContext {
    private readonly AdminCompactionApiClient _mockCompactionApi;
    private readonly AdminTenantOptionsProvider _mockTenantOptions;

    public CompactionPageTests() {
        _mockCompactionApi = Substitute.For<AdminCompactionApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminCompactionApiClient>.Instance);
        _ = Services.AddScoped(_ => _mockCompactionApi);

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
    }

    [Fact]
    public void CompactionPage_LoadsWithExplicitTenant_NeverSendsNull() {
        SetupJobs([
            new CompactionJob("op-1", "tenant-a", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                5000, 1_048_576, null),
        ]);

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Active Jobs"), TimeSpan.FromSeconds(5));

        _ = _mockCompactionApi.Received(1).GetCompactionJobsAsync("tenant-a", Arg.Any<CancellationToken>());
        _ = _mockCompactionApi.DidNotReceive().GetCompactionJobsAsync(null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CompactionPage_EmptyTenantOptions_DoesNotCallApiOrShowZeroMetrics() {
        _ = _mockTenantOptions.GetTenantOptionsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TenantOptionsResult(
                [],
                TenantOptionsLoadStatus.Empty,
                AdminTenantOptionsProvider.EmptyMessage)));

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Select a tenant"), TimeSpan.FromSeconds(5));

        _mockCompactionApi.ReceivedCalls().ShouldBeEmpty();
        cut.Markup.ShouldNotContain("Active Jobs");
        cut.Markup.ShouldContain(AdminTenantOptionsProvider.EmptyMessage);
    }

    [Fact]
    public void CompactionPage_RendersStatCardsAndDeferredBanner() {
        SetupJobs([
            new CompactionJob("op-1", "tenant-a", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                5000, 1_048_576, null),
            new CompactionJob("op-2", "tenant-a", "orders", CompactionJobStatus.Running,
                DateTimeOffset.UtcNow.AddMinutes(-5), null, null, null, null),
        ]);

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Active Jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Active Jobs");
        cut.Markup.ShouldContain("Completed (30d)");
        cut.Markup.ShouldContain("Space Reclaimed");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("NFR15 / BACKLOG-COMPACTION");
        cut.Markup.ShouldContain("BACKLOG-COMPACTION");
        cut.Markup.ShouldContain("/deferred");
    }

    [Fact]
    public void CompactionPage_HidesTriggerCompactionControlsForAllRoles() {
        SetupJobs([]);

        IRenderedComponent<Compaction> cut = RenderScoped();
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

        IRenderedComponent<Compaction> cut = RenderScoped();

        cut.Markup.ShouldContain("aria-hidden=\"true\"");
    }

    [Fact]
    public void CompactionPage_JobGrid_RendersAllJobsAndStatuses() {
        SetupJobs([
            new CompactionJob("op-1", "tenant-a", null, CompactionJobStatus.Pending,
                DateTimeOffset.UtcNow.AddMinutes(-10), null, null, null, null),
            new CompactionJob("op-2", "tenant-a", "orders", CompactionJobStatus.Running,
                DateTimeOffset.UtcNow.AddMinutes(-5), null, null, null, null),
            new CompactionJob("op-3", "tenant-a", null, CompactionJobStatus.Completed,
                DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                1000, 512_000, null),
            new CompactionJob("op-4", "tenant-a", null, CompactionJobStatus.Failed,
                DateTimeOffset.UtcNow.AddHours(-3), DateTimeOffset.UtcNow.AddHours(-2),
                null, null, "Error occurred"),
        ]);

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-a"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("tenant-a");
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

        IRenderedComponent<Compaction> cut = RenderScoped();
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
    public void CompactionPage_InitialFailure_HidesMetricsAndShowsIssueBanner(string errorKind) {
        Exception ex = errorKind switch {
            "401" => new UnauthorizedAccessException("auth"),
            "403" => new ForbiddenAccessException("forbidden"),
            "timeout" => new TimeoutException("timed out"),
            "json" => new JsonException("bad json"),
            _ => new ServiceUnavailableException("test"),
        };
        _ = _mockCompactionApi.GetCompactionJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(ex);

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load compaction jobs"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("Unable to load compaction jobs");
        cut.Markup.ShouldNotContain("No compaction jobs");
        cut.Markup.ShouldNotContain("Active Jobs");
    }

    [Fact]
    public async Task CompactionPage_RefreshFailure_ClearsStaleRowsAndMetrics() {
        int callCount = 0;
        _ = _mockCompactionApi.GetCompactionJobsAsync("tenant-a", Arg.Any<CancellationToken>())
            .Returns(_ => Interlocked.Increment(ref callCount) == 1
                ? Task.FromResult<IReadOnlyList<CompactionJob>>([
                    new CompactionJob("op-stale", "tenant-a", "orders-stale", CompactionJobStatus.Completed,
                        DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                        1000, 512_000, null),
                ])
                : Task.FromException<IReadOnlyList<CompactionJob>>(new ServiceUnavailableException("down")));

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("orders-stale"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("Active Jobs");

        IRenderedComponent<FluentButton> refreshBtn = cut.FindComponents<FluentButton>()
            .First(b => b.Markup.Contains("Refresh"));
        await refreshBtn.InvokeAsync(refreshBtn.Instance.OnClick.InvokeAsync);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Unable to load compaction jobs"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldNotContain("orders-stale");
        cut.Markup.ShouldNotContain("Active Jobs");
    }

    [Fact]
    public void CompactionPage_UrlParameters_RequestsExplicitTenantFromApi() {
        _ = _mockCompactionApi.GetCompactionJobsAsync("tenant-b", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CompactionJob>>([
                new CompactionJob("op-1", "tenant-b", null, CompactionJobStatus.Completed,
                    DateTimeOffset.UtcNow.AddHours(-2), DateTimeOffset.UtcNow.AddHours(-1),
                    1000, 512_000, null),
            ]));

        NavManager.NavigateTo("/compaction?tenant=tenant-b");
        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("tenant-b"), TimeSpan.FromSeconds(5));

        _ = _mockCompactionApi.Received(1).GetCompactionJobsAsync("tenant-b", Arg.Any<CancellationToken>());
        cut.Markup.ShouldContain("tenant-b");
    }

    [Fact]
    public void CompactionPage_HasH1Heading() {
        SetupJobs([]);

        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Compaction"), TimeSpan.FromSeconds(5));

        cut.Markup.ShouldContain("<h1");
        cut.Markup.ShouldContain("Compaction");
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
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/compaction" + query);
        IRenderedComponent<Compaction> cut = Render<Compaction>();
        cut.Markup.ShouldContain("Select a tenant");
        cut.Markup.ShouldNotContain("unknown");
        _mockCompactionApi.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task DirectorySelection_LoadsOnlyTheExplicitTenant() {
        SetupJobs([]);
        IRenderedComponent<Compaction> cut = Render<Compaction>();
        _mockCompactionApi.ReceivedCalls().ShouldBeEmpty();
        IRenderedComponent<FluentSelect<string, string>> selector = cut.FindComponent<FluentSelect<string, string>>();
        await selector.InvokeAsync(() => selector.Instance.ValueChanged.InvokeAsync("tenant-b"));
        _ = _mockCompactionApi.Received(1).GetCompactionJobsAsync("tenant-b", Arg.Any<CancellationToken>());
        _mockCompactionApi.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public void NavigationToInvalidQuery_ClearsPreviousScopeWithoutReloadingIt() {
        SetupJobs([]);
        IRenderedComponent<Compaction> cut = RenderScoped();
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/compaction?tenant=unknown");
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Select a tenant"));
        _mockCompactionApi.ReceivedCalls().Count().ShouldBe(1);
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
        IRenderedComponent<Compaction> cut = Render<Compaction>();
        _mockCompactionApi.ReceivedCalls().ShouldBeEmpty();
        cut.FindComponents<FluentOption<string>>().Select(option => option.Instance.Value).ShouldBe([string.Empty, "tenant-c"]);
        IRenderedComponent<FluentSelect<string, string>> selector = cut.FindComponent<FluentSelect<string, string>>();
        await selector.InvokeAsync(() => selector.Instance.ValueChanged.InvokeAsync("tenant-c"));
        _ = _mockCompactionApi.Received(1).GetCompactionJobsAsync("tenant-c", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void FailedRow_DisplaysOnlyLocalError() {
        SetupJobs([new CompactionJob("failed-1", "tenant-a", null, CompactionJobStatus.Failed, DateTimeOffset.UtcNow, null, null, null, "SENTINEL")]);
        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.FindAll("tr").First(row => row.TextContent.Contains("tenant-a", StringComparison.Ordinal)).Click();
        cut.Markup.ShouldContain("Compaction failed. Check the service logs for details.");
        cut.Markup.ShouldNotContain("SENTINEL");
    }

    [Fact]
    public void ForeignJob_RejectsEntireResponse() {
        SetupJobs([new CompactionJob("foreign", "tenant-b", null, CompactionJobStatus.Completed, DateTimeOffset.UtcNow, null, null, null, null)]);
        IRenderedComponent<Compaction> cut = RenderScoped();
        cut.Markup.ShouldContain("Job history did not match");
        cut.Markup.ShouldNotContain("foreign");
    }

    private IRenderedComponent<Compaction> RenderScoped() {
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("/compaction?tenant=tenant-a");
        return Render<Compaction>();
    }

    private void SetupJobs(IReadOnlyList<CompactionJob> jobs)
        => _ = _mockCompactionApi.GetCompactionJobsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(jobs));

    private Microsoft.AspNetCore.Components.NavigationManager NavManager =>
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
}
