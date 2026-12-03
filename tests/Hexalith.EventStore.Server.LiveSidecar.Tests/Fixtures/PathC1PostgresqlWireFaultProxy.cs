using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Hexalith.EventStore.Server.Actors;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Loopback PostgreSQL v3 TCP wire-fault proxy for Story 4.16 Path C1 live AC6 tests.
/// Relays all PostgreSQL traffic transparently when disarmed, and supports deterministic
/// one-shot post-commit acknowledgement loss (TCP RST before <c>CommandComplete "COMMIT"</c>)
/// plus optional subsequent readback drops scoped to a single <c>targetActorId</c>.
/// </summary>
public sealed class PathC1PostgresqlWireFaultProxy : IAsyncDisposable
{
    private const int ModeDisarmed = 0;
    private const int ModeArmedCommitAckDrop = 1;
    private const int ModeDroppingReadbacks = 2;

    private const int SslRequestCode = 80877103;
    private const int GssEncRequestCode = 80877104;
    private const int CancelRequestCode = 80877102;
    private const int MaxFrameBytes = 64 * 1024 * 1024;

    private static readonly byte[] CommitTagBytes = "COMMIT\0"u8.ToArray();

    private readonly int _upstreamPort;
    private readonly Lock _stateLock = new();
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly ConcurrentDictionary<int, Task> _activeConnections = new();
    private readonly ConcurrentDictionary<TcpClient, byte> _activeSockets = new();

    private TcpListener? _listener;
    private Task? _acceptLoopTask;
    private int _nextConnectionId;
    private int _disposed;

    private int _mode = ModeDisarmed;
    private bool _dropReadbacksAfterCommitAckDrop;
    private long _armGeneration;
    private byte[]? _targetActorBytes;
    private byte[]? _targetEventMarkerBytes;
    private byte[]? _targetWitnessMarkerBytes;
    private int _commitAckDropsInjected;
    private int _readbackDropsInjected;

    /// <summary>Initializes a loopback PostgreSQL v3 wire-fault proxy targeting a local PostgreSQL port.</summary>
    /// <param name="upstreamPort">The local TCP port where PostgreSQL is listening.</param>
    public PathC1PostgresqlWireFaultProxy(int upstreamPort)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(upstreamPort, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(upstreamPort, 65535);
        _upstreamPort = upstreamPort;
    }

    /// <summary>Gets the loopback TCP port this proxy is listening on.</summary>
    public int ListenPort { get; private set; }

    /// <summary>Gets the number of post-commit <c>COMMIT</c>-ack RST faults injected since the last reset.</summary>
    public int CommitAckDropsInjected
    {
        get
        {
            lock (_stateLock)
            {
                return _commitAckDropsInjected;
            }
        }
    }

    /// <summary>Gets the number of post-fault readback RST faults injected since the last reset.</summary>
    public int ReadbackDropsInjected
    {
        get
        {
            lock (_stateLock)
            {
                return _readbackDropsInjected;
            }
        }
    }

    /// <summary>Gets the total number of wire faults injected since the last reset.</summary>
    public int TotalFaultsInjected
    {
        get
        {
            lock (_stateLock)
            {
                return _commitAckDropsInjected + _readbackDropsInjected;
            }
        }
    }

    /// <summary>Starts listening on an ephemeral loopback port and accepting PostgreSQL client connections.</summary>
    public void Start()
    {
        lock (_stateLock)
        {
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            if (_listener is not null)
            {
                throw new InvalidOperationException("The Path C1 PostgreSQL wire fault proxy is already running.");
            }

            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            _listener = listener;
            ListenPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            _acceptLoopTask = Task.Run(() => AcceptLoopAsync(listener, _shutdownCts.Token));
        }
    }

    /// <summary>
    /// Arms a one-shot post-commit acknowledgement RST drop for a specific actor's event-batch commit
    /// (a transaction writing both <c>||{targetActorId}||{targetActorId}:events:</c> and
    /// <c>||{targetActorId}||event_batch_commit_witness</c>).
    /// </summary>
    /// <param name="targetActorId">The exact Dapr actor ID to target.</param>
    /// <param name="dropSubsequentReadbacks">
    /// When <see langword="true"/>, after dropping the <c>COMMIT</c> acknowledgement, any subsequent frontend
    /// frame matching <c>||{targetActorId}||</c> on any connection is also RST-dropped until <see cref="Disarm"/>
    /// or <see cref="Reset"/> is called.
    /// </param>
    public void ArmCommitAckDrop(string targetActorId, bool dropSubsequentReadbacks = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetActorId);

        byte[] actorBytes = Encoding.UTF8.GetBytes($"||{targetActorId}||");
        byte[] eventMarkerBytes = Encoding.UTF8.GetBytes($"||{targetActorId}||{targetActorId}:events:");
        byte[] witnessMarkerBytes = Encoding.UTF8.GetBytes($"||{targetActorId}||{AggregateActor.EventBatchCommitWitnessKey}");

        Arm(actorBytes, eventMarkerBytes, witnessMarkerBytes, dropSubsequentReadbacks);
    }

    internal void ArmGovernedCommitAckDrop(string record, string operation, bool dropSubsequentReadbacks)
        => Arm(Encoding.UTF8.GetBytes(operation), Encoding.UTF8.GetBytes(record),
            Encoding.UTF8.GetBytes(operation), dropSubsequentReadbacks);

    private void Arm(byte[] actorBytes, byte[] eventMarkerBytes, byte[] witnessMarkerBytes, bool dropSubsequentReadbacks)
    {
        lock (_stateLock)
        {
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            _armGeneration++;
            _mode = ModeArmedCommitAckDrop;
            _dropReadbacksAfterCommitAckDrop = dropSubsequentReadbacks;
            _targetActorBytes = actorBytes;
            _targetEventMarkerBytes = eventMarkerBytes;
            _targetWitnessMarkerBytes = witnessMarkerBytes;
        }
    }

    /// <summary>Disarms any active fault injection while preserving fault counters for test assertions.</summary>
    public void Disarm()
    {
        lock (_stateLock)
        {
            _armGeneration++;
            _mode = ModeDisarmed;
            _dropReadbacksAfterCommitAckDrop = false;
            _targetActorBytes = null;
            _targetEventMarkerBytes = null;
            _targetWitnessMarkerBytes = null;
        }
    }

    /// <summary>Disarms any active fault injection and resets all fault counters to zero.</summary>
    public void Reset()
    {
        lock (_stateLock)
        {
            _armGeneration++;
            _mode = ModeDisarmed;
            _dropReadbacksAfterCommitAckDrop = false;
            _targetActorBytes = null;
            _targetEventMarkerBytes = null;
            _targetWitnessMarkerBytes = null;
            _commitAckDropsInjected = 0;
            _readbackDropsInjected = 0;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        TcpListener? listener;
        Task? acceptLoopTask;
        lock (_stateLock)
        {
            if (_disposed != 0)
            {
                return;
            }

            _disposed = 1;
            _armGeneration++;
            _mode = ModeDisarmed;
            _dropReadbacksAfterCommitAckDrop = false;
            _targetActorBytes = null;
            _targetEventMarkerBytes = null;
            _targetWitnessMarkerBytes = null;
            listener = _listener;
            _listener = null;
            acceptLoopTask = _acceptLoopTask;
            _acceptLoopTask = null;
        }

        await _shutdownCts.CancelAsync().ConfigureAwait(false);

        if (listener is not null)
        {
            try
            {
                listener.Stop();
            }
            catch
            {
                // Best-effort listener shutdown.
            }
        }

        foreach (TcpClient socket in _activeSockets.Keys)
        {
            CloseQuietly(socket);
        }

        if (acceptLoopTask is not null)
        {
            try
            {
                await acceptLoopTask.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch
            {
                // Expected on shutdown cancellation.
            }
        }

        Task[] remaining = [.. _activeConnections.Values];
        if (remaining.Length > 0)
        {
            try
            {
                await Task.WhenAll(remaining).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort connection task drain.
            }
        }

        _shutdownCts.Dispose();
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                try
                {
                    await Task.Delay(50, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                continue;
            }

            int connectionId = Interlocked.Increment(ref _nextConnectionId);
            var registered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task connectionTask = Task.Run(
                () => HandleConnectionAsync(connectionId, client, registered.Task, cancellationToken),
                CancellationToken.None);
            _activeConnections[connectionId] = connectionTask;
            registered.SetResult();
        }
    }

    private async Task HandleConnectionAsync(
        int connectionId,
        TcpClient client,
        Task registeredTask,
        CancellationToken shutdownToken)
    {
        using TcpClient clientSocket = client;
        using var upstreamSocket = new TcpClient();
        CancellationTokenSource? connectionCts = null;

        _ = _activeSockets.TryAdd(clientSocket, 0);
        _ = _activeSockets.TryAdd(upstreamSocket, 0);

        try
        {
            await registeredTask.ConfigureAwait(false);
            connectionCts = CancellationTokenSource.CreateLinkedTokenSource(shutdownToken);
            clientSocket.NoDelay = true;
            upstreamSocket.NoDelay = true;
            await upstreamSocket.ConnectAsync(IPAddress.Loopback, _upstreamPort, connectionCts.Token).ConfigureAwait(false);

            NetworkStream clientStream = clientSocket.GetStream();
            NetworkStream upstreamStream = upstreamSocket.GetStream();

            int startupOutcome = await RelayStartupHandshakeAsync(
                clientStream,
                upstreamSocket,
                upstreamStream,
                connectionCts.Token).ConfigureAwait(false);
            if (startupOutcome == 0)
            {
                // EOF or CancelRequest: nothing further to relay.
                return;
            }

            if (startupOutcome == 2)
            {
                // Non-'N' negotiation response (TLS/GSS/ErrorResponse): fall back to transparent byte relay.
                await RelayOpaqueAsync(clientStream, upstreamStream, connectionCts).ConfigureAwait(false);
                return;
            }

            var connectionLock = new Lock();
            long matchedGeneration = 0;
            bool sawTargetEventWrite = false;
            bool sawTargetWitnessWrite = false;

            Task frontendTask = RelayFrontendToBackendAsync(
                clientSocket,
                upstreamSocket,
                clientStream,
                upstreamStream,
                connectionLock,
                connectionCts.Token);

            Task backendTask = RelayBackendToFrontendAsync(
                clientSocket,
                upstreamSocket,
                upstreamStream,
                clientStream,
                connectionLock,
                connectionCts.Token);

            _ = await Task.WhenAny(frontendTask, backendTask).ConfigureAwait(false);
            await connectionCts.CancelAsync().ConfigureAwait(false);
            CloseQuietly(clientSocket);
            CloseQuietly(upstreamSocket);

            try
            {
                await Task.WhenAll(frontendTask, backendTask).ConfigureAwait(false);
            }
            catch
            {
                // Expected when peer closes or fault injection resets the socket.
            }

            async Task RelayFrontendToBackendAsync(
                TcpClient frontendClient,
                TcpClient backendClient,
                NetworkStream source,
                NetworkStream destination,
                Lock perConnectionLock,
                CancellationToken cancellationToken)
            {
                byte[] header = new byte[5];
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (!await TryReadExactAsync(source, header, cancellationToken).ConfigureAwait(false))
                    {
                        return;
                    }

                    byte tag = header[0];
                    int frameLength = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1, 4));
                    if (frameLength < 4 || frameLength > MaxFrameBytes)
                    {
                        return;
                    }

                    int payloadLength = frameLength - 4;
                    int totalLength = 5 + payloadLength;
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(totalLength);
                    try
                    {
                        header.CopyTo(buffer, 0);
                        if (payloadLength > 0
                            && !await TryReadExactAsync(source, buffer.AsMemory(5, payloadLength), cancellationToken).ConfigureAwait(false))
                        {
                            return;
                        }

                        if (tag is (byte)'Q' or (byte)'P' or (byte)'B')
                        {
                            ReadOnlySpan<byte> payload = buffer.AsSpan(5, payloadLength);
                            if (InspectFrontendFrame(
                                payload,
                                perConnectionLock,
                                ref matchedGeneration,
                                ref sawTargetEventWrite,
                                ref sawTargetWitnessWrite))
                            {
                                ResetSocket(frontendClient);
                                CloseQuietly(backendClient);
                                return;
                            }
                        }

                        await destination.WriteAsync(buffer.AsMemory(0, totalLength), cancellationToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }
            }

            async Task RelayBackendToFrontendAsync(
                TcpClient frontendClient,
                TcpClient backendClient,
                NetworkStream source,
                NetworkStream destination,
                Lock perConnectionLock,
                CancellationToken cancellationToken)
            {
                byte[] header = new byte[5];
                while (!cancellationToken.IsCancellationRequested)
                {
                    if (!await TryReadExactAsync(source, header, cancellationToken).ConfigureAwait(false))
                    {
                        return;
                    }

                    byte tag = header[0];
                    int frameLength = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(1, 4));
                    if (frameLength < 4 || frameLength > MaxFrameBytes)
                    {
                        return;
                    }

                    int payloadLength = frameLength - 4;
                    int totalLength = 5 + payloadLength;
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(totalLength);
                    try
                    {
                        header.CopyTo(buffer, 0);
                        if (payloadLength > 0
                            && !await TryReadExactAsync(source, buffer.AsMemory(5, payloadLength), cancellationToken).ConfigureAwait(false))
                        {
                            return;
                        }

                        if (tag == (byte)'C' && buffer.AsSpan(5, payloadLength).SequenceEqual(CommitTagBytes))
                        {
                            long observedGeneration;
                            bool shouldAttemptDrop;
                            lock (perConnectionLock)
                            {
                                observedGeneration = matchedGeneration;
                                shouldAttemptDrop = sawTargetEventWrite && sawTargetWitnessWrite;
                            }

                            if (shouldAttemptDrop && TryConsumeCommitAckDrop(observedGeneration))
                            {
                                ResetSocket(frontendClient);
                                CloseQuietly(backendClient);
                                return;
                            }
                        }
                        else if (tag == (byte)'Z' && payloadLength == 1 && buffer[5] == (byte)'I')
                        {
                            lock (perConnectionLock)
                            {
                                sawTargetEventWrite = false;
                                sawTargetWitnessWrite = false;
                            }
                        }

                        await destination.WriteAsync(buffer.AsMemory(0, totalLength), cancellationToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }
            }
        }
        catch
        {
            // Connection terminated due to client disconnect, shutdown, or injected fault.
        }
        finally
        {
            connectionCts?.Dispose();
            _ = _activeSockets.TryRemove(clientSocket, out _);
            _ = _activeSockets.TryRemove(upstreamSocket, out _);
            _ = _activeConnections.TryRemove(connectionId, out _);
        }
    }

    private bool InspectFrontendFrame(
        ReadOnlySpan<byte> payload,
        Lock perConnectionLock,
        ref long matchedGeneration,
        ref bool sawTargetEventWrite,
        ref bool sawTargetWitnessWrite)
    {
        int mode;
        long generation;
        byte[]? actorBytes;
        byte[]? eventMarkerBytes;
        byte[]? witnessMarkerBytes;

        lock (_stateLock)
        {
            mode = _mode;
            generation = _armGeneration;
            actorBytes = _targetActorBytes;
            eventMarkerBytes = _targetEventMarkerBytes;
            witnessMarkerBytes = _targetWitnessMarkerBytes;
        }

        if (mode == ModeDisarmed)
        {
            return false;
        }

        if (mode == ModeDroppingReadbacks)
        {
            if (actorBytes is not null && payload.IndexOf(actorBytes) >= 0)
            {
                lock (_stateLock)
                {
                    if (_mode == ModeDroppingReadbacks && _armGeneration == generation)
                    {
                        _readbackDropsInjected++;
                        return true;
                    }
                }
            }

            return false;
        }

        if (mode == ModeArmedCommitAckDrop)
        {
            bool matchedEvent = eventMarkerBytes is not null && payload.IndexOf(eventMarkerBytes) >= 0;
            bool matchedWitness = witnessMarkerBytes is not null && payload.IndexOf(witnessMarkerBytes) >= 0;
            if (matchedEvent || matchedWitness)
            {
                lock (perConnectionLock)
                {
                    if (matchedGeneration != generation)
                    {
                        matchedGeneration = generation;
                        sawTargetEventWrite = false;
                        sawTargetWitnessWrite = false;
                    }

                    if (matchedEvent)
                    {
                        sawTargetEventWrite = true;
                    }

                    if (matchedWitness)
                    {
                        sawTargetWitnessWrite = true;
                    }
                }
            }
        }

        return false;
    }

    private bool TryConsumeCommitAckDrop(long observedGeneration)
    {
        lock (_stateLock)
        {
            if (_mode != ModeArmedCommitAckDrop || _armGeneration != observedGeneration)
            {
                return false;
            }

            _commitAckDropsInjected++;
            if (_dropReadbacksAfterCommitAckDrop)
            {
                _mode = ModeDroppingReadbacks;
            }
            else
            {
                _mode = ModeDisarmed;
                _dropReadbacksAfterCommitAckDrop = false;
                _targetActorBytes = null;
                _targetEventMarkerBytes = null;
                _targetWitnessMarkerBytes = null;
            }

            return true;
        }
    }

    private static async Task<int> RelayStartupHandshakeAsync(
        NetworkStream clientStream,
        TcpClient upstreamSocket,
        NetworkStream upstreamStream,
        CancellationToken cancellationToken)
    {
        byte[] lengthBytes = new byte[4];
        byte[] singleByteResponse = new byte[1];

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!await TryReadExactAsync(clientStream, lengthBytes, cancellationToken).ConfigureAwait(false))
            {
                return 0;
            }

            int packetLength = BinaryPrimitives.ReadInt32BigEndian(lengthBytes);
            if (packetLength < 8 || packetLength > MaxFrameBytes)
            {
                return 0;
            }

            byte[] packet = ArrayPool<byte>.Shared.Rent(packetLength);
            try
            {
                lengthBytes.CopyTo(packet, 0);
                if (!await TryReadExactAsync(clientStream, packet.AsMemory(4, packetLength - 4), cancellationToken).ConfigureAwait(false))
                {
                    return 0;
                }

                await upstreamStream.WriteAsync(packet.AsMemory(0, packetLength), cancellationToken).ConfigureAwait(false);
                int code = BinaryPrimitives.ReadInt32BigEndian(packet.AsSpan(4, 4));
                if (code is SslRequestCode or GssEncRequestCode)
                {
                    if (!await TryReadExactAsync(upstreamStream, singleByteResponse, cancellationToken).ConfigureAwait(false))
                    {
                        return 0;
                    }

                    await clientStream.WriteAsync(singleByteResponse, cancellationToken).ConfigureAwait(false);
                    if (singleByteResponse[0] != (byte)'N')
                    {
                        return 2;
                    }

                    continue;
                }

                if (code == CancelRequestCode)
                {
                    try
                    {
                        upstreamSocket.Client.Shutdown(SocketShutdown.Send);
                    }
                    catch
                    {
                        // Best-effort half-close so PostgreSQL drains the cancel packet cleanly.
                    }

                    return 0;
                }

                return 1;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(packet);
            }
        }

        return 0;
    }

    private static async Task RelayOpaqueAsync(
        NetworkStream clientStream,
        NetworkStream upstreamStream,
        CancellationTokenSource connectionCts)
    {
        Task forward = clientStream.CopyToAsync(upstreamStream, connectionCts.Token);
        Task backward = upstreamStream.CopyToAsync(clientStream, connectionCts.Token);
        _ = await Task.WhenAny(forward, backward).ConfigureAwait(false);
        await connectionCts.CancelAsync().ConfigureAwait(false);
        try
        {
            await Task.WhenAll(forward, backward).ConfigureAwait(false);
        }
        catch
        {
            // Expected on cancellation/close.
        }
    }

    private static async ValueTask<bool> TryReadExactAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int bytesRead = await stream.ReadAsync(buffer[totalRead..], cancellationToken).ConfigureAwait(false);
            if (bytesRead == 0)
            {
                return false;
            }

            totalRead += bytesRead;
        }

        return true;
    }

    private static void ResetSocket(TcpClient client)
    {
        try
        {
            client.Client.LingerState = new LingerOption(enable: true, seconds: 0);
        }
        catch
        {
            // Best-effort SO_LINGER(1, 0) for immediate TCP RST.
        }

        CloseQuietly(client);
    }

    private static void CloseQuietly(TcpClient client)
    {
        try
        {
            client.Dispose();
        }
        catch
        {
            // Best-effort socket disposal.
        }
    }
}
