using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Lightweight Redis-backed Dapr sidecar fixture for state-only live-sidecar test classes
/// that only require an isolated <c>AppId</c> and <c>DaprGrpcEndpoint</c>, allowing them to run
/// in parallel with <see cref="DaprTestContainerFixture"/> without mutating process-wide env vars.
/// </summary>
public sealed class DaprStateSidecarFixture : IAsyncLifetime
{
    private static readonly int RedisPort = DaprTestInfrastructurePorts.Read("EVENTSTORE_TEST_REDIS_PORT", 6379);
    private const int HealthTimeoutSeconds = 60;

    private Process? _daprProcess;
    private int _daprHttpPort;
    private int _daprGrpcPort;
    private int _daprInternalGrpcPort;
    private int _daprMetricsPort;
    private int _daprProfilePort;
    private string? _componentsDir;
    private string? _runtimeConfigurationPath;
    private readonly StringBuilder _daprStdout = new();
    private readonly StringBuilder _daprStderr = new();

    /// <summary>Gets the isolated Dapr application ID for this disposable fixture.</summary>
    public string AppId { get; init; } = $"eventstore-state-test-{Guid.NewGuid():N}";

    /// <summary>Gets the loopback Redis endpoint for tests with an owned backend.</summary>
    internal string RedisEndpoint { get; init; } = $"localhost:{RedisPort}";

    /// <summary>Gets the HTTP endpoint of the isolated Dapr sidecar.</summary>
    public string DaprHttpEndpoint => $"http://localhost:{_daprHttpPort}";

    /// <summary>Gets the gRPC endpoint of the isolated Dapr sidecar.</summary>
    public string DaprGrpcEndpoint => $"http://localhost:{_daprGrpcPort}";

    /// <summary>Throws if the isolated sidecar process exited unexpectedly.</summary>
    public void ThrowIfHostStopped()
    {
        if (_daprProcess is null || _daprProcess.HasExited)
        {
            throw new InvalidOperationException(
                $"The isolated state-only Dapr sidecar for '{AppId}' is not running.\n" +
                $"stdout:\n{GetCapturedStdout()}\nstderr:\n{GetCapturedStderr()}");
        }
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        int[] ports = GetAvailablePorts(5);
        _daprHttpPort = ports[0];
        _daprGrpcPort = ports[1];
        _daprInternalGrpcPort = ports[2];
        _daprMetricsPort = ports[3];
        _daprProfilePort = ports[4];

        try
        {
            _componentsDir = CreateComponentFiles();
            _runtimeConfigurationPath = DaprTestRuntimeConfiguration.Create(
                _componentsDir,
                Environment.GetEnvironmentVariable("EVENTSTORE_TEST_DAPR_HOT_RELOAD"));
            StartDaprSidecar();
            await WaitForDaprHealthAsync().ConfigureAwait(false);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_daprProcess is not null)
        {
            try
            {
                if (!_daprProcess.HasExited)
                {
                    _daprProcess.Kill(entireProcessTree: true);
                    await _daprProcess.WaitForExitAsync().ConfigureAwait(false);
                }
            }
            catch
            {
                // Best-effort process stop.
            }
            finally
            {
                _daprProcess.Dispose();
                _daprProcess = null;
            }
        }

        if (_componentsDir is not null && Directory.Exists(_componentsDir))
        {
            try
            {
                Directory.Delete(_componentsDir, recursive: true);
            }
            catch
            {
                // Best-effort temp cleanup.
            }
        }

        _componentsDir = null;
    }

    private string CreateComponentFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dapr-state-components-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(tempDir);

        string stateStoreYaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: statestore
            spec:
              type: state.redis
              version: v1
              metadata:
                - name: redisHost
                  value: "{{RedisEndpoint}}"
                - name: redisPassword
                  value: ""
                - name: actorStateStore
                  value: "false"
            scopes:
              - {{AppId}}
            """;

        File.WriteAllText(Path.Combine(tempDir, "statestore.yaml"), stateStoreYaml);
        return tempDir;
    }

    private void StartDaprSidecar()
    {
        string daprdPath = DaprTestContainerFixture.ResolveDaprdPath();
        var startInfo = new ProcessStartInfo
        {
            FileName = daprdPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--app-id");
        startInfo.ArgumentList.Add(AppId);
        startInfo.ArgumentList.Add("--dapr-http-port");
        startInfo.ArgumentList.Add(_daprHttpPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--dapr-grpc-port");
        startInfo.ArgumentList.Add(_daprGrpcPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--dapr-internal-grpc-port");
        startInfo.ArgumentList.Add(_daprInternalGrpcPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--metrics-port");
        startInfo.ArgumentList.Add(_daprMetricsPort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--profile-port");
        startInfo.ArgumentList.Add(_daprProfilePort.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--resources-path");
        startInfo.ArgumentList.Add(_componentsDir!);
        startInfo.ArgumentList.Add("--log-level");
        startInfo.ArgumentList.Add("warn");
        startInfo.ArgumentList.Add("--placement-host-address");
        startInfo.ArgumentList.Add(string.Empty);
        startInfo.ArgumentList.Add("--scheduler-host-address");
        startInfo.ArgumentList.Add(string.Empty);
        if (_runtimeConfigurationPath is not null)
        {
            startInfo.ArgumentList.Add("--config");
            startInfo.ArgumentList.Add(_runtimeConfigurationPath);
        }

        startInfo.Environment["NAMESPACE"] = AppId;

        _daprProcess = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true,
        };
        _daprProcess.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (_daprStdout)
                {
                    _ = _daprStdout.AppendLine(e.Data);
                }
            }
        };
        _daprProcess.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (_daprStderr)
                {
                    _ = _daprStderr.AppendLine(e.Data);
                }
            }
        };

        _ = _daprProcess.Start();
        _daprProcess.BeginOutputReadLine();
        _daprProcess.BeginErrorReadLine();
    }

    private async Task WaitForDaprHealthAsync()
    {
        using var httpClient = new HttpClient();
        string healthUrl = $"{DaprHttpEndpoint}/v1.0/healthz/outbound";
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(HealthTimeoutSeconds));

        while (!deadline.IsCancellationRequested)
        {
            if (_daprProcess?.HasExited == true)
            {
                throw new InvalidOperationException(
                    $"State-only daprd exited with code {_daprProcess.ExitCode} during health check.\n" +
                    $"stdout:\n{GetCapturedStdout()}\nstderr:\n{GetCapturedStderr()}");
            }

            try
            {
                using HttpResponseMessage response = await httpClient.GetAsync(healthUrl, deadline.Token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }

            await Task.Delay(200, deadline.Token).ConfigureAwait(false);
        }

        throw new InvalidOperationException(
            $"State-only Dapr sidecar did not become healthy within {HealthTimeoutSeconds} seconds.\n" +
            $"stdout:\n{GetCapturedStdout()}\nstderr:\n{GetCapturedStderr()}");
    }

    private string GetCapturedStdout()
    {
        lock (_daprStdout)
        {
            return _daprStdout.ToString();
        }
    }

    private string GetCapturedStderr()
    {
        lock (_daprStderr)
        {
            return _daprStderr.ToString();
        }
    }

    private static int[] GetAvailablePorts(int count)
    {
        var listeners = new List<TcpListener>(count);
        try
        {
            for (int i = 0; i < count; i++)
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                listeners.Add(listener);
            }

            return listeners.Select(static l => ((IPEndPoint)l.LocalEndpoint).Port).ToArray();
        }
        finally
        {
            foreach (TcpListener listener in listeners)
            {
                listener.Stop();
            }
        }
    }
}
