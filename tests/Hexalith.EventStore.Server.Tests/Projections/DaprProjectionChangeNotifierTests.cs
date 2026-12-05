using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Projections;

public class DaprProjectionChangeNotifierTests {
    [Fact]
    public async Task DetailMetadata_ClipsSerializedOverheadEscapingAndMultibyteValues()
    {
        foreach ((string value, int repetitions, bool retained) in new[] {
            ("x", 2_040, true), ("x", 2_041, false), ("\\", 1_021, false),
            ("\"", 400, false), ("é", 342, false), ("😀", 200, false),
        }) {
            DaprClient daprClient = Substitute.For<DaprClient>();
            IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
            IETagActor actor = Substitute.For<IETagActor>();
            _ = actorProxyFactory.CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(actor);
            IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
            IReadOnlyDictionary<string, string>? sent = null;
            _ = broadcaster.BroadcastChangedAsync(Arg.Do<ProjectionChangedDetail>(detail => sent = detail.Metadata), Arg.Any<CancellationToken>())
                .Returns(Task.CompletedTask);
            var sut = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster,
                Options.Create(new ProjectionChangeNotifierOptions()),
                Substitute.For<ILogger<DaprProjectionChangeNotifier>>());
            var metadata = new Dictionary<string, string> { ["k"] = string.Concat(Enumerable.Repeat(value, repetitions)) };

            await sut.NotifyProjectionChangedAsync(new ProjectionChangedDetail("order-list", "acme", "scope", metadata));

            sent.ShouldNotBeNull();
            sent.Count.ShouldBe(retained ? 1 : 0);
            JsonSerializer.SerializeToUtf8Bytes(sent).Length.ShouldBeLessThanOrEqualTo(2_048);
            if (retained) {
                JsonSerializer.SerializeToUtf8Bytes(sent).Length.ShouldBe(2_048);
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task NotifyProjectionChangedAsync_InjectedPubSubIsRefusedBeforeAnyWork(bool detail, bool hasIssuer)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        IWorkloadAssertionIssuer? issuer = hasIssuer ? Substitute.For<IWorkloadAssertionIssuer>() : null;
        if (issuer is not null)
        {
            issuer.CanBindResources.Returns(true);
            issuer.IssueAsync(Arg.Any<WorkloadAssertionRequest>(), Arg.Any<CancellationToken>())
                .Returns(ValueTask.FromResult<string?>("legacy-provenance"));
        }
        var notifier = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster,
            Options.Create(new ProjectionChangeNotifierOptions { Transport = ProjectionChangeTransport.PubSub }),
            Substitute.For<ILogger<DaprProjectionChangeNotifier>>(), issuer);

        InvalidOperationException refusal = await Should.ThrowAsync<InvalidOperationException>(() => detail
            ? notifier.NotifyProjectionChangedAsync(new ProjectionChangedDetail("order-list", "AcMe", "order-123", new Dictionary<string, string>()))
            : notifier.NotifyProjectionChangedAsync("order-list", "AcMe", "order-123"));

        refusal.Message.ShouldContain("Transport=Direct");
        refusal.Message.ShouldContain("remove the stale projection-changed subscription");
        daprClient.ReceivedCalls().ShouldBeEmpty();
        actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        broadcaster.ReceivedCalls().ShouldBeEmpty();
        if (issuer is not null)
        {
            issuer.ReceivedCalls().ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task NotifyProjectionChangedAsync_DirectTransport_InvokesActorProxy() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        ILogger<DaprProjectionChangeNotifier> logger = Substitute.For<ILogger<DaprProjectionChangeNotifier>>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        IOptions<ProjectionChangeNotifierOptions> options = Options.Create(
            new ProjectionChangeNotifierOptions { Transport = ProjectionChangeTransport.Direct });
        var sut = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster, options, logger);

        _ = actorProxyFactory.CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), Arg.Is(ETagActor.ETagActorTypeName))
            .Returns(actor);

        await sut.NotifyProjectionChangedAsync("order-list", "acme");

        _ = await actor.Received(1).RegenerateAsync();
        await daprClient.DidNotReceiveWithAnyArgs().PublishEventAsync<object>(default!, default!, default!, default!, default);
    }

    /// <summary>Both Direct overloads use the same canonical tenant for the actor and broadcast.</summary>
    /// <param name="hasDetail">Whether to use scoped detail.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NotifyProjectionChangedAsync_DirectTransport_CanonicalizesTenantForActorAndBroadcast(bool hasDetail) {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        ILogger<DaprProjectionChangeNotifier> logger = Substitute.For<ILogger<DaprProjectionChangeNotifier>>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        IOptions<ProjectionChangeNotifierOptions> options = Options.Create(
            new ProjectionChangeNotifierOptions { Transport = ProjectionChangeTransport.Direct });
        var sut = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster, options, logger);
        var detail = new ProjectionChangedDetail(
            "order-list",
            "AcME",
            "order-123",
            new Dictionary<string, string>(StringComparer.Ordinal));

        _ = actorProxyFactory.CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), Arg.Is(ETagActor.ETagActorTypeName))
            .Returns(actor);

        if (hasDetail) {
            await sut.NotifyProjectionChangedAsync(detail).ConfigureAwait(true);
            await broadcaster.Received(1).BroadcastChangedAsync(
                Arg.Is<ProjectionChangedDetail>(d =>
                    d.ProjectionType == "order-list"
                    && d.TenantId == "acme"
                    && d.GroupScope == "order-123"),
                Arg.Any<CancellationToken>()).ConfigureAwait(true);
        }
        else {
            await sut.NotifyProjectionChangedAsync(detail.ProjectionType, detail.TenantId).ConfigureAwait(true);
            await broadcaster.Received(1).BroadcastChangedAsync("order-list", "acme", Arg.Any<CancellationToken>()).ConfigureAwait(true);
        }

        _ = actorProxyFactory.Received(1).CreateActorProxy<IETagActor>(new ActorId("order-list:acme"), ETagActor.ETagActorTypeName);
        _ = await actor.Received(1).RegenerateAsync().ConfigureAwait(true);
    }

    /// <summary>Neither overload can emit a notification or touch resources for a non-tenant.</summary>
    /// <param name="tenantId">An invalid or reserved tenant identifier.</param>
    [Theory]
    [InlineData("sYsTeM")]
    [InlineData(" acme")]
    public async Task NotifyProjectionChangedAsync_NonTenantIsRejectedBeforeEffects(string tenantId)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        var sut = new DaprProjectionChangeNotifier(
            daprClient,
            actorProxyFactory,
            broadcaster,
            Options.Create(new ProjectionChangeNotifierOptions()),
            Substitute.For<ILogger<DaprProjectionChangeNotifier>>());

        _ = await Should.ThrowAsync<ArgumentException>(() =>
            sut.NotifyProjectionChangedAsync("order-list", tenantId)).ConfigureAwait(true);
        _ = await Should.ThrowAsync<ArgumentException>(() => sut.NotifyProjectionChangedAsync(
            new ProjectionChangedDetail("order-list", tenantId, null, new Dictionary<string, string>(StringComparer.Ordinal))))
            .ConfigureAwait(true);

        daprClient.ReceivedCalls().ShouldBeEmpty();
        actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        broadcaster.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task NotifyProjectionChangedAsync_DetailDirectTransport_ClipsMetadataBeforeBroadcast()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        actorProxyFactory.CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), ETagActor.ETagActorTypeName).Returns(actor);
        ILogger<DaprProjectionChangeNotifier> logger = Substitute.For<ILogger<DaprProjectionChangeNotifier>>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        IOptions<ProjectionChangeNotifierOptions> options = Options.Create(new ProjectionChangeNotifierOptions {
            MaxDetailMetadataEntries = 1,
            MaxDetailMetadataBytes = 2_048,
        });
        var sut = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster, options, logger);
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal) {
            ["a"] = "1",
            ["b"] = "2",
        };
        var detail = new ProjectionChangedDetail("order-list", "acme", "order-123", metadata);

        await sut.NotifyProjectionChangedAsync(detail).ConfigureAwait(true);

        await broadcaster.Received(1).BroadcastChangedAsync(
            Arg.Is<ProjectionChangedDetail>(n =>
                n.GroupScope == "order-123"
                && n.Metadata.Count == 1
                && n.Metadata.ContainsKey("a")),
            Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Fact]
    public async Task NotifyProjectionChangedAsync_DetailDirectTransport_ClipsMetadataByByteLimitBeforeBroadcast()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        actorProxyFactory.CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), ETagActor.ETagActorTypeName).Returns(actor);
        ILogger<DaprProjectionChangeNotifier> logger = Substitute.For<ILogger<DaprProjectionChangeNotifier>>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        IOptions<ProjectionChangeNotifierOptions> options = Options.Create(new ProjectionChangeNotifierOptions {
            MaxDetailMetadataEntries = 16,
            MaxDetailMetadataBytes = 9,
        });
        var sut = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster, options, logger);
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal) {
            ["a"] = "1",
            ["b"] = "2",
        };
        var detail = new ProjectionChangedDetail("order-list", "acme", "order-123", metadata);

        await sut.NotifyProjectionChangedAsync(detail).ConfigureAwait(true);

        await broadcaster.Received(1).BroadcastChangedAsync(
            Arg.Is<ProjectionChangedDetail>(n =>
                n.GroupScope == "order-123"
                && n.Metadata.Count == 1
                && n.Metadata.ContainsKey("a")),
            Arg.Any<CancellationToken>()).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NotifyProjectionChangedAsync_DetailDirectTransport_InvalidScopeThrowsBeforeActorAndBroadcast(bool tooLong)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        ILogger<DaprProjectionChangeNotifier> logger = Substitute.For<ILogger<DaprProjectionChangeNotifier>>();
        IProjectionChangedBroadcaster broadcaster = Substitute.For<IProjectionChangedBroadcaster>();
        IOptions<ProjectionChangeNotifierOptions> options = Options.Create(new ProjectionChangeNotifierOptions());
        var sut = new DaprProjectionChangeNotifier(daprClient, actorProxyFactory, broadcaster, options, logger);
        var detail = new ProjectionChangedDetail(
            "order-list",
            "acme",
            tooLong ? new string('a', 65) : "bad:scope",
            new Dictionary<string, string>(StringComparer.Ordinal));

        _ = await Should.ThrowAsync<ArgumentException>(() =>
            sut.NotifyProjectionChangedAsync(detail)).ConfigureAwait(true);

        daprClient.ReceivedCalls().ShouldBeEmpty();
        actorProxyFactory.ReceivedCalls().ShouldBeEmpty();
        broadcaster.ReceivedCalls().ShouldBeEmpty();
    }
}
