using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>
/// DAPR-backed implementation of <see cref="IProjectionCommandService"/>.
/// All write methods delegate to EventStore via DAPR service invocation — never writes directly.
/// </summary>
public sealed class DaprProjectionCommandService : IProjectionCommandService {
    private const int MaxProblemDetailsBytes = 65_536;
    private const string ErrorNoOperation = "error-no-operation";

    private readonly IAdminAuthContext _authContext;
    private readonly DaprClient _daprClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<DaprProjectionCommandService> _logger;
    private readonly AdminServerOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprProjectionCommandService"/> class.
    /// </summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="httpClientFactory">The HTTP client factory for DAPR service invocation.</param>
    /// <param name="options">The admin server options.</param>
    /// <param name="authContext">The admin auth context for JWT forwarding.</param>
    /// <param name="logger">The logger.</param>
    public DaprProjectionCommandService(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IOptions<AdminServerOptions> options,
        IAdminAuthContext authContext,
        ILogger<DaprProjectionCommandService> logger) {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(authContext);
        ArgumentNullException.ThrowIfNull(logger);
        _daprClient = daprClient;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _authContext = authContext;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<AdminOperationResult> PauseProjectionAsync(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => await InvokeEventStorePostAsync(
            $"api/v1/admin/projections/{Uri.EscapeDataString(tenantId)}/{Uri.EscapeDataString(projectionName)}/pause",
            new { tenantId },
            ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<AdminOperationResult> ResumeProjectionAsync(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => await InvokeEventStorePostAsync(
            $"api/v1/admin/projections/{Uri.EscapeDataString(tenantId)}/{Uri.EscapeDataString(projectionName)}/resume",
            new { tenantId },
            ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<AdminOperationResult> ResetProjectionAsync(
        string tenantId,
        string projectionName,
        long? fromPosition,
        CancellationToken ct = default)
        => await InvokeEventStorePostAsync(
            $"api/v1/admin/projections/{Uri.EscapeDataString(tenantId)}/{Uri.EscapeDataString(projectionName)}/reset",
            new { tenantId, fromPosition },
            ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<AdminOperationResult> ReplayProjectionAsync(
        string tenantId,
        string projectionName,
        long fromPosition,
        long toPosition,
        CancellationToken ct = default)
        => await InvokeEventStorePostAsync(
            $"api/v1/admin/projections/{Uri.EscapeDataString(tenantId)}/{Uri.EscapeDataString(projectionName)}/replay",
            new { tenantId, fromPosition, toPosition },
            ct).ConfigureAwait(false);

    private async Task<AdminOperationResult> InvokeEventStorePostAsync<TRequest>(
        string endpoint,
        TRequest request,
        CancellationToken ct) {
        bool dispatched = false;
        try {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.ServiceInvocationTimeoutSeconds));

            using HttpRequestMessage httpRequest = _daprClient.CreateInvokeMethodRequest(
                _options.EventStoreAppId, endpoint, request)
                ?? CreateFallbackRequest(endpoint, request);

            string? token = _authContext.GetToken();
            if (token is not null) {
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            httpRequest.Options.Set(AdminMutationTransport.SingleAttempt, true);
            HttpClient httpClient = _httpClientFactory.CreateClient();
            ct.ThrowIfCancellationRequested();
            dispatched = true;
            using HttpResponseMessage httpResponse = await httpClient.SendAsync(httpRequest, cts.Token).ConfigureAwait(false);
            if (!httpResponse.IsSuccessStatusCode) {
                return await MapFailureResponseAsync(httpResponse, cts.Token).ConfigureAwait(false);
            }

            AdminOperationResult? result = await httpResponse.Content.ReadFromJsonAsync<AdminOperationResult>(cts.Token).ConfigureAwait(false);

            if (httpResponse.StatusCode == HttpStatusCode.Accepted && result?.ErrorCode == "operation-in-flight"
                && !string.IsNullOrWhiteSpace(result.OperationId) && result.OperationId != ErrorNoOperation) {
                return result with { State = "pending" };
            }

            return result ?? new AdminOperationResult(false, ErrorNoOperation, "Null response from EventStore", "NULL_RESPONSE");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) {
            _logger.LogWarning("EventStore endpoint '{Endpoint}' timed out.", endpoint);
            return new AdminOperationResult(false, ErrorNoOperation, "Service invocation timed out", "TIMEOUT");
        }
        catch (OperationCanceledException) when (dispatched) {
            return new AdminOperationResult(false, ErrorNoOperation, "Acknowledgement lost after dispatch.", "TIMEOUT");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Failed to invoke EventStore endpoint '{Endpoint}'.", endpoint);
            return new AdminOperationResult(false, ErrorNoOperation, ex.Message, GetErrorCode(ex));
        }
    }

    private static string GetErrorCode(Exception exception) {
        Exception current = exception;
        while (true) {
            if (current is HttpRequestException httpRequestException && httpRequestException.StatusCode is HttpStatusCode statusCode) {
                return ((int)statusCode).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            object? reflectedStatus = current.GetType().GetProperty("StatusCode")?.GetValue(current);
            if (reflectedStatus is not null) {
                return reflectedStatus.ToString() ?? current.GetType().Name;
            }

            if (current.InnerException is null) {
                return current.GetType().Name;
            }

            current = current.InnerException;
        }
    }

    private static async Task<AdminOperationResult> MapFailureResponseAsync(
        HttpResponseMessage httpResponse,
        CancellationToken cancellationToken) {
        string statusCode = ((int)httpResponse.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture);
        string statusMessage = GetStatusMessage(httpResponse);
        if (IsJsonResponse(httpResponse)) {
            try {
                using JsonDocument? document = await TryReadBoundedJsonAsync(httpResponse, cancellationToken).ConfigureAwait(false);
                if (document is null) {
                    return new AdminOperationResult(false, ErrorNoOperation, statusMessage, statusCode);
                }

                JsonElement root = document.RootElement;
                string? detail = GetString(root, "detail");
                string? reasonCode = GetString(root, "reasonCode");
                string? title = GetString(root, "title");
                return new AdminOperationResult(
                    false,
                    ErrorNoOperation,
                    detail ?? title ?? statusMessage,
                    string.IsNullOrWhiteSpace(reasonCode) ? statusCode : reasonCode);
            }
            catch (JsonException) {
                // Fall back to status metadata below.
            }
        }

        return new AdminOperationResult(false, ErrorNoOperation, statusMessage, statusCode);
    }

    private static async Task<JsonDocument?> TryReadBoundedJsonAsync(
        HttpResponseMessage httpResponse,
        CancellationToken cancellationToken) {
        if (httpResponse.Content.Headers.ContentLength > MaxProblemDetailsBytes) {
            return null;
        }

        using Stream stream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream(capacity: Math.Min(MaxProblemDetailsBytes, (int)(httpResponse.Content.Headers.ContentLength ?? MaxProblemDetailsBytes)));
        byte[] chunk = new byte[8192];
        int totalRead = 0;
        while (true) {
            int read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0) {
                break;
            }

            totalRead += read;
            if (totalRead > MaxProblemDetailsBytes) {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return await JsonDocument.ParseAsync(buffer, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static string GetStatusMessage(HttpResponseMessage httpResponse)
        => string.IsNullOrWhiteSpace(httpResponse.ReasonPhrase)
            ? httpResponse.StatusCode.ToString()
            : httpResponse.ReasonPhrase;

    private static bool IsJsonResponse(HttpResponseMessage response) {
        string? mediaType = response.Content.Headers.ContentType?.MediaType;
        return mediaType is not null
            && (mediaType.Contains("json", StringComparison.OrdinalIgnoreCase)
                || mediaType.Contains("problem+json", StringComparison.OrdinalIgnoreCase));
    }

    private static string? GetString(JsonElement root, string propertyName)
        => root.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static HttpRequestMessage CreateFallbackRequest<TRequest>(string endpoint, TRequest request)
        => new(HttpMethod.Post, endpoint) {
            Content = JsonContent.Create(request),
        };
}
