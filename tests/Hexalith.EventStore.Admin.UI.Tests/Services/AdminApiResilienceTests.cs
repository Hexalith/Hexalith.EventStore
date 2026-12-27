using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;

using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Services;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.ServiceDefaults.Tests;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Polly.Timeout;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

/// <summary>Exercises the actual Admin API registration with catalog fencing and owned bearer/Dapr handlers.</summary>
public sealed class AdminApiResilienceTests
{
    [Fact]
    public async Task ProductionAdminPolicyPreservesHandlerOrderOuterTimeoutAndTokenClientIsolation()
    {
        var capture = new BoundedInvocationResilienceCapture((_, _) => Task.FromResult(Success()));
        await using WebApplication app = Application(capture);
        IHttpClientFactory clients = app.Services.GetRequiredService<IHttpClientFactory>();
        using HttpClient admin = clients.CreateClient("AdminApi");
        admin.Timeout.ShouldBe(TimeSpan.FromSeconds(30));
        capture.AssertPolicy(app.Services, "AdminApi", "", "admin-unrelated-control", nameof(AdminApiAccessTokenProvider));
        Type[] handlers = capture.HandlerTypes["AdminApi"];
        handlers[^2].ShouldBe(typeof(AdminApiAuthorizationHandler));
        handlers[^1].Name.ShouldBe("DaprServiceInvocationHandler");
        foreach (string name in new[] { "", "admin-unrelated-control", nameof(AdminApiAccessTokenProvider) })
        {
            capture.HandlerTypes[name].ShouldNotContain(typeof(AdminApiAuthorizationHandler));
            capture.HandlerTypes[name].ShouldNotContain(type => type.Name == "DaprServiceInvocationHandler");
        }
    }

    [Fact(Timeout = 10000)]
    public async Task HeldAdminReadSurvivesElevenSecondsInOneAttemptAndReleasesItsFence()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int attempts = 0;
        var capture = new BoundedInvocationResilienceCapture(async (request, token) =>
        {
            AssertOwnedAdmin(request);
            Interlocked.Increment(ref attempts);
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return Success();
        });
        await using WebApplication app = Application(capture, services => services.AddSingleton<TimeProvider>(clock));
        using HttpClient client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("AdminApi");
        Task<HttpResponseMessage> pending = client.GetAsync("api/v1/admin/dapr/components", TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(11));
        pending.IsCompleted.ShouldBeFalse();
        release.TrySetResult();
        using HttpResponseMessage response = await pending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        attempts.ShouldBe(1);
        capture.OutstandingLeases.ShouldBe(0);
    }

    [Theory(Timeout = 15000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EarlyAdminFailuresRetryWithoutForgivingAnAmbiguousPriorAttempt(bool ambiguous)
    {
        int attempts = 0;
        var capture = new BoundedInvocationResilienceCapture((request, _) =>
        {
            AssertOwnedAdmin(request);
            if (Interlocked.Increment(ref attempts) == 1)
            {
                if (ambiguous) throw new HttpRequestException("isolated ambiguous transport");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }
            return Task.FromResult(Success());
        });
        await using WebApplication app = Application(capture);
        using HttpClient client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("AdminApi");
        using HttpResponseMessage response = await client.GetAsync("api/v1/admin/dapr/components", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        attempts.ShouldBe(2);
        capture.OutstandingLeases.ShouldBe(ambiguous ? 1 : 0);
    }

    [Fact(Timeout = 10000)]
    public async Task AdminCallerCancellationReachesTransportAndRetainsItsAmbiguousFence()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int attempts = 0;
        var capture = new BoundedInvocationResilienceCapture(async (_, token) =>
        {
            Interlocked.Increment(ref attempts);
            started.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            catch (OperationCanceledException) { canceled.TrySetResult(); throw; }
            return Success();
        });
        await using WebApplication app = Application(capture);
        using HttpClient client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("AdminApi");
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        caller.CancelAfter(TimeSpan.FromSeconds(5));
        Task<HttpResponseMessage> pending = client.GetAsync("api/v1/admin/dapr/components", caller.Token);
        await started.Task.WaitAsync(caller.Token);
        await caller.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => pending);
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        attempts.ShouldBe(1);
        capture.OutstandingLeases.ShouldBe(1);
    }

    [Fact(Timeout = 10000)]
    public async Task AdminThirtySecondBudgetCancelsOneAttemptAndRetainsItsAmbiguousFence()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        int attempts = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var capture = new BoundedInvocationResilienceCapture(async (_, token) =>
        {
            Interlocked.Increment(ref attempts);
            started.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            catch (OperationCanceledException) { canceled.TrySetResult(); throw; }
            return Success();
        });
        await using WebApplication app = Application(capture, services => services.AddSingleton<TimeProvider>(clock));
        using HttpClient client = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("AdminApi");
        Task<HttpResponseMessage> pending = client.GetAsync("api/v1/admin/dapr/components", TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(29));
        canceled.Task.IsCompleted.ShouldBeFalse();
        pending.IsCompleted.ShouldBeFalse();
        clock.Advance(TimeSpan.FromSeconds(1));
        Exception? failure = await Record.ExceptionAsync(() => pending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        (failure is OperationCanceledException or TimeoutRejectedException).ShouldBeTrue();
        await canceled.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        attempts.ShouldBe(1);
        capture.OutstandingLeases.ShouldBe(1);
    }

    /// <summary>A transient failure cannot resubmit a mutation through the production pipeline.</summary>
    [Fact(Timeout = 15000)]
    public async Task AmbiguousMutationHasOneAuthenticatedAttempt()
    {
        int attempts = 0;
        HttpRequestMessage? captured = null;
        var capture = new BoundedInvocationResilienceCapture((request, _) =>
        {
            captured = request;
            Interlocked.Increment(ref attempts);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        });
        await using WebApplication app = Application(capture, additionalOperations: [
            new("eventstore-admin", "api/v1/admin/projections/tenant-a/orders/pause", "admin:read", "admin"),
        ]);
        using IServiceScope scope = app.Services.CreateScope();
        AdminClient client = scope.ServiceProvider.GetRequiredService<AdminClient>();
        var result = await client.Projections.PauseProjectionAsync("tenant-a", "orders", TestContext.Current.CancellationToken);
        attempts.ShouldBe(1);
        result.Outcome.ShouldBe(AdminOutcome.Unavailable);
        result.Retryable.ShouldBeFalse();
        captured.ShouldNotBeNull().Headers.Authorization!.Scheme.ShouldBe("Bearer");
        captured.Headers.GetValues("X-Correlation-ID").Single().ShouldBe(result.CorrelationId);
        captured.Headers.GetValues("dapr-app-id").Single().ShouldBe("eventstore-admin");
        captured.Headers.GetValues("dapr-api-token").Single().ShouldBe("[redacted]");
    }

    [Fact(Timeout = 10000)]
    public async Task NotImplemented501IsTerminalAndNeverRetriedAcrossAdminApiPipeline()
    {
        int healthAttempts = 0;
        int backupAttempts = 0;
        var capture = new BoundedInvocationResilienceCapture((request, _) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            if (path.Contains("/health/dapr/history", StringComparison.Ordinal))
            {
                int attempt = Interlocked.Increment(ref healthAttempts);
                if (attempt == 1)
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotImplemented)
                    {
                        Content = new StringContent(
                            """{"type":"https://hexalith.io/problems/not-implemented","title":"Not Implemented","status":501,"detail":"Unavailable in this release.","reasonCode":"health-history-disabled","capabilityId":"health-history","trackingArtifact":"FR34 / NFR15","trackingStory":"7.19"}""",
                            System.Text.Encoding.UTF8,
                            "application/problem+json"),
                    });
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"entries":[],"hasData":false,"isTruncated":false}""", System.Text.Encoding.UTF8, "application/json"),
                });
            }

            int backupAttempt = Interlocked.Increment(ref backupAttempts);
            if (backupAttempt == 1)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotImplemented)
                {
                    Content = new StringContent(
                        """{"type":"https://hexalith.io/problems/not-implemented","title":"Not Implemented","status":501,"detail":"Unavailable in this release.","reasonCode":"operation-deferred","capabilityId":"backup-create","trackingArtifact":"NFR15","trackingStory":"7.22"}""",
                        System.Text.Encoding.UTF8,
                        "application/problem+json"),
                });
            }

            return Task.FromResult(Success());
        });

        await using WebApplication app = Application(
            capture,
            additionalOperations: [
                new("eventstore-admin", "api/v1/admin/health/dapr/history", "admin:read", "admin"),
                new("eventstore-admin", "api/v1/admin/backups/tenant-a", "admin:full", "admin"),
            ]);
        using IServiceScope scope = app.Services.CreateScope();
        AdminHealthHistoryApiClient healthClient = scope.ServiceProvider.GetRequiredService<AdminHealthHistoryApiClient>();
        AdminBackupApiClient backupClient = scope.ServiceProvider.GetRequiredService<AdminBackupApiClient>();

        AdminApiProblemException healthEx = await Should.ThrowAsync<AdminApiProblemException>(() =>
            healthClient.GetHealthHistoryAsync(
                DateTimeOffset.UtcNow.AddHours(-1),
                DateTimeOffset.UtcNow,
                ct: TestContext.Current.CancellationToken));
        healthAttempts.ShouldBe(1);
        healthEx.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        healthEx.ErrorCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeHealthHistoryDisabled);

        AdminApiProblemException backupEx = await Should.ThrowAsync<AdminApiProblemException>(() =>
            backupClient.TriggerBackupAsync("tenant-a", ct: TestContext.Current.CancellationToken));
        backupAttempts.ShouldBe(1);
        backupEx.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        backupEx.ErrorCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
    }

    private static WebApplication Application(
        BoundedInvocationResilienceCapture capture,
        Action<IServiceCollection>? configure = null,
        RouteCatalogAuxiliaryOperation[]? additionalOperations = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DAPR_HTTP_ENDPOINT"] = "http://127.0.0.1:3500", ["DAPR_API_TOKEN"] = "[redacted]",
            ["EventStore:Authentication:Issuer"] = "isolated-issuer", ["EventStore:Authentication:Audience"] = "isolated-audience",
            ["EventStore:Authentication:SigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            ["EventStore:Authentication:Subject"] = "isolated-user", ["EventStore:Authentication:Tenants:0"] = "tenant-a",
            ["EventStore:Authentication:Domains:0"] = "counter", ["EventStore:Authentication:Permissions:0"] = "admin:read",
        });
        capture.Observe(builder.Services);
        builder.AddServiceDefaults();
        builder.AddAdminUI();
        builder.Services.AddEventStoreRouteCatalog(builder.Configuration);
        capture.IsolateCatalog(builder.Services, additionalOperations ?? []);
        configure?.Invoke(builder.Services);
        return builder.Build();
    }

    private static void AssertOwnedAdmin(HttpRequestMessage request)
    {
        request.RequestUri.ShouldBe(new Uri("http://127.0.0.1:3500/api/v1/admin/dapr/components"));
        request.Headers.Authorization!.Scheme.ShouldBe("Bearer");
        request.Headers.Authorization.Parameter.ShouldNotBeNullOrWhiteSpace();
        request.Headers.GetValues("dapr-app-id").ShouldBe(["eventstore-admin"]);
        request.Headers.GetValues("dapr-api-token").ShouldBe(["[redacted]"]);
        request.Headers.GetValues(RouteCatalogInvocationHandler.EpochHeader).ShouldBe(["1"]);
    }

    private static HttpResponseMessage Success() => new(HttpStatusCode.OK) { Content = new StringContent("[]") };

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private readonly object _gate = new();
        private readonly List<ManualTimer> _timers = [];
        private long _ticks;

        public override DateTimeOffset GetUtcNow() => start.AddTicks(Interlocked.Read(ref _ticks));

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref _ticks);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            lock (_gate) { _timers.Add(timer); }
            _ = timer.Change(dueTime, period);
            return timer;
        }

        public void Advance(TimeSpan elapsed)
        {
            long now = Interlocked.Add(ref _ticks, elapsed.Ticks);
            List<ManualTimer> due = [];
            lock (_gate)
            {
                for (int i = _timers.Count - 1; i >= 0; i--)
                {
                    ManualTimer timer = _timers[i];
                    if (timer.IsDisposed) { _timers.RemoveAt(i); continue; }
                    if (timer.TryTakeDue(now)) { due.Add(timer); }
                }
            }

            foreach (ManualTimer timer in due) { timer.Invoke(); }
        }

        private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
        {
            private long _dueTicks = long.MaxValue;
            private long _periodTicks = Timeout.Infinite;

            public bool IsDisposed { get; private set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                bool fireNow = false;
                lock (owner._gate)
                {
                    if (IsDisposed) { return false; }
                    _periodTicks = period == Timeout.InfiniteTimeSpan ? Timeout.Infinite : period.Ticks;
                    if (dueTime == Timeout.InfiniteTimeSpan) { _dueTicks = long.MaxValue; return true; }
                    if (dueTime <= TimeSpan.Zero) { _dueTicks = long.MaxValue; fireNow = true; }
                    else { _dueTicks = Interlocked.Read(ref owner._ticks) + dueTime.Ticks; }
                }

                if (fireNow) { _ = ThreadPool.UnsafeQueueUserWorkItem(static t => t.Invoke(), this, preferLocal: false); }
                return true;
            }

            public bool TryTakeDue(long nowTicks)
            {
                if (IsDisposed || nowTicks < _dueTicks) { return false; }
                _dueTicks = _periodTicks > 0 ? nowTicks + _periodTicks : long.MaxValue;
                return true;
            }

            public void Invoke() => callback(state);

            public void Dispose() { lock (owner._gate) { IsDisposed = true; _dueTicks = long.MaxValue; } }

            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
