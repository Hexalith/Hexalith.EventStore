using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;
using System.Text.Json;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.IntegrationTests.Fixtures;
using Hexalith.EventStore.IntegrationTests.Helpers;

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

using CommunityToolkit.Aspire.Hosting.Dapr;

namespace Hexalith.EventStore.IntegrationTests.Security;

/// <summary>Owns the data and actor routing services for one authentication topology.</summary>
internal sealed class PrivateAuthenticationInfrastructure : IAsyncDisposable
{
    private const string ProofSubscriber = "eventstore-test-subscriber";
    internal const string ProofOperations = "eventstore-operations";
    internal const string ProofDeadLetterTopic = "deadletter.tenant-a.counter.events";
    internal const string ProofObserverRoute = "/internal/dead-letters/subscriber-delivery";
    internal const string ProofOperatorRoute = "/internal/dead-letters";
    private const string ProofAttempts = "2";
    private readonly OwnedAuthenticationContainer _redis;
    private DevelopmentRouteCatalogTransport? _transport;
    private string? _transportCustody;
    private readonly PrivateAuthenticationCertificate _certificate;
    private bool _disposed;
    private DevelopmentRouteCatalogComposition? _catalog;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("eventstore-private-auth-");
    private readonly DirectoryInfo _discovery = Directory.CreateTempSubdirectory("eventstore-private-discovery-");

    /// <summary>Creates the private certificate for the owned application cohort.</summary>
    internal PrivateAuthenticationInfrastructure() : this(new OwnedAuthenticationContainer()) { }

    /// <summary>Allows focused cleanup retry controls to supply the owned Redis boundary.</summary>
    internal PrivateAuthenticationInfrastructure(OwnedAuthenticationContainer redis)
    {
        _redis = redis;
        _certificate = new PrivateAuthenticationCertificate(_directory.FullName);
    }

    /// <summary>Creates a client retaining TLS chain and hostname validation against this run's certificate.</summary>
    internal HttpClient CreateClient(Uri endpoint) => _certificate.CreateClient(endpoint);

    /// <summary>Creates a transport handler with strict run-private TLS trust for SignalR.</summary>
    internal HttpMessageHandler CreateTransportHandler() => _certificate.CreateHandler();

    /// <summary>Gets the private Redis endpoint.</summary>
    internal string RedisEndpoint => _redis.Endpoint;

    /// <summary>Reads generation hints written by the real SDK after its live authority commits.</summary>
    internal RouteCatalogGenerationReadback ReadCommittedGateway()
    {
        DevelopmentRouteCatalogComposition catalog = _catalog ?? throw new InvalidOperationException("The private catalog is unavailable.");
        RouteCatalogGenerationReadback readback = JsonSerializer.Deserialize<RouteCatalogGenerationReadback>(
            File.ReadAllBytes(Path.Combine(catalog.Directory, "eventstore.committed.json")))
            ?? throw new InvalidOperationException("The committed gateway readback is unavailable.");
        if (!readback.Serving || readback.Epoch <= 0 || readback.RootDigest != catalog.RootDigest
            || readback.ActivationBindingDigest is null)
            throw new InvalidOperationException("The private gateway has not committed its complete catalog binding.");
        return readback;
    }

    /// <summary>starts disposable infrastructure before the AppHost is evaluated.</summary>
    internal async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Private authentication transport requires Linux.");
        _transportCustody = CreateTransportCustodyPath(Environment.GetEnvironmentVariable("HEXALITH_PRIVATE_AUTH_TEMP") ?? Path.GetTempPath());
        int redisPort = OwnedAuthenticationContainer.CandidatePort();
        await _redis.StartAsync("redis:7.4-alpine", null, redisPort, ["redis-server", "--port", redisPort.ToString(System.Globalization.CultureInfo.InvariantCulture)], cancellationToken).ConfigureAwait(false);
        string runtime = Environment.GetEnvironmentVariable("EVENTSTORE_TEST_DAPRD_PATH") is { Length: > 0 } configuredRuntime
            ? configuredRuntime
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dapr/bin/daprd");
        DevelopmentRouteCatalogRuntimeProfile profile = SelectRuntimeProfile(runtime);
        _transport = await DevelopmentRouteCatalogTransport.StartAsync(
            new DevelopmentRouteCatalogTransportOptions(_transportCustody, runtime) { RuntimeProfile = profile },
            "Development", cancellationToken).ConfigureAwait(false);
    }

    private static DevelopmentRouteCatalogRuntimeProfile SelectRuntimeProfile(string runtimePath)
    {
        string? selected = Environment.GetEnvironmentVariable("EVENTSTORE_DAPR_RUNTIME_PROFILE");
        if (!string.IsNullOrWhiteSpace(selected))
        {
            return DevelopmentRouteCatalogRuntimeProfile.Select(selected);
        }

        if (File.Exists(runtimePath))
        {
            string sha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(runtimePath)));
            if (string.Equals(sha256, DevelopmentRouteCatalogRuntimeProfile.Dapr1193.RuntimeSha256, StringComparison.Ordinal))
            {
                return DevelopmentRouteCatalogRuntimeProfile.Dapr1193;
            }
        }

        return DevelopmentRouteCatalogRuntimeProfile.Dapr1191;
    }

    /// <summary>Selects new custody beneath private temporary space, outside every enclosing checkout.</summary>
    internal static string CreateTransportCustodyPath(string temporaryRoot)
    {
        if (!Path.IsPathFullyQualified(temporaryRoot) || !Directory.Exists(temporaryRoot))
            throw new InvalidOperationException("Private authentication transport requires existing absolute temporary space.");
        for (DirectoryInfo? parent = new(temporaryRoot); parent is not null; parent = parent.Parent)
            if (parent.LinkTarget is not null || File.Exists(Path.Combine(parent.FullName, ".git")) || Directory.Exists(Path.Combine(parent.FullName, ".git")))
                throw new InvalidOperationException("Private authentication temporary space must be outside all checkouts and links.");
        return Path.Combine(temporaryRoot, "authentication-custody-" + Guid.NewGuid().ToString("N"));
    }

    /// <summary>Replaces only fixture-model infrastructure; retained component ACLs and authentication remain authoritative.</summary>
    internal void Configure(IDistributedApplicationTestingBuilder builder, bool includePubSubSubscriber = false)
    {
        string store = ConfigureTransport(builder, includePubSubSubscriber, tenants: false);
        ComposeCatalog(builder, store, includePubSubSubscriber);
    }

    /// <summary>Starts a separate gateway, Tenants and generated API cohort on the same isolated transport.</summary>
    internal string ConfigureTenantBootstrap(IDistributedApplicationTestingBuilder builder)
    {
        string store = ConfigureTransport(builder, includePubSubSubscriber: false, tenants: true);
        _catalog = TenantBootstrapCatalog.Compose(builder, store, CatalogOptions());
        string receipt = Path.Combine(_catalog.Directory, "tenants.bootstrap.json");
        builder.CreateResourceBuilder<ProjectResource>("tenants")
            .WithEnvironment("Tenants__BootstrapBoundWorkloadReceiptPath", receipt);
        return receipt;
    }

    private string ConfigureTransport(IDistributedApplicationTestingBuilder builder, bool includePubSubSubscriber, bool tenants)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Private authentication transport requires Linux.");
        DevelopmentRouteCatalogTransport transport = _transport ?? throw new InvalidOperationException("Private transport has not started.");
        string[] retained = tenants ? ["eventstore", "tenants", "tenants-api"]
            : includePubSubSubscriber ? ["eventstore", "sample", ProofSubscriber] : ["eventstore", "sample"];
        foreach (ProjectResource ancillary in builder.Resources.OfType<ProjectResource>()
            .Where(project => !retained.Contains(project.Name, StringComparer.Ordinal)).ToArray())
            builder.Resources.Remove(ancillary);
        if (builder.Resources.OfType<ContainerResource>().SingleOrDefault(resource => resource.Name == "security") is { } security)
        {
            builder.CreateResourceBuilder(security).WithContainerRuntimeArgs(
                "--label", "hexalith.eventstore.authentication-test-owner=" + _redis.Owner);
            ConfigurePrivateRealm(security);
        }
        if (includePubSubSubscriber)
        {
            AddProofOperations(builder);
        }
        var replacements = new Dictionary<IDaprComponentResource, IDaprComponentResource>();
        string components = _directory.CreateSubdirectory("components").FullName;
        foreach (IDaprComponentResource component in builder.Resources.OfType<IDaprComponentResource>().ToArray())
        {
            // Keep the AppHost-staged OpenBao endpoint, private token path and scope intact.
            if (component.Type == "secretstores.hashicorp.vault") continue;
            string sourceName = component.Name switch
            {
                "subscriber-proof-state" => "statestore-subscriber-proof",
                "tenants-statestore" => "statestore-tenants",
                _ => component.Name,
            };
            string source = Path.Combine(builder.AppHostDirectory, "DaprComponents", sourceName + ".yaml");
            string content = File.ReadAllText(source);
            content = Regex.Replace(content, @"(?m)(^[ \t]*- name: redisHost\r?\n[ \t]*value: )[^\r\n]*", "$1\"" + RedisEndpoint + "\"");
            content = Regex.Replace(content, @"(?m)(^[ \t]*- name: redisPassword\r?\n[ \t]*value: )[^\r\n]*", "$1\"\"");
            if (includePubSubSubscriber)
            {
                if (component.Name is "statestore" or "pubsub")
                    content += $"\n  - {ProofOperations}\n";
                if (component.Name == "pubsub")
                {
                    content = Regex.Replace(content, @"(?m)(- name: publishingScopes\r?\n[ \t]*value: ""[^""]*)""",
                        $"$1;{ProofOperations}=\"");
                    content = Regex.Replace(content, @"(?m)(- name: subscriptionScopes\r?\n[ \t]*value: ""[^""]*)""",
                        $"$1;{ProofOperations}={ProofDeadLetterTopic}\"");
                }
            }
            string path = Path.Combine(components, component.Name + ".yaml");
            File.WriteAllText(path, content);
            builder.Resources.Remove(component);
            IDaprComponentResource replacement = builder.AddDaprComponent(component.Name, component.Type,
                new DaprComponentOptions { LocalPath = path }).Resource;
            replacements.Add(component, replacement);
        }
        string isolatedResources = _directory.CreateSubdirectory("isolated-resources").FullName;
        if (includePubSubSubscriber)
            File.Copy(Path.Combine(builder.AppHostDirectory, "DaprComponents", "resiliency.yaml"), Path.Combine(isolatedResources, "resiliency.yaml"));
        // Stage only the owner's service invocation policy. Do not mount the other AppHost components.
        if (tenants)
        {
            string projectPath = builder.CreateResourceBuilder<ProjectResource>("tenants").Resource.GetProjectMetadata().ProjectPath;
            string policy = Path.Combine(Path.GetDirectoryName(projectPath)!, "..", "Hexalith.Tenants.AppHost", "DaprComponents", "resiliency.yaml");
            File.Copy(policy, Path.Combine(isolatedResources, "resiliency.yaml"));
        }
        var certificatePassword = builder.AddParameter("private-auth-https-" + Guid.NewGuid().ToString("N"), () => _certificate.Password, secret: true);
        int eventstorePort = OwnedAuthenticationContainer.CandidatePort();
        foreach (ProjectResource project in builder.Resources.OfType<ProjectResource>().ToArray())
        {
            builder.CreateResourceBuilder(project)
                .WithEnvironment("Logging__LogLevel__Default", "Warning")
                .WithEnvironment("Kestrel__Certificates__Default__Path", _certificate.Path)
                .WithEnvironment("Kestrel__Certificates__Default__Password", certificatePassword);
            foreach (WaitAnnotation wait in project.Annotations.OfType<WaitAnnotation>().ToArray())
            {
                if (wait.Resource is IDaprComponentResource original && replacements.TryGetValue(original, out IDaprComponentResource? replacement))
                    project.Annotations[project.Annotations.IndexOf(wait)] = new WaitAnnotation(replacement, wait.WaitType, wait.ExitCode) { WaitBehavior = wait.WaitBehavior };
            }
            foreach (EndpointAnnotation endpoint in project.Annotations.OfType<EndpointAnnotation>()) endpoint.Port = null;
            foreach (DaprSidecarAnnotation annotation in project.Annotations.OfType<DaprSidecarAnnotation>())
            {
                IDaprSidecarResource sidecar = annotation.Sidecar;
                foreach (DaprComponentReferenceAnnotation reference in sidecar.Annotations.OfType<DaprComponentReferenceAnnotation>().ToArray())
                {
                    if (replacements.TryGetValue(reference.Component, out IDaprComponentResource? replacement))
                        sidecar.Annotations[sidecar.Annotations.IndexOf(reference)] = new DaprComponentReferenceAnnotation(replacement);
                }
                foreach (WaitAnnotation wait in sidecar.Annotations.OfType<WaitAnnotation>().ToArray())
                {
                    if (wait.Resource is IDaprComponentResource original && replacements.TryGetValue(original, out IDaprComponentResource? replacement))
                        sidecar.Annotations[sidecar.Annotations.IndexOf(wait)] = new WaitAnnotation(replacement, wait.WaitType, wait.ExitCode) { WaitBehavior = wait.WaitBehavior };
                }
                DaprSidecarOptionsAnnotation options = sidecar.Annotations.OfType<DaprSidecarOptionsAnnotation>().Single();
                string configuration = options.Options.Config is { } receiverPolicy ? File.ReadAllText(receiverPolicy)
                    : project.Name is ProofSubscriber or ProofOperations or "tenants-api" ? ClosedReceiverPolicy
                    : throw new InvalidOperationException("Private authentication requires a receiver policy.");
                configuration = Regex.Replace(configuration, @"(?m)(^[ \t]*defaultAction:[ \t]*)allow\b", "${1}deny");
                // mDNS resolves fixed application IDs outside this topology. Keep discovery
                // in the same owned scratch boundary as state and control-plane trust.
                var specification = new Regex(@"(?m)^spec:[ \t]*\r?$");
                if (specification.Matches(configuration).Count != 1)
                    throw new InvalidOperationException("Private discovery requires one explicit Dapr specification.");
                configuration = specification.Replace(configuration,
                    "spec:\n  nameResolution:\n    component: sqlite\n    version: v1\n    configuration:\n      connectionString: "
                    + JsonSerializer.Serialize(Path.Combine(_discovery.FullName, "discovery.sqlite")));
                string closedConfiguration = Path.Combine(_directory.FullName, project.Name + ".closed.yaml");
                File.WriteAllText(closedConfiguration, configuration);
                sidecar.Annotations[sidecar.Annotations.IndexOf(options)] = new DaprSidecarOptionsAnnotation(options.Options with
                {
                    Config = closedConfiguration,
                    // Private SQLite discovery is isolated per fixture and never uses local mDNS.
                    DaprInternalGrpcPort = null,
                    DaprHttpPort = project.Name == "eventstore" ? eventstorePort : null,
                    PlacementHostAddress = transport.PlacementAddress,
                    SchedulerHostAddress = transport.SchedulerAddress,
                    LogLevel = "warn",
                    ResourcesPaths = project.Name is ProofSubscriber or "tenants" or "tenants-api" ? [isolatedResources] : options.Options.ResourcesPaths,
                });
            }
            builder.CreateResourceBuilder(project).WithEventStoreDevelopmentRouteCatalogTransport(transport);
        }
        return Path.Combine(components, "statestore.yaml");
    }

    private static void AddProofOperations(IDistributedApplicationTestingBuilder builder)
    {
        var signingKey = builder.AddParameter("proof-operations-signing-key", () => TestJwtTokenGenerator.SigningKey, secret: true);
        var subscriber = builder.CreateResourceBuilder(builder.Resources.OfType<ProjectResource>()
            .Single(project => project.Name == ProofSubscriber));
        _ = subscriber
            .WithEnvironment("EVENTSTORE_TEST_SUBSCRIBER_NO_EFFECT_CORRELATION_PREFIX", AspirePubSubProofTestFixture.NoEffectCorrelationPrefix)
            .WithEnvironment("EventStore__SubscriberDelivery__DevelopmentOperationsAppId", ProofOperations)
            .WithEnvironment("EventStore__SubscriberDelivery__MaximumDeliveryAttempts", ProofAttempts)
            .WithEnvironment("EventStore__SubscriberDelivery__MaximumDeliveryAge", "00:10:00")
            .WithEnvironment("Authentication__JwtBearer__Issuer", TestJwtTokenGenerator.Issuer)
            .WithEnvironment("Authentication__JwtBearer__Audience", TestJwtTokenGenerator.Audience)
            .WithEnvironment("Authentication__JwtBearer__AllowedAlgorithms__0", "HS256")
            .WithEnvironment("Authentication__JwtBearer__SigningKey", signingKey);

        var state = builder.CreateResourceBuilder(builder.Resources.OfType<IDaprComponentResource>().Single(component => component.Name == "statestore"));
        var pubsub = builder.CreateResourceBuilder(builder.Resources.OfType<IDaprComponentResource>().Single(component => component.Name == "pubsub"));
        string projectPath = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "Hexalith.EventStore.Operations",
            "Hexalith.EventStore.Operations.csproj"));
        _ = builder.AddProject(ProofOperations, projectPath)
            .WithHttpEndpoint(name: "http")
            .WithHttpHealthCheck("/ready", statusCode: 200, endpointName: "http")
            .WithDaprSidecar(sidecar => sidecar.WithOptions(DaprAppHealth.Receiver(new DaprSidecarOptions { AppId = ProofOperations }))
                .WithReference(state).WithReference(pubsub))
            .WithEnvironment("EventStore__Actors__StateStoreName", "statestore")
            .WithEnvironment("EventStore__RouteCatalog__DevelopmentBootstrap__Role", "operations-receiver")
            .WithEnvironment("EventStoreOperations__IsolatedSubscriberRecovery", "true")
            .WithEnvironment("EventStoreOperations__TopicName", ProofDeadLetterTopic)
            .WithEnvironment("EventStoreOperations__LiveTopicName", AspirePubSubProofTestFixture.LiveTopic)
            .WithEnvironment("EventStoreOperations__CaptureRoute", "/dead-letters/proof-broker")
            .WithEnvironment("EventStoreOperations__AdminCallerAppId", "eventstore")
            .WithEnvironment("EventStoreOperations__ReplayAppId", ProofSubscriber)
            .WithEnvironment("EventStoreOperations__ReplayMethodName", AspirePubSubProofTestFixture.SubscriberRoute.TrimStart('/'))
            .WithEnvironment("EventStoreOperations__MaximumDeliveryAttempts", ProofAttempts)
            .WithEnvironment("EventStoreOperations__ReplayReminderPeriodSeconds", "2")
            .WithEnvironment("Authentication__JwtBearer__Issuer", TestJwtTokenGenerator.Issuer)
            .WithEnvironment("Authentication__JwtBearer__Audience", TestJwtTokenGenerator.Audience)
            .WithEnvironment("Authentication__JwtBearer__AllowedAlgorithms__0", "HS256")
            .WithEnvironment("Authentication__JwtBearer__SigningKey", signingKey);
    }

    private const string ClosedReceiverPolicy = """
        apiVersion: dapr.io/v1alpha1
        kind: Configuration
        metadata:
          name: private-receiver
        spec:
          accessControl:
            defaultAction: deny
            trustDomain: public
        """;

    private static void ConfigurePrivateRealm(ContainerResource keycloak)
    {
        ContainerFileSystemCallbackAnnotation import = keycloak.Annotations.OfType<ContainerFileSystemCallbackAnnotation>()
            .Single(annotation => annotation.DestinationPath == "/opt/keycloak/data/import");
        keycloak.Annotations[keycloak.Annotations.IndexOf(import)] = new ContainerFileSystemCallbackAnnotation
        {
            DestinationPath = import.DestinationPath, DefaultOwner = import.DefaultOwner,
            DefaultGroup = import.DefaultGroup, Umask = import.Umask,
            Callback = async (context, cancellationToken) =>
            {
                ContainerFileSystemItem[] files = (await import.Callback(context, cancellationToken).ConfigureAwait(false)).ToArray();
                ContainerFile file = files.OfType<ContainerFile>().Single(entry => entry.Name == "hexalith-realm.json");
                string contents = file.Contents ?? await File.ReadAllTextAsync(file.SourcePath!, cancellationToken).ConfigureAwait(false);
                file.SourcePath = null;
                file.Contents = InteractiveRealm(contents);
                return files;
            },
        };
    }

    private static string InteractiveRealm(string contents)
    {
        JsonNode realm = JsonNode.Parse(contents)!;
        JsonArray clients = realm["clients"]!.AsArray();
        JsonNode human = clients.Single(client => client!["clientId"]!.GetValue<string>() == "hexalith-eventstore")!;
        JsonNode unmarked = human.DeepClone();
        unmarked["clientId"] = "hexalith-eventstore-unmarked";
        clients.Add(unmarked);
        human["protocolMappers"]!.AsArray().Add(SurfaceMapper("ui"));
        JsonNode workload = clients.Single(client => client!["clientId"]!.GetValue<string>() == "eventstore")!;
        workload["protocolMappers"] = workload["protocolMappers"] ?? new JsonArray();
        workload["protocolMappers"]!.AsArray().Add(SurfaceMapper("service"));
        JsonNode reserved = human.DeepClone();
        reserved["clientId"] = "hexalith-eventstore-reserved-tenant";
        JsonArray mappings = reserved["protocolMappers"]!.AsArray();
        JsonNode tenantMapping = mappings.Single(mapper => mapper!["name"]!.GetValue<string>() == "tenants-mapper")!;
        tenantMapping["config"]!["user.attribute"] = "private-reserved-tenants";
        tenantMapping["config"]!["multivalued"] = "true";
        clients.Add(reserved);
        foreach (JsonNode? user in realm["users"]!.AsArray())
        {
            if (user?["attributes"]?["tenants"] is not JsonArray grants) continue;
            foreach (JsonNode? grant in grants.Where(grant => grant?.GetValue<string>() == "system").ToArray()) grants.Remove(grant);
            if (user["username"]?.GetValue<string>() == "tenant-a-user")
                user["attributes"]!["private-reserved-tenants"] = new JsonArray("tenant-a", "system");
        }
        return realm.ToJsonString();
    }

    private static JsonObject SurfaceMapper(string surface) => new()
        {
            ["name"] = "private-interactive-surface",
            ["protocol"] = "openid-connect",
            ["protocolMapper"] = "oidc-hardcoded-claim-mapper",
            ["consentRequired"] = false,
            ["config"] = new JsonObject
            {
                ["claim.name"] = "eventstore:surface", ["claim.value"] = surface, ["jsonType.label"] = "String",
                ["id.token.claim"] = "false", ["access.token.claim"] = "true", ["userinfo.token.claim"] = "false",
            },
        };

    private DevelopmentRouteCatalogCompositionOptions CatalogOptions() => new(
            Path.Combine(_directory.FullName, "custody"), "authentication-routing", "authentication-routing", "run-key",
            new Dictionary<string, string> { ["run-key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) }, "run-secret-map");

    private void ComposeCatalog(IDistributedApplicationTestingBuilder builder, string stateStorePath, bool includePubSubSubscriber)
    {
        var gateway = builder.CreateResourceBuilder(builder.Resources.OfType<ProjectResource>().Single(project => project.Name == "eventstore"));
        var sample = builder.CreateResourceBuilder(builder.Resources.OfType<ProjectResource>().Single(project => project.Name == "sample"));
        DevelopmentRouteCatalogInvocation[] calls = EventStoreDomainServiceRoutes.Operational
            .Select(route => new DevelopmentRouteCatalogInvocation(gateway, route.Route, ["POST"]))
            .Append(new DevelopmentRouteCatalogInvocation(gateway, "/health", ["GET"])).ToArray();
        var receivers = new List<DevelopmentRouteCatalogReceiver> { new(gateway, []) { TechnicalHttp = true }, new(sample, calls) };
        if (includePubSubSubscriber)
        {
            var subscriber = builder.CreateResourceBuilder(builder.Resources.OfType<ProjectResource>()
                .Single(project => project.Name == ProofSubscriber));
            var operations = builder.CreateResourceBuilder(builder.Resources.OfType<ProjectResource>()
                .Single(project => project.Name == ProofOperations));
            receivers.Add(new(subscriber, [new(operations, AspirePubSubProofTestFixture.SubscriberRoute, ["POST"])]));
            receivers.Add(new(operations,
                [new(subscriber, ProofObserverRoute, ["POST"]), new(gateway, ProofOperatorRoute + "/list", ["GET"]),
                    new(gateway, ProofOperatorRoute + "/count", ["GET"]), new(gateway, ProofOperatorRoute + "/retry", ["POST"]),
                    new(gateway, ProofOperatorRoute + "/skip", ["POST"]), new(gateway, ProofOperatorRoute + "/archive", ["POST"])]));
        }
        _catalog = builder.AddEventStoreDevelopmentRouteCatalog(gateway,
            [new(sample, typeof(Hexalith.EventStore.Sample.Counter.SampleCatalog).Assembly,
                typeof(Hexalith.EventStore.Sample.Counter.CounterAggregate).Assembly)],
            receivers,
            stateStorePath, CatalogOptions());
        if (includePubSubSubscriber)
        {
            var subscriber = receivers.Single(receiver => receiver.Project.Resource.Name == ProofSubscriber).Project;
            var channelToken = builder.CreateResourceBuilder(builder.Resources.OfType<ParameterResource>()
                .Single(resource => resource.Name == "test-subscriber-app-channel"));
            _ = subscriber.WithEventStoreAppChannelToken(channelToken);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        var failures = new List<Exception>();
        if (OperatingSystem.IsLinux() && _transport is not null)
        {
            try
            {
                await _transport.DisposeAsync().ConfigureAwait(false);
                _transport = null;
            }
            catch (Exception ex) { failures.Add(ex); }
        }
        if (_transport is null && _transportCustody is not null)
        {
            try
            {
                if (Directory.Exists(_transportCustody) || File.Exists(_transportCustody)) Directory.Delete(_transportCustody, recursive: true);
                _transportCustody = null;
            }
            catch (Exception ex) { failures.Add(ex); }
        }
        foreach (OwnedAuthenticationContainer container in new[] { _redis })
        {
            try { await container.DisposeAsync().ConfigureAwait(false); }
            catch (Exception ex) { failures.Add(ex); }
        }
        if (_catalog is not null)
        {
            try
            {
                await _catalog.DisposeAsync().ConfigureAwait(false);
                _catalog = null;
            }
            catch (Exception ex) { failures.Add(ex); }
        }
        if (_transport is null && _catalog is null)
        {
            try { _certificate.Dispose(); }
            catch (Exception ex) { failures.Add(ex); }
            try { if (Directory.Exists(_directory.FullName)) _directory.Delete(recursive: true); }
            catch (Exception ex) { failures.Add(ex); }
            try { if (Directory.Exists(_discovery.FullName)) _discovery.Delete(recursive: true); }
            catch (Exception ex) { failures.Add(ex); }
        }
        if (failures.Count != 0) throw new AggregateException("Private authentication infrastructure cleanup failed.", failures);
        _disposed = true;
    }
}
