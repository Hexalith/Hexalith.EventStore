using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Health;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// Scoped service that polls Admin.Server for health and stream data at a fixed 30-second interval.
/// SignalR signals can trigger an immediate refresh via <see cref="TriggerImmediateRefreshAsync"/>.
/// </summary>
public sealed class DashboardRefreshService : IAsyncDisposable, IDisposable {
    private readonly AdminStreamApiClient _apiClient;
    private readonly ILogger<DashboardRefreshService> _logger;
    private readonly Lock _lifecycleLock = new();
    private CancellationTokenSource? _cts;
    private PeriodicTimer? _timer;
    private int _isRefreshing;
    private Task? _timerLoop;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardRefreshService"/> class.
    /// </summary>
    /// <param name="apiClient">The Admin API client.</param>
    /// <param name="logger">Logger for diagnostics.</param>
    public DashboardRefreshService(
        AdminStreamApiClient apiClient,
        ILogger<DashboardRefreshService> logger) {
        _apiClient = apiClient;
        _logger = logger;
    }

    /// <summary>Gets whether the background polling loop is currently active.</summary>
    public bool IsRunning {
        get {
            lock (_lifecycleLock) {
                return _timerLoop is not null && !_disposed;
            }
        }
    }

    /// <summary>
    /// Raised when fresh data is available from the API.
    /// </summary>
    public event Action<DashboardData>? OnDataChanged;

    /// <summary>
    /// Raised when a refresh attempt fails.
    /// </summary>
    public event Action<Exception>? OnError;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() {
        (CancellationTokenSource? cts, PeriodicTimer? timer, Task? loop) = DetachLoop(markDisposed: true);
        if (cts is not null) {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        timer?.Dispose();
        if (loop is not null) {
            try {
                await loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException) {
            }
        }

        cts?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public void Dispose() {
        (CancellationTokenSource? cts, PeriodicTimer? timer, Task? loop) = DetachLoop(markDisposed: true);
        cts?.Cancel();
        timer?.Dispose();
        if (loop is not null) {
            try {
                loop.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException) {
            }
        }

        cts?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Starts the polling timer loop.
    /// </summary>
    public void Start() {
        lock (_lifecycleLock) {
            if (_disposed || _timerLoop is not null) {
                return;
            }

            CancellationTokenSource cts = new();
            PeriodicTimer timer = new(TimeSpan.FromSeconds(30));
            _cts = cts;
            _timer = timer;
            _timerLoop = RunTimerLoopAsync(timer, cts.Token);
        }
    }

    /// <summary>
    /// Stops the active polling timer loop without disposing the service so an authenticated
    /// scope transition can safely restart polling later.
    /// </summary>
    public void Stop() {
        (CancellationTokenSource? cts, PeriodicTimer? timer, _) = DetachLoop(markDisposed: false);
        cts?.Cancel();
        timer?.Dispose();
        cts?.Dispose();
    }

    /// <summary>
    /// Triggers an immediate refresh, bypassing the polling interval.
    /// Called by SignalR signal handlers to provide near-real-time updates.
    /// </summary>
    public async Task TriggerImmediateRefreshAsync() {
        CancellationToken ct;
        lock (_lifecycleLock) {
            if (_disposed) {
                return;
            }

            ct = _cts?.Token ?? CancellationToken.None;
        }

        await RefreshAsync(ct).ConfigureAwait(false);
    }

    private (CancellationTokenSource? Cts, PeriodicTimer? Timer, Task? Loop) DetachLoop(bool markDisposed) {
        lock (_lifecycleLock) {
            if (markDisposed) {
                _disposed = true;
            }

            CancellationTokenSource? cts = _cts;
            PeriodicTimer? timer = _timer;
            Task? loop = _timerLoop;
            _cts = null;
            _timer = null;
            _timerLoop = null;
            return (cts, timer, loop);
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken) {
        if (Interlocked.CompareExchange(ref _isRefreshing, 1, 0) != 0) {
            return;
        }

        try {
            SystemHealthReport? health = await _apiClient
                .GetSystemHealthAsync(cancellationToken)
                .ConfigureAwait(false);
            PagedResult<StreamSummary>? streams = null;
            if (health is not null && health.TotalEventCount > 0) {
                streams = await _apiClient
                    .GetRecentlyActiveStreamsAsync(null, null, 100, cancellationToken)
                    .ConfigureAwait(false);
            }

            OnDataChanged?.Invoke(new DashboardData(health, streams));
        }
        catch (OperationCanceledException) {
            // Service is stopping or disposing — do not fire error event
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Dashboard refresh failed");
            OnError?.Invoke(ex);
        }
        finally {
            _ = Interlocked.Exchange(ref _isRefreshing, 0);
        }
    }

    private async Task RunTimerLoopAsync(PeriodicTimer timer, CancellationToken cancellationToken) {
        try {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false)) {
                await RefreshAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) {
            // Expected on stop or dispose
        }
    }
}

/// <summary>
/// Holds the latest data from a dashboard refresh cycle.
/// </summary>
/// <param name="Health">The system health report, or null if unavailable.</param>
/// <param name="Streams">The recently active streams, or null if not fetched.</param>
public record DashboardData(SystemHealthReport? Health, PagedResult<StreamSummary>? Streams);
