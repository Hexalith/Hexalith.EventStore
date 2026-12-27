using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Manages local live <c>daprd</c> sidecar launches, prerequisite checks (failing explicitly as
/// <see cref="LaneVerificationState.Unproven"/> when <c>daprd</c> or Redis <c>127.0.0.1:6379</c> is
/// unavailable), temporary strict <c>defaultAction: deny</c> ACL configs, and observation projection.
/// </summary>
internal static class LiveDaprTopologyHarness
{
    /// <summary>
    /// Expected bound local Dapr sidecar runtime version from <c>dapr-infrastructure-inventory.yaml</c>.
    /// </summary>
    public const string ExpectedDaprRuntimeVersion = "1.19.3";

    /// <summary>
    /// Resolves the local <c>daprd</c> executable path from <c>~/.dapr/bin</c> or <c>PATH</c>.
    /// </summary>
    /// <returns>The full executable path if found; otherwise <see langword="null"/>.</returns>
    public static string? ResolveDaprdExecutable()
    {
        string exeName = OperatingSystem.IsWindows() ? "daprd.exe" : "daprd";
        string homeCandidate = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".dapr",
            "bin",
            exeName);
        if (File.Exists(homeCandidate))
        {
            return homeCandidate;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (string segment in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = Path.Combine(segment, exeName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Verifies that local <c>daprd</c> and Redis <c>127.0.0.1:6379</c> prerequisites are available.
    /// Returns an explicit <see cref="ProviderLaneStatus"/> reporting <see cref="LaneVerificationState.Unproven"/>
    /// whenever a prerequisite is missing (never silently passing or skipping).
    /// </summary>
    /// <param name="overrideDaprdPath">Optional explicit path to validate (for negative tests).</param>
    /// <param name="redisPort">Optional Redis port to probe (defaults to 6379).</param>
    /// <returns>The resolved daprd path (if present) and explicit lane status.</returns>
    public static (string? DaprdPath, ProviderLaneStatus LaneStatus) CheckPrerequisites(
        string? overrideDaprdPath = null,
        int redisPort = 6379)
    {
        string? daprdPath = overrideDaprdPath ?? ResolveDaprdExecutable();
        if (string.IsNullOrWhiteSpace(daprdPath) || !File.Exists(daprdPath))
        {
            return (null, new ProviderLaneStatus(
                LaneId: "local-live-daprd-runtime",
                Provider: "state.redis+pubsub.redis",
                Scope: "local-live-runtime",
                State: LaneVerificationState.Unproven,
                Reason: $"Unproven prerequisite missing: local daprd binary not found (checked '{overrideDaprdPath ?? "~/.dapr/bin/daprd and PATH"}').",
                OwnerStory: "5.8"));
        }

        if (!RedisDirectProbeClient.IsReachable("127.0.0.1", redisPort))
        {
            return (daprdPath, new ProviderLaneStatus(
                LaneId: "local-live-daprd-runtime",
                Provider: "state.redis+pubsub.redis",
                Scope: "local-live-runtime",
                State: LaneVerificationState.Unproven,
                Reason: $"Unproven prerequisite missing: local Redis at 127.0.0.1:{redisPort.ToString(CultureInfo.InvariantCulture)} is unreachable.",
                OwnerStory: "5.8"));
        }

        return (daprdPath, new ProviderLaneStatus(
            LaneId: "local-live-daprd-runtime",
            Provider: "state.redis+pubsub.redis",
            Scope: "local-live-runtime",
            State: LaneVerificationState.Verified,
            Reason: "Local daprd binary and 127.0.0.1:6379 Redis prerequisites verified.",
            OwnerStory: "5.8"));
    }

    /// <summary>
    /// Requires local <c>daprd</c> and Redis <c>127.0.0.1:6379</c> prerequisites to be available,
    /// throwing an explicit <see cref="InvalidOperationException"/> naming <c>Unproven</c> and the
    /// missing prerequisite if unavailable (never skipping into false closure).
    /// </summary>
    /// <param name="overrideDaprdPath">Optional explicit binary path override.</param>
    /// <param name="redisPort">Optional Redis port override.</param>
    /// <returns>The verified <c>daprd</c> executable path.</returns>
    public static string RequirePrerequisites(string? overrideDaprdPath = null, int redisPort = 6379)
    {
        (string? daprdPath, ProviderLaneStatus status) = CheckPrerequisites(overrideDaprdPath, redisPort);
        if (status.State != LaneVerificationState.Verified || daprdPath is null)
        {
            throw new InvalidOperationException($"[{status.State}] {status.Reason}");
        }

        return daprdPath;
    }

    /// <summary>
    /// Executes <c>daprd --version</c> and returns the trimmed runtime version string.
    /// </summary>
    /// <param name="daprdPath">Full path to the <c>daprd</c> binary.</param>
    /// <returns>The trimmed version output.</returns>
    public static string ReadDaprdCliVersion(string daprdPath)
    {
        ProcessStartInfo psi = new(daprdPath, "--version")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using Process process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start daprd --version.");
        string output = process.StandardOutput.ReadToEnd().Trim();
        _ = process.WaitForExit(5000);
        return output;
    }

    /// <summary>
    /// Allocates <paramref name="count"/> distinct ephemeral loopback TCP ports.
    /// </summary>
    /// <param name="count">The number of ports to reserve.</param>
    /// <returns>An array of distinct available loopback ports.</returns>
    public static int[] AllocateDistinctPorts(int count)
    {
        TcpListener[] listeners = new TcpListener[count];
        int[] ports = new int[count];
        try
        {
            for (int i = 0; i < count; i++)
            {
                listeners[i] = new TcpListener(IPAddress.Loopback, 0);
                listeners[i].Start();
                ports[i] = ((IPEndPoint)listeners[i].LocalEndpoint).Port;
            }

            return ports;
        }
        finally
        {
            foreach (TcpListener? listener in listeners)
            {
                listener?.Stop();
            }
        }
    }

    /// <summary>
    /// Starts a live <c>daprd</c> sidecar process with isolated ports and namespace, waiting until
    /// <c>/v1.0/metadata</c> responds successfully.
    /// </summary>
    /// <param name="daprdPath">Full path to <c>daprd</c>.</param>
    /// <param name="appId">Dapr <c>--app-id</c>.</param>
    /// <param name="resourcesPaths">List of <c>--resources-path</c> directories.</param>
    /// <param name="namespaceName">Isolated <c>NAMESPACE</c> environment variable.</param>
    /// <param name="configPath">Optional <c>--config</c> YAML file path.</param>
    /// <param name="appPort">Optional <c>--app-port</c> loopback port.</param>
    /// <param name="enableAppHealthCheck">Whether to pass <c>--enable-app-health-check</c>.</param>
    /// <param name="appHealthCheckPath">Optional <c>--app-health-check-path</c> (for example <c>/alive</c>).</param>
    /// <param name="appApiToken">Optional <c>APP_API_TOKEN</c> sent by sidecar to app.</param>
    /// <param name="daprApiToken">Optional <c>DAPR_API_TOKEN</c> required by sidecar on incoming API calls.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="useReceiverTiming">Use deployed timing for traffic gating instead of accelerated inventory discovery.</param>
    /// <returns>A running <see cref="LiveDaprSidecarHandle"/>.</returns>
    public static async Task<LiveDaprSidecarHandle> StartSidecarAsync(
        string daprdPath,
        string appId,
        IReadOnlyList<string> resourcesPaths,
        string namespaceName,
        string? configPath = null,
        int? appPort = null,
        bool enableAppHealthCheck = false,
        string? appHealthCheckPath = null,
        string? appApiToken = null,
        string? daprApiToken = null,
        CancellationToken cancellationToken = default,
        bool useReceiverTiming = false)
    {
        int[] ports = AllocateDistinctPorts(4);
        int httpPort = ports[0];
        int grpcPort = ports[1];
        int internalGrpcPort = ports[2];
        int metricsPort = ports[3];

        ProcessStartInfo startInfo = new(daprdPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.Environment["NAMESPACE"] = namespaceName;
        if (!string.IsNullOrEmpty(appApiToken))
        {
            startInfo.Environment["APP_API_TOKEN"] = appApiToken;
        }

        if (!string.IsNullOrEmpty(daprApiToken))
        {
            startInfo.Environment["DAPR_API_TOKEN"] = daprApiToken;
        }

        List<string> args =
        [
            "--app-id", appId,
            "--dapr-listen-addresses", "127.0.0.1",
            "--dapr-http-port", httpPort.ToString(CultureInfo.InvariantCulture),
            "--dapr-grpc-port", grpcPort.ToString(CultureInfo.InvariantCulture),
            "--dapr-internal-grpc-port", internalGrpcPort.ToString(CultureInfo.InvariantCulture),
            "--metrics-port", metricsPort.ToString(CultureInfo.InvariantCulture),
            "--enable-metrics=false",
            "--placement-host-address", string.Empty,
            "--scheduler-host-address", string.Empty,
            "--log-level", "info",
        ];

        if (appPort.HasValue)
        {
            args.Add("--app-port");
            args.Add(appPort.Value.ToString(CultureInfo.InvariantCulture));
            args.Add("--app-channel-address");
            args.Add("127.0.0.1");
        }

        if (enableAppHealthCheck)
        {
            args.Add("--enable-app-health-check");
            if (!string.IsNullOrWhiteSpace(appHealthCheckPath))
            {
                args.Add("--app-health-check-path");
                args.Add(appHealthCheckPath);
            }

            args.Add("--app-health-probe-interval");
            args.Add(useReceiverTiming ? "5" : "1");
            args.Add("--app-health-threshold");
            args.Add(useReceiverTiming ? "3" : "1");
            if (useReceiverTiming)
            {
                args.Add("--app-health-probe-timeout");
                args.Add("500");
            }
        }

        if (!string.IsNullOrWhiteSpace(configPath))
        {
            args.Add("--config");
            args.Add(configPath);
        }

        foreach (string dir in resourcesPaths)
        {
            args.Add("--resources-path");
            args.Add(dir);
        }

        foreach (string arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        ValidateLaunch(startInfo.ArgumentList.ToArray(), appId, httpPort, resourcesPaths, configPath, appPort, enableAppHealthCheck, appHealthCheckPath);

        // Capture the exact resources selected by the emitted arguments before starting daprd.
        IReadOnlyDictionary<string, string> inputDigests = CaptureInputDigests(startInfo.ArgumentList.ToArray());
        StringBuilder logBuilder = new();
        object logLock = new();
        Process process = new() { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (logLock)
                {
                    _ = logBuilder.AppendLine(e.Data);
                }
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (logLock)
                {
                    _ = logBuilder.AppendLine(e.Data);
                }
            }
        };

        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException($"Failed to start daprd for '{appId}'.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        LiveDaprSidecarHandle handle = new(appId, httpPort, startInfo.ArgumentList.ToArray(), daprApiToken, process, logBuilder, logLock, inputDigests);
        try
        {
            using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(2) };
            if (!string.IsNullOrEmpty(daprApiToken))
            {
                client.DefaultRequestHeaders.Add("dapr-api-token", daprApiToken);
            }

            string metadataUrl = $"{handle.HttpEndpoint}/v1.0/metadata";
            DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(25);
            bool ready = false;
            while (DateTimeOffset.UtcNow < deadline)
            {
                if (process.HasExited)
                {
                    throw new InvalidOperationException(
                        $"daprd for '{appId}' exited prematurely with code {process.ExitCode}. Logs:{Environment.NewLine}{handle.GetLogsSnapshot()}");
                }

                try
                {
                    using HttpResponseMessage response = await client.GetAsync(metadataUrl, cancellationToken).ConfigureAwait(false);
                    if (response.IsSuccessStatusCode)
                    {
                        ready = true;
                        break;
                    }
                }
                catch (HttpRequestException)
                {
                }
                catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                }

                await Task.Delay(120, cancellationToken).ConfigureAwait(false);
            }

            if (!ready)
            {
                throw new TimeoutException(
                    $"Timed out waiting for daprd '{appId}' /v1.0/metadata. Logs:{Environment.NewLine}{handle.GetLogsSnapshot()}");
            }

            return handle;
        }
        catch
        {
            await handle.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Gets the canonical <c>src/Hexalith.EventStore.AppHost/DaprComponents</c> directory path.
    /// </summary>
    /// <returns>The full path to the tracked AppHost DaprComponents directory.</returns>
    public static string GetAppHostDaprComponentsRoot()
        => Path.Combine(
            RepositoryProjectPaths.GetRepositoryRoot(),
            "src",
            "Hexalith.EventStore.AppHost",
            "DaprComponents");

    /// <summary>
    /// Projects a single <see cref="LiveSidecarObservation"/> into a comparable <see cref="TopologyProjection"/>
    /// so mutated live sidecars fail exact <c>(source, resource, field, expected, observed)</c> drift checks.
    /// </summary>
    /// <param name="sourceName">Diagnostic source name.</param>
    /// <param name="observation">Observed live sidecar facts.</param>
    /// <returns>A canonical <see cref="TopologyProjection"/> of the live sidecar.</returns>
    public static TopologyProjection ProjectLiveObservation(string sourceName, LiveSidecarObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);

        bool healthEnabled = observation.EffectiveArgs.Contains("--enable-app-health-check", StringComparer.Ordinal);
        string? healthPath = GetFlagValue(observation.EffectiveArgs, "--app-health-check-path");
        string? configArg = GetFlagValue(observation.EffectiveArgs, "--config");
        string? configFile = string.IsNullOrWhiteSpace(configArg) ? null : Path.GetFileName(configArg);

        List<ComponentTopologyEntry> components = [];
        SortedDictionary<string, string> componentVersions = new(StringComparer.Ordinal);
        foreach ((string name, string typeAndVersion) in observation.LoadedComponents.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            string[] parts = typeAndVersion.Split('/', 2);
            string type = parts[0];
            string version = parts.Length > 1 ? parts[1] : string.Empty;
            componentVersions[type] = version;
            components.Add(new ComponentTopologyEntry(
                Name: name,
                Type: type,
                Version: version,
                ComponentPathKey: null,
                SourceFileName: null,
                ActorStateStore: null,
                KeyPrefix: null,
                PhysicalTarget: "live-sidecar-runtime",
                PrincipalRef: "live-sidecar-runtime",
                Scopes: [observation.AppId],
                EnableDeadLetter: null,
                DeliveryDefaultAction: null,
                PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)));
        }

        List<ResiliencyTargetTopologyEntry> resiliencyTargets = observation.ResiliencyLoaded
            ? [new ResiliencyTargetTopologyEntry("sidecar", observation.AppId, "loaded", "resiliency", null, null, null, null, null)]
            : [];

        string[] mountedYamlPaths = [.. observation.EffectiveArgs
            .Select((arg, index) => arg == "--resources-path" && index + 1 < observation.EffectiveArgs.Count
                ? observation.EffectiveArgs[index + 1]
                : null)
            .OfType<string>()
            .SelectMany(static dir => Directory.EnumerateFiles(dir, "*.yaml"))];
        string? mountedResiliencyPath = mountedYamlPaths.FirstOrDefault(
            static path => string.Equals(Path.GetFileName(path), "resiliency.yaml", StringComparison.Ordinal));
        string? resiliencySha256 = observation.InputDigests.GetValueOrDefault("resiliency.yaml")
            ?? (mountedResiliencyPath is not null ? StrictTopologyYamlLoader.ComputeFileSha256Hex(mountedResiliencyPath) : null);

        WorkloadTopologyEntry workload = new(
            ResourceName: observation.AppId,
            AppId: observation.AppId,
            ReceivingSidecarConfigName: null,
            ReceivingSidecarConfigFile: configFile,
            AclDefaultAction: null,
            AclTrustDomain: null,
            AppHealthEnabled: healthEnabled,
            AppHealthPath: healthPath,
            DaprHttpPort: int.TryParse(GetFlagValue(observation.EffectiveArgs, "--dapr-http-port"), out int port) ? port : null,
            PlacementHostAddress: GetFlagValue(observation.EffectiveArgs, "--placement-host-address"),
            SchedulerHostAddress: GetFlagValue(observation.EffectiveArgs, "--scheduler-host-address"),
            ReferencedComponents: [.. components.Select(static c => c.Name)],
            MountedResourceFiles: [.. mountedYamlPaths.Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal)],
            MountsIsolatedEmptyResourcesDirectory: components.Count == 0 && !observation.ResiliencyLoaded,
            ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal),
            ComponentPathKeys: [],
            PrincipalReferences: [],
            ReceivingPolicySha256: configFile is null ? null : observation.InputDigests.GetValueOrDefault(configFile)
                ?? StrictTopologyYamlLoader.ComputeFileSha256Hex(configArg!),
            ResiliencyPolicySha256: resiliencySha256);

        return new TopologyProjection(
            SourceName: sourceName,
            ProfileId: "live-daprd-local",
            Posture: new ConflictGuardPosture(
                ConflictGuardMode: "live-local-redis-sidecar",
                GuardedInitRestorePosture: "live-sidecar-observation",
                DaprRuntimeVersion: observation.RuntimeVersion,
                DaprSdkVersion: "unmodeled-in-live-sidecar",
                AspireAppHostSdkVersion: "unmodeled-in-live-sidecar",
                AspireHostingDaprVersion: "unmodeled-in-live-sidecar",
                QualifiedComponentVersions: componentVersions),
            Workloads: [workload],
            Components: components,
            AclRules: [],
            Subscriptions: observation.LoadedSubscriptions,
            ResiliencyTargets: resiliencyTargets,
            LaneStatuses:
            [
                new ProviderLaneStatus(
                    LaneId: "local-live-daprd-runtime",
                    Provider: "state.redis+pubsub.redis",
                    Scope: "local-live-runtime",
                    State: LaneVerificationState.Verified,
                    Reason: "Captured local daprd metadata. Health and resiliency observations are per sidecar.",
                    OwnerStory: "5.8"),
            ],
            SourceFileDigests: new Dictionary<string, string>(StringComparer.Ordinal));
    }

    /// <summary>
    /// Writes a temporary strict <c>defaultAction: deny</c> Dapr <c>Configuration</c> YAML matching
    /// Story 5.17 exact receiver/caller/operation tuples for self-hosted ACL testing.
    /// </summary>
    /// <param name="directory">Temporary scratch directory.</param>
    /// <param name="fileName">Output YAML file name.</param>
    /// <param name="configName">Configuration <c>metadata.name</c>.</param>
    /// <param name="namespaceName">Isolated namespace matching sidecars' <c>NAMESPACE</c> env var.</param>
    /// <param name="policiesYaml">YAML block for <c>policies</c> (for example <c>[]</c> or caller entries).</param>
    /// <returns>The full path to the written YAML file.</returns>
    public static string WriteStrictDenyAclConfiguration(
        string directory,
        string fileName,
        string configName,
        string namespaceName,
        string policiesYaml)
    {
        string path = Path.Combine(directory, fileName);
        string yaml = $"""
            apiVersion: dapr.io/v1alpha1
            kind: Configuration
            metadata:
              name: {configName}
            spec:
              accessControl:
                defaultAction: deny
                trustDomain: "public"
                policies: {policiesYaml}
            """.Replace("{NS}", namespaceName, StringComparison.Ordinal);
        File.WriteAllText(path, yaml, Encoding.UTF8);
        return path;
    }

    /// <summary>Captures the receiving policy and every mounted YAML file by safe file identity.</summary>
    internal static IReadOnlyDictionary<string, string> CaptureInputDigests(IReadOnlyList<string> args)
    {
        SortedDictionary<string, string> digests = new(StringComparer.Ordinal);
        for (int i = 0; i + 1 < args.Count; i++)
        {
            if (args[i] == "--config")
            {
                Add(args[i + 1]);
            }
            else if (args[i] == "--resources-path")
            {
                foreach (string file in Directory.EnumerateFiles(args[i + 1], "*.yaml"))
                {
                    Add(file);
                }
            }
        }

        return digests;

        void Add(string path) => digests.Add(Path.GetFileName(path), StrictTopologyYamlLoader.ComputeFileSha256Hex(path));
    }

    /// <summary>Checks the full argument values independently against the requested launch.</summary>
    internal static void ValidateLaunch(
        IReadOnlyList<string> args, string appId, int httpPort, IReadOnlyList<string> resources,
        string? config, int? appPort, bool health, string? healthPath)
    {
        Check("--app-id", [appId]);
        Check("--dapr-http-port", [httpPort.ToString(CultureInfo.InvariantCulture)]);
        Check("--app-port", appPort is int port ? [port.ToString(CultureInfo.InvariantCulture)] : []);
        Check("--placement-host-address", [string.Empty]);
        Check("--scheduler-host-address", [string.Empty]);
        Check("--config", config is null ? [] : [config]);
        Check("--resources-path", resources);
        Check("--app-health-check-path", health && healthPath is not null ? [healthPath] : []);
        Check("--enable-app-health-check", health ? ["true"] : []);

        void Check(string flag, IReadOnlyList<string> expected)
        {
            List<string> observed = [];
            for (int i = 0; i < args.Count; i++)
            {
                if (args[i] == flag)
                {
                    observed.Add(flag == "--enable-app-health-check" ? "true" : i + 1 < args.Count ? args[i + 1] : "<missing>");
                }
                else if (args[i].StartsWith(flag + "=", StringComparison.Ordinal))
                {
                    observed.Add(args[i][(flag.Length + 1)..]);
                }
            }

            if (!observed.SequenceEqual(expected, StringComparer.Ordinal))
            {
                throw new InvalidDataException($"source=daprd, resource={appId}, field={flag}, expected=[{string.Join(",", expected)}], observed=[{string.Join(",", observed)}]");
            }
        }
    }

    private static string? GetFlagValue(IReadOnlyList<string> args, string flag)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
