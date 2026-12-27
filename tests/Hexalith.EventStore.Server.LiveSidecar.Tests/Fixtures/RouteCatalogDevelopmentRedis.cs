using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>Owns one isolated Redis backend on a random loopback port; no shared machine state is read, written or cleared.</summary>
internal sealed class RouteCatalogDevelopmentRedis : IAsyncDisposable
{
    // Reuses the existing published-compatibility Redis pin; no new version/profile authority.
    public const string Image = "redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf";
    private const string OwnerLabel = "hexalith.route-catalog-fixture";
    private readonly string _owner = UniqueIdHelper.GenerateSortableUniqueStringId().ToLowerInvariant();
    private string? _containerId;
    private RouteCatalogDocker? _docker;
    internal RouteCatalogDocker Docker => _docker ?? throw new InvalidOperationException("The local Docker endpoint has not been captured.");
    /// <summary>Gets the exact container identity checked before fixture cleanup.</summary>
    internal string ContainerId => _containerId ?? throw new InvalidOperationException("The owned Redis has not started.");
    public string Endpoint { get; private set; } = "";

    public async Task StartAsync(bool persistent = false)
    {
        _docker = await RouteCatalogDocker.CaptureAsync();
        string[] storage = !persistent && Environment.GetEnvironmentVariable("EVENTSTORE_DAPR_RUNTIME_PROFILE") == "1.19.1"
            ? ["--tmpfs", "/data"] : [];
        _containerId = (await RunAsync(["run", "--detach", "--rm", "--pull", "never", "--name", "catalog-redis-" + _owner,
            "--label", OwnerLabel + "=" + _owner, "--publish", "127.0.0.1::6379", .. storage, Image, "redis-server", "--save", "", "--appendonly", persistent ? "yes" : "no"])).Trim();
        await WaitForRedisAsync();
    }

    /// <summary>Restarts only this instance and resolves the new Docker port before returning.</summary>
    internal async Task RestartAsync()
    {
        using var inspection = JsonDocument.Parse(await RunAsync(["inspect", ContainerId]));
        RequireOwnership(inspection.RootElement[0]);
        await RunAsync(["restart", ContainerId]);
        await WaitForRedisAsync();
    }

    private async Task WaitForRedisAsync()
    {
        using var inspection = JsonDocument.Parse(await RunAsync(["inspect", ContainerId]));
        JsonElement owned = inspection.RootElement[0];
        RequireOwnership(owned);
        JsonElement binding = owned.GetProperty("NetworkSettings").GetProperty("Ports").GetProperty("6379/tcp")[0];
        if (binding.GetProperty("HostIp").GetString() != "127.0.0.1"
            || !int.TryParse(binding.GetProperty("HostPort").GetString(), out int port) || port <= 0)
            throw new InvalidOperationException("Catalog Redis must bind one owned random loopback port.");
        Endpoint = "127.0.0.1:" + port;
        for (int attempt = 0; attempt < 50; attempt++)
        {
            try
            {
                if ((await RunAsync(["exec", ContainerId, "redis-cli", "ping"])).Trim() == "PONG"
                    && await IsHostLoopbackRedisReadyAsync(port))
                {
                    return;
                }
            }
            catch (InvalidOperationException) { }
            await Task.Delay(100);
        }
        throw new InvalidOperationException("Owned catalog Redis did not become ready.");
    }

    private static async Task<bool> IsHostLoopbackRedisReadyAsync(int port)
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            NetworkStream stream = client.GetStream();
            await stream.WriteAsync("*1\r\n$4\r\nPING\r\n"u8.ToArray(), timeout.Token);
            byte[] buffer = new byte[16];
            int read = await stream.ReadAsync(buffer, timeout.Token);
            return read > 0 && Encoding.ASCII.GetString(buffer, 0, read).Contains("PONG", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_containerId is null) return;
        using var inspection = JsonDocument.Parse(await RunAsync(["inspect", ContainerId]));
        RequireOwnership(inspection.RootElement[0]);
        string container = _containerId;
        await RunAsync(["rm", "--force", container]);
        _containerId = null;
    }

    private void RequireOwnership(JsonElement container)
    {
        if (container.GetProperty("Id").GetString() != _containerId
            || container.GetProperty("Config").GetProperty("Labels").GetProperty(OwnerLabel).GetString() != _owner)
            throw new InvalidOperationException("Refusing to operate on a Redis container without this fixture's exact ownership identity.");
    }

    private Task<string> RunAsync(string[] arguments) => Docker.RunAsync(arguments);
}
