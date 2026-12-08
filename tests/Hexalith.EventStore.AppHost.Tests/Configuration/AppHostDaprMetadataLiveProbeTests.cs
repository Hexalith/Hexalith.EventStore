using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>
/// Story 5.6 (R6 / R15): focused local <c>daprd</c> startup + <c>/v1.0/metadata</c> probe
/// proving that staged AppHost isolated directories load exact modeled component identities/types,
/// literal Redis pub/sub and state stores, resiliency policies, and zero ambient components.
/// </summary>
public sealed class AppHostDaprMetadataLiveProbeTests
{
    private static string DaprComponentsRoot => Path.Combine(
        RepositoryProjectPaths.GetRepositoryRoot(),
        "src",
        "Hexalith.EventStore.AppHost",
        "DaprComponents");

    [Fact]
    public async Task LiveDaprdMetadataProbe_StagedAppHostDirectories_MatchModeledComponentsAndResiliency()
    {
        string? daprdPath = ResolveDaprdExecutable();
        if (daprdPath is null || !IsTcpPortOpen("127.0.0.1", 6379))
        {
            Assert.Skip("Local daprd binary or localhost:6379 Redis is unavailable in this environment.");
            return;
        }

        using DaprResourceDirectory staged = DaprResourceDirectory.Create(
            DaprComponentPathResolver.ResolveCanonicalPath(DaprComponentsRoot, "statestore.yaml", "eventstore", "EventStore:StateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(DaprComponentsRoot, "operational-statestore.yaml", "eventstore", "EventStore:OperationalStateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(DaprComponentsRoot, "pubsub.yaml", "eventstore", "EventStore:PubSubComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(DaprComponentsRoot, "resiliency.yaml", "eventstore", "EventStore:ResiliencyConfigPath"),
            tenantsStateStoreSource: DaprComponentPathResolver.ResolveCanonicalPath(DaprComponentsRoot, "statestore-tenants.yaml", "tenants", "Tenants:StateStoreComponentPath"));

        // 1. eventstore sidecar: statestore + operational-statestore + pubsub + resiliency.
        (Dictionary<string, string> eventStoreComponents, string eventStoreLogs) = await ProbeSidecarAsync(
            daprdPath,
            "eventstore",
            [
                Path.GetDirectoryName(staged.StateStorePath)!,
                Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                Path.GetDirectoryName(staged.PubSubPath!)!,
                staged.ResiliencyResourcesPath!,
            ],
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        eventStoreComponents.Keys.Order(StringComparer.Ordinal).ShouldBe(
            ["operational-statestore", "pubsub", "statestore"]);
        eventStoreComponents["statestore"].ShouldBe("state.redis/v1");
        eventStoreComponents["operational-statestore"].ShouldBe("state.redis/v1");
        eventStoreComponents["pubsub"].ShouldBe("pubsub.redis/v1");
        eventStoreLogs.ShouldContain("Loading Resiliency configuration: resiliency", Case.Insensitive);
        eventStoreLogs.ShouldNotContain("no such host", Case.Insensitive);
        eventStoreLogs.ShouldNotContain("duplicate definition", Case.Insensitive);

        // 2. eventstore-admin sidecar: operational-statestore + resiliency ONLY (no statestore, no pubsub).
        (Dictionary<string, string> adminComponents, string adminLogs) = await ProbeSidecarAsync(
            daprdPath,
            "eventstore-admin",
            [
                Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                staged.ResiliencyResourcesPath!,
            ],
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        adminComponents.Keys.Order(StringComparer.Ordinal).ShouldBe(["operational-statestore"]);
        adminComponents["operational-statestore"].ShouldBe("state.redis/v1");
        adminLogs.ShouldContain("Loading Resiliency configuration: resiliency", Case.Insensitive);

        // 3. tenants sidecar: tenants-statestore + resiliency ONLY (no statestore, no pubsub).
        (Dictionary<string, string> tenantsComponents, string tenantsLogs) = await ProbeSidecarAsync(
            daprdPath,
            "tenants",
            [
                Path.GetDirectoryName(staged.TenantsStateStorePath!)!,
                staged.ResiliencyResourcesPath!,
            ],
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        tenantsComponents.Keys.Order(StringComparer.Ordinal).ShouldBe(["tenants-statestore"]);
        tenantsComponents["tenants-statestore"].ShouldBe("state.redis/v1");
        tenantsLogs.ShouldContain("Loading Resiliency configuration: resiliency", Case.Insensitive);

        // 4. Service-invocation-only sidecar with EmptyResourcesPath: ZERO components (no ~/.dapr/components fallback).
        (Dictionary<string, string> isolatedComponents, string isolatedLogs) = await ProbeSidecarAsync(
            daprdPath,
            "sample",
            [staged.EmptyResourcesPath],
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        isolatedComponents.ShouldBeEmpty();
        isolatedLogs.ShouldNotContain("Loading Resiliency configuration", Case.Insensitive);
    }

    private static async Task<(Dictionary<string, string> Components, string Logs)> ProbeSidecarAsync(
        string daprdPath,
        string appId,
        IReadOnlyList<string> resourcesPaths,
        CancellationToken cancellationToken)
    {
        int[] ports = AllocateDistinctEphemeralPorts(4);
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
        startInfo.ArgumentList.Add("--app-id");
        startInfo.ArgumentList.Add(appId);
        startInfo.ArgumentList.Add("--dapr-listen-addresses");
        startInfo.ArgumentList.Add("127.0.0.1");
        startInfo.ArgumentList.Add("--dapr-http-port");
        startInfo.ArgumentList.Add(httpPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--dapr-grpc-port");
        startInfo.ArgumentList.Add(grpcPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--dapr-internal-grpc-port");
        startInfo.ArgumentList.Add(internalGrpcPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--metrics-port");
        startInfo.ArgumentList.Add(metricsPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--enable-metrics=false");
        startInfo.ArgumentList.Add("--placement-host-address");
        startInfo.ArgumentList.Add(string.Empty);
        startInfo.ArgumentList.Add("--scheduler-host-address");
        startInfo.ArgumentList.Add(string.Empty);
        startInfo.ArgumentList.Add("--log-level");
        startInfo.ArgumentList.Add("info");
        foreach (string path in resourcesPaths)
        {
            startInfo.ArgumentList.Add("--resources-path");
            startInfo.ArgumentList.Add(path);
        }

        StringBuilder logBuilder = new();
        object logLock = new();
        using Process process = new() { StartInfo = startInfo };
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

        process.Start().ShouldBeTrue($"Failed to start daprd for '{appId}'.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(2) };
            string metadataUrl = $"http://127.0.0.1:{httpPort}/v1.0/metadata";
            DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            string? metadataJson = null;

            while (DateTimeOffset.UtcNow < deadline)
            {
                if (process.HasExited)
                {
                    string earlyLogs;
                    lock (logLock)
                    {
                        earlyLogs = logBuilder.ToString();
                    }

                    throw new InvalidOperationException(
                        $"daprd for '{appId}' exited prematurely with code {process.ExitCode}. Logs:{Environment.NewLine}{earlyLogs}");
                }

                try
                {
                    using HttpResponseMessage response = await client.GetAsync(metadataUrl, cancellationToken).ConfigureAwait(false);
                    if (response.IsSuccessStatusCode)
                    {
                        metadataJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                        break;
                    }
                }
                catch (HttpRequestException)
                {
                }
                catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                }

                await Task.Delay(150, cancellationToken).ConfigureAwait(false);
            }

            string capturedLogs;
            lock (logLock)
            {
                capturedLogs = logBuilder.ToString();
            }

            metadataJson.ShouldNotBeNull($"Timed out waiting for daprd /v1.0/metadata for '{appId}'. Logs:{Environment.NewLine}{capturedLogs}");

            using JsonDocument document = JsonDocument.Parse(metadataJson);
            Dictionary<string, string> components = new(StringComparer.Ordinal);
            if (document.RootElement.TryGetProperty("components", out JsonElement componentsElement)
                && componentsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in componentsElement.EnumerateArray())
                {
                    string name = item.GetProperty("name").GetString() ?? string.Empty;
                    string type = item.GetProperty("type").GetString() ?? string.Empty;
                    string version = item.GetProperty("version").GetString() ?? string.Empty;
                    components.ShouldNotContainKey(name, $"Duplicate component '{name}' reported by daprd for '{appId}'.");
                    components[name] = $"{type}/{version}";
                }
            }

            return (components, capturedLogs);
        }
        finally
        {
            if (!process.HasExited)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    _ = process.WaitForExit(3000);
                }
                catch (InvalidOperationException)
                {
                }
            }
        }
    }

    private static string? ResolveDaprdExecutable()
    {
        string homeDaprd = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".dapr",
            "bin",
            OperatingSystem.IsWindows() ? "daprd.exe" : "daprd");
        if (File.Exists(homeDaprd))
        {
            return homeDaprd;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            string executableName = OperatingSystem.IsWindows() ? "daprd.exe" : "daprd";
            foreach (string segment in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate = Path.Combine(segment, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static bool IsTcpPortOpen(string host, int port)
    {
        try
        {
            using CancellationTokenSource cts = new(TimeSpan.FromSeconds(1));
            using TcpClient client = new();
            client.ConnectAsync(host, port, cts.Token).GetAwaiter().GetResult();
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private static int[] AllocateDistinctEphemeralPorts(int count)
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
}
