using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Contracts.Commands;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>Exercises the domain host's gateway command transport through the SDK registrations.</summary>
public sealed class GatewayCommandTransportTests {
    private const string CorrelationId = "01M8BW8JP30GM8YQ54NTVJP452";

    /// <summary>
    /// Holds the original submission longer than the inherited ten-second attempt timeout. A transport resubmission
    /// would reach a duplicate admission that answers Pending with 202 and replaces the original synchronous rejection.
    /// The gateway client may be registered before or after the domain service, as hosts do.
    /// </summary>
    /// <param name="clientRegisteredFirst">Whether the host registers the gateway client before the domain service.</param>
    [Theory(Timeout = 10000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HeldSubmissionReturnsItsOwnRejectionFromOneAttempt(bool clientRegisteredFirst) {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new GatewayCommandTransportStub(async (attempt, token) => {
            if (attempt > 1) {
                return GatewayCommandTransportStub.Pending(CorrelationId);
            }

            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return GatewayCommandTransportStub.Rejected(CorrelationId);
        });
        await using WebApplication host = Host(transport, clientRegisteredFirst, services => services.AddSingleton<TimeProvider>(clock));
        IEventStoreGatewayClient gateway = host.Services.GetRequiredService<IEventStoreGatewayClient>();

        Task<SubmitCommandResponse> pending = gateway.SubmitCommandAsync(Command(), TestContext.Current.CancellationToken);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromSeconds(11));
        pending.IsCompleted.ShouldBeFalse();
        release.TrySetResult();
        EventStoreGatewayException rejection = await Should.ThrowAsync<EventStoreGatewayException>(
            () => pending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        rejection.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
        transport.Attempts.ShouldBe(1);
    }

    /// <summary>An early unavailable reply ends its HTTP attempt, so the standard retry resends the same command once.</summary>
    [Fact(Timeout = 15000)]
    public async Task EarlyUnavailableReplyStillRetriesTheSameCommand() {
        var transport = new GatewayCommandTransportStub((attempt, _) => Task.FromResult(attempt == 1
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : GatewayCommandTransportStub.Pending(CorrelationId)));
        await using WebApplication host = Host(transport, clientRegisteredFirst: false);
        IEventStoreGatewayClient gateway = host.Services.GetRequiredService<IEventStoreGatewayClient>();

        SubmitCommandResponse accepted = await gateway.SubmitCommandAsync(Command(), TestContext.Current.CancellationToken);

        accepted.CorrelationId.ShouldBe(CorrelationId);
        transport.Attempts.ShouldBe(2);
        transport.Bodies.Distinct(StringComparer.Ordinal).ShouldHaveSingleItem();
    }

    /// <summary>Only the gateway client's pipeline is bounded; every other client keeps the inherited defaults.</summary>
    [Fact]
    public async Task GatewayClientAloneUsesTheBoundedSingleAttemptBudget() {
        await using WebApplication host = Host(new GatewayCommandTransportStub((_, _) => Task.FromResult(GatewayCommandTransportStub.Pending(CorrelationId))),
            clientRegisteredFirst: true);
        IOptionsMonitor<HttpStandardResilienceOptions> policies = host.Services.GetRequiredService<IOptionsMonitor<HttpStandardResilienceOptions>>();
        var defaults = new HttpStandardResilienceOptions();

        HttpStandardResilienceOptions gateway = policies.Get(nameof(IEventStoreGatewayClient) + "-standard");
        HttpStandardResilienceOptions inherited = policies.Get("-standard");

        gateway.AttemptTimeout.Timeout.ShouldBe(TimeSpan.FromSeconds(30));
        gateway.TotalRequestTimeout.Timeout.ShouldBe(TimeSpan.FromSeconds(30));
        gateway.Retry.MaxRetryAttempts.ShouldBe(defaults.Retry.MaxRetryAttempts);
        inherited.AttemptTimeout.Timeout.ShouldBe(defaults.AttemptTimeout.Timeout);
        inherited.TotalRequestTimeout.Timeout.ShouldBe(defaults.TotalRequestTimeout.Timeout);
    }

    private static WebApplication Host(GatewayCommandTransportStub transport, bool clientRegisteredFirst, Action<IServiceCollection>? configure = null) {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        if (clientRegisteredFirst) {
            _ = builder.Services.AddEventStoreGatewayClient();
        }

        _ = builder.AddEventStoreDomainService();
        _ = builder.Services.AddEventStoreGatewayClient()
            .ConfigureHttpClient(static client => client.BaseAddress = new Uri("http://eventstore"))
            .ConfigurePrimaryHttpMessageHandler(() => transport);
        configure?.Invoke(builder.Services);
        return builder.Build();
    }

    private static SubmitCommandRequest Command()
        => new("01M8BW8JP30GM8YQ54NTVJP453", "tenant-a", "sample", "aggregate-a", "RejectableCommand",
            JsonSerializer.SerializeToElement(new { value = "rejected" }), CorrelationId,
            IdempotencyKey: "01M8BW8JP30GM8YQ54NTVJP454");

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
