using System.Reflection;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Owns one real EventStore process and its independent Dapr sidecar for the qualification fixture.</summary>
public sealed class SignalRDaprDistributionNode : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> _applicationLog = new();
    private readonly ConcurrentQueue<string> _sidecarLog = new();
    private Process? _application;
    private Process? _sidecar;
    private ProcessStartInfo? _applicationStartInfo;

    /// <summary>Initializes one isolated process pair.</summary>
    public SignalRDaprDistributionNode(string name)
    {
        Name = name;
        string? selectedRuntime = Environment.GetEnvironmentVariable("HEXALITH_STORY_2_13_DAPRD_PATH");
        SidecarExecutablePath = string.IsNullOrWhiteSpace(selectedRuntime)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dapr", "bin", "daprd")
            : Path.IsPathFullyQualified(selectedRuntime)
                ? selectedRuntime
                : throw new ArgumentException("The fixture-only Dapr runtime selection must be an absolute path.");
        SidecarExecutableSha256 = HashSidecarExecutable();
        AppPort = ReservePort();
        DaprHttpPort = ReservePort();
        DaprGrpcPort = ReservePort();
        DaprInternalGrpcPort = ReservePort();
        MetricsPort = ReservePort();
        ProfilePort = ReservePort();
        AppChannelToken = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    }

    /// <summary>Gets the fixture-local node label.</summary>
    public string Name { get; }

    /// <summary>Gets the explicitly selected fixture runtime, or the installed runtime when no selection is supplied.</summary>
    public string SidecarExecutablePath { get; }

    /// <summary>Gets the selected runtime hash, which must remain unchanged before startup.</summary>
    public string SidecarExecutableSha256 { get; }

    /// <summary>Gets the application HTTP port.</summary>
    public int AppPort { get; }

    /// <summary>Gets the sidecar HTTP port.</summary>
    public int DaprHttpPort { get; }

    /// <summary>Gets the sidecar gRPC port.</summary>
    public int DaprGrpcPort { get; }

    /// <summary>Gets the sidecar internal gRPC port.</summary>
    public int DaprInternalGrpcPort { get; }

    /// <summary>Gets the sidecar metrics port.</summary>
    public int MetricsPort { get; }

    /// <summary>Gets the sidecar profile port.</summary>
    public int ProfilePort { get; }

    /// <summary>Gets the application-channel secret, shared only with this node's sidecar.</summary>
    public string AppChannelToken { get; }

    /// <summary>Gets the application HTTP endpoint.</summary>
    public Uri AppEndpoint => new($"http://127.0.0.1:{AppPort}");

    /// <summary>Gets the sidecar HTTP endpoint.</summary>
    public Uri DaprHttpEndpoint => new($"http://127.0.0.1:{DaprHttpPort}");

    /// <summary>Gets the sidecar gRPC endpoint.</summary>
    public string DaprGrpcEndpoint => $"http://127.0.0.1:{DaprGrpcPort}";

    /// <summary>Gets the application process ID after startup.</summary>
    public int ApplicationProcessId => _application?.Id ?? throw new InvalidOperationException("Application has not started.");

    /// <summary>Gets the sidecar process ID after startup.</summary>
    public int SidecarProcessId => _sidecar?.Id ?? throw new InvalidOperationException("Sidecar has not started.");

    /// <summary>Starts the product host and then its own sidecar.</summary>
    public async Task StartAsync(
        string repositoryRoot,
        string componentsPath,
        CancellationToken cancellationToken)
    {
        string configuration = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";
        string assembly = Path.Combine(repositoryRoot, "src", "Hexalith.EventStore", "bin", configuration, "net11.0", "Hexalith.EventStore.dll");
        if (!File.Exists(assembly))
        {
            throw new FileNotFoundException($"Build the IntegrationTests project in {configuration} before running this proof.", assembly);
        }

        var application = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(assembly)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        application.ArgumentList.Add("exec");
        application.ArgumentList.Add(assembly);
        application.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        application.Environment["DOTNET_ENVIRONMENT"] = "Development";
        application.Environment["ASPNETCORE_URLS"] = AppEndpoint.ToString();
        application.Environment["DAPR_APP_ID"] = "eventstore";
        application.Environment["DAPR_HTTP_PORT"] = DaprHttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        application.Environment["DAPR_GRPC_PORT"] = DaprGrpcPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        application.Environment["DAPR_HTTP_ENDPOINT"] = DaprHttpEndpoint.ToString();
        application.Environment["DAPR_GRPC_ENDPOINT"] = DaprGrpcEndpoint;
        application.Environment["APP_API_TOKEN"] = AppChannelToken;
        application.Environment["EnableKeycloak"] = "false";
        application.Environment["Authentication__JwtBearer__Authority"] = string.Empty;
        application.Environment["Authentication__JwtBearer__Issuer"] = Helpers.TestJwtTokenGenerator.Issuer;
        application.Environment["Authentication__JwtBearer__Audience"] = Helpers.TestJwtTokenGenerator.Audience;
        application.Environment["Authentication__JwtBearer__AllowedAlgorithms__0"] = "HS256";
        application.Environment["Authentication__JwtBearer__SigningKey"] = Helpers.TestJwtTokenGenerator.SigningKey;
        application.Environment["Authentication__JwtBearer__RequireHttpsMetadata"] = "false";
        application.Environment["Authentication__JwtBearer__AllowInsecureSymmetricKey"] = "true";
        application.Environment["EventStore__SignalR__Enabled"] = "true";
        application.Environment["EventStore__SignalR__RuntimeProof__Enabled"] = "true";
        application.Environment["EventStore__OpenApi__Enabled"] = "false";
        application.Environment["Logging__LogLevel__Default"] = "Information";
        application.Environment["Logging__LogLevel__Hexalith.EventStore.Controllers.ProjectionNotificationController"] = "Debug";
        application.Environment["Logging__LogLevel__Hexalith.EventStore.Server.Actors.ETagActor"] = "Debug";
        _ = application.Environment.Remove("EVENTSTORE_SIGNALR_REDIS");
        _ = application.Environment.Remove("EventStore__SignalR__BackplaneRedisConnectionString");
        _applicationStartInfo = application;
        _application = StartCapturedProcess(application, _applicationLog);

        await StartSidecarAsync(componentsPath, cancellationToken).ConfigureAwait(false);
        await WaitForHealthyAsync(AppEndpoint, "/alive", _application, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Restarts just the owned SignalR host, leaving its Dapr sidecar and network identity alone.</summary>
    internal async Task RestartApplicationAsync(CancellationToken cancellationToken)
    {
        ProcessStartInfo startInfo = _applicationStartInfo ?? throw new InvalidOperationException("The fixture host was not started.");
        await StopProcessAsync(_application).ConfigureAwait(false);
        _application = null;
        _application = StartCapturedProcess(startInfo, _applicationLog);
        await WaitForHealthyAsync(AppEndpoint, "/alive", _application, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Waits for the owned sidecar to report that the exact event was dropped after a callback 404.</summary>
    internal async Task WaitForRetiredDeliveryAsync(string eventId, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            while (!_sidecarLog.Any(line => line.Contains($"pub/sub event {eventId}:", StringComparison.Ordinal)
                && line.Contains("non-retriable error", StringComparison.OrdinalIgnoreCase)
                && line.Contains("status code returned: 404", StringComparison.Ordinal)))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{Name} did not report a non-retryable callback 404 for event {eventId}. {SnapshotDiagnostics()}");
        }
    }

    /// <summary>Stops this node's sidecar so the test can exercise outage and recovery.</summary>
    private async Task StopSidecarAsync()
    {
        await StopProcessAsync(_sidecar).ConfigureAwait(false);
        _sidecar = null;
    }

    /// <summary>Stops the owned replica and sidecar, and discards their process handles.</summary>
    internal async Task StopAsync()
    {
        await StopSidecarAsync().ConfigureAwait(false);
        await StopProcessAsync(_application).ConfigureAwait(false);
        _application = null;
    }

    private async Task StartSidecarAsync(string componentsPath, CancellationToken cancellationToken)
    {
        if (!string.Equals(HashSidecarExecutable(), SidecarExecutableSha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The selected fixture runtime changed after its identity was captured.");
        }

        var sidecar = new ProcessStartInfo(SidecarExecutablePath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        string[] arguments = [
            "--app-id", "eventstore",
            "--app-port", AppPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--app-protocol", "http",
            "--app-channel-address", "127.0.0.1",
            "--dapr-http-port", DaprHttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--dapr-grpc-port", DaprGrpcPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--dapr-internal-grpc-port", DaprInternalGrpcPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--metrics-port", MetricsPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--profile-port", ProfilePort.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "--resources-path", componentsPath,
            "--placement-host-address", $"127.0.0.1:{ReadLoopbackPort("EVENTSTORE_TEST_PLACEMENT_PORT", 50005)}",
            "--scheduler-host-address", $"127.0.0.1:{ReadLoopbackPort("EVENTSTORE_TEST_SCHEDULER_PORT", 50006)}",
            "--log-level", "debug",
        ];
        foreach (string argument in arguments)
        {
            sidecar.ArgumentList.Add(argument);
        }

        sidecar.Environment["APP_API_TOKEN"] = AppChannelToken;
        _sidecar = StartCapturedProcess(sidecar, _sidecarLog);
        try
        {
            await WaitForHealthyAsync(DaprHttpEndpoint, "/v1.0/healthz", _sidecar, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"{Name} sidecar failed to start. {SnapshotDiagnostics()}", exception);
        }
    }

    /// <summary>Returns bounded diagnostics without credentials.</summary>
    public string SnapshotDiagnostics()
    {
        string combined = string.Join('\n', _applicationLog.Concat(_sidecarLog)
            .Where(static line => line.Contains("/projections/changed", StringComparison.OrdinalIgnoreCase)
                || line.Contains("projection change notification", StringComparison.OrdinalIgnoreCase)
                || line.Contains("SignalR broadcast", StringComparison.OrdinalIgnoreCase)
                || line.Contains("detail", StringComparison.OrdinalIgnoreCase)
                || line.Contains("subscribed to the following topics", StringComparison.OrdinalIgnoreCase)
                || line.Contains("error", StringComparison.OrdinalIgnoreCase))
            .TakeLast(40));
        return combined.Replace(AppChannelToken, "[redacted]", StringComparison.Ordinal)
            .Replace(Helpers.TestJwtTokenGenerator.SigningKey, "[redacted]", StringComparison.Ordinal);
    }

    /// <summary>Returns bounded captured process logs with test keys and JWT credentials removed.</summary>
    public string SnapshotRedactedLogs()
    {
        string combined = string.Join('\n', _applicationLog.Concat(_sidecarLog))
            .Replace(AppChannelToken, "[redacted]", StringComparison.Ordinal)
            .Replace(Helpers.TestJwtTokenGenerator.SigningKey, "[redacted]", StringComparison.Ordinal);
        return Regex.Replace(combined, @"\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\b", "[redacted-jwt]") + "\n";
    }

    /// <summary>Reads value-free runtime/component/subscription identities through the Dapr metadata API.</summary>
    public async Task<JsonElement> GetRuntimeMetadataAsync(CancellationToken cancellationToken)
    {
        using var client = new HttpClient { BaseAddress = DaprHttpEndpoint, Timeout = TimeSpan.FromSeconds(5) };
        string json = await client.GetStringAsync("/v1.0/metadata", cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        JsonElement[] subscriptions = root.TryGetProperty("subscriptions", out JsonElement subscriptionList)
            && subscriptionList.ValueKind != JsonValueKind.Null ? subscriptionList.EnumerateArray().ToArray() : [];
        return JsonSerializer.SerializeToElement(new
        {
            id = root.GetProperty("id").GetString(),
            runtimeVersion = root.GetProperty("runtimeVersion").GetString(),
            actorRuntime = root.TryGetProperty("actorRuntime", out JsonElement actorRuntime) ? actorRuntime : (JsonElement?)null,
            actors = root.TryGetProperty("actors", out JsonElement actors) ? actors : (JsonElement?)null,
            components = root.GetProperty("components").EnumerateArray().Select(component => new
            {
                name = component.GetProperty("name").GetString(),
                type = component.GetProperty("type").GetString(),
                version = component.GetProperty("version").GetString(),
            }).ToArray(),
            subscriptions = subscriptions.Select(subscription => new
            {
                pubsubname = subscription.GetProperty("pubsubname").GetString(),
                topic = subscription.GetProperty("topic").GetString(),
                type = subscription.GetProperty("type").GetString(),
            }).ToArray(),
        });
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    /// <summary>Reads one explicit, validated loopback port or the disposable fixture's default.</summary>
    internal static int ReadLoopbackPort(string variableName, int defaultPort)
    {
        string? value = Environment.GetEnvironmentVariable(variableName);
        if (value is null)
        {
            return defaultPort;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port is >= 1 and <= 65_535
            ? port
            : throw new InvalidOperationException($"{variableName} must name a loopback port between 1 and 65535.");
    }

    private string HashSidecarExecutable()
    {
        if (!File.Exists(SidecarExecutablePath))
        {
            throw new FileNotFoundException("The selected Dapr runtime is required; fixture selection never falls back.", SidecarExecutablePath);
        }

        using FileStream executable = File.OpenRead(SidecarExecutablePath);
        return Convert.ToHexStringLower(SHA256.HashData(executable));
    }

    private static int ReservePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static Process StartCapturedProcess(ProcessStartInfo info, ConcurrentQueue<string> log)
    {
        Process process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {info.FileName}.");
        int processId = process.Id;
        process.OutputDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                log.Enqueue($"{DateTimeOffset.UtcNow:O} pid={processId} {args.Data}");
                TrimLog(log);
            }
        };
        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is not null)
            {
                log.Enqueue($"{DateTimeOffset.UtcNow:O} pid={processId} {args.Data}");
                TrimLog(log);
            }
        };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static void TrimLog(ConcurrentQueue<string> log)
    {
        while (log.Count > 2_000)
        {
            _ = log.TryDequeue(out _);
        }
    }

    private static async Task WaitForHealthyAsync(Uri endpoint, string path, Process? process, CancellationToken cancellationToken)
    {
        using var client = new HttpClient { BaseAddress = endpoint, Timeout = TimeSpan.FromSeconds(2) };
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (process?.HasExited == true)
            {
                throw new InvalidOperationException($"Process {process.Id} exited with code {process.ExitCode} before health.");
            }

            try
            {
                using HttpResponseMessage response = await client.GetAsync(path, cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
            }

            await Task.Delay(250, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException($"Process at {endpoint} did not become healthy within 60 seconds.");
    }

    private static async Task StopProcessAsync(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            }
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            process.Dispose();
        }
    }
}
