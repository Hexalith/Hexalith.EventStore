using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Checks that recovery only resumes from canonical persisted catalog keys.</summary>
public sealed class ProcessCatalogCursorTests
{
    /// <summary>Malformed cursor state cannot skip all catalog sources and leave a Healthy sweep.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("\uffff")]
    [InlineData("tenant\0sample")]
    [InlineData("tenant\0sample\0source\0extra")]
    [InlineData("\0sample\0source")]
    [InlineData("tenant\0\0source")]
    [InlineData("tenant\0sample\0")]
    [InlineData("Tenant\0sample\0source")]
    [InlineData("tenant\0Sample\0source")]
    [InlineData("tenant\0sample\0invalid/aggregate")]
    public async Task MalformedPersistedCursorRefusesCoverage(string cursor)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions();
        var catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProcessSourcePage([], null)));
        (_, ProcessSweepStore sweeps, ProcessReconciler reconciler) = ProcessRecoveryTests.Runtime(store, options, catalog);
        using var disposal = reconciler;
        ProcessSweepState owned = (await sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Sweep, owned with
        {
            Owner = null,
            LeaseUntil = null,
            CandidatesComplete = true,
            CatalogAfterKey = cursor,
        });
        ReadModelEntry<ProcessSweepState> before = await store.GetAsync<ProcessSweepState>(
            options.StateStoreName, ProcessStateKeys.Sweep, cancellationToken);

        await Should.ThrowAsync<InvalidOperationException>(() => reconciler.RunPassAsync(cancellationToken));

        _ = catalog.DidNotReceive().ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        var health = new ProcessReadinessHealthCheck(sweeps, Options.Create(options), TimeProvider.System);
        HealthCheckResult readiness = await health.CheckHealthAsync(new HealthCheckContext(), cancellationToken);
        readiness.Status.ShouldBe(HealthStatus.Degraded);
        readiness.Data["stateAvailable"].ShouldBe(false);
        ReadModelEntry<ProcessSweepState> after = await store.GetAsync<ProcessSweepState>(
            options.StateStoreName, ProcessStateKeys.Sweep, cancellationToken);
        after.ETag.ShouldBe(before.ETag);
        ProcessSweepState persisted = after.Value.ShouldNotBeNull();
        persisted.CatalogAfterKey.ShouldBe(cursor);
        persisted.Complete.ShouldBeFalse();
    }

    /// <summary>Initial and canonical historical cursors resume through the regular catalog path.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidPersistedCursorDiscoversLaterSource(bool resume)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions();
        var historical = new ProcessSource("tenant-a", "sample", "Z_1.2-3");
        string? cursor = resume ? historical.CatalogKey : null;
        var later = new ProcessSource("tenant-z", "sample", "later");
        var catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(cursor, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProcessSourcePage([later], null)));
        (ProcessCheckpointStore checkpoints, ProcessSweepStore sweeps, ProcessReconciler reconciler) =
            ProcessRecoveryTests.Runtime(store, options, catalog);
        using var disposal = reconciler;
        ProcessSweepState owned = (await sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Sweep, owned with
        {
            Owner = null,
            LeaseUntil = null,
            CatalogAfterKey = cursor,
        });

        _ = await reconciler.RunPassAsync(cancellationToken);

        _ = catalog.Received(1).ListAsync(cursor, Arg.Any<int>(), Arg.Any<CancellationToken>());
        (await checkpoints.GetAsync(later, cancellationToken)).Checkpoint.ShouldBe(1);
        (await sweeps.GetAsync(cancellationToken)).CatalogComplete.ShouldBeTrue();
    }
}
