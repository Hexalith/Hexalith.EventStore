using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>
/// DAPR-backed implementation of <see cref="IDeadLetterCommandService"/>.
/// All write methods delegate to the EventStore operations workload via DAPR service invocation.
/// </summary>
public sealed class DaprDeadLetterCommandService : IDeadLetterCommandService {
    private const string ErrorNoOperation = "error-no-operation";

    private readonly IAdminAuthContext _authContext;
    private readonly DaprClient _daprClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<DaprDeadLetterCommandService> _logger;
    private readonly AdminServerOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprDeadLetterCommandService"/> class.
    /// </summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="httpClientFactory">The HTTP client factory for DAPR service invocation.</param>
    /// <param name="options">The admin server options.</param>
    /// <param name="authContext">The admin auth context for JWT forwarding.</param>
    /// <param name="logger">The logger.</param>
    public DaprDeadLetterCommandService(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IOptions<AdminServerOptions> options,
        IAdminAuthContext authContext,
        ILogger<DaprDeadLetterCommandService> logger) {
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
    /// <remarks>
    /// Each call is a new operator decision. Operations derives a fixed identity for a request without an action ID,
    /// so a retry after a failed campaign would read back the stored failure instead of replaying. A fresh action ID
    /// is generated once per call, before sending, so transport retries of the same request reuse it.
    /// </remarks>
    public Task<AdminOperationResult> RetryDeadLettersAsync(
        string tenantId,
        IReadOnlyList<string> messageIds,
        CancellationToken ct = default)
        => RetryDeadLettersAsync(tenantId, messageIds, NewActionId(), ct);

    /// <inheritdoc/>
    public Task<AdminOperationResult> RetryDeadLettersAsync(string tenantId, IReadOnlyList<string> messageIds, string actionId, CancellationToken ct = default)
        => InvokeOperationsPostAsync("internal/dead-letters/retry", new { tenantId, messageIds, actionId }, ct);

    /// <inheritdoc/>
    /// <remarks>Generates one fresh action ID per call; see <see cref="RetryDeadLettersAsync(string, IReadOnlyList{string}, CancellationToken)"/>.</remarks>
    public Task<AdminOperationResult> SkipDeadLettersAsync(
        string tenantId,
        IReadOnlyList<string> messageIds,
        CancellationToken ct = default)
        => SkipDeadLettersAsync(tenantId, messageIds, NewActionId(), ct);

    /// <inheritdoc/>
    public Task<AdminOperationResult> SkipDeadLettersAsync(string tenantId, IReadOnlyList<string> messageIds, string actionId, CancellationToken ct = default)
        => InvokeOperationsPostAsync("internal/dead-letters/skip", new { tenantId, messageIds, actionId }, ct);

    /// <inheritdoc/>
    /// <remarks>Generates one fresh action ID per call; see <see cref="RetryDeadLettersAsync(string, IReadOnlyList{string}, CancellationToken)"/>.</remarks>
    public Task<AdminOperationResult> ArchiveDeadLettersAsync(
        string tenantId,
        IReadOnlyList<string> messageIds,
        CancellationToken ct = default)
        => ArchiveDeadLettersAsync(tenantId, messageIds, NewActionId(), ct);

    /// <inheritdoc/>
    public Task<AdminOperationResult> ArchiveDeadLettersAsync(string tenantId, IReadOnlyList<string> messageIds, string actionId, CancellationToken ct = default)
        => InvokeOperationsPostAsync("internal/dead-letters/archive", new { tenantId, messageIds, actionId }, ct);

    private async Task<AdminOperationResult> InvokeOperationsPostAsync<TRequest>(
        string endpoint,
        TRequest request,
        CancellationToken ct) {
        bool dispatched = false;
        try {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.ServiceInvocationTimeoutSeconds));

            using HttpRequestMessage httpRequest = _daprClient.CreateInvokeMethodRequest(
                HttpMethod.Post,
                _options.OperationsAppId,
                endpoint);
            httpRequest.Content = JsonContent.Create(request);

            string? token = _authContext.GetToken();
            if (token is not null) {
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            httpRequest.Options.Set(AdminMutationTransport.SingleAttempt, true);
            HttpClient httpClient = _httpClientFactory.CreateClient();
            ct.ThrowIfCancellationRequested();
            dispatched = true;
            using HttpResponseMessage httpResponse = await httpClient.SendAsync(httpRequest, cts.Token).ConfigureAwait(false);
            _ = httpResponse.EnsureSuccessStatusCode();
            AdminOperationResult? result = await httpResponse.Content.ReadFromJsonAsync<AdminOperationResult>(cts.Token).ConfigureAwait(false);

            return result ?? new AdminOperationResult(false, ErrorNoOperation, "Null response from EventStore", "NULL_RESPONSE");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) {
            _logger.LogWarning("Operations endpoint '{Endpoint}' timed out.", endpoint);
            return new AdminOperationResult(false, ErrorNoOperation, "Service invocation timed out", "TIMEOUT");
        }
        catch (OperationCanceledException) when (dispatched) {
            return new AdminOperationResult(false, ErrorNoOperation, "Acknowledgement lost after dispatch.", "TIMEOUT");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning("Operations endpoint '{Endpoint}' failed. FailureType={FailureType}", endpoint, ex.GetType().Name);
            string errorCode = GetErrorCode(ex);
            return new AdminOperationResult(false, ErrorNoOperation, "The recovery action is unavailable.", errorCode) {
                State = dispatched && errorCode == "Unavailable" ? "indeterminate" : null,
            };
        }
    }

    private static string NewActionId() => UniqueIdHelper.GenerateSortableUniqueStringId();

    private static string GetErrorCode(Exception exception) {
        Exception current = exception;
        while (true) {
            if (current is HttpRequestException httpRequestException && httpRequestException.StatusCode is HttpStatusCode statusCode) {
                return MapHttpStatusToErrorCode(statusCode);
            }

            object? reflectedStatus = current.GetType().GetProperty("StatusCode")?.GetValue(current);
            if (reflectedStatus is HttpStatusCode reflectedHttpStatus) {
                return MapHttpStatusToErrorCode(reflectedHttpStatus);
            }

            if (reflectedStatus is not null) {
                return reflectedStatus.ToString() ?? current.GetType().Name;
            }

            if (current.InnerException is null) {
                return current.GetType().Name;
            }

            current = current.InnerException;
        }
    }

    private static string MapHttpStatusToErrorCode(HttpStatusCode statusCode) => statusCode switch {
        HttpStatusCode.ServiceUnavailable => "Unavailable",
        HttpStatusCode.NotFound => "NotFound",
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Unauthorized",
        HttpStatusCode.BadRequest
            or HttpStatusCode.Conflict
            or HttpStatusCode.UnprocessableEntity
            or HttpStatusCode.MethodNotAllowed
            or HttpStatusCode.Gone => "InvalidOperation",
        _ => ((int)statusCode).ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
