using System.Globalization;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.EventStore.Aspire;

using Microsoft.Extensions.DependencyInjection;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Eventing;
using global::Aspire.Hosting.Lifecycle;
using global::Aspire.Hosting.Testing;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>
/// Story 5.6 (R6 / R9): inspects sidecar annotations, environment bindings, and effective
/// <c>dapr run</c> CLI arguments emitted via <see cref="BeforeStartEvent"/> and
/// <see cref="CommandLineArgsCallbackAnnotation"/> across every EventStore AppHost resource
/// in run mode, test-subscriber mode, and publish mode.
/// </summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class AppHostSidecarArgumentParityTests
{
    private const string PlacementAddress = "localhost:6050";
    private const string SchedulerAddress = "localhost:6060";

    private static readonly string[] ClearedKeys =
    [
        "SKIP_PREREQUISITE_CHECK",
        "EnableKeycloak",
        "EnableOpenBao",
        "OpenBaoHttpPort",
        "EnablePubSubTestSubscriber",
        "Dapr__PlacementHostAddress",
        "Dapr__SchedulerHostAddress",
        "EventStore__StateStoreComponentPath",
        "EventStore__OperationalStateStoreComponentPath",
        "EventStore__PubSubComponentPath",
        "EventStore__SecretStoreComponentPath",
        "EventStore__ResiliencyConfigPath",
        "Authentication__JwtBearer__Authority",
        "Authentication__JwtBearer__Issuer",
        "Authentication__JwtBearer__ValidAudiences__0",
        "Authentication__JwtBearer__AllowedAlgorithms__0",
        "Authentication__JwtBearer__SampleUi__GrantType",
        "Authentication__JwtBearer__SampleUi__Scope",
        "Authentication__JwtBearer__AdminUi__GrantType",
        "Authentication__JwtBearer__AdminUi__Scope",
        "Parameters__external-sample-auth-client-id",
        "Parameters__external-sample-auth-client-secret",
        "Parameters__external-admin-auth-client-id",
        "Parameters__external-admin-auth-client-secret",
        "Parameters__external-eventstore-workload-client-id",
        "Parameters__external-eventstore-workload-client-secret",
    ];

    [Fact]
    public async Task RunMode_DefaultTopology_EmitsExactSidecarCliArgumentsAndIsolatedDirectories()
    {
        Dictionary<string, string?> saved = CaptureAndClearEnvironment();
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("Dapr__PlacementHostAddress", PlacementAddress);
            Environment.SetEnvironmentVariable("Dapr__SchedulerHostAddress", SchedulerAddress);

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>()
                .ConfigureAwait(true);

            // Verify component resources have explicit isolated LocalPaths (zero generated fallbacks).
            DaprComponentResource[] components = builder.Resources.OfType<DaprComponentResource>().ToArray();
            components.Select(static c => c.Name).Order(StringComparer.Ordinal).ShouldBe(
                ["openbao", "operational-statestore", "pubsub", "statestore", "tenants-statestore"]);
            foreach (DaprComponentResource component in components)
            {
                string localPath = component.Options.ShouldNotBeNull().LocalPath.ShouldNotBeNull(
                    $"Component '{component.Name}' must have an explicit isolated LocalPath (no generated fallback).");
                File.Exists(localPath).ShouldBeTrue();
                Directory.GetFiles(Path.GetDirectoryName(localPath)!).ShouldBe([localPath]);
            }

            // Verify environment bindings for separated non-actor stores.
            IReadOnlyDictionary<string, object> eventStoreEnv = await EvaluateEnvironmentAsync(builder, "eventstore").ConfigureAwait(true);
            eventStoreEnv["EventStore__Actors__StateStoreName"].ShouldBe("statestore");
            eventStoreEnv["EventStore__CommandStatus__StateStoreName"].ShouldBe("operational-statestore");
            eventStoreEnv["EventStore__Projections__CheckpointStateStoreName"].ShouldBe("operational-statestore");
            eventStoreEnv["EventStore__Projections__ReadModelStateStoreName"].ShouldBe("operational-statestore");
            eventStoreEnv["EventStore__Publisher__PubSubName"].ShouldBe("pubsub");

            IReadOnlyDictionary<string, object> adminEnv = await EvaluateEnvironmentAsync(builder, "eventstore-admin").ConfigureAwait(true);
            adminEnv["AdminServer__Profile"].ShouldBe("Compatibility");
            adminEnv["AdminServer__StateStoreName"].ShouldBe("operational-statestore");

            IReadOnlyDictionary<string, object> tenantsEnv = await EvaluateEnvironmentAsync(builder, "tenants").ConfigureAwait(true);
            tenantsEnv["EventStore__Projections__ReadModelStateStoreName"].ShouldBe("tenants-statestore");
            tenantsEnv["EventStore__DataProtection__StateStoreName"].ShouldBe("tenants-statestore");

            // Render effective `dapr run` CLI arguments for every sidecar resource without triggering Program.RunAsync.
            Dictionary<string, string[]> sidecarArgs = await RenderDaprRunArgsAsync(builder).ConfigureAwait(true);

            AssertProbeMatrix(builder, sidecarArgs, subscriber: false);

            // 1. eventstore: statestore + operational-statestore + pubsub + openbao + resiliency, port 3501, /alive, ACL.
            string[] eventStoreCli = sidecarArgs["eventstore"];
            AssertSingleFlag(eventStoreCli, "--app-id", "eventstore");
            AssertSingleFlag(eventStoreCli, "--dapr-http-port", "3501");
            AssertSingleFlag(eventStoreCli, "--placement-host-address", PlacementAddress);
            AssertSingleFlag(eventStoreCli, "--scheduler-host-address", SchedulerAddress);
            AssertFlagPresent(eventStoreCli, "--enable-app-health-check");
            AssertSingleFlag(eventStoreCli, "--app-health-check-path", "/alive");
            Path.GetFileName(GetSingleFlagValue(eventStoreCli, "--config")).ShouldBe("accesscontrol.yaml");
            AssertMountedYamlFileNames(
                eventStoreCli,
                ["operational-statestore.yaml", "pubsub.yaml", "resiliency.yaml", "secretstore-openbao.yaml", "statestore.yaml"]);

            // 2. eventstore-admin: operational-statestore + resiliency ONLY (no statestore, no pubsub), /alive, ACL.
            string[] adminCli = sidecarArgs["eventstore-admin"];
            AssertSingleFlag(adminCli, "--app-id", "eventstore-admin");
            AssertSingleFlag(adminCli, "--placement-host-address", PlacementAddress);
            AssertSingleFlag(adminCli, "--scheduler-host-address", SchedulerAddress);
            AssertFlagPresent(adminCli, "--enable-app-health-check");
            AssertSingleFlag(adminCli, "--app-health-check-path", "/alive");
            Path.GetFileName(GetSingleFlagValue(adminCli, "--config")).ShouldBe("accesscontrol.eventstore-admin.yaml");
            AssertMountedYamlFileNames(adminCli, ["operational-statestore.yaml", "resiliency.yaml"]);

            // 3. tenants: tenants-statestore + resiliency ONLY (no statestore, no pubsub), /alive, ACL.
            string[] tenantsCli = sidecarArgs["tenants"];
            AssertSingleFlag(tenantsCli, "--app-id", "tenants");
            AssertSingleFlag(tenantsCli, "--placement-host-address", PlacementAddress);
            AssertSingleFlag(tenantsCli, "--scheduler-host-address", SchedulerAddress);
            AssertFlagPresent(tenantsCli, "--enable-app-health-check");
            AssertSingleFlag(tenantsCli, "--app-health-check-path", "/alive");
            Path.GetFileName(GetSingleFlagValue(tenantsCli, "--config")).ShouldBe("accesscontrol.tenants.yaml");
            AssertMountedYamlFileNames(tenantsCli, ["resiliency.yaml", "statestore-tenants.yaml"]);

            // 4. Service-invocation-only sidecars: isolated empty --resources-path with ZERO YAML files!
            foreach (string appId in new[] { "eventstore-admin-ui", "sample", "sample-blazor-ui", "sample-api", "tenants-api" })
            {
                string[] cli = sidecarArgs[appId];
                AssertSingleFlag(cli, "--app-id", appId);
                AssertSingleFlag(cli, "--placement-host-address", PlacementAddress);
                AssertSingleFlag(cli, "--scheduler-host-address", SchedulerAddress);
                string[] resourceDirs = GetFlagValues(cli, "--resources-path");
                resourceDirs.ShouldNotBeEmpty($"Sidecar '{appId}' must pass an isolated empty --resources-path to prevent ~/.dapr/components discovery.");
                foreach (string dir in resourceDirs)
                {
                    Directory.Exists(dir).ShouldBeTrue($"Empty resources dir '{dir}' for '{appId}' must exist.");
                    Directory.GetFileSystemEntries(dir).ShouldBeEmpty(
                        $"Service-invocation-only sidecar '{appId}' must mount zero YAML files, found entries in '{dir}'.");
                }
            }

            // sample also has /alive app-health and its own ACL config.
            AssertFlagPresent(sidecarArgs["sample"], "--enable-app-health-check");
            AssertSingleFlag(sidecarArgs["sample"], "--app-health-check-path", "/alive");
            Path.GetFileName(GetSingleFlagValue(sidecarArgs["sample"], "--config")).ShouldBe("accesscontrol.sample.yaml");
        }
        finally
        {
            RestoreEnvironment(saved);
        }
    }

    [Fact]
    public async Task RunMode_WithTestSubscriberEnabled_MountsOnlyIsolatedProofStatePubSubAndResiliency()
    {
        Dictionary<string, string?> saved = CaptureAndClearEnvironment();
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("EnablePubSubTestSubscriber", "true");
            Environment.SetEnvironmentVariable("Dapr__PlacementHostAddress", PlacementAddress);
            Environment.SetEnvironmentVariable("Dapr__SchedulerHostAddress", SchedulerAddress);

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>(["--environment=Development"])
                .ConfigureAwait(true);

            Dictionary<string, string[]> sidecarArgs = await RenderDaprRunArgsAsync(builder).ConfigureAwait(true);

            AssertProbeMatrix(builder, sidecarArgs, subscriber: true);
            sidecarArgs.ShouldContainKey("eventstore-test-subscriber");
            string[] subscriberCli = sidecarArgs["eventstore-test-subscriber"];
            AssertSingleFlag(subscriberCli, "--app-id", "eventstore-test-subscriber");
            AssertSingleFlag(subscriberCli, "--placement-host-address", PlacementAddress);
            AssertSingleFlag(subscriberCli, "--scheduler-host-address", SchedulerAddress);

            // Must mount ONLY isolated subscriber-proof-state + pubsub + resiliency (NEVER broad DaprComponents/).
            AssertMountedYamlFileNames(
                subscriberCli,
                ["pubsub.yaml", "resiliency.yaml", "statestore-subscriber-proof.yaml"]);

            string daprComponentsDir = Path.GetFullPath(Path.Combine(
                RepositoryProjectPaths.GetRepositoryRoot(),
                "src",
                "Hexalith.EventStore.AppHost",
                "DaprComponents"));
            foreach (string mountedDir in GetFlagValues(subscriberCli, "--resources-path"))
            {
                Path.GetFullPath(mountedDir).ShouldNotBe(
                    daprComponentsDir,
                    "eventstore-test-subscriber must never mount the broad DaprComponents directory.");
            }
        }
        finally
        {
            RestoreEnvironment(saved);
        }
    }

    [Fact]
    public async Task PublishMode_ResolvesCanonicalComponentsWithoutTenantsOrGeneratedFallbacks()
    {
        Dictionary<string, string?> saved = CaptureAndClearEnvironment();
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("Dapr__PlacementHostAddress", PlacementAddress);
            Environment.SetEnvironmentVariable("Dapr__SchedulerHostAddress", SchedulerAddress);
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__Authority", "https://identity.example.test/tenant");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__Issuer", "https://identity.example.test/tenant");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__ValidAudiences__0", "primary-api");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__AllowedAlgorithms__0", "RS256");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__SampleUi__GrantType", "client_credentials");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__SampleUi__Scope", "sample.read");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__AdminUi__GrantType", "client_credentials");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__AdminUi__Scope", "admin.read");
            Environment.SetEnvironmentVariable("Parameters__external-sample-auth-client-id", "sample-ui");
            Environment.SetEnvironmentVariable("Parameters__external-sample-auth-client-secret", Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("Parameters__external-admin-auth-client-id", "admin-ui");
            Environment.SetEnvironmentVariable("Parameters__external-admin-auth-client-secret", Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("Parameters__external-eventstore-workload-client-id", "eventstore");
            Environment.SetEnvironmentVariable("Parameters__external-eventstore-workload-client-secret", Guid.NewGuid().ToString("N"));

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>(["--AppHost:Operation=publish"])
                .ConfigureAwait(true);

            builder.ExecutionContext.IsPublishMode.ShouldBeTrue();
            AssertProbeMatrix(builder, null, subscriber: false);

            DaprComponentResource[] components = builder.Resources.OfType<DaprComponentResource>().ToArray();
            components.Select(static c => c.Name).Order(StringComparer.Ordinal).ShouldBe(
                ["operational-statestore", "pubsub", "statestore"]);
            foreach (DaprComponentResource component in components)
            {
                string localPath = component.Options.ShouldNotBeNull().LocalPath.ShouldNotBeNull();
                File.Exists(localPath).ShouldBeTrue();
                Directory.GetFiles(Path.GetDirectoryName(localPath)!).ShouldBe([localPath]);
            }

            // Confirm service-invocation-only sidecars in publish mode still carry EmptyResourcesPath.
            foreach (string projectName in new[] { "eventstore-admin-ui", "sample", "sample-blazor-ui", "sample-api" })
            {
                ProjectResource project = builder.Resources.OfType<ProjectResource>().Single(r => r.Name == projectName);
                project.TryGetLastAnnotation<DaprSidecarAnnotation>(out DaprSidecarAnnotation? sidecar).ShouldBeTrue();
                sidecar!.Sidecar.TryGetLastAnnotation<DaprSidecarOptionsAnnotation>(out DaprSidecarOptionsAnnotation? options).ShouldBeTrue();
                string emptyDir = options!.Options.ResourcesPaths.ShouldNotBeNull().ShouldHaveSingleItem();
                Directory.GetFileSystemEntries(emptyDir).ShouldBeEmpty();
            }
        }
        finally
        {
            RestoreEnvironment(saved);
        }
    }

    private static void AssertProbeMatrix(IDistributedApplicationTestingBuilder builder,
        Dictionary<string, string[]>? commands, bool subscriber)
    {
        string[] receivers = ["eventstore", "eventstore-admin", "sample", "tenants", "eventstore-test-subscriber"];
        List<string> expected = ["eventstore", "eventstore-admin", "eventstore-admin-ui", "sample", "sample-api", "sample-blazor-ui"];
        if (builder.ExecutionContext.IsRunMode) expected.AddRange(["tenants", "tenants-api"]);
        if (subscriber) expected.Add("eventstore-test-subscriber");
        var projects = builder.Resources.OfType<ProjectResource>().ToArray();
        projects.Select(project => project.Name).Order().ShouldBe(expected.Order());
        if (commands is not null) commands.Keys.Order().ShouldBe(expected.Order());
        foreach (var project in projects)
        {
            string id = project.Name;
            bool receiver = receivers.Contains(id);
            var sidecar = project.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar;
            var options = sidecar.Annotations.OfType<DaprSidecarOptionsAnnotation>().Single().Options;
            options.AppId.ShouldBe(id);
            int? internalPort = receiver && builder.ExecutionContext.IsRunMode ? 21001 + Array.IndexOf(receivers, id) : null;
            options.DaprInternalGrpcPort.ShouldBe(internalPort);
            (options.EnableAppHealthCheck == true).ShouldBe(receiver);
            options.AppHealthCheckPath.ShouldBe(receiver ? "/alive" : null);
            options.AppHealthProbeInterval.ShouldBe(receiver ? 5 : null);
            options.AppHealthProbeTimeout.ShouldBe(receiver ? 500 : null);
            options.AppHealthThreshold.ShouldBe(receiver ? 3 : null);
            const string scheme = "http";
            project.Annotations.OfType<HealthCheckAnnotation>().ShouldHaveSingleItem().Key
                .ShouldBe($"{id}_{scheme}_/ready_200_check");
            project.Annotations.OfType<EndpointAnnotation>().Single(endpoint => endpoint.Name == scheme)
                .UriScheme.ShouldBe(scheme);
            var waits = project.Annotations.OfType<WaitAnnotation>().Where(wait => wait.Resource is ProjectResource).ToArray();
            string[] peers = id switch
            {
                "eventstore" or "eventstore-admin" => [],
                "eventstore-admin-ui" => ["eventstore-admin"],
                _ => ["eventstore"],
            };
            waits.Select(wait => wait.Resource.Name).ShouldBe(peers);
            waits.ShouldAllBe(wait => wait.WaitType == WaitType.WaitUntilStarted);
            if (commands is null) continue;
            string[] args = commands[id];
            var http = project.Annotations.OfType<EndpointAnnotation>().Single(endpoint => endpoint.Name == "http");
            AssertSingleFlag(args, "--app-port", http.AllocatedEndpoint!.Port.ToString(CultureInfo.InvariantCulture));
            if (receiver)
            {
                AssertSingleFlag(args, "--app-protocol", "http");
                AssertSingleFlag(args, "--dapr-internal-grpc-port", internalPort!.Value.ToString(CultureInfo.InvariantCulture));
                AssertSingleFlag(args, "--app-health-check-path", "/alive");
                AssertSingleFlag(args, "--app-health-probe-interval", "5");
                AssertSingleFlag(args, "--app-health-probe-timeout", "500");
                AssertSingleFlag(args, "--app-health-threshold", "3");
                args.Count(arg => arg == "--enable-app-health-check").ShouldBe(1);
            }
            else
            {
                args.ShouldNotContain(arg => arg.Contains("app-health", StringComparison.Ordinal));
            }
        }
    }

    private static async Task<Dictionary<string, string[]>> RenderDaprRunArgsAsync(
        IDistributedApplicationTestingBuilder builder)
    {
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        DistributedApplicationEventing eventing = new();
        DistributedApplicationModel model = new(builder.Resources);

        foreach (IDistributedApplicationEventingSubscriber subscriber in services
            .GetServices<IDistributedApplicationEventingSubscriber>()
            .Where(static s => s.GetType().Name == "DaprDistributedApplicationLifecycleHook"))
        {
            await subscriber.SubscribeAsync(eventing, builder.ExecutionContext, TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        await eventing.PublishAsync(new BeforeStartEvent(services, model), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Dictionary<string, string[]> result = new(StringComparer.Ordinal);
        int syntheticPort = 45000;
        foreach (var endpoint in model.Resources.OfType<ProjectResource>()
            .SelectMany(project => project.Annotations.OfType<EndpointAnnotation>()))
        {
            int port = endpoint.Port ?? syntheticPort++;
            endpoint.AllocatedEndpoint = new AllocatedEndpoint(endpoint, "127.0.0.1", port,
                targetPortExpression: (endpoint.TargetPort ?? port).ToString(CultureInfo.InvariantCulture));
        }

        foreach (ExecutableResource executable in model.Resources
            .OfType<ExecutableResource>()
            .Where(static resource => resource.Name.EndsWith("-dapr-cli", StringComparison.Ordinal)))
        {
            foreach (EndpointAnnotation endpoint in executable.Annotations.OfType<EndpointAnnotation>())
            {
                int selected = endpoint.Port ?? endpoint.TargetPort ?? syntheticPort++;
                endpoint.AllocatedEndpoint = new AllocatedEndpoint(
                    endpoint,
                    "127.0.0.1",
                    selected,
                    targetPortExpression: (endpoint.TargetPort ?? selected).ToString(CultureInfo.InvariantCulture));
            }

            List<object> rawArgs = [];
            foreach (CommandLineArgsCallbackAnnotation callback in executable.Annotations.OfType<CommandLineArgsCallbackAnnotation>())
            {
                await callback.Callback(new CommandLineArgsCallbackContext(rawArgs, executable, TestContext.Current.CancellationToken)).ConfigureAwait(true);
            }

            string[] args = new string[rawArgs.Count];
            for (int i = 0; i < rawArgs.Count; i++)
            {
                args[i] = rawArgs[i] is IValueProvider provider
                    ? (await provider.GetValueAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)) ?? string.Empty
                    : rawArgs[i]?.ToString() ?? string.Empty;
            }

            int appIdIndex = Array.IndexOf(args, "--app-id");
            if (appIdIndex >= 0 && appIdIndex + 1 < args.Length)
            {
                result.Add(args[appIdIndex + 1], args);
            }
        }

        return result;
    }

    private static async Task<IReadOnlyDictionary<string, object>> EvaluateEnvironmentAsync(
        IDistributedApplicationTestingBuilder builder,
        string resourceName)
    {
        ProjectResource project = builder.Resources.OfType<ProjectResource>().Single(r => r.Name == resourceName);
        Dictionary<string, object> env = [];
        foreach (EnvironmentCallbackAnnotation callback in project.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(new EnvironmentCallbackContext(builder.ExecutionContext, project, env, TestContext.Current.CancellationToken))
                .ConfigureAwait(true);
        }

        return env;
    }

    private static void AssertMountedYamlFileNames(string[] cliArgs, string[] expectedFileNames)
    {
        string[] resourceDirs = GetFlagValues(cliArgs, "--resources-path");
        resourceDirs.ShouldNotBeEmpty("Sidecar must explicitly declare --resources-path.");

        List<string> foundFiles = [];
        foreach (string dir in resourceDirs)
        {
            Directory.Exists(dir).ShouldBeTrue($"Mounted --resources-path directory '{dir}' must exist.");
            string[] files = Directory.GetFiles(dir);
            files.Length.ShouldBe(1, $"Each isolated resources directory must contain exactly one YAML file (dir: '{dir}').");
            foundFiles.Add(Path.GetFileName(files[0]));
        }

        foundFiles.Order(StringComparer.Ordinal).ShouldBe(expectedFileNames.Order(StringComparer.Ordinal));
    }

    private static void AssertFlagPresent(string[] args, string flag)
        => args.ShouldContain(flag);

    private static void AssertSingleFlag(string[] args, string flag, string expectedValue)
        => GetSingleFlagValue(args, flag).ShouldBe(expectedValue);

    private static string GetSingleFlagValue(string[] args, string flag)
        => GetFlagValues(args, flag).ShouldHaveSingleItem($"Expected exactly one '{flag}' CLI argument.");

    private static string[] GetFlagValues(string[] args, string flag)
    {
        List<string> values = [];
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.Ordinal))
            {
                values.Add(args[i + 1]);
            }
        }

        return [.. values];
    }

    private static Dictionary<string, string?> CaptureAndClearEnvironment()
    {
        Dictionary<string, string?> saved = new(StringComparer.Ordinal);
        foreach (string key in ClearedKeys)
        {
            saved[key] = Environment.GetEnvironmentVariable(key);
            Environment.SetEnvironmentVariable(key, null);
        }

        return saved;
    }

    private static void RestoreEnvironment(IReadOnlyDictionary<string, string?> saved)
    {
        foreach ((string key, string? value) in saved)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
