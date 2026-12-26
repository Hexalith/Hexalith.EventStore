using System.Net;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Microsoft.Extensions.Logging.Abstractions;

using Dapr.Actors.Runtime;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Projections;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Configuration;

public class EventStoreServerServiceCollectionExtensionsTests {
    private static readonly string _strongDigestKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x2A, 32).ToArray());

    [Theory]
    [InlineData("http://dapr-tunnel.test:43210", "3501", "http://dapr-tunnel.test:43210")]
    [InlineData("http://dapr-tunnel.test:43210", null, "http://dapr-tunnel.test:43210")]
    [InlineData(null, "3501", "http://127.0.0.1:3501")]
    public void ActorRuntimeUsesExplicitDaprEndpointBeforeLoopbackPort(string? endpoint, string? port, string expected)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["DAPR_HTTP_ENDPOINT"] = endpoint, ["DAPR_HTTP_PORT"] = port }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddEventStoreServer(configuration);
        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IOptions<ActorRuntimeOptions>>().Value.HttpEndpoint.ShouldBe(expected);
    }

    [Theory]
    [InlineData("*", "canonical_execution_unavailable")]
    [InlineData("Counter", "canonical_execution_unavailable")]
    [InlineData("counter", "")]
    [InlineData("counter", "Do not disclose this detail.")]
    public void OwnerCommandRefusalsRejectInvalidDomainNamesAndPublicCodes(string domain, string code)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [$"EventStore:OwnerCommandRefusals:Domains:{domain}"] = code }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(configuration);
        services.AddEventStoreServer(configuration);
        using ServiceProvider provider = services.BuildServiceProvider();

        _ = Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<OwnerCommandRefusalOptions>>().Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultSubmitAliasUsesOwningFactoryInBothAssemblyScanOrders(bool scanBeforeServer)
    {
        using ServiceProvider provider = BuildSubmitAliasProvider(scanBeforeServer);
        provider.GetRequiredService<IRequestHandler<SubmitCommand, SubmitCommandResult>>().ShouldBeOfType<SubmitCommandHandler>();
        ServiceDescriptor descriptor = provider.GetRequiredService<IReadOnlyList<ServiceDescriptor>>()
            .Single(item => item.ServiceType == typeof(IRequestHandler<SubmitCommand, SubmitCommandResult>));
        descriptor.ImplementationFactory.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SubmitCompositionPreservesCustomConcreteAndInterfaceRegistrations(bool scanBeforeServer, bool customConcrete)
    {
        var concrete = new SubmitCommandHandler(Substitute.For<ICommandStatusStore>(), Substitute.For<ICommandArchiveStore>(),
            Substitute.For<ICommandRouter>(), NullLogger<SubmitCommandHandler>.Instance);
        var alias = Substitute.For<IRequestHandler<SubmitCommand, SubmitCommandResult>>();
        using ServiceProvider provider = BuildSubmitAliasProvider(scanBeforeServer, customConcrete ? concrete : null, customConcrete ? null : alias);
        if (customConcrete)
        {
            provider.GetRequiredService<SubmitCommandHandler>().ShouldBeSameAs(concrete);
            provider.GetRequiredService<IRequestHandler<SubmitCommand, SubmitCommandResult>>().ShouldBeSameAs(concrete);
        }
        else provider.GetRequiredService<IRequestHandler<SubmitCommand, SubmitCommandResult>>().ShouldBeSameAs(alias);
    }

    private static ServiceProvider BuildSubmitAliasProvider(bool scanBeforeServer, SubmitCommandHandler? concrete = null,
        IRequestHandler<SubmitCommand, SubmitCommandResult>? alias = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        IConfiguration configuration = new ConfigurationBuilder().Build();
        services.AddSingleton(configuration);
        if (concrete is not null) services.AddSingleton(concrete);
        if (alias is not null) services.AddSingleton(alias);
        if (scanBeforeServer) services.AddEventStoreRequestPipeline(pipeline => pipeline.AddRequestHandler<SubmitCommand, SubmitCommandResult, SubmitCommandHandler>());
        services.AddEventStoreServer(configuration);
        if (!scanBeforeServer) services.AddEventStoreRequestPipeline(pipeline => pipeline.AddRequestHandler<SubmitCommand, SubmitCommandResult, SubmitCommandHandler>());
        services.AddSingleton(Substitute.For<ICommandStatusStore>());
        services.AddSingleton(Substitute.For<ICommandArchiveStore>());
        services.AddSingleton(Substitute.For<ICommandRouter>());
        services.AddSingleton(Substitute.For<IProjectionUpdateOrchestrator>());
        services.AddSingleton(Substitute.For<IRouteCatalogAuthority>());
        services.AddSingleton(Substitute.For<IProjectionActivationOutbox>());
        services.AddSingleton(Substitute.For<IIdempotencyAdmissionCoordinator>());
        services.AddSingleton(Substitute.For<ICommandActivityTracker>());
        services.AddSingleton(Substitute.For<IStreamActivityTracker>());
        services.AddSingleton(Substitute.For<ICommandCorrelationIndex>());
        ServiceDescriptor[] descriptors = [.. services];
        services.AddSingleton<IReadOnlyList<ServiceDescriptor>>(descriptors);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void ProjectionEffectWorkersFollowRecoveryControl(string? setting, bool expected) {
        Dictionary<string, string?> settings = [];
        if (setting is not null) {
            settings["EventStore:Projections:WorkersEnabled"] = setting;
        }

        using ServiceProvider provider = BuildProvider(registerDaprClient: true, settings);
        IHostedService[] hosted = [.. provider.GetServices<IHostedService>()];

        hosted.ShouldContain(service => service is ProjectionDiscoveryHostedService);
        hosted.Any(service => service is ProjectionDeliveryRetryWorker).ShouldBe(expected);
        hosted.Any(service => service is ProjectionActivationWorker).ShouldBe(expected);
        ProjectionActivationWorkerCapability? capability = provider.GetService<ProjectionActivationWorkerCapability>();
        if (expected) {
            capability.ShouldNotBeNull().Worker.ShouldBeSameAs(hosted.Single(service => service is ProjectionActivationWorker));
            capability.Enabled.ShouldBeFalse();
            capability.CanDefer(provider.GetRequiredService<IProjectionActivationOutbox>(), "counter").ShouldBeFalse();
        }
        else {
            capability.ShouldBeNull();
        }
        hosted.Any(service => service is ActiveRebuildIndexCleanupService).ShouldBe(expected);
        hosted.Any(service => service is ProjectionPollerService).ShouldBe(expected);
    }

    [Fact]
    public void AddEventStoreServerWithoutDaprClientDoesNotActivateCleanupService() {
        using ServiceProvider provider = BuildProvider(registerDaprClient: false);

        IHostedService[] hostedServices = [.. provider.GetServices<IHostedService>()];

        hostedServices.ShouldNotContain(service => service is ActiveRebuildIndexCleanupService);
        hostedServices.ShouldNotContain(service => service is ProjectionActivationWorker);
        provider.GetService<ProjectionActivationWorkerCapability>().ShouldBeNull();
    }

    [Fact]
    public void AddEventStoreServerWithDaprClientActivatesCleanupService() {
        using ServiceProvider provider = BuildProvider(registerDaprClient: true);

        IHostedService[] hostedServices = [.. provider.GetServices<IHostedService>()];

        hostedServices.ShouldContain(service => service is ActiveRebuildIndexCleanupService);
    }

    [Fact]
    public void AddEventStoreServerRegistersDaprGlobalPositionAllocator() {
        using ServiceProvider provider = BuildProvider(registerDaprClient: false);

        IGlobalPositionAllocator allocator = provider.GetRequiredService<IGlobalPositionAllocator>();

        _ = allocator.ShouldBeOfType<DaprGlobalPositionAllocator>();
    }

    [Fact]
    public void AddEventStoreServerRegistersGlobalPositionActor() {
        using ServiceProvider provider = BuildProvider(registerDaprClient: false);

        ActorRuntime actorRuntime = provider.GetRequiredService<ActorRuntime>();

        actorRuntime.RegisteredActors.ShouldContain(registration =>
            registration.Type.ImplementationType == typeof(GlobalPositionActor)
            && registration.Type.ActorTypeName == GlobalPositionActor.ActorTypeName);
    }

    [Fact]
    public void AddEventStoreServerRegistersIdempotencyAdmissionActorsWithStableNames() {
        using ServiceProvider provider = BuildProvider(registerDaprClient: false);

        ActorRuntime actorRuntime = provider.GetRequiredService<ActorRuntime>();

        (Type ImplementationType, string ActorTypeName)[] expectedActors = [
            (typeof(IdempotencyAdmissionActor), IdempotencyAdmissionActor.ActorTypeName),
            (typeof(IdempotencyAdmissionDirectoryActor), IdempotencyAdmissionDirectoryActor.ActorTypeName),
            (typeof(IdempotencyTenantLifecycleActor), IdempotencyTenantLifecycleActor.ActorTypeName),
            (typeof(IdempotencyLegacyInventoryActor), IdempotencyLegacyInventoryActor.ActorTypeName),
            (typeof(CoordinatedCommandActor), CoordinatedCommandActor.ActorTypeName),
        ];
        foreach ((Type implementationType, string actorTypeName) in expectedActors) {
            actorRuntime.RegisteredActors.ShouldContain(registration =>
                registration.Type.ImplementationType == implementationType
                && registration.Type.ActorTypeName == actorTypeName);
        }
    }

    [Fact]
    public void AddEventStoreServerSelectsConfigurationDigestKeyProvider() {
        using ServiceProvider provider = BuildProvider(
            registerDaprClient: false,
            CreateConfigurationDigestKeySettings());

        provider.GetRequiredService<IIdempotencyDigestKeyProvider>()
            .ShouldBeOfType<ConfigurationIdempotencyDigestKeyProvider>();
        _ = provider.GetRequiredService<IdempotencyKeyProtector>();
    }

    [Fact]
    public void AddEventStoreServerSelectsDaprSecretDigestKeyProvider() {
        using ServiceProvider provider = BuildProvider(
            registerDaprClient: true,
            CreateDaprSecretDigestKeySettings());

        provider.GetRequiredService<IIdempotencyDigestKeyProvider>()
            .ShouldBeOfType<DaprSecretIdempotencyDigestKeyProvider>();
        _ = provider.GetRequiredService<IdempotencyKeyProtector>();
    }

    [Fact]
    public void AddEventStoreServerRetainsBuiltInIdempotencyAdmissionValidator() {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> {
                ["EventStore:IdempotencyAdmission:Enabled"] = "true",
                ["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "v1",
                ["EventStore:IdempotencyAdmission:DigestKeySource"] = "Configuration",
            })
            .Build();
        var services = new ServiceCollection();
        _ = services.AddLogging();
        RegisterDevelopmentEnvironment(services);
        IValidateOptions<IdempotencyAdmissionOptions> consumerValidator =
            Substitute.For<IValidateOptions<IdempotencyAdmissionOptions>>();
        _ = consumerValidator.Validate(Arg.Any<string?>(), Arg.Any<IdempotencyAdmissionOptions>())
            .Returns(ValidateOptionsResult.Success);
        _ = services.AddSingleton(consumerValidator);
        _ = services.AddEventStoreServer(configuration);
        using ServiceProvider provider = services.BuildServiceProvider();

        OptionsValidationException exception = Should.Throw<OptionsValidationException>(
            () => _ = provider.GetRequiredService<IOptions<IdempotencyAdmissionOptions>>().Value);

        provider.GetServices<IValidateOptions<IdempotencyAdmissionOptions>>().Count().ShouldBe(2);
        exception.OptionsType.ShouldBe(typeof(IdempotencyAdmissionOptions));
        exception.Failures.ShouldContain(failure => failure.Contains("strong key", StringComparison.Ordinal));
    }

    [Fact]
    public void AddEventStoreServerRegistersDeliveryStateMachineAndReadyHealthGate() {
        using ServiceProvider provider = BuildProvider(registerDaprClient: true);

        provider.GetRequiredService<IProjectionDeliveryStateStore>()
            .ShouldBeOfType<DaprProjectionDeliveryStateStore>();
        provider.GetRequiredService<IProjectionDeliveryIdempotencyCoordinator>()
            .ShouldBeOfType<ProjectionDeliveryIdempotencyCoordinator>();
        provider.GetRequiredService<IProjectionDeliveryReconciler>()
            .ShouldBeOfType<ProjectionDeliveryReconciler>();
        provider.GetRequiredService<IProjectionDeliveryCutover>()
            .ShouldBeOfType<ProjectionDeliveryCutover>();
        provider.GetRequiredService<IOptions<ProjectionDeliveryIdempotencyOptions>>().Value
            .CompletedReceiptLimit.ShouldBe(256);
        HealthCheckRegistration registration = provider
            .GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations
            .Single(value => value.Name == "projection-delivery-writer-protocol");
        registration.Tags.ShouldContain("ready");
        HealthCheckRegistration unresolvedRegistration = provider
            .GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations
            .Single(value => value.Name == "projection-delivery-unresolved-conflict");
        unresolvedRegistration.Tags.ShouldContain("ready");
        provider.GetRequiredService<IProjectionDeliveryRetryScheduler>()
            .ShouldBeSameAs(provider.GetRequiredService<DaprProjectionDeliveryRetryScheduler>());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(DomainServiceOptions.MaximumInvocationTimeoutSeconds + 1)]
    public void AddEventStoreServerRejectsInvocationTimeoutOutsideSupportedRange(int timeoutSeconds) {
        using ServiceProvider provider = BuildProvider(
            registerDaprClient: false,
            new Dictionary<string, string?> {
                ["EventStore:DomainServices:InvocationTimeoutSeconds"] = timeoutSeconds.ToString(
                    System.Globalization.CultureInfo.InvariantCulture),
            });

        OptionsValidationException exception = Should.Throw<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<DomainServiceOptions>>().Value);
        exception.OptionsType.ShouldBe(typeof(DomainServiceOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains(nameof(DomainServiceOptions.InvocationTimeoutSeconds), StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsInvalidInvocationTimeoutAtHostStartupAsync() {
        using IHost host = Host.CreateDefaultBuilder()
            .ConfigureAppConfiguration(static configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> {
                    ["EventStore:DomainServices:InvocationTimeoutSeconds"] = "0",
                }))
            .ConfigureServices(static (context, services) =>
                _ = services.AddEventStoreServer(context.Configuration))
            .Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);
        exception.OptionsType.ShouldBe(typeof(DomainServiceOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains(nameof(DomainServiceOptions.InvocationTimeoutSeconds), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(DomainServiceOptions.MaximumInvocationTimeoutSeconds)]
    public void AddEventStoreServerAcceptsInvocationTimeoutBoundaries(int timeoutSeconds) {
        using ServiceProvider provider = BuildProvider(
            registerDaprClient: false,
            new Dictionary<string, string?> {
                ["EventStore:DomainServices:InvocationTimeoutSeconds"]
                    = timeoutSeconds.ToString(
                        System.Globalization.CultureInfo.InvariantCulture),
            });

        provider.GetRequiredService<IOptions<DomainServiceOptions>>()
            .Value.InvocationTimeoutSeconds.ShouldBe(timeoutSeconds);
        using HttpClient client = provider.GetRequiredService<IHttpClientFactory>()
            .CreateClient(DaprDomainServiceInvoker.HttpClientName);
        client.Timeout.ShouldBe(Timeout.InfiniteTimeSpan);
    }

    [Fact]
    public async Task AddEventStoreServerAcceptsOneSecondInvocationTimeoutAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["EventStore:DomainServices:InvocationTimeoutSeconds"] = "1",
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        await host.StartAsync().ConfigureAwait(true);

        host.Services.GetRequiredService<IOptions<DomainServiceOptions>>()
            .Value.InvocationTimeoutSeconds.ShouldBe(1);
        await host.StopAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(nameof(DomainServiceOptions.MaxEventsPerResult))]
    [InlineData(nameof(DomainServiceOptions.MaxEventSizeBytes))]
    public async Task AddEventStoreServerRejectsNegativeDomainServiceResultLimitAtHostStartAsync(string limitKey) {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            [$"EventStore:DomainServices:{limitKey}"] = "-1",
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);
        exception.OptionsType.ShouldBe(typeof(DomainServiceOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains(limitKey, StringComparison.Ordinal)
            && failure.Contains("nonnegative", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerAcceptsZeroDomainServiceResultLimitsAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["EventStore:DomainServices:MaxEventsPerResult"] = "0",
            ["EventStore:DomainServices:MaxEventSizeBytes"] = "0",
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        await host.StartAsync().ConfigureAwait(true);

        DomainServiceOptions options = host.Services.GetRequiredService<IOptions<DomainServiceOptions>>().Value;
        options.MaxEventsPerResult.ShouldBe(0);
        options.MaxEventSizeBytes.ShouldBe(0);
        await host.StopAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task AddEventStoreServerRejectsInvalidInvocationTimeoutAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["EventStore:DomainServices:InvocationTimeoutSeconds"] = "0",
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);
        exception.OptionsType.ShouldBe(typeof(DomainServiceOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains(nameof(DomainServiceOptions.InvocationTimeoutSeconds), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("134217729")]
    public async Task AddEventStoreServerRejectsInvalidMaxReplayResponseBytesAtHostStartAsync(string invalidLimit) {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["EventStore:DomainServices:MaxReplayResponseBytes"] = invalidLimit,
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);
        exception.OptionsType.ShouldBe(typeof(DomainServiceOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains(nameof(DomainServiceOptions.MaxReplayResponseBytes), StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsInvalidIdempotencyAdmissionAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Environment.EnvironmentName = Environments.Development;
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["EventStore:IdempotencyAdmission:Enabled"] = "true",
            ["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "v1",
            ["EventStore:IdempotencyAdmission:DigestKeySource"] = "Configuration",
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(IdempotencyAdmissionOptions));
        exception.Failures.ShouldContain(failure => failure.Contains("strong key", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsDuplicateTrustedAdaptersAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        IIdempotencyIntentAdapter first = CreateTrustedAdapter("CreateFolderCommand", "folders-v1");
        IIdempotencyIntentAdapter second = CreateTrustedAdapter("CreateFolderCommand", "folders-v2");
        _ = builder.Services.AddSingleton(first);
        _ = builder.Services.AddSingleton(second);
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => host.StartAsync()).ConfigureAwait(true);

        exception.Message.ShouldBe(
            "Multiple trusted idempotency adapters are registered for one command type.");
    }

    [Theory]
    [InlineData("not-base64")]
    [InlineData("c2hvcnQ=")]
    public async Task AddEventStoreServerRejectsWeakConfiguredDigestKeyAtHostStartAsync(string encodedKey) {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Environment.EnvironmentName = Environments.Development;
        Dictionary<string, string?> settings = CreateConfigurationDigestKeySettings();
        settings["EventStore:IdempotencyAdmission:DigestKeys:v1"] = encodedKey;
        _ = builder.Configuration.AddInMemoryCollection(settings);
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(IdempotencyAdmissionOptions));
        exception.Failures.ShouldContain(failure => failure.Contains("strong key", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsConfiguredDigestKeyInProductionAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Environment.EnvironmentName = Environments.Production;
        _ = builder.Configuration.AddInMemoryCollection(CreateConfigurationDigestKeySettings());
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(IdempotencyAdmissionOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains("permitted only in Development or test environments", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddEventStoreServerRejectsUndefinedDigestKeySourceAtHostStartAsync() {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["EventStore:IdempotencyAdmission:Enabled"] = "true",
            ["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "v1",
            ["EventStore:IdempotencyAdmission:DigestKeySource"] = "999",
            ["EventStore:IdempotencyAdmission:DigestKeys:v1"] = _strongDigestKey,
        });
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        using IHost host = builder.Build();

        OptionsValidationException exception = await Should.ThrowAsync<OptionsValidationException>(
            () => host.StartAsync()).ConfigureAwait(true);

        exception.OptionsType.ShouldBe(typeof(IdempotencyAdmissionOptions));
        exception.Failures.ShouldContain(failure =>
            failure.Contains("digest-key source is invalid", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DomainServiceInvocationClientDoesNotInheritDefaultResilienceRetriesAsync() {
        var handler = new CountingFailureHandler();
        var services = new ServiceCollection();
        _ = services.ConfigureHttpClientDefaults(clientBuilder =>
            _ = clientBuilder.AddStandardResilienceHandler(options => {
                options.Retry.Delay = TimeSpan.Zero;
                options.Retry.MaxRetryAttempts = 3;
            }));
        _ = services.AddHttpClient(DaprDomainServiceInvoker.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        _ = services.AddLogging();
        _ = services.AddEventStoreServer(new ConfigurationBuilder().Build());
        using ServiceProvider provider = services.BuildServiceProvider();
        using HttpClient client = provider.GetRequiredService<IHttpClientFactory>()
            .CreateClient(DaprDomainServiceInvoker.HttpClientName);

        using HttpResponseMessage response = await client
            .PostAsync("https://domain-service.test/process", content: null)
            .ConfigureAwait(true);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        handler.AttemptCount.ShouldBe(1);
    }

    private static ServiceProvider BuildProvider(
        bool registerDaprClient,
        IEnumerable<KeyValuePair<string, string?>>? configurationValues = null) {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configurationValues ?? [])
            .Build();
        var services = new ServiceCollection();
        _ = services.AddLogging();
        RegisterDevelopmentEnvironment(services);
        if (registerDaprClient) {
            _ = services.AddSingleton(Substitute.For<DaprClient>());
        }

        _ = services.AddEventStoreServer(configuration);
        return services.BuildServiceProvider();
    }

    private static void RegisterDevelopmentEnvironment(IServiceCollection services) {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        _ = environment.EnvironmentName.Returns(Environments.Development);
        _ = services.AddSingleton(environment);
    }

    private static Dictionary<string, string?> CreateConfigurationDigestKeySettings() => new() {
        ["EventStore:IdempotencyAdmission:Enabled"] = "true",
        ["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "v1",
        ["EventStore:IdempotencyAdmission:DigestKeySource"] = "Configuration",
        ["EventStore:IdempotencyAdmission:DigestKeys:v1"] = _strongDigestKey,
    };

    private static Dictionary<string, string?> CreateDaprSecretDigestKeySettings() => new() {
        ["EventStore:IdempotencyAdmission:Enabled"] = "true",
        ["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "v1",
        ["EventStore:IdempotencyAdmission:DigestKeySource"] = "DaprSecret",
        ["EventStore:IdempotencyAdmission:DigestKeySecretStoreName"] = "openbao",
        ["EventStore:IdempotencyAdmission:DigestKeySecretName"] = "eventstore/idempotency-digest-keys",
        ["EventStore:IdempotencyAdmission:DigestKeySecretGeneration"] = "generation-1",
    };

    private static IIdempotencyIntentAdapter CreateTrustedAdapter(string commandType, string adapterId) {
        IIdempotencyIntentAdapter adapter = Substitute.For<IIdempotencyIntentAdapter>();
        adapter.CommandType.Returns(commandType);
        adapter.AdapterId.Returns(adapterId);
        adapter.OperationId.Returns("create-folder");
        adapter.DescriptorVersion.Returns(1);
        adapter.RetentionTier.Returns(IdempotencyReplayRetentionTier.Mutation);
        return adapter;
    }

    private sealed class CountingFailureHandler : HttpMessageHandler {
        public int AttemptCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) {
            AttemptCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        }
    }
}
