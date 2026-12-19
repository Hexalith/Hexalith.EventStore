
using Dapr.Client;

using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.HealthChecks;

public class HealthCheckRegistrationTests {
    private static IServiceProvider CreateServiceProvider() {
        var services = new ServiceCollection();
        _ = services.AddSingleton(Substitute.For<DaprClient>());
        return services.BuildServiceProvider();
    }

    private static HealthCheckServiceOptions GetHealthCheckOptions(Action<IHealthChecksBuilder>? configure = null) {
        var services = new ServiceCollection();
        _ = services.AddSingleton(Substitute.For<DaprClient>());
        IHealthChecksBuilder builder = services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);
        configure?.Invoke(builder);
        _ = builder.AddEventStoreDaprHealthChecks();
        ServiceProvider sp = services.BuildServiceProvider();
        return sp.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
    }

    [Fact]
    public void AddEventStoreAppChannelTokenHealthCheck_RegistersReadyUnhealthyCheck() {
        var services = new ServiceCollection();
        _ = services.AddHealthChecks().AddEventStoreAppChannelTokenHealthCheck();
        using ServiceProvider sp = services.BuildServiceProvider();

        HealthCheckRegistration registration = sp.GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations.Single(r => r.Name == HealthCheckBuilderExtensions.AppChannelTokenHealthCheckName);

        registration.Name.ShouldBe("dapr-app-channel-token");
        registration.Tags.ShouldContain("ready");
        registration.FailureStatus.ShouldBe(HealthStatus.Unhealthy);
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_RegistersAllDaprChecks() {
        HealthCheckServiceOptions options = GetHealthCheckOptions();

        // 6 DAPR checks (sidecar, actor-placement, statestore, pubsub, configstore, secretstore) + 1 "self" = 7 total.
        // dapr-actor-placement was added in commit 2c37ae2c (actor placement readiness probe).
        // dapr-secretstore was added in Story 7.6 (OpenBao-backed DAPR secret store readiness).
        options.Registrations.Count.ShouldBe(7);
        options.Registrations.ShouldContain(r => r.Name == "dapr-sidecar");
        options.Registrations.ShouldContain(r => r.Name == "dapr-actor-placement");
        options.Registrations.ShouldContain(r => r.Name == "dapr-statestore");
        options.Registrations.ShouldContain(r => r.Name == "dapr-pubsub");
        options.Registrations.ShouldContain(r => r.Name == "dapr-configstore");
        options.Registrations.ShouldContain(r => r.Name == "dapr-secretstore");
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_SidecarStateStoreAndSecretStoreAreUnhealthy() {
        HealthCheckServiceOptions options = GetHealthCheckOptions();

        options.Registrations.First(r => r.Name == "dapr-sidecar").FailureStatus.ShouldBe(HealthStatus.Unhealthy);
        options.Registrations.First(r => r.Name == "dapr-statestore").FailureStatus.ShouldBe(HealthStatus.Unhealthy);
        options.Registrations.First(r => r.Name == "dapr-secretstore").FailureStatus.ShouldBe(HealthStatus.Unhealthy);
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_PubSubAndConfigStoreAreDegraded() {
        HealthCheckServiceOptions options = GetHealthCheckOptions();

        options.Registrations.First(r => r.Name == "dapr-pubsub").FailureStatus.ShouldBe(HealthStatus.Degraded);
        options.Registrations.First(r => r.Name == "dapr-configstore").FailureStatus.ShouldBe(HealthStatus.Degraded);
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_AllChecksHaveReadyTag() {
        HealthCheckServiceOptions options = GetHealthCheckOptions();

        IEnumerable<HealthCheckRegistration> daprChecks = options.Registrations.Where(r => r.Name.StartsWith("dapr-"));
        daprChecks.Count().ShouldBe(6);
        foreach (HealthCheckRegistration? check in daprChecks) {
            check.Tags.ShouldContain("ready");
        }
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_AllChecksHaveThreeSecondTimeout() {
        HealthCheckServiceOptions options = GetHealthCheckOptions();

        IEnumerable<HealthCheckRegistration> daprChecks = options.Registrations.Where(r => r.Name.StartsWith("dapr-"));
        foreach (HealthCheckRegistration? check in daprChecks) {
            check.Timeout.ShouldBe(TimeSpan.FromSeconds(3));
        }
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_CustomComponentNames_UsesProvidedNames() {
        var services = new ServiceCollection();
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = services.AddSingleton(daprClient);
        IHealthChecksBuilder builder = services.AddHealthChecks();
        _ = builder.AddEventStoreDaprHealthChecks(
            stateStoreName: "my-state",
            pubSubName: "my-pubsub",
            configStoreName: "my-config");

        ServiceProvider sp = services.BuildServiceProvider();
        HealthCheckServiceOptions options = sp.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;

        // Verify registrations exist (names are customized internally, registration names stay the same)
        options.Registrations.ShouldContain(r => r.Name == "dapr-statestore");
        options.Registrations.ShouldContain(r => r.Name == "dapr-pubsub");
        options.Registrations.ShouldContain(r => r.Name == "dapr-configstore");
    }

    [Fact]
    public void AddEventStoreDaprHealthChecks_ExistingSelfCheckUnchanged() {
        HealthCheckServiceOptions options = GetHealthCheckOptions();

        HealthCheckRegistration? selfCheck = options.Registrations.FirstOrDefault(r => r.Name == "self");
        _ = selfCheck.ShouldNotBeNull();
        selfCheck.Tags.ShouldContain("live");
    }

    [Fact]
    public async Task AddEventStoreDaprHealthChecks_HonorsConfiguredCommandStatusOperationalStateStore() {
        var services = new ServiceCollection();
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = services.AddSingleton(daprClient);
        _ = services.AddSingleton(Options.Create(new CommandStatusOptions { StateStoreName = "operational-statestore" }));
        _ = services.AddHealthChecks().AddEventStoreDaprHealthChecks();

        await using ServiceProvider sp = services.BuildServiceProvider();
        HealthCheckServiceOptions options = sp.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;
        HealthCheckRegistration registration = options.Registrations.Single(r => r.Name == "dapr-statestore");
        IHealthCheck healthCheck = registration.Factory(sp);

        HealthCheckResult result = await healthCheck.CheckHealthAsync(new HealthCheckContext { Registration = registration });

        result.Status.ShouldBe(HealthStatus.Healthy);
        _ = await daprClient.Received(1).GetStateAsync<string>(
            "operational-statestore",
            "__health_check__",
            cancellationToken: Arg.Any<CancellationToken>());
        _ = await daprClient.DidNotReceive().GetStateAsync<string>(
            "statestore",
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }
}
