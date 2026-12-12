// Effective authority: eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9; base PF-02/section 10; amendment section 7.
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

using Dapr.Client;

namespace Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests;

/// <summary>
/// Lazily owns one assembly-shared PostgreSQL container, independent Dapr sidecar process, and
/// <see cref="DaprClient"/> while assigning each fixture class an isolated state component slot.
/// </summary>
internal static class PayloadProtectionSharedDaprRuntime
{
    private const string RetainedRuntimeVersion = "1.18.7";
    private const string HostedRuntimeVersion = "1.19.3";
    private const int ComponentSlotCount = 12;

    private static readonly SemaphoreSlim _gate = new(1, 1);

    private static OwnedPostgresContainer? _container;
    private static Process? _sidecar;
    private static Task<string>? _stdout;
    private static Task<string>? _stderr;
    private static string? _directory;
    private static DaprClient? _client;
    private static int _nextSlot;
    private static bool _initializationFailed;
    private static bool _disposed;

    /// <summary>
    /// Lazily starts the shared PostgreSQL container and Dapr sidecar on first demand and returns
    /// a fresh unqualified <see cref="DaprPayloadProtectionStateStore"/> bound to a unique component slot.
    /// </summary>
    /// <returns>An unqualified state store backed by the shared Dapr client with class-isolated state.</returns>
    internal static async ValueTask<DaprPayloadProtectionStateStore> AcquireStoreAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, nameof(PayloadProtectionSharedDaprRuntime));
            if (_initializationFailed)
            {
                throw new InvalidOperationException("The shared PF-02 runtime failed to initialize earlier.");
            }

            if (_client is null)
            {
                await InitializeCoreAsync().ConfigureAwait(false);
            }

            if (_nextSlot >= ComponentSlotCount)
            {
                throw new InvalidOperationException($"The shared PF-02 runtime supports at most {ComponentSlotCount} isolated state store fixtures.");
            }

            string storeName = $"statestore-{_nextSlot++}";
            return new DaprPayloadProtectionStateStore(_client!, storeName);
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <summary>
    /// Disposes the shared PostgreSQL container, Dapr sidecar, client, and temporary component directory
    /// once at assembly teardown; performs zero Docker work if the runtime was never initialized.
    /// </summary>
    /// <returns>A task representing the asynchronous teardown.</returns>
    internal static async ValueTask DisposeSharedAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _disposed = true;
            await DisposeResourcesAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    private static async ValueTask InitializeCoreAsync()
    {
        try
        {
            string identity = "pp-lifecycle-" + Guid.NewGuid().ToString("N");
            string password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            _ = await RunAsync("docker", ["image", "inspect", "--format", "{{.RepoDigests}}", PayloadProtectionDaprFixture.PostgresImage]).ConfigureAwait(false);
            _container = new OwnedPostgresContainer(identity);
            int postgresPort = await _container.StartAsync(password).ConfigureAwait(false);
            int[] ports = Ports(4);
            _directory = Path.Combine(Path.GetTempPath(), identity);
            _ = Directory.CreateDirectory(_directory);

            for (int slot = 0; slot < ComponentSlotCount; slot++)
            {
                string component = $"""
                    apiVersion: dapr.io/v1alpha1
                    kind: Component
                    metadata:
                      name: statestore-{slot}
                    spec:
                      type: state.postgresql
                      version: v2
                      metadata:
                        - name: connectionString
                          value: "host=127.0.0.1 port={postgresPort} user=postgres password={password} dbname=postgres sslmode=disable pool_max_conns=4"
                        - name: tableName
                          value: "pp_state_{slot}"
                        - name: metadataTableName
                          value: "pp_meta_{slot}"
                        - name: timeout
                          value: "10s"
                        - name: keyPrefix
                          value: "name"
                    """;
                await File.WriteAllTextAsync(Path.Combine(_directory, $"statestore-{slot}.yaml"), component).ConfigureAwait(false);
            }

            await WaitPostgresAsync(identity).ConfigureAwait(false);
            string daprd = Environment.GetEnvironmentVariable("EVENTSTORE_PAYLOAD_DAPRD")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dapr", "bin", OperatingSystem.IsWindows() ? "daprd.exe" : "daprd");
            string expectedVersion = Environment.GetEnvironmentVariable("DAPR_RUNTIME_VERSION") ?? RetainedRuntimeVersion;
            if (expectedVersion is not (RetainedRuntimeVersion or HostedRuntimeVersion))
            {
                throw new InvalidOperationException("PF-02 received an unsupported Dapr runtime selection.");
            }

            string version = await RunAsync(daprd, ["--version"]).ConfigureAwait(false);
            if (!string.Equals(version.Trim(), expectedVersion, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"PF-02 requires the selected Dapr runtime {expectedVersion}.");
            }

            _sidecar = PayloadProtectionDaprFixture.Start(daprd, [
                "--app-id", identity,
                "--resources-path", _directory,
                "--dapr-http-port", ports[0].ToString(CultureInfo.InvariantCulture),
                "--dapr-grpc-port", ports[1].ToString(CultureInfo.InvariantCulture),
                "--dapr-internal-grpc-port", ports[2].ToString(CultureInfo.InvariantCulture),
                "--metrics-port", ports[3].ToString(CultureInfo.InvariantCulture),
                "--log-level", "warn",
            ]);
            _stdout = _sidecar.StandardOutput.ReadToEndAsync();
            _stderr = _sidecar.StandardError.ReadToEndAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            using var http = new HttpClient();
            while (true)
            {
                deadline.Token.ThrowIfCancellationRequested();
                if (_sidecar.HasExited)
                {
                    throw new InvalidOperationException("The isolated PF-02 sidecar exited before readiness.");
                }

                try
                {
                    using HttpResponseMessage response = await http.GetAsync(
                        $"http://127.0.0.1:{ports[0]}/v1.0/healthz/outbound",
                        deadline.Token).ConfigureAwait(false);
                    if (response.IsSuccessStatusCode)
                    {
                        break;
                    }
                }
                catch (HttpRequestException)
                {
                }

                await Task.Delay(200, deadline.Token).ConfigureAwait(false);
            }

            _client = new DaprClientBuilder().UseGrpcEndpoint($"http://127.0.0.1:{ports[1]}").Build();
        }
        catch
        {
            _initializationFailed = true;
            try
            {
                await DisposeResourcesAsync().ConfigureAwait(false);
            }
            catch (InvalidOperationException cleanupFailure)
            {
                // CleanupAsync reports only bounded step indexes, never private fixture details.
                Console.Error.WriteLine(cleanupFailure.Message);
            }

            throw;
        }
    }

    private static async ValueTask DisposeResourcesAsync()
    {
        if (_client is null && _sidecar is null && _container is null && _directory is null)
        {
            return;
        }

        OwnedPostgresContainer? container = _container;
        _container = null;
        string? directory = _directory;
        _directory = null;

        await PayloadProtectionDaprFixture.CleanupAsync([
            () =>
            {
                _client?.Dispose();
                _client = null;
                return ValueTask.CompletedTask;
            },
            async () =>
            {
                Process? sidecar = _sidecar;
                if (sidecar is null)
                {
                    return;
                }

                try
                {
                    await PayloadProtectionDaprFixture.CleanupAsync([
                        async () =>
                        {
                            if (!sidecar.HasExited)
                            {
                                sidecar.Kill(entireProcessTree: true);
                            }

                            await sidecar.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                        },
                        async () =>
                        {
                            if (_stdout is not null)
                            {
                                _ = await _stdout.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                            }
                        },
                        async () =>
                        {
                            if (_stderr is not null)
                            {
                                _ = await _stderr.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                            }
                        },
                    ]).ConfigureAwait(false);
                }
                finally
                {
                    sidecar.Dispose();
                    _sidecar = null;
                    _stdout = null;
                    _stderr = null;
                }
            },
            () => container is not null ? container.CleanupAsync() : ValueTask.CompletedTask,
            () =>
            {
                if (directory is not null && Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }

                return ValueTask.CompletedTask;
            },
        ]).ConfigureAwait(false);
    }

    private static async Task WaitPostgresAsync(string identity)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        while (true)
        {
            deadline.Token.ThrowIfCancellationRequested();
            // The bootstrap server can accept Unix-socket checks before the final TCP listener starts.
            try
            {
                _ = await RunAsync("docker", ["exec", identity, "pg_isready", "-h", "127.0.0.1", "-U", "postgres"]).ConfigureAwait(false);
                return;
            }
            catch (InvalidOperationException)
            {
            }

            await Task.Delay(200, deadline.Token).ConfigureAwait(false);
        }
    }

    private static async Task<string> RunAsync(string command, string[] arguments, string? postgresPassword = null)
    {
        using Process process = PayloadProtectionDaprFixture.Start(command, arguments, postgresPassword);
        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            await process.WaitForExitAsync(deadline.Token).ConfigureAwait(false);
        }
        catch
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            throw;
        }

        string output = await stdout.ConfigureAwait(false);
        string error = await stderr.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"A required PF-02 process failed with exit {process.ExitCode}; stderrSha256={Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(error)))}.");
        }

        return output;
    }

    private static int[] Ports(int count)
    {
        var sockets = new List<TcpListener>();
        try
        {
            for (int i = 0; i < count; i++)
            {
                var socket = new TcpListener(IPAddress.Loopback, 0);
                socket.Start();
                sockets.Add(socket);
            }

            return sockets.Select(s => ((IPEndPoint)s.LocalEndpoint).Port).ToArray();
        }
        finally
        {
            foreach (TcpListener socket in sockets)
            {
                socket.Stop();
            }
        }
    }
}
