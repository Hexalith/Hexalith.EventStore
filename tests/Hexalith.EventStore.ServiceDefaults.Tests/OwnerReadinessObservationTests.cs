using Microsoft.Extensions.Diagnostics.HealthChecks;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests;

/// <summary>Exercises publication order independently of probe duration.</summary>
public sealed class OwnerReadinessObservationTests
{
    [Fact]
    public async Task DelayedHealthyCaptureCannotRestoreReadinessAfterFailure()
    {
        var clock = Substitute.For<TimeProvider>();
        var observation = new OwnerReadinessObservation(clock);
        var sampled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        int samples = 0;
        clock.GetUtcNow().Returns(_ =>
        {
            if (Interlocked.Increment(ref samples) == 1)
            {
                sampled.SetResult();
                resume.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ShouldBeTrue();
            }

            return DateTimeOffset.UnixEpoch;
        });

        Task earlier = Task.Run(() => observation.Capture(Report(HealthStatus.Healthy)), TestContext.Current.CancellationToken);
        try
        {
            await sampled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            observation.Capture(Report(HealthStatus.Unhealthy));
        }
        finally
        {
            resume.Set();
            await earlier;
        }

        observation.IsReady.ShouldBeFalse();
        observation.Capture(Report(HealthStatus.Healthy));
        observation.IsReady.ShouldBeTrue();
    }

    private static HealthReport Report(HealthStatus status)
        => new(new Dictionary<string, HealthReportEntry>
        {
            ["owner"] = new(status, null, TimeSpan.Zero, null, null),
        }, TimeSpan.Zero);
}
