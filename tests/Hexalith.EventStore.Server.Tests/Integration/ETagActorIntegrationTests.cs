
extern alias eventstore;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.Testing.Fakes;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using EventStoreProgram = eventstore::Program;

namespace Hexalith.EventStore.Server.Tests.Integration;

/// <summary>
/// Tier 2 integration tests for ETag actor notification paths.
/// Uses WebApplicationFactory with mocked IActorProxyFactory.
/// </summary>
public class ETagActorIntegrationTests : IClassFixture<ETagActorIntegrationTests.ETagTestFactory>, IDisposable {
    private readonly ETagTestFactory _factory;
    private readonly HttpClient _client;

    private const string ChannelToken = "story-5-5-etag-channel-token";

    public ETagActorIntegrationTests(ETagTestFactory factory) {
        _factory = factory;
        _factory.ResetActors();
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add(DaprAppChannelToken.HeaderName, ChannelToken);
    }

    public void Dispose() {
        _client.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task InProcessPath_NotifyProjectionChanged_InvokesRegenerateViaProxy() {
        // Arrange — Use the DaprProjectionChangeNotifier directly from DI
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        Client.Projections.IProjectionChangeNotifier notifier =
            scope.ServiceProvider.GetRequiredService<Client.Projections.IProjectionChangeNotifier>();

        // Act
        await notifier.NotifyProjectionChangedAsync("order-list", "acme");

        // Assert
        _factory.FakeETagActor.RegenerateCount.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task InProcessPath_WithEntityId_InvokesRegenerate() {
        // Arrange
        await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
        Client.Projections.IProjectionChangeNotifier notifier =
            scope.ServiceProvider.GetRequiredService<Client.Projections.IProjectionChangeNotifier>();

        // Act
        await notifier.NotifyProjectionChangedAsync("order-list", "acme", "order-123");

        // Assert
        _factory.FakeETagActor.RegenerateCount.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task FakeETagActor_ColdStart_ReturnsNull() {
        // Arrange — fresh actor with no configured ETag
        var actor = new FakeETagActor();

        // Act
        string? result = await actor.GetCurrentETagAsync();

        // Assert — AC #6: cold start returns null
        result.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task FakeETagActor_AfterRegenerate_ReturnsNewETag() {
        // Arrange
        var actor = new FakeETagActor();

        // Act
        string newETag = await actor.RegenerateAsync();
        string? currentETag = await actor.GetCurrentETagAsync();

        // Assert
        _ = currentETag.ShouldNotBeNull();
        currentETag.ShouldBe(newETag);
        newETag.ShouldContain("."); // Self-routing format: {base64url(projectionType)}.{guid}
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task ETagActor_RegenerateAsync_PersistsThenCachesValue() {
        (ETagActor actor, IActorStateManager stateManager) = CreateEtagActor();

        string etag = await actor.RegenerateAsync();

        await stateManager.Received(1).SetStateAsync("etag", etag, Arg.Any<CancellationToken>());
        await stateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
        (await actor.GetCurrentETagAsync()).ShouldBe(etag);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task ETagActor_OnActivateAsync_ColdStart_LoadsNull() {
        (ETagActor actor, IActorStateManager stateManager) = CreateEtagActor();
        _ = stateManager.TryGetStateAsync<string>("etag", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<string>(false, default!));

        await InvokeActivateAsync(actor);

        (await actor.GetCurrentETagAsync()).ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task ETagActor_Reactivate_LoadsPersistedValue() {
        string? persisted = null;
        (ETagActor actor1, IActorStateManager stateManager1) = CreateEtagActor();
        stateManager1.When(x => x.SetStateAsync("etag", Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(call => persisted = call.ArgAt<string>(1));

        string generated = await actor1.RegenerateAsync();

        (ETagActor actor2, IActorStateManager stateManager2) = CreateEtagActor();
        _ = stateManager2.TryGetStateAsync<string>("etag", Arg.Any<CancellationToken>())
            .Returns(_ => new ConditionalValue<string>(true, persisted!));

        await InvokeActivateAsync(actor2);

        (await actor2.GetCurrentETagAsync()).ShouldBe(generated);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task ETagActor_SaveStateFailure_DoesNotUpdateInMemoryCache() {
        (ETagActor actor, IActorStateManager stateManager) = CreateEtagActor();
        _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("save failed"));

        _ = await Should.ThrowAsync<InvalidOperationException>(actor.RegenerateAsync);

        (await actor.GetCurrentETagAsync()).ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task ETagActor_OnActivateAsync_OldFormatETag_MigratesToSelfRoutingFormat() {
        string oldFormat = Convert.ToBase64String(Guid.NewGuid().ToByteArray())
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        (ETagActor actor, IActorStateManager stateManager) = CreateEtagActor();
        _ = stateManager.TryGetStateAsync<string>("etag", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<string>(true, oldFormat));

        await InvokeActivateAsync(actor);

        string? migrated = await actor.GetCurrentETagAsync();

        _ = migrated.ShouldNotBeNull();
        migrated.ShouldContain('.');
        SelfRoutingETag.TryDecode(migrated, out string? projectionType, out _).ShouldBeTrue();
        projectionType.ShouldBe("order-list");
        await stateManager.Received(1).SetStateAsync("etag", Arg.Is<string>(value => value.Contains('.')), Arg.Any<CancellationToken>());
        await stateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task NotificationCausesETagStaleness_OldETagNoLongerMatches() {
        // Arrange — set initial ETag so Gate 1 has something to compare against
        string initialETag = await _factory.FakeETagActor.RegenerateAsync();
        string? before = await _factory.FakeETagActor.GetCurrentETagAsync();
        before.ShouldBe(initialETag);

        IProjectionChangeNotifier notifier = _factory.Services.GetRequiredService<IProjectionChangeNotifier>();
        await notifier.NotifyProjectionChangedAsync("test-projection", "AcMe");

        _ = _factory.MockProxyFactory.Received().CreateActorProxy<IETagActor>(
            Arg.Is<ActorId>(id => id.GetId() == "test-projection:acme"),
            Arg.Is(ETagActor.ETagActorTypeName));
        string? after = await _factory.FakeETagActor.GetCurrentETagAsync();
        _ = after.ShouldNotBeNull();
        after.ShouldNotBe(initialETag, "ETag should have been regenerated, making the previous one stale");
        _factory.FakeETagActor.RegenerateCount.ShouldBe(2); // 1 initial + 1 from notification
    }

    [Fact]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    public async Task ETagActor_OnActivateAsync_OldFormatMigrationFailure_LeavesCacheNull() {
        string oldFormat = Convert.ToBase64String(Guid.NewGuid().ToByteArray())
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        (ETagActor actor, IActorStateManager stateManager) = CreateEtagActor();
        _ = stateManager.TryGetStateAsync<string>("etag", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<string>(true, oldFormat));
        _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("migration failed"));

        await InvokeActivateAsync(actor);

        (await actor.GetCurrentETagAsync()).ShouldBeNull();
    }

    private static (ETagActor Actor, IActorStateManager StateManager) CreateEtagActor() {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        ILogger<ETagActor> logger = Substitute.For<ILogger<ETagActor>>();
        var host = ActorHost.CreateForTest<ETagActor>(
            new ActorTestOptions { ActorId = new ActorId("order-list:acme") });
        var actor = new ETagActor(host, logger);

        ActorStateManagerTestHelper.SetStateManager(actor, stateManager);

        return (actor, stateManager);
    }

    private static async Task InvokeActivateAsync(ETagActor actor) {
        System.Reflection.MethodInfo method = typeof(ETagActor).GetMethod(
            "OnActivateAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            ?? throw new InvalidOperationException("Could not locate OnActivateAsync.");

        var task = (Task)method.Invoke(actor, null)!;
        await task.ConfigureAwait(false);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    [InlineData("application/json", "{")]
    [InlineData("application/cloudevents+json", "{")]
    [InlineData("application/cloudevents+json", """{"data":{"projectionType":"order-list","tenantId":"AcMe"},"data_base64":"invalid"}""")]
    [InlineData("text/plain", "retired-body-marker")]
    public async Task RetiredCallback_RefusesBeforeReadingOrBindingMalformedBody(string mediaType, string body)
    {
        string initialETag = await _factory.FakeETagActor.RegenerateAsync();
        int baseline = _factory.FakeETagActor.RegenerateCount;
        using var content = new StringContent(body, System.Text.Encoding.UTF8, mediaType);

        using HttpResponseMessage response = await _client.PostAsync("/projections/changed", content);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        await AssertFreshnessUnchangedAsync(initialETag, baseline);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    [InlineData(false, "AcMe")]
    [InlineData(true, "AcMe")]
    [InlineData(true, "sYsTeM")]
    public async Task RetiredCallback_RefusesEvenWellFormedLegacyDeliveries(bool signed, string tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        string initialETag = await _factory.FakeETagActor.RegenerateAsync();
        int baseline = _factory.FakeETagActor.RegenerateCount;
        const string projection = "order-list";
        string canonicalTenant = tenant.ToLowerInvariant();
        string? provenance = signed
            ? WorkloadAssertionTestTokens.Create("eventstore", "eventstore", [EventStoreWorkloadOperations.ProjectionNotify],
                bindings: new Dictionary<string, string>(StringComparer.Ordinal) {
                    [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = canonicalTenant,
                    [EventStoreWorkloadAuthenticationDefaults.ProjectionTypeBindingClaimType] = projection,
                    [EventStoreWorkloadAuthenticationDefaults.TopicBindingClaimType] = $"{canonicalTenant}.{projection}.projection-changed",
                })
            : null;
        var delivery = new ProjectionChangedNotification(projection, tenant, GroupScope: "order-123",
            Metadata: new Dictionary<string, string> { ["freshness"] = "changed" }) { Provenance = provenance };

        using HttpResponseMessage response = await _client.PostAsJsonAsync("/projections/changed", delivery);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        await AssertFreshnessUnchangedAsync(initialETag, baseline);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [Trait("Tier", "2")]
    [InlineData("missing", WorkloadAuthenticationReasons.ChannelTokenMissing)]
    [InlineData("wrong", WorkloadAuthenticationReasons.ChannelTokenInvalid)]
    [InlineData("duplicate", WorkloadAuthenticationReasons.ChannelTokenDuplicate)]
    [InlineData("bearer-conflict", WorkloadAuthenticationReasons.CredentialConflict)]
    [InlineData("workload-conflict", WorkloadAuthenticationReasons.CredentialConflict)]
    public async Task RetiredCallback_StillRequiresOneValidChannelCredential(string scenario, string expectedReason)
    {
        const string correlationId = "story-5-5-etag-callback";
        string initialETag = await _factory.FakeETagActor.RegenerateAsync();
        int baseline = _factory.FakeETagActor.RegenerateCount;
        using HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/projections/changed") {
            Content = new StringContent("{", System.Text.Encoding.UTF8, "application/cloudevents+json"),
        };
        request.Headers.Add("X-Correlation-ID", correlationId);
        if (scenario == "wrong")
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, "wrong-channel-marker");
        }
        else if (scenario == "duplicate")
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, [ChannelToken, ChannelToken]);
        }
        else if (scenario is "bearer-conflict" or "workload-conflict")
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
            string marker = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            if (scenario == "bearer-conflict")
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", marker);
            }
            else
            {
                request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, marker);
            }
        }

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await AssertFreshnessUnchangedAsync(initialETag, baseline);
        string denial = _factory.Logs.Messages
            .Where(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal))
            .ShouldHaveSingleItem(scenario);
        denial.ShouldContain($"Reason={expectedReason}", Case.Sensitive, scenario);
        denial.ShouldContain($"CorrelationId={correlationId}", Case.Sensitive, scenario);
        _factory.Logs.Messages.ShouldAllBe(message => !message.Contains(ChannelToken, StringComparison.Ordinal), scenario);
        _factory.Logs.Messages.ShouldNotContain(static message => message.Contains("SecurityEvent=AuthenticationFailed", StringComparison.Ordinal));
    }

    private async Task AssertFreshnessUnchangedAsync(string initialETag, int baseline)
    {
        _factory.FakeETagActor.RegenerateCount.ShouldBe(baseline);
        (await _factory.FakeETagActor.GetCurrentETagAsync()).ShouldBe(initialETag);
        _factory.MockProxyFactory.ReceivedCalls().ShouldBeEmpty();
        _factory.Broadcaster.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>
    /// WebApplicationFactory for ETag actor integration tests.
    /// </summary>
    public class ETagTestFactory : WebApplicationFactory<EventStoreProgram> {
        public FakeETagActor FakeETagActor { get; } = new();
        public IActorProxyFactory MockProxyFactory { get; } = Substitute.For<IActorProxyFactory>();
        public IProjectionChangedBroadcaster Broadcaster { get; } = Substitute.For<IProjectionChangedBroadcaster>();
        public CapturingLoggerProvider Logs { get; } = new();

        public void ResetActors() {
            FakeETagActor.Reset();
            Broadcaster.ClearReceivedCalls();
            MockProxyFactory.ClearReceivedCalls();
            Logs.Clear();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder) {
            ArgumentNullException.ThrowIfNull(builder);
            _ = builder.UseEnvironment("Development");
            _ = builder.ConfigureLogging(logging => logging.AddProvider(Logs));
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> {
                    [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
                }));

            _ = builder.ConfigureTestServices(services => {
                WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService(services);

                // Remove existing registrations and replace with mocks.
                services.RemoveAll<IActorProxyFactory>();
                services.RemoveAll<IProjectionChangedBroadcaster>();

                // Configure mock to return fake ETag actor for any actor ID
                _ = MockProxyFactory
                    .CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), Arg.Is(ETagActor.ETagActorTypeName))
                    .Returns(FakeETagActor);

                _ = services.AddSingleton<IOptions<ProjectionChangeNotifierOptions>>(
                    Options.Create(
                        new ProjectionChangeNotifierOptions {
                            Transport = ProjectionChangeTransport.Direct,
                        }));
                _ = services.AddSingleton(MockProxyFactory);
                _ = services.AddSingleton(Broadcaster);
            });
        }
    }
}
