using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Owns one live local <c>daprd</c> child process, exposes its HTTP endpoint and captured logs,
/// and guarantees process-tree termination on disposal.
/// </summary>
internal sealed class LiveDaprSidecarHandle : IAsyncDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _logs;
    private readonly object _logLock;
    private readonly IReadOnlyDictionary<string, string> _inputDigests;

    /// <summary>
    /// Initializes a live sidecar handle around a started <c>daprd</c> process.
    /// </summary>
    /// <param name="appId">The sidecar Dapr app ID.</param>
    /// <param name="httpPort">The bound loopback Dapr HTTP port.</param>
    /// <param name="effectiveArgs">The CLI arguments passed to <c>daprd</c>.</param>
    /// <param name="daprApiToken">Optional <c>DAPR_API_TOKEN</c> required on inbound sidecar HTTP calls.</param>
    /// <param name="process">The running <c>daprd</c> process.</param>
    /// <param name="logs">The shared log buffer.</param>
    /// <param name="logLock">Synchronization lock protecting <paramref name="logs"/>.</param>
    /// <param name="inputDigests">Digests captured immediately before launching the sidecar.</param>
    public LiveDaprSidecarHandle(
        string appId,
        int httpPort,
        IReadOnlyList<string> effectiveArgs,
        string? daprApiToken,
        Process process,
        StringBuilder logs,
        object logLock,
        IReadOnlyDictionary<string, string> inputDigests)
    {
        _inputDigests = inputDigests;
        AppId = appId;
        HttpPort = httpPort;
        HttpEndpoint = $"http://127.0.0.1:{httpPort}";
        EffectiveArgs = effectiveArgs;
        DaprApiToken = daprApiToken;
        _process = process;
        _logs = logs;
        _logLock = logLock;
    }

    /// <summary>
    /// Gets the Dapr application identifier.
    /// </summary>
    public string AppId { get; }

    /// <summary>
    /// Gets the bound Dapr loopback HTTP port.
    /// </summary>
    public int HttpPort { get; }

    /// <summary>
    /// Gets the Dapr loopback HTTP base URL.
    /// </summary>
    public string HttpEndpoint { get; }

    /// <summary>
    /// Gets the effective CLI arguments launched for this sidecar.
    /// </summary>
    public IReadOnlyList<string> EffectiveArgs { get; }

    /// <summary>
    /// Gets the optional <c>DAPR_API_TOKEN</c> configured on this sidecar.
    /// </summary>
    public string? DaprApiToken { get; }

    /// <summary>
    /// Gets a snapshot of the captured stdout/stderr logs from this <c>daprd</c> process.
    /// </summary>
    /// <returns>The full captured log text.</returns>
    public string GetLogsSnapshot()
    {
        lock (_logLock)
        {
            return _logs.ToString();
        }
    }

    /// <summary>
    /// Queries <c>/v1.0/metadata</c> and <c>/v1.0/healthz</c> on the running sidecar and builds a
    /// structured <see cref="LiveSidecarObservation"/>.
    /// </summary>
    /// <param name="appEndpoint">Optional probe HTTP endpoint to confirm live <c>/alive</c> probes.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="expectedSubscriptions">Wait for this many discovered subscriptions before returning the full inventory.</param>
    /// <returns>The verified <see cref="LiveSidecarObservation"/>.</returns>
    public async Task<LiveSidecarObservation> ObserveAsync(
        TopologyProbeHttpEndpoint? appEndpoint = null,
        CancellationToken cancellationToken = default,
        int expectedSubscriptions = 0)
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(5) };
        if (!string.IsNullOrEmpty(DaprApiToken))
        {
            client.DefaultRequestHeaders.Add("dapr-api-token", DaprApiToken);
        }

        bool healthVerified = false;
        if (appEndpoint is not null)
        {
            DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(10);
            while (DateTimeOffset.UtcNow < deadline && appEndpoint.AliveProbeCount == 0)
            {
                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }

            using HttpResponseMessage healthz = await client.GetAsync($"{HttpEndpoint}/v1.0/healthz", cancellationToken).ConfigureAwait(false);
            healthVerified = healthz.IsSuccessStatusCode && appEndpoint.AliveProbeCount > 0;
        }

        DateTimeOffset registrationDeadline = DateTimeOffset.UtcNow.AddSeconds(10);
        LiveSidecarObservation observation;
        while (true)
        {
            string metadataJson = await client.GetStringAsync($"{HttpEndpoint}/v1.0/metadata", cancellationToken).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(metadataJson);
            bool resiliencyLoaded = GetLogsSnapshot().Contains("Loading Resiliency configuration: resiliency", StringComparison.OrdinalIgnoreCase);
            observation = ParseMetadata(doc.RootElement, EffectiveArgs, healthVerified, resiliencyLoaded);
            if (observation.LoadedSubscriptions.Count >= expectedSubscriptions || DateTimeOffset.UtcNow >= registrationDeadline)
            {
                break;
            }

            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyDictionary<string, string> current = LiveDaprTopologyHarness.CaptureInputDigests(EffectiveArgs);
        if (!_inputDigests.SequenceEqual(current))
        {
            throw new InvalidDataException($"source=live, resource={AppId}, field=inputDigests, expected={string.Join(",", _inputDigests)}, observed={string.Join(",", current)}");
        }

        return observation with { InputDigests = _inputDigests };
    }

    /// <summary>Decodes a single, unambiguous sidecar metadata snapshot.</summary>
    internal static LiveSidecarObservation ParseMetadata(
        JsonElement root, IReadOnlyList<string> args, bool healthVerified, bool resiliencyLoaded)
    {
        string observedAppId = root.GetProperty("id").GetString() ?? string.Empty;
        string runtimeVersion = root.TryGetProperty("runtimeVersion", out JsonElement verEl)
            ? verEl.GetString() ?? string.Empty
            : string.Empty;

        SortedDictionary<string, string> components = new(StringComparer.Ordinal);
        if (root.TryGetProperty("components", out JsonElement componentsEl)
            && componentsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in componentsEl.EnumerateArray())
            {
                string name = item.GetProperty("name").GetString() ?? string.Empty;
                string type = item.GetProperty("type").GetString() ?? string.Empty;
                string version = item.GetProperty("version").GetString() ?? string.Empty;
                if (!components.TryAdd(name, $"{type}/{version}"))
                {
                    throw new InvalidDataException($"source=metadata, resource={observedAppId}, field=component.name, expected=unique, observed=duplicate:{name}");
                }
            }
        }

        List<SubscriptionTopologyEntry> subscriptions = [];
        if (root.TryGetProperty("subscriptions", out JsonElement subsEl)
            && subsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement sub in subsEl.EnumerateArray())
            {
                string pubsub = sub.GetProperty("pubsubname").GetString() ?? string.Empty;
                string topic = sub.GetProperty("topic").GetString() ?? string.Empty;
                string? dlq = sub.TryGetProperty("deadLetterTopic", out JsonElement dlqEl) && dlqEl.ValueKind == JsonValueKind.String
                    ? dlqEl.GetString()
                    : null;
                if (string.IsNullOrEmpty(dlq))
                {
                    dlq = null;
                }

                JsonElement rules = sub.GetProperty("rules");
                if (rules.ValueKind == JsonValueKind.Object)
                {
                    rules = rules.GetProperty("rules");
                }

                if (rules.ValueKind != JsonValueKind.Array || rules.GetArrayLength() != 1
                    || !rules[0].TryGetProperty("path", out JsonElement path) || string.IsNullOrWhiteSpace(path.GetString())
                    || (rules[0].TryGetProperty("match", out JsonElement match) && !string.IsNullOrEmpty(match.GetString()))
                    || subscriptions.Any(s => s.PubSubName == pubsub && s.Topic == topic))
                {
                    throw new InvalidDataException($"source=metadata, resource={observedAppId}, field={pubsub}.{topic}.rules, expected=one unconditional route, observed={rules}");
                }

                bool? rawPayload = null;
                ReadPayloadMode(sub);
                if (sub.TryGetProperty("metadata", out JsonElement metadata) && metadata.ValueKind != JsonValueKind.Null)
                {
                    ReadPayloadMode(metadata);
                }

                void ReadPayloadMode(JsonElement container)
                {
                    foreach (JsonProperty property in container.EnumerateObject())
                    {
                        if (string.Equals(property.Name, "rawPayload", StringComparison.OrdinalIgnoreCase))
                        {
                            if (rawPayload.HasValue || !bool.TryParse(property.Value.ToString(), out bool parsed))
                            {
                                throw new InvalidDataException($"source=metadata, resource={observedAppId}, field={pubsub}.{topic}.rawPayload, expected=single boolean, observed={property.Value}");
                            }

                            rawPayload = parsed;
                        }
                    }
                }

                subscriptions.Add(new SubscriptionTopologyEntry(
                    Name: $"{pubsub}:{topic}",
                    PubSubName: pubsub,
                    Topic: topic,
                    Route: path.GetString()!,
                    DeadLetterTopic: dlq,
                    RawPayload: rawPayload ?? false,
                    Scopes: [observedAppId]));
            }
        }

        subscriptions.Sort(static (a, b) => string.CompareOrdinal(a.SubscriptionKey, b.SubscriptionKey));

        return new LiveSidecarObservation(
            AppId: observedAppId,
            RuntimeVersion: runtimeVersion,
            EffectiveArgs: args,
            LoadedComponents: components,
            LoadedSubscriptions: subscriptions,
            AppHealthEndpointVerified: healthVerified,
            ResiliencyLoaded: resiliencyLoaded,
            SanitizedLogs: string.Empty);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            try
            {
                _process.Kill(entireProcessTree: true);
                _ = _process.WaitForExit(3000);
            }
            catch (InvalidOperationException)
            {
            }
        }

        _process.Dispose();
        return ValueTask.CompletedTask;
    }
}
