
using System.Text.Json;

using Hexalith.EventStore.ServiceDefaults;

namespace Hexalith.EventStore.HealthChecks;

/// <summary>
/// Default <see cref="IDaprActorPlacementProbe"/> that reads the local DAPR sidecar's
/// <c>/v1.0/metadata</c> document and extracts the <c>actorRuntime</c> placement state.
/// </summary>
/// <remarks>
/// The typed <c>DaprClient.GetMetadataAsync</c> result does not expose <c>actorRuntime.hostReady</c>
/// or <c>actorRuntime.placement</c> (it surfaces only the registered actor type list), so this probe
/// reads the raw metadata JSON over HTTP. The endpoint is resolved from the sidecar-injected
/// <c>DAPR_HTTP_ENDPOINT</c> / <c>DAPR_HTTP_PORT</c> environment variables (default port 3500).
/// The configured <c>DAPR_API_TOKEN</c> authenticates this request without changing shared client headers.
/// </remarks>
public sealed class DaprActorPlacementProbe : IDaprActorPlacementProbe {
    /// <summary>Gets the keyed service name of the dedicated single-sample metadata probe HTTP client.</summary>
    internal const string HttpClientKey = "EventStore.ActorPlacementProbe";

    /// <summary>Gets the upper bound in bytes accepted for a DAPR <c>/v1.0/metadata</c> response.</summary>
    internal const int MaxMetadataBytes = 256 * 1024;

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly string? _apiToken;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprActorPlacementProbe"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client used to call the local sidecar.</param>
    /// <param name="configuration">Application configuration providing the DAPR HTTP endpoint.</param>
    public DaprActorPlacementProbe(HttpClient httpClient, IConfiguration configuration) {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _apiToken = configuration["DAPR_API_TOKEN"];
    }

    /// <summary>Creates a single-sample, non-redirecting, bounded HTTP client independent of application resilience defaults.</summary>
    /// <returns>A configured <see cref="HttpClient"/> for local sidecar metadata probes.</returns>
    internal static HttpClient CreateHttpClient()
        => new(new SocketsHttpHandler {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        }) { MaxResponseContentBufferSize = MaxMetadataBytes };

    /// <inheritdoc/>
    public async Task<DaprActorPlacementStatus> CheckAsync(CancellationToken cancellationToken) {
        string metadataUri = $"{DaprHttpOrigin.Resolve(_configuration)}/v1.0/metadata";
        using var request = new HttpRequestMessage(HttpMethod.Get, metadataUri);
        if (!string.IsNullOrWhiteSpace(_apiToken)) {
            request.Headers.Add("dapr-api-token", _apiToken);
        }

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();

        using JsonDocument document = await ParseBoundedJsonAsync(response.Content, cancellationToken)
            .ConfigureAwait(false);

        if (!document.RootElement.TryGetProperty("actorRuntime", out JsonElement actorRuntime)
            || actorRuntime.ValueKind != JsonValueKind.Object) {
            // Metadata responded but exposes no actor runtime section — treat as host-not-ready.
            return new DaprActorPlacementStatus(MetadataReachable: true, HostReady: false, Placement: null, RuntimeStatus: null);
        }

        bool hostReady = actorRuntime.TryGetProperty("hostReady", out JsonElement hostReadyElement)
            && hostReadyElement.ValueKind is JsonValueKind.True or JsonValueKind.False
            && hostReadyElement.GetBoolean();
        string? placement = actorRuntime.TryGetProperty("placement", out JsonElement placementElement)
            ? placementElement.GetString()
            : null;
        string? runtimeStatus = actorRuntime.TryGetProperty("runtimeStatus", out JsonElement runtimeStatusElement)
            ? runtimeStatusElement.GetString()
            : null;

        return new DaprActorPlacementStatus(MetadataReachable: true, hostReady, placement, runtimeStatus);
    }

    private static async Task<JsonDocument> ParseBoundedJsonAsync(HttpContent content, CancellationToken cancellationToken) {
        Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false)) {
            using var buffer = new MemoryStream();
            byte[] chunk = new byte[8192];
            int total = 0;
            while (true) {
                int read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
                if (read == 0) {
                    break;
                }

                total += read;
                if (total > MaxMetadataBytes) {
                    throw new InvalidDataException($"DAPR metadata response exceeded the {MaxMetadataBytes}-byte limit.");
                }

                buffer.Write(chunk, 0, read);
            }

            return JsonDocument.Parse(buffer.GetBuffer().AsMemory(0, (int)buffer.Length));
        }
    }
}
