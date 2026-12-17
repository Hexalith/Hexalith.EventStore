using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Tests.Actors;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Commands;

/// <summary>Source evidence and joint-retention admission tests.</summary>
public sealed class TrustedEffectRetentionGateTests
{
    /// <summary>The source floor comes from committed stream metadata in the source actor.</summary>
    [Fact]
    public async Task ActorSourceFloorReadsAuthoritativeCommittedMetadata()
    {
        var identity = new EffectIdentity(
            "tenant-a", "works", "source-1", 7,
            EffectKindCatalog.DateResume, "works", "target-1", 0);
        var sourceIdentity = new Hexalith.EventStore.Contracts.Identity.AggregateIdentity(
            identity.Tenant, identity.SourceDomain, identity.SourceAggregate);
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [sourceIdentity.MetadataKey] = new AggregateMetadata(8, DateTimeOffset.UnixEpoch, null, 8),
        });
        ActorTestContext source = AggregateActorTestHelper.CreateActor(
            stateManager: state, actorId: sourceIdentity.ActorId);
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        _ = factory.CreateActorProxy<IAggregateActor>(
            Arg.Is<ActorId>(id => id.GetId() == sourceIdentity.ActorId), nameof(AggregateActor))
            .Returns(source.Actor);
        var floors = new ActorTrustedEffectSourceFloorProvider(
            factory, Options.Create(new EventStoreActorOptions()));

        (await floors.GetRetainedFloorAsync(identity)).ShouldBe(8);
        _ = await state.TryRemoveStateAsync(sourceIdentity.MetadataKey);
        await state.SaveStateAsync();
        await state.ClearCacheAsync();
        (await floors.GetRetainedFloorAsync(identity)).ShouldBeNull();
    }

    /// <summary>A retained exact source envelope permits admission while the tenant is active.</summary>
    [Fact]
    public async Task RetainedSourceAndJointDecisionPermitAdmission()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, IIdempotencyTenantLifecycleActor lifecycle, IAggregateActor source, _) = CreateGate();

        await gate.ValidateAsync(identity);

        _ = await source.Received(1).ReadEventsRangeAsync(6, 7, 1);
        await lifecycle.Received(1).RegisterTrustedEffectAsync(identity);
    }

    /// <summary>An alternate lookup validates the exact retained source without enrolling it for erasure.</summary>
    [Fact]
    public async Task AlternateLookupChecksRetainedEvidenceWithoutRegistration()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, ITrustedEffectSourceFloorProvider floors,
            IIdempotencyTenantLifecycleActor lifecycle, IAggregateActor source, ITrustedEffectJointRetentionPolicy joint) = CreateGate();

        await gate.ValidateReceiptLookupAsync(identity);

        _ = await lifecycle.Received(1).GetAsync();
        await joint.Received(1).ValidateAsync(identity, Arg.Any<CancellationToken>());
        _ = await floors.Received(1).GetRetainedFloorAsync(identity, Arg.Any<CancellationToken>());
        _ = await source.Received(1).ReadEventsRangeAsync(6, 7, 1);
        await lifecycle.DidNotReceiveWithAnyArgs().RegisterTrustedEffectAsync(default!);
        await lifecycle.DidNotReceiveWithAnyArgs().CompleteTrustedEffectAsync(default!);
    }

    /// <summary>A restored source below its retained floor cannot redispatch an effect.</summary>
    [Fact]
    public async Task SourceBelowFloorDeniesBeforeSourceRead()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, ITrustedEffectSourceFloorProvider floors, _, IAggregateActor source, _) = CreateGate();
        _ = floors.GetRetainedFloorAsync(identity, Arg.Any<CancellationToken>()).Returns(8);

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));

        _ = await source.DidNotReceiveWithAnyArgs().ReadEventsRangeAsync(default, default, default);
    }

    /// <summary>Unknown floor is a denial, including when source bytes still exist.</summary>
    [Fact]
    public async Task UnknownFloorDeniesBeforeSourceRead()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, ITrustedEffectSourceFloorProvider floors, _, IAggregateActor source, _) = CreateGate();
        _ = floors.GetRetainedFloorAsync(identity, Arg.Any<CancellationToken>()).Returns((long?)null);

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));

        _ = await source.DidNotReceiveWithAnyArgs().ReadEventsRangeAsync(default, default, default);
    }

    /// <summary>Legal hold and offboarding close receipt disclosure before inspecting source state.</summary>
    [Theory]
    [InlineData(IdempotencyTenantLifecycleState.LegalHold)]
    [InlineData(IdempotencyTenantLifecycleState.Retaining)]
    [InlineData(IdempotencyTenantLifecycleState.PurgeEligible)]
    [InlineData(IdempotencyTenantLifecycleState.Purged)]
    public async Task NonActiveLifecycleDeniesBeforeSourceRead(IdempotencyTenantLifecycleState state)
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, IIdempotencyTenantLifecycleActor lifecycle, IAggregateActor source, _) = CreateGate();
        _ = lifecycle.GetAsync().Returns(ActiveRecord() with { State = state });

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));

        _ = await source.DidNotReceiveWithAnyArgs().ReadEventsRangeAsync(default, default, default);
    }

    /// <summary>A floor alone cannot prove the source event survived a restore.</summary>
    [Fact]
    public async Task MissingSourceEnvelopeDeniesAdmission()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, _, IAggregateActor source, _) = CreateGate();
        _ = source.ReadEventsRangeAsync(6, 7, 1).Returns([]);

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));
    }

    /// <summary>A source actor returning another tenant or stream is not evidence.</summary>
    [Fact]
    public async Task MismatchedSourceEnvelopeDeniesAdmission()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, _, IAggregateActor source, _) = CreateGate();
        _ = source.ReadEventsRangeAsync(6, 7, 1).Returns([SourceEnvelope() with { TenantId = "tenant-b" }]);

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));
    }

    /// <summary>A failed joint retention decision prevents source inspection or receipt disclosure.</summary>
    [Fact]
    public async Task JointRetentionDenialStopsAdmission()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, _, IAggregateActor source,
            ITrustedEffectJointRetentionPolicy joint) = CreateGate();
        _ = joint.ValidateAsync(identity, Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("Joint decision unavailable."));

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));

        _ = await source.DidNotReceiveWithAnyArgs().ReadEventsRangeAsync(default, default, default);
    }

    /// <summary>Offboarding racing source inspection is rejected by serialized registration.</summary>
    [Fact]
    public async Task DeletionStartedBeforeRegistrationDeniesAdmission()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, IIdempotencyTenantLifecycleActor lifecycle,
            _, _) = CreateGate();
        _ = lifecycle.RegisterTrustedEffectAsync(identity)
            .Returns<Task>(_ => throw new InvalidOperationException("deletion started"));

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));
    }

    /// <summary>Completion is delegated to the serialized tenant lifecycle and its failure is not swallowed.</summary>
    [Fact]
    public async Task CompleteForwardsToTenantLifecycleAndPropagatesFailure()
    {
        (TrustedEffectRetentionGate gate, EffectIdentity identity, _, IIdempotencyTenantLifecycleActor lifecycle, _, _) = CreateGate();

        await gate.CompleteAsync(identity);
        await lifecycle.Received(1).CompleteTrustedEffectAsync(identity);

        _ = lifecycle.CompleteTrustedEffectAsync(identity)
            .Returns<Task>(_ => throw new InvalidOperationException("tenant purged"));
        await Should.ThrowAsync<InvalidOperationException>(() => gate.CompleteAsync(identity));
        await lifecycle.Received(2).CompleteTrustedEffectAsync(identity);
    }

    /// <summary>A gate without both host policies fails closed before any lifecycle or source access.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task MissingSourceFloorOrJointPolicyFailsClosed(bool withFloors, bool withJoint)
    {
        var identity = new EffectIdentity(
            "tenant-a", "works", "source-1", 7,
            EffectKindCatalog.DateResume, "works", "target-1", 0);
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        var gate = new TrustedEffectRetentionGate(
            factory,
            Options.Create(new EventStoreActorOptions()),
            withFloors ? Substitute.For<ITrustedEffectSourceFloorProvider>() : null,
            withJoint ? Substitute.For<ITrustedEffectJointRetentionPolicy>() : null);

        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(identity));
        await Should.ThrowAsync<InvalidOperationException>(() => gate.CompleteAsync(identity));

        _ = factory.DidNotReceiveWithAnyArgs().CreateActorProxy<IIdempotencyTenantLifecycleActor>(default!, default!);
        _ = factory.DidNotReceiveWithAnyArgs().CreateActorProxy<IAggregateActor>(default!, default!);
    }

    /// <summary>
    /// Registering only the gate cannot break ordinary aggregate actor activation; the gate
    /// resolves and denies trusted effects instead.
    /// </summary>
    [Fact]
    public async Task PartialRetentionRegistrationStillActivatesOrdinaryAggregateActor()
    {
        var services = new ServiceCollection();
        _ = services.AddLogging();
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        _ = environment.EnvironmentName.Returns(Environments.Development);
        _ = services.AddSingleton(environment);
        _ = services.AddSingleton(Substitute.For<DaprClient>());
        // The gateway host registers the status store; it is unrelated to trusted-effect retention.
        _ = services.AddSingleton(Substitute.For<ICommandStatusStore>());
        IConfiguration configuration = new ConfigurationBuilder().Build();
        _ = services.AddSingleton(configuration);
        _ = services.AddEventStoreServer(configuration);
        _ = services.AddEventStoreTrustedEffectRetention();
        using ServiceProvider provider = services.BuildServiceProvider();

        AggregateActor actor = ActivatorUtilities.CreateInstance<AggregateActor>(
            provider,
            ActorHost.CreateForTest<AggregateActor>(new ActorTestOptions { ActorId = new ActorId("tenant-a:works:target-1") }));

        _ = actor.ShouldNotBeNull();
        ITrustedEffectRetentionGate gate = provider.GetRequiredService<ITrustedEffectRetentionGate>();
        await Should.ThrowAsync<InvalidOperationException>(() => gate.ValidateAsync(new EffectIdentity(
            "tenant-a", "works", "source-1", 7,
            EffectKindCatalog.DateResume, "works", "target-1", 0)));
    }

    private static (TrustedEffectRetentionGate Gate, EffectIdentity Identity,
        ITrustedEffectSourceFloorProvider Floors, IIdempotencyTenantLifecycleActor Lifecycle,
        IAggregateActor Source, ITrustedEffectJointRetentionPolicy Joint) CreateGate()
    {
        var identity = new EffectIdentity(
            "tenant-a", "works", "source-1", 7,
            EffectKindCatalog.DateResume, "works", "target-1", 0);
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        ITrustedEffectSourceFloorProvider floors = Substitute.For<ITrustedEffectSourceFloorProvider>();
        ITrustedEffectJointRetentionPolicy joint = Substitute.For<ITrustedEffectJointRetentionPolicy>();
        IIdempotencyTenantLifecycleActor lifecycle = Substitute.For<IIdempotencyTenantLifecycleActor>();
        IAggregateActor source = Substitute.For<IAggregateActor>();
        _ = factory.CreateActorProxy<IIdempotencyTenantLifecycleActor>(
            Arg.Any<ActorId>(), IdempotencyTenantLifecycleActor.ActorTypeName).Returns(lifecycle);
        _ = factory.CreateActorProxy<IAggregateActor>(
            Arg.Any<ActorId>(), nameof(AggregateActor)).Returns(source);
        _ = lifecycle.GetAsync().Returns(ActiveRecord());
        _ = floors.GetRetainedFloorAsync(identity, Arg.Any<CancellationToken>()).Returns(1);
        _ = source.ReadEventsRangeAsync(6, 7, 1).Returns([SourceEnvelope()]);
        var gate = new TrustedEffectRetentionGate(
            factory, Options.Create(new EventStoreActorOptions()), floors, joint);
        return (gate, identity, floors, lifecycle, source, joint);
    }

    private static IdempotencyTenantLifecycleRecord ActiveRecord()
        => new(1, "tenant-a", IdempotencyTenantLifecycleState.Active,
            DateTimeOffset.UnixEpoch, null, null, null, null, []);

    private static EventEnvelope SourceEnvelope()
        => new("event-1", "source-1", "work-item", "tenant-a", "works", 7, 7,
            DateTimeOffset.UnixEpoch, "correlation", "causation", "workload", "v1",
            "SourceOccurred", 1, "json", [], null);
}
