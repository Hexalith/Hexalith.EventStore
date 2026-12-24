using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Grpc.Net.Client;

using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>Attaches only to an independently approved and measured Development state sidecar.</summary>
internal sealed class RestrictedArchiveComponentFixture : IDisposable
{
    private readonly string _endpoint;
    private readonly CancellationTokenSource _deadline;

    private RestrictedArchiveComponentFixture(string endpoint, int ttl, DateTimeOffset expiry, CancellationToken token)
    {
        _endpoint = endpoint;
        _deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        _deadline.CancelAfter(expiry - DateTimeOffset.UtcNow);
        Options = Microsoft.Extensions.Options.Options.Create(new CommandStatusOptions { RestrictedArchives = true, TtlSeconds = ttl });
        Client = CreateClient();
    }

    /// <summary>Gets the approved state client.</summary>
    internal DaprClient Client { get; }

    /// <summary>Gets the approved state lifetime.</summary>
    internal IOptions<CommandStatusOptions> Options { get; }

    /// <summary>Gets the bounded operation token.</summary>
    internal CancellationToken Token => _deadline.Token;

    /// <summary>Checks two independent attestations over the exact same scope before any provider contact.</summary>
    internal static async Task<RestrictedArchiveComponentFixture> OpenAsync(CancellationToken token)
    {
        string? selected = Environment.GetEnvironmentVariable("HEXALITH_ARCHIVE_COMPONENT_RUN");
        if (!OperatingSystem.IsLinux() || !Guid.TryParseExact(selected, "N", out var run)
            || run == Guid.Empty || selected != run.ToString("N"))
            throw new InvalidOperationException("Run selection required.");

        // A protected operator service authenticates and checks the signed infrastructure
        // decision and a separate readback. The runner receives read-only projections only.
        string directory = $"/run/hexalith/archive/{selected}";
        var settings = new JsonDocumentOptions { AllowDuplicateProperties = false };
        using var approval = JsonDocument.Parse(await ReadProtectedAsync(directory, "infrastructure.json", token), settings);
        using var measurement = JsonDocument.Parse(await ReadProtectedAsync(directory, "measurement.json", token), settings);
        var decision = approval.RootElement;
        var scope = decision.GetProperty("scope");
        var observed = measurement.RootElement;
        if (decision.GetProperty("schemaVersion").GetInt32() != 1 || decision.GetProperty("purpose").GetString() != "infrastructure"
            || decision.GetProperty("disposition").GetString() != "APPROVED"
            || decision.GetProperty("allowedActions").EnumerateArray().Count(a => a.GetString() == "RestrictedArchiveComponentTests") != 1
            || decision.GetProperty("decisionId").GetGuid() == Guid.Empty || decision.GetProperty("runId").GetGuid() != run
            || observed.GetProperty("runId").GetGuid() != run
            || observed.GetProperty("decisionId").GetGuid() != decision.GetProperty("decisionId").GetGuid()
            || !JsonElement.DeepEquals(scope, observed.GetProperty("scope")))
            throw new InvalidOperationException("Unapproved component scope.");

        string appId = scope.GetProperty("appId").GetString()!;
        int ttl = scope.GetProperty("ttlSeconds").GetInt32();
        int port = scope.GetProperty("grpcPort").GetInt32();
        var from = decision.GetProperty("validFromUtc").GetDateTimeOffset();
        var expiry = decision.GetProperty("expiresAtUtc").GetDateTimeOffset();
        var measured = observed.GetProperty("measuredAtUtc").GetDateTimeOffset();
        string? runtime = scope.GetProperty("runtime").GetString();
        if (string.IsNullOrWhiteSpace(appId) || scope.GetProperty("environment").GetString() != "Development"
            || !scope.GetProperty("isolated").GetBoolean() || scope.GetProperty("stateScopeId").GetGuid() == Guid.Empty
            || from > measured || measured > DateTimeOffset.UtcNow || expiry <= DateTimeOffset.UtcNow.AddSeconds((double)ttl + 2)
            || ttl <= 0 || port is < 1 or > 65535
            || !Version.TryParse(runtime, out var version) || version.Build < 0
            || !IsDigest(scope, "configurationDigest") || !IsDigest(scope, "runtimeDigest") || !IsDigest(scope, "daprImageDigest") || !IsDigest(scope, "redisImageDigest"))
            throw new InvalidOperationException("Unapproved component scope.");

        byte[] component = await ReadProtectedAsync(directory, "statestore.json", token);
        using var config = JsonDocument.Parse(component, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var root = config.RootElement;
        var spec = root.GetProperty("spec");
        if (scope.GetProperty("configurationDigest").GetString() != "sha256:" + Convert.ToHexStringLower(SHA256.HashData(component))
            || root.GetProperty("kind").GetString() != "Component"
            || root.GetProperty("apiVersion").GetString() != "dapr.io/v1alpha1"
            || root.GetProperty("metadata").GetProperty("name").GetString() != "statestore"
            || spec.GetProperty("type").GetString() != "state.redis" || spec.GetProperty("version").GetString() != "v1"
            || spec.GetProperty("metadata").EnumerateArray().Count(m => m.GetProperty("name").GetString() == "redisHost") != 1
            || root.GetProperty("scopes").EnumerateArray().Select(e => e.GetString()).ToArray() is not [var only] || only != appId)
            throw new InvalidOperationException("Component binding mismatch.");

        var fixture = new RestrictedArchiveComponentFixture($"http://127.0.0.1:{port}", ttl, expiry, token);
        try
        {
            var live = await fixture.Client.GetMetadataAsync(fixture.Token);
            if (live.Id != appId || live.Extended["daprRuntimeVersion"] != runtime
                || live.Components.Where(c => c.Type.StartsWith("state.", StringComparison.Ordinal)).ToArray()
                    is not [{ Name: "statestore", Type: "state.redis", Version: "v1" }])
                throw new InvalidOperationException("Loaded component mismatch.");
            return fixture;
        }
        catch
        {
            fixture.Dispose();
            throw;
        }
    }

    /// <summary>Creates an isolated client for the selected endpoint with optional transport interruption.</summary>
    internal DaprClient CreateClient(HttpMessageHandler? transport = null)
        => new DaprClientBuilder().UseGrpcEndpoint(_endpoint)
            .UseGrpcChannelOptions(new GrpcChannelOptions
            {
                HttpHandler = transport ?? new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false },
                DisposeHttpClient = true,
            }).Build();

    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    private static Task<byte[]> ReadProtectedAsync(string directory, string name, CancellationToken token)
    {
        string path = Path.Combine(directory, name);
        const UnixFileMode writable = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        for (DirectoryInfo? parent = new(directory); parent is not null; parent = parent.Parent)
            if (!IndependentlyOwned(parent.FullName) || parent.LinkTarget is not null || (parent.UnixFileMode & writable) != 0)
                throw new InvalidOperationException("Untrusted operator directory.");
        var file = new FileInfo(path);
        if (!IndependentlyOwned(path) || file.LinkTarget is not null || (file.UnixFileMode & (writable | UnixFileMode.UserWrite)) != 0)
            throw new InvalidOperationException("Untrusted operator projection.");
        return File.ReadAllBytesAsync(path, token);
    }

    // Linux statx reports ownership even for read-only files whose owner could change the mode.
    private static bool IndependentlyOwned(string path)
    {
        const int currentDirectory = -100, noFollow = 0x100;
        const uint uid = 0x08;
        return Statx(currentDirectory, path, noFollow, uid, out var info) == 0
            && (info.Mask & uid) != 0 && info.Owner != EffectiveUser();
    }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct FileOwnership
    {
        [FieldOffset(0)] internal uint Mask;
        [FieldOffset(20)] internal uint Owner;
    }

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint EffectiveUser();

    [DllImport("libc", EntryPoint = "statx")]
    private static extern int Statx(int directory, [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        int flags, uint mask, out FileOwnership info);

    private static bool IsDigest(JsonElement scope, string field)
        => scope.GetProperty(field).GetString() is { Length: 71 } digest
            && digest.StartsWith("sha256:", StringComparison.Ordinal)
            && digest[7..].All(char.IsAsciiHexDigitLower) && digest[7..].Distinct().Count() > 1;

    /// <inheritdoc/>
    public void Dispose()
    {
        Client.Dispose();
        _deadline.Dispose();
    }
}
