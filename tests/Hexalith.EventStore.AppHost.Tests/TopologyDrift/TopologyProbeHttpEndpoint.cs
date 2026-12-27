using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Lightweight loopback HTTP receiver used by live <c>daprd</c> tests to serve <c>/alive</c>,
/// <c>/ready</c>, <c>/dapr/subscribe</c>, service-invocation routes, and pub/sub callbacks while
/// enforcing app-channel token and tenant guards and recording exact delivery evidence.
/// </summary>
internal sealed class TopologyProbeHttpEndpoint : IAsyncDisposable
{
    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loopTask;
    private readonly string? _expectedChannelToken;
    private readonly string? _allowedTenantId;
    private readonly IReadOnlySet<(string Caller, string Method, string Path)>? _allowedInvocations;
    private readonly IReadOnlyList<SubscriptionTopologyEntry> _subscriptions;
    private readonly Func<string, string, string, CancellationToken, Task>? _onAcceptedRequestAsync;
    private readonly ConcurrentQueue<string> _acceptedEntries = new();
    private readonly ConcurrentQueue<string> _deadLetterEntries = new();
    private readonly ConcurrentQueue<string> _receivedBodies = new();
    private volatile bool _alive = true;
    private int _failedSamples;
    private int _aliveProbeCount;

    /// <summary>Changes liveness without closing the channel or restarting the process.</summary>
    internal bool Alive { get => _alive; set => _alive = value; }

    /// <summary>Counts failed probe responses independently from normal requests.</summary>
    internal int FailedSamples => Volatile.Read(ref _failedSamples);
    private int _totalProtectedAttempts;
    private int _rejectedUnauthorizedCount;
    private int _rejectedForbiddenOperationCount;
    private int _rejectedForbiddenCallerCount;
    private int _rejectedForbiddenTenantCount;
    private int _poisonDroppedCount;

    /// <summary>
    /// Starts a new loopback probe HTTP endpoint on the specified port.
    /// </summary>
    /// <param name="port">The loopback TCP port to listen on.</param>
    /// <param name="expectedChannelToken">Optional expected <c>dapr-api-token</c> header enforced on protected routes.</param>
    /// <param name="allowedTenantId">Optional expected <c>x-hexalith-tenant</c> header enforced on tenant-scoped routes.</param>
    /// <param name="subscriptions">Optional programmatic subscriptions returned by <c>GET /dapr/subscribe</c>.</param>
    /// <param name="onAcceptedRequestAsync">Optional callback invoked ONLY after all guards succeed (for persisting state markers).</param>
    /// <param name="allowedInvocations">Exact local caller, verb and path combinations for invocation checks.</param>
    public TopologyProbeHttpEndpoint(
        int port,
        string? expectedChannelToken = null,
        string? allowedTenantId = null,
        IReadOnlyList<SubscriptionTopologyEntry>? subscriptions = null,
        Func<string, string, string, CancellationToken, Task>? onAcceptedRequestAsync = null,
        IReadOnlySet<(string Caller, string Method, string Path)>? allowedInvocations = null)
    {
        Port = port;
        _expectedChannelToken = expectedChannelToken;
        _allowedTenantId = allowedTenantId;
        _allowedInvocations = allowedInvocations;
        _subscriptions = subscriptions ?? [];
        _onAcceptedRequestAsync = onAcceptedRequestAsync;

        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://127.0.0.1:{port.ToString(CultureInfo.InvariantCulture)}/");
        _listener.Start();
        _loopTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    /// <summary>
    /// Gets the bound loopback port.
    /// </summary>
    public int Port { get; }

    /// <summary>
    /// Gets the number of <c>GET /alive</c> probes served.
    /// </summary>
    public int AliveProbeCount => Volatile.Read(ref _aliveProbeCount);

    /// <summary>
    /// Gets the total number of non-probe requests received.
    /// </summary>
    public int TotalProtectedAttempts => Volatile.Read(ref _totalProtectedAttempts);

    /// <summary>
    /// Gets the number of requests rejected with HTTP 401 due to missing or mismatched <c>dapr-api-token</c>.
    /// </summary>
    public int RejectedUnauthorizedCount => Volatile.Read(ref _rejectedUnauthorizedCount);

    /// <summary>
    /// Gets the number of requests rejected with HTTP 403 due to a forbidden method/path operation.
    /// </summary>
    public int RejectedForbiddenOperationCount => Volatile.Read(ref _rejectedForbiddenOperationCount);

    /// <summary>
    /// Gets the number of requests rejected with HTTP 403 due to an unauthorized caller app ID.
    /// </summary>
    public int RejectedForbiddenCallerCount => Volatile.Read(ref _rejectedForbiddenCallerCount);

    /// <summary>
    /// Gets the number of requests rejected with HTTP 403 due to missing or mismatched tenant guard.
    /// </summary>
    public int RejectedForbiddenTenantCount => Volatile.Read(ref _rejectedForbiddenTenantCount);

    /// <summary>
    /// Gets the number of poison callback deliveries dropped for dead-letter routing.
    /// </summary>
    public int PoisonDroppedCount => Volatile.Read(ref _poisonDroppedCount);

    /// <summary>
    /// Gets the snapshot of accepted request markers (format <c>{METHOD} {PATH}</c>).
    /// </summary>
    public IReadOnlyList<string> AcceptedEntries => [.. _acceptedEntries];

    /// <summary>
    /// Gets the snapshot of dead-letter callback deliveries received.
    /// </summary>
    public IReadOnlyList<string> DeadLetterEntries => [.. _deadLetterEntries];

    /// <summary>
    /// Gets the snapshot of all non-probe request bodies observed by this endpoint.
    /// </summary>
    public IReadOnlyList<string> ReceivedBodies => [.. _receivedBodies];

    /// <summary>
    /// Resets request counters and recorded entries between test phases.
    /// </summary>
    public void ResetObservations()
    {
        _ = Interlocked.Exchange(ref _totalProtectedAttempts, 0);
        _ = Interlocked.Exchange(ref _rejectedUnauthorizedCount, 0);
        _ = Interlocked.Exchange(ref _rejectedForbiddenOperationCount, 0);
        _ = Interlocked.Exchange(ref _rejectedForbiddenCallerCount, 0);
        _ = Interlocked.Exchange(ref _rejectedForbiddenTenantCount, 0);
        _ = Interlocked.Exchange(ref _poisonDroppedCount, 0);
        while (_acceptedEntries.TryDequeue(out _))
        {
        }

        while (_deadLetterEntries.TryDequeue(out _))
        {
        }

        while (_receivedBodies.TryDequeue(out _))
        {
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        try
        {
            _listener.Stop();
            _listener.Close();
        }
        catch (ObjectDisposedException)
        {
        }

        try
        {
            await _loopTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (HttpListenerException)
        {
        }

        _cts.Dispose();
    }

    private async Task ListenLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            try
            {
                await HandleRequestAsync(context, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                try
                {
                    context.Response.StatusCode = 500;
                    context.Response.Close();
                }
                catch
                {
                }
            }
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context, CancellationToken cancellationToken)
    {
        string method = context.Request.HttpMethod;
        string path = context.Request.Url?.AbsolutePath ?? "/";

        if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase)
            && string.Equals(path, "/alive", StringComparison.Ordinal))
        {
            if (!Alive)
            {
                await WriteJsonResponseAsync(context.Response, 503, "{}", cancellationToken).ConfigureAwait(false);
                Interlocked.Increment(ref _failedSamples);
                return;
            }
            _ = Interlocked.Increment(ref _aliveProbeCount);
            await WriteJsonResponseAsync(context.Response, 200, """{"status":"alive"}""", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase)
            && string.Equals(path, "/dapr/subscribe", StringComparison.Ordinal))
        {
            var payload = _subscriptions.Select(static s => new
            {
                pubsubname = s.PubSubName,
                topic = s.Topic,
                route = s.Route,
                deadLetterTopic = s.DeadLetterTopic,
            });
            string json = JsonSerializer.Serialize(payload);
            await WriteJsonResponseAsync(context.Response, 200, json, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase)
            && string.Equals(path, "/dapr/config", StringComparison.Ordinal))
        {
            await WriteJsonResponseAsync(context.Response, 200, "{}", cancellationToken).ConfigureAwait(false);
            return;
        }

        _ = Interlocked.Increment(ref _totalProtectedAttempts);

        // Enforce app-channel token guard on all protected invocation and callback routes.
        if (!string.IsNullOrEmpty(_expectedChannelToken))
        {
            string? providedToken = context.Request.Headers["dapr-api-token"];
            if (!string.Equals(providedToken, _expectedChannelToken, StringComparison.Ordinal))
            {
                _ = Interlocked.Increment(ref _rejectedUnauthorizedCount);
                await WriteJsonResponseAsync(context.Response, 401, """{"error":"unauthorized-channel-token"}""", cancellationToken).ConfigureAwait(false);
                return;
            }
        }

        string body;
        using (StreamReader reader = new(context.Request.InputStream, Encoding.UTF8))
        {
            body = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }

        _receivedBodies.Enqueue(body);

        // Dead-letter callback endpoint (receives Dapr dead-lettered CloudEvents).
        if (string.Equals(path, "/deadletter-events", StringComparison.Ordinal))
        {
            _deadLetterEntries.Enqueue(body);
            await WriteJsonResponseAsync(context.Response, 200, """{"status":"SUCCESS"}""", cancellationToken).ConfigureAwait(false);
            return;
        }

        // Live pub/sub callback endpoint: drop poison messages so Dapr routes to deadLetterTopic.
        if (string.Equals(path, "/domain-events", StringComparison.Ordinal))
        {
            using JsonDocument envelope = JsonDocument.Parse(body);
            JsonElement data = envelope.RootElement.GetProperty("data");
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("poison", out JsonElement poison)
                && poison.ValueKind == JsonValueKind.True)
            {
                await WriteJsonResponseAsync(context.Response, 200, """{"status":"DROP"}""", cancellationToken).ConfigureAwait(false);
                _ = Interlocked.Increment(ref _poisonDroppedCount);
                return;
            }

            if (!string.IsNullOrEmpty(_allowedTenantId)
                && (data.ValueKind != JsonValueKind.Object
                    || data.EnumerateObject().Count(static p => p.NameEquals("tenant")) != 1
                    || !data.TryGetProperty("tenant", out JsonElement tenant)
                    || tenant.ValueKind != JsonValueKind.String || tenant.GetString() != _allowedTenantId))
            {
                await WriteJsonResponseAsync(context.Response, 200, """{"status":"DROP"}""", cancellationToken).ConfigureAwait(false);
                _ = Interlocked.Increment(ref _rejectedForbiddenTenantCount);
                return;
            }

            _acceptedEntries.Enqueue($"{method} {path}");
            if (_onAcceptedRequestAsync is not null)
            {
                await _onAcceptedRequestAsync(method, path, body, cancellationToken).ConfigureAwait(false);
            }

            await WriteJsonResponseAsync(context.Response, 200, """{"status":"SUCCESS"}""", cancellationToken).ConfigureAwait(false);
            return;
        }

        // Fixture identity comes from the sending sidecar handle. Self-hosted mode does not prove SPIFFE.
        string? caller = context.Request.Headers["x-caller-app-id"];
        if (caller is null || _allowedInvocations is null || !_allowedInvocations.Any(rule => rule.Caller == caller))
        {
            _ = Interlocked.Increment(ref _rejectedForbiddenCallerCount);
            await WriteJsonResponseAsync(context.Response, 403, """{"error":"forbidden-caller"}""", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (!_allowedInvocations.Contains((caller, method, path)))
        {
            _ = Interlocked.Increment(ref _rejectedForbiddenOperationCount);
            await WriteJsonResponseAsync(context.Response, 403, """{"error":"forbidden-operation"}""", cancellationToken).ConfigureAwait(false);
            return;
        }

        if (path != "/ready" && !string.IsNullOrEmpty(_allowedTenantId)
            && context.Request.Headers["x-hexalith-tenant"] != _allowedTenantId)
        {
            _ = Interlocked.Increment(ref _rejectedForbiddenTenantCount);
            await WriteJsonResponseAsync(context.Response, 403, """{"error":"forbidden-tenant"}""", cancellationToken).ConfigureAwait(false);
            return;
        }

        _acceptedEntries.Enqueue($"{method} {path}");
        if (_onAcceptedRequestAsync is not null)
        {
            await _onAcceptedRequestAsync(method, path, body, cancellationToken).ConfigureAwait(false);
        }

        await WriteJsonResponseAsync(context.Response, 200, """{"status":"accepted"}""", cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteJsonResponseAsync(
        HttpListenerResponse response,
        int statusCode,
        string json,
        CancellationToken cancellationToken)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        response.StatusCode = statusCode;
        response.ContentType = "application/json";
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        response.Close();
    }
}
