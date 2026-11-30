using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Recovery of a persisted catalog continuation across failed coverage cycles.</summary>
public sealed class ProcessCatalogRecoveryTests
{
    /// <summary>Catalog retries resume at the last valid key while retained-only sources keep draining their backlogs.</summary>
    [Theory]
    [InlineData("catalog-unavailable")]
    [InlineData("read-worker-exhausted")]
    public async Task FailedCatalogResumesExactKeyAcrossDegradedCycles(string reason)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        ProcessSource prefix = new("tenant-a", "sample", "prefix");
        ProcessSource suffix = new("tenant-a", "sample", "suffix");
        ProcessSource retained = new("tenant-b", "sample", "retained");
        bool unavailable = true;
        List<string?> attempts = [];
        IProcessSourceCatalog catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            string? after = call.ArgAt<string?>(0);
            attempts.Add(after);
            if (after is null)
                return Task.FromResult(new ProcessSourcePage([prefix], prefix.CatalogKey));

            after.ShouldBe(prefix.CatalogKey);
            if (unavailable)
            {
                Exception failure = reason == "catalog-unavailable"
                    ? new TimeoutException("Catalog continuation is unavailable.")
                    : new ProcessReadAdmissionException();
                return Task.FromException<ProcessSourcePage>(failure);
            }

            return Task.FromResult(new ProcessSourcePage([suffix], null));
        });

        var first = ProcessRecoveryTests.Runtime(store, options, catalog, ReadStream);
        await first.Checkpoints.EnsureCandidateAsync(retained, cancellationToken: TestContext.Current.CancellationToken);
        using (first.Reconciler)
            await CompleteCycleAsync(first.Reconciler);
        attempts.ShouldBe([null, prefix.CatalogKey]);
        ProcessSweepState firstCycle = await first.Sweeps.GetAsync(TestContext.Current.CancellationToken);
        firstCycle.Reasons[reason].ShouldBe(1);
        (await first.Checkpoints.GetAsync(retained, TestContext.Current.CancellationToken)).Checkpoint.ShouldBe(1);
        (await CheckReadinessAsync(first.Sweeps, options)).ShouldBe(HealthStatus.Degraded);

        for (int checkpoint = 2; checkpoint <= 3; checkpoint++)
        {
            attempts.Clear();
            var restarted = ProcessRecoveryTests.Runtime(store, options, catalog, ReadStream);
            using (restarted.Reconciler)
                await CompleteCycleAsync(restarted.Reconciler);
            attempts.ShouldBe([prefix.CatalogKey]);
            ProcessSweepState retry = await restarted.Sweeps.GetAsync(TestContext.Current.CancellationToken);
            retry.Cycle.ShouldBe(firstCycle.Cycle + checkpoint - 1);
            retry.Reasons[reason].ShouldBe(1);
            (await restarted.Checkpoints.GetAsync(retained, TestContext.Current.CancellationToken)).Checkpoint.ShouldBe(checkpoint);
            (await restarted.Checkpoints.GetAsync(suffix, TestContext.Current.CancellationToken)).Checkpoint.ShouldBe(0);
            (await CheckReadinessAsync(restarted.Sweeps, options)).ShouldBe(HealthStatus.Degraded);
        }

        unavailable = false;
        attempts.Clear();
        var recovering = ProcessRecoveryTests.Runtime(store, options, catalog, ReadStream);
        using (recovering.Reconciler)
        {
            await CompleteCycleAsync(recovering.Reconciler);
            attempts.ShouldBe([prefix.CatalogKey]);
            (await recovering.Checkpoints.GetAsync(suffix, TestContext.Current.CancellationToken)).Checkpoint.ShouldBe(1);
            (await CheckReadinessAsync(recovering.Sweeps, options)).ShouldBe(HealthStatus.Degraded);

            attempts.Clear();
            await CompleteCycleAsync(recovering.Reconciler);
            attempts.ShouldBe([null, prefix.CatalogKey]);
            (await CheckReadinessAsync(recovering.Sweeps, options)).ShouldBe(HealthStatus.Healthy);
        }
    }

    /// <summary>Outside-pass publications preserve the latest catalog key until the resumed suffix is exhausted.</summary>
    [Fact]
    public async Task OutsidePassPublicationPreservesResumedCatalogProgress()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 1 };
        ProcessSource prefix = new("tenant-a", "sample", "a");
        ProcessSource middle = new("tenant-a", "sample", "b");
        ProcessSource suffix = new("tenant-a", "sample", "c");
        bool unavailable = true;
        List<string?> attempts = [];
        IProcessSourceCatalog catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            string? after = call.ArgAt<string?>(0);
            attempts.Add(after);
            if (after is null)
                return Task.FromResult(new ProcessSourcePage([prefix], prefix.CatalogKey));
            if (unavailable)
                return Task.FromException<ProcessSourcePage>(new TimeoutException("Catalog continuation is unavailable."));
            if (after == prefix.CatalogKey)
                return Task.FromResult(new ProcessSourcePage([middle], middle.CatalogKey));

            after.ShouldBe(middle.CatalogKey);
            return Task.FromResult(new ProcessSourcePage([suffix], null));
        });

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var runtime = ProcessRecoveryTests.Runtime(store, options, catalog);
        using var reconciler = runtime.Reconciler;
        await CompleteCycleAsync(reconciler);
        attempts.ShouldBe([null, prefix.CatalogKey]);

        await runtime.Checkpoints.EnsureCandidateAsync(new ProcessSource("tenant-b", "sample", "a"), cancellationToken);
        await runtime.Checkpoints.EnsureCandidateAsync(new ProcessSource("tenant-b", "sample", "b"), cancellationToken);
        (await runtime.Sweeps.GetAsync(cancellationToken)).CatalogAfterKey.ShouldBe(prefix.CatalogKey);
        (await CheckReadinessAsync(runtime.Sweeps, options)).ShouldBe(HealthStatus.Degraded);

        unavailable = false;
        attempts.Clear();
        for (int pass = 0; pass < 12 && (await runtime.Sweeps.GetAsync(cancellationToken)).CatalogAfterKey != middle.CatalogKey; pass++)
            await reconciler.RunPassAsync(cancellationToken);
        (await runtime.Sweeps.GetAsync(cancellationToken)).CatalogAfterKey.ShouldBe(middle.CatalogKey);
        attempts.ShouldBe([prefix.CatalogKey]);

        await runtime.Checkpoints.EnsureCandidateAsync(new ProcessSource("tenant-b", "sample", "c"), cancellationToken);
        (await runtime.Sweeps.GetAsync(cancellationToken)).CatalogAfterKey.ShouldBe(middle.CatalogKey);
        await CompleteCycleAsync(reconciler);
        attempts.ShouldBe([prefix.CatalogKey, middle.CatalogKey]);
        (await runtime.Checkpoints.GetAsync(suffix, cancellationToken)).Checkpoint.ShouldBe(1);
        (await CheckReadinessAsync(runtime.Sweeps, options)).ShouldBe(HealthStatus.Degraded);

        attempts.Clear();
        await CompleteCycleAsync(reconciler);
        attempts.ShouldBe([null, prefix.CatalogKey, middle.CatalogKey]);
        (await CheckReadinessAsync(runtime.Sweeps, options)).ShouldBe(HealthStatus.Healthy);
    }

    private static async Task CompleteCycleAsync(ProcessReconciler reconciler)
    {
        for (int pass = 0; pass < 24; pass++)
        {
            if ((await reconciler.RunPassAsync(TestContext.Current.CancellationToken)).CycleComplete) return;
        }

        Assert.Fail("The recovery cycle did not finish within the expected pass budget.");
    }

    private static async Task<HealthStatus> CheckReadinessAsync(ProcessSweepStore sweeps, EventStoreProcessOptions options)
        => (await new ProcessReadinessHealthCheck(sweeps, Options.Create(options), TimeProvider.System)
            .CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken)).Status;

    private static StreamReadPage ReadStream(StreamReadRequest request)
    {
        long latest = request.AggregateId == "retained" ? 3 : 1;
        long sequence = request.FromSequence + 1;
        StreamReadEvent[] events = sequence <= latest
            ? [new(sequence, "SyntheticEvent", [123], "json", 1, $"message-{sequence}", null, null, DateTimeOffset.UtcNow, null)]
            : [];
        return new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, events,
            new StreamReadMetadata(request.FromSequence, null, events.Length == 0 ? null : sequence, latest,
                events.Length, sequence < latest, null));
    }
}
