using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>
/// Isolates provider network faults to the qualification sidecars without stopping the shared Redis service.
/// It forwards opaque bytes on loopback only and never interprets or retains the provider protocol.
/// </summary>
public sealed class SignalRDaprNetworkFaultProxy : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<long, (TcpClient Incoming, TcpClient Outgoing)> _connections = new();
    private readonly ConcurrentDictionary<long, Task> _forwarders = new();
    private readonly Task _accepting;
    private readonly int _redisPort;
    private long _nextId;
    private long _rejected;
    private long _disconnected;
    private long _blackholedBytes;
    private int _blocked;
    private int _blackholed;

    /// <summary>Starts a transparent test-only route to the existing loopback Redis service.</summary>
    /// <param name="redisPort">The fixture Redis provider port.</param>
    public SignalRDaprNetworkFaultProxy(int redisPort)
    {
        _redisPort = redisPort;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = AcceptAsync();
    }

    /// <summary>Gets the isolated loopback port used in the disposable Dapr component files.</summary>
    public int Port { get; }

    /// <summary>Gets the number of connections actively forwarded to the existing provider.</summary>
    public int ActiveConnections => _connections.Count;

    /// <summary>Gets the number of new connections refused during the network fault.</summary>
    public long RejectedConnections => Interlocked.Read(ref _rejected);

    /// <summary>Gets the number of established connections severed by the fault.</summary>
    public long DisconnectedConnections => Interlocked.Read(ref _disconnected);

    /// <summary>Gets the number of opaque bytes discarded during the silent network fault.</summary>
    public long BlackholedBytes => Interlocked.Read(ref _blackholedBytes);

    /// <summary>Severs this fixture's active provider connections and refuses reconnects.</summary>
    public async Task BlockAsync(CancellationToken cancellationToken)
    {
        Interlocked.Exchange(ref _blocked, 1);
        foreach ((TcpClient incoming, TcpClient outgoing) in _connections.Values)
        {
            Reset(incoming);
            outgoing.Dispose();
            Interlocked.Increment(ref _disconnected);
        }

        await Task.WhenAll(_forwarders.Values).WaitAsync(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Silently discards traffic in both directions while retaining TCP connections and accepting reconnects.</summary>
    public void Blackhole() => Interlocked.Exchange(ref _blackholed, 1);

    /// <summary>Restores this fixture's provider route; it does not restart either application or sidecar.</summary>
    public void Restore()
    {
        Interlocked.Exchange(ref _blackholed, 0);
        Interlocked.Exchange(ref _blocked, 0);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        foreach ((TcpClient incoming, TcpClient outgoing) in _connections.Values)
        {
            incoming.Dispose();
            outgoing.Dispose();
        }

        await _accepting.ConfigureAwait(false);
        await Task.WhenAll(_forwarders.Values).WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        _stopping.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stopping.IsCancellationRequested)
            {
                TcpClient incoming = await _listener.AcceptTcpClientAsync(_stopping.Token).ConfigureAwait(false);
                if (Volatile.Read(ref _blocked) != 0)
                {
                    Interlocked.Increment(ref _rejected);
                    Reset(incoming);
                    continue;
                }

                long id = Interlocked.Increment(ref _nextId);
                _forwarders[id] = ForwardAsync(id, incoming);
            }
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
        }
        catch (SocketException) when (_stopping.IsCancellationRequested)
        {
        }
    }

    private async Task ForwardAsync(long id, TcpClient incoming)
    {
        using (incoming)
        using (var outgoing = new TcpClient())
        {
            _connections[id] = (incoming, outgoing);
            try
            {
                // Recheck after registration so a concurrent fault cannot leave a live bypass.
                if (Volatile.Read(ref _blocked) != 0 || _stopping.IsCancellationRequested)
                {
                    if (Volatile.Read(ref _blocked) != 0)
                    {
                        Interlocked.Increment(ref _rejected);
                        Reset(incoming);
                    }

                    return;
                }

                await outgoing.ConnectAsync(IPAddress.Loopback, _redisPort, _stopping.Token).ConfigureAwait(false);
                NetworkStream source = incoming.GetStream();
                NetworkStream target = outgoing.GetStream();
                Task upload = ForwardOpaqueBytesAsync(source, target);
                Task download = ForwardOpaqueBytesAsync(target, source);
                await Task.WhenAny(upload, download).ConfigureAwait(false);
                incoming.Dispose();
                outgoing.Dispose();
                await Task.WhenAll(upload, download).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
                // Closing either end is the deliberately injected network fault.
            }
            finally
            {
                _connections.TryRemove(id, out _);
            }
        }
    }

    private static void Reset(TcpClient connection)
    {
        try
        {
            // Abort the sidecar-facing socket instead of sending a graceful TCP FIN.
            if (connection.Client is { } socket)
            {
                socket.LingerState = new LingerOption(enable: true, seconds: 0);
            }
        }
        catch (Exception exception) when (exception is ObjectDisposedException or SocketException)
        {
            // The forwarder can close the socket while the fault is being applied.
        }
        finally
        {
            connection.Dispose();
        }
    }

    private async Task ForwardOpaqueBytesAsync(NetworkStream source, NetworkStream target)
    {
        byte[] buffer = new byte[16_384];
        while (true)
        {
            int count = await source.ReadAsync(buffer, _stopping.Token).ConfigureAwait(false);
            if (count == 0)
            {
                return;
            }

            if (Volatile.Read(ref _blackholed) != 0)
            {
                Interlocked.Add(ref _blackholedBytes, count);
                continue;
            }

            await target.WriteAsync(buffer.AsMemory(0, count), _stopping.Token).ConfigureAwait(false);
        }
    }
}
