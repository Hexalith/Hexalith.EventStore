using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Hexalith.EventStore.Contracts.Identity;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Commands;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>
/// DAPR-backed implementation of <see cref="IStreamQueryService"/>.
/// Event data reads delegate to EventStore via InvokeMethodAsync because
/// actor state uses a different key namespace not accessible via plain GetStateAsync.
/// </summary>
public sealed class DaprStreamQueryService : IStreamQueryService {
    private readonly IAdminAuthContext _authContext;
    private readonly DaprClient _daprClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<DaprStreamQueryService> _logger;
    private readonly AdminServerOptions _options;
    private static readonly ISet<string> ProtectedProblemTypes = new HashSet<string>(StringComparer.Ordinal) {
        UnreadableProtectedDataProblem.TypeUri,
        CryptoShreddingWorkflowProblem.TypeUri,
        RestoredBackupAdmissionProblem.TypeUri,
    };

    private static readonly ISet<string> SafeProblemExtensions = new HashSet<string>(StringComparer.Ordinal) {
        "correlationId",
        "reasonCode",
        "tenantId",
        "stage",
        UnreadableProtectedDataProblem.ExtensionReasonCategory,
        UnreadableProtectedDataProblem.ExtensionStage,
        UnreadableProtectedDataProblem.ExtensionSequenceNumber,
        UnreadableProtectedDataProblem.ExtensionCheckpointId,
        UnreadableProtectedDataProblem.ExtensionDomain,
        UnreadableProtectedDataProblem.ExtensionAggregateId,
        UnreadableProtectedDataProblem.ExtensionMetadataVersion,
        UnreadableProtectedDataProblem.ExtensionRetryable,
        UnreadableProtectedDataProblem.ExtensionPermanent,
        CryptoShreddingWorkflowProblem.ExtensionWorkflowId,
        CryptoShreddingWorkflowProblem.ExtensionWorkflowState,
        CryptoShreddingWorkflowProblem.ExtensionReasonCode,
        CryptoShreddingWorkflowProblem.ExtensionNextAction,
        CryptoShreddingWorkflowProblem.ExtensionTenantId,
        CryptoShreddingWorkflowProblem.ExtensionDomain,
        CryptoShreddingWorkflowProblem.ExtensionAggregateId,
        CryptoShreddingWorkflowProblem.ExtensionFromSequence,
        CryptoShreddingWorkflowProblem.ExtensionToSequence,
        CryptoShreddingWorkflowProblem.ExtensionCorrelationId,
        CryptoShreddingWorkflowProblem.ExtensionAuditId,
        CryptoShreddingWorkflowProblem.ExtensionIrreversibleDecisionRecorded,
        RestoredBackupAdmissionProblem.ExtensionAdmissionId,
        RestoredBackupAdmissionProblem.ExtensionAdmissionState,
        RestoredBackupAdmissionProblem.ExtensionReasonCode,
        RestoredBackupAdmissionProblem.ExtensionNextAction,
        RestoredBackupAdmissionProblem.ExtensionTenantId,
        RestoredBackupAdmissionProblem.ExtensionDomain,
        RestoredBackupAdmissionProblem.ExtensionBackupManifestId,
        RestoredBackupAdmissionProblem.ExtensionMetadataVersion,
        RestoredBackupAdmissionProblem.ExtensionWatermarkConflict,
        RestoredBackupAdmissionProblem.ExtensionCorrelationId,
        RestoredBackupAdmissionProblem.ExtensionAuditId,
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprStreamQueryService"/> class.
    /// </summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="httpClientFactory">The HTTP client factory for DAPR service invocation.</param>
    /// <param name="options">The admin server options.</param>
    /// <param name="authContext">The admin auth context for JWT forwarding.</param>
    /// <param name="logger">The logger.</param>
    public DaprStreamQueryService(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IOptions<AdminServerOptions> options,
        IAdminAuthContext authContext,
        ILogger<DaprStreamQueryService> logger) {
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
    public async Task<PagedResult<CommandSummary>> GetRecentCommandsAsync(
        string? tenantId,
        string? status,
        string? commandType,
        int count = 1000,
        CancellationToken ct = default) {
        if (tenantId is not null && !TenantCanonicalizer.TryCanonicalize(tenantId, out tenantId))
            throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
        string? platformScope = ResolvePlatformReadScope(tenantId);
        string endpoint = "api/v1/admin/streams/commands";
        var queryParams = new List<string> { $"count={count}" };
        if (!string.IsNullOrWhiteSpace(tenantId)) {
            queryParams.Add($"tenantId={Uri.EscapeDataString(tenantId)}");
        }

        if (!string.IsNullOrWhiteSpace(status)) {
            queryParams.Add($"status={Uri.EscapeDataString(status)}");
        }

        if (!string.IsNullOrWhiteSpace(commandType)) {
            queryParams.Add($"commandType={Uri.EscapeDataString(commandType)}");
        }

        endpoint += "?" + string.Join("&", queryParams);

        try {
            PagedResult<CommandSummary>? result = await InvokeEventStoreAsync<PagedResult<CommandSummary>>(
                HttpMethod.Get, endpoint, ct, platformScope: platformScope).ConfigureAwait(false);
            return result ?? new PagedResult<CommandSummary>([], 0, null);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to get recent commands via DAPR service invocation to '{AppId}'.", _options.EventStoreAppId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<PagedResult<StreamSummary>> GetRecentlyActiveStreamsAsync(
        string? tenantId,
        string? domain,
        int count = 1000,
        CancellationToken ct = default)
        => await ReadRecentActivityAsync(tenantId, domain, count, ct).ConfigureAwait(false)
            ?? new PagedResult<StreamSummary>([], 0, null);

    /// <summary>Reads recent activity for local diagnostics and preserves source absence when supported.</summary>
    /// <param name="service">The configured stream query implementation.</param>
    /// <param name="tenantId">The requested tenant scope.</param>
    /// <param name="domain">The optional domain filter.</param>
    /// <param name="count">The maximum number of rows.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The authorized page, or null when the activity source is missing.</returns>
    internal static async Task<PagedResult<StreamSummary>?> ReadRecentActivityAsync(
        IStreamQueryService service, string? tenantId, string? domain, int count, CancellationToken ct)
        => service is DaprStreamQueryService dapr
            ? await dapr.ReadRecentActivityAsync(tenantId, domain, count, ct).ConfigureAwait(false)
            : await service.GetRecentlyActiveStreamsAsync(tenantId, domain, count, ct).ConfigureAwait(false);

    private async Task<PagedResult<StreamSummary>?> ReadRecentActivityAsync(
        string? tenantId,
        string? domain,
        int count,
        CancellationToken ct) {
        if (tenantId is not null && !TenantCanonicalizer.TryCanonicalize(tenantId, out tenantId))
            throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
        _ = ResolvePlatformReadScope(tenantId);
        const string indexKey = StreamActivityIndexKeys.VerifiedRecent;
        try {
            List<StreamSummary>? result = await _daprClient
                .GetStateAsync<List<StreamSummary>>(_options.StateStoreName, indexKey, ConsistencyMode.Strong, cancellationToken: ct)
                .ConfigureAwait(false);

            if (result is null) {
                _logger.LogDebug("Verified stream activity index '{IndexKey}' is unavailable.", indexKey);
                return null;
            }

            IEnumerable<StreamSummary> filtered = result;

            if (!string.IsNullOrWhiteSpace(tenantId)) {
                filtered = filtered.Where(s => TenantCanonicalizer.TryCanonicalize(s.TenantId, out string candidate)
                    && string.Equals(candidate, tenantId, StringComparison.Ordinal));
            }

            if (!string.IsNullOrWhiteSpace(domain)) {
                filtered = filtered.Where(s => s.Domain.Equals(domain, StringComparison.OrdinalIgnoreCase));
            }

            var filteredList = filtered.ToList();
            IReadOnlyList<StreamSummary> page = filteredList
                .OrderByDescending(s => s.LastActivityUtc)
                .Take(count)
                .ToList();
            return new PagedResult<StreamSummary>(page, filteredList.Count, null);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to read stream activity index '{IndexKey}' from state store '{StateStore}'.", indexKey, _options.StateStoreName);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<PagedResult<TimelineEntry>> GetStreamTimelineAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long? fromSequence,
        long? toSequence,
        int count = 100,
        CancellationToken ct = default) {
        int maxEvents = _options.MaxTimelineEvents;
        count = Math.Clamp(count, 1, maxEvents);
        if (fromSequence.HasValue && toSequence.HasValue
            && toSequence.Value > fromSequence.Value + maxEvents) {
            toSequence = fromSequence.Value + maxEvents;
        }

        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/timeline";
        string query = BuildQueryString(fromSequence, toSequence, count);
        if (query.Length > 0) {
            endpoint += "?" + query;
        }

        try {
            PagedResult<TimelineEntry>? result = await InvokeEventStoreAsync<PagedResult<TimelineEntry>>(
                HttpMethod.Get, endpoint, ct).ConfigureAwait(false);
            return result ?? new PagedResult<TimelineEntry>([], 0, null);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to get stream timeline for {TenantId}/{Domain}/{AggregateId} via DAPR service invocation to '{AppId}'.", tenantId, domain, aggregateId, _options.EventStoreAppId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<AggregateStateSnapshot> GetAggregateStateAtPositionAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default) {
        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/state?at={sequenceNumber}";
        try {
            AggregateStateSnapshot? result = await InvokeEventStoreAsync<AggregateStateSnapshot>(
                HttpMethod.Get, endpoint, ct).ConfigureAwait(false);
            return result ?? throw new KeyNotFoundException("Aggregate state not found at the specified position.");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) {
            throw new KeyNotFoundException("Aggregate state not found at the specified position.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest) {
            throw new ArgumentException("Invalid sequence position for aggregate state.");
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to get aggregate state at position {Sequence} for {TenantId}/{Domain}/{AggregateId} via DAPR service invocation to '{AppId}'.", sequenceNumber, tenantId, domain, aggregateId, _options.EventStoreAppId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<AggregateStateDiff> DiffAggregateStateAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long fromSequence,
        long toSequence,
        CancellationToken ct = default) {
        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/diff?from={fromSequence}&to={toSequence}";
        try {
            AggregateStateDiff? result = await InvokeEventStoreAsync<AggregateStateDiff>(
                HttpMethod.Get, endpoint, ct).ConfigureAwait(false);
            return result ?? throw new KeyNotFoundException("Aggregate state diff not found for the specified range.");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) {
            throw new KeyNotFoundException("Aggregate state diff not found for the specified range.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest) {
            throw new ArgumentException("Invalid sequence range for aggregate state diff.");
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to diff aggregate state for {TenantId}/{Domain}/{AggregateId} via DAPR service invocation to '{AppId}'.", tenantId, domain, aggregateId, _options.EventStoreAppId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<AggregateBlameView> GetAggregateBlameAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long? atSequence,
        CancellationToken ct = default) {
        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/blame";
        var queryParams = new List<string>();
        if (atSequence.HasValue) {
            queryParams.Add($"at={atSequence.Value}");
        }

        queryParams.Add($"maxEvents={_options.MaxBlameEvents}");
        queryParams.Add($"maxFields={_options.MaxBlameFields}");
        endpoint += "?" + string.Join("&", queryParams);

        try {
            // Use 30-second timeout for blame (longer than default because blame replays the entire event stream)
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(30));

            AggregateBlameView? result = await InvokeEventStoreAsync<AggregateBlameView>(
                HttpMethod.Get, endpoint, cts.Token).ConfigureAwait(false);
            return result ?? new AggregateBlameView(tenantId, domain, aggregateId, atSequence ?? 0, DateTimeOffset.MinValue, [], false, false);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Failed to compute blame for {TenantId}/{Domain}/{AggregateId}.", tenantId, domain, aggregateId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<EventStepFrame> GetEventStepFrameAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default) {
        if (sequenceNumber < 1) {
            throw new ArgumentException("sequenceNumber must be >= 1.");
        }

        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/step?at={sequenceNumber}";

        try {
            // Use 30-second timeout (same as blame — single state reconstruction + diff is comparable workload)
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(30));

            EventStepFrame? result = await InvokeEventStoreAsync<EventStepFrame>(
                HttpMethod.Get, endpoint, cts.Token).ConfigureAwait(false);
            return result ?? new EventStepFrame(tenantId, domain, aggregateId, sequenceNumber, string.Empty, DateTimeOffset.MinValue, string.Empty, string.Empty, string.Empty, "{}", "{}", [], 0);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Failed to get event step frame for {TenantId}/{Domain}/{AggregateId} at {SequenceNumber}.", tenantId, domain, aggregateId, sequenceNumber);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<BisectResult> BisectAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long goodSequence,
        long badSequence,
        IReadOnlyList<string>? fieldPaths,
        CancellationToken ct = default) {
        if (goodSequence < 0) {
            throw new ArgumentException("goodSequence must be >= 0.");
        }

        if (badSequence < 0) {
            throw new ArgumentException("badSequence must be >= 0.");
        }

        if (goodSequence >= badSequence) {
            throw new ArgumentException("goodSequence must be less than badSequence.");
        }

        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/bisect";
        var queryParams = new List<string>
        {
            $"good={goodSequence}",
            $"bad={badSequence}",
            $"maxSteps={_options.MaxBisectSteps}",
            $"maxFields={_options.MaxBisectFields}",
        };

        if (fieldPaths is { Count: > 0 }) {
            queryParams.Add($"fields={Uri.EscapeDataString(string.Join(",", fieldPaths))}");
        }

        endpoint += "?" + string.Join("&", queryParams);

        try {
            // Use 60-second timeout for bisect (longer than blame's 30s because bisect performs O(log N) state reconstructions)
            BisectResult? result = await InvokeEventStoreAsync<BisectResult>(
                HttpMethod.Get, endpoint, ct, timeoutSeconds: 60).ConfigureAwait(false);
            return result ?? new BisectResult(tenantId, domain, aggregateId, goodSequence, badSequence, DateTimeOffset.MinValue, string.Empty, string.Empty, string.Empty, [], [], [], 0, false);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Failed to bisect aggregate state for {TenantId}/{Domain}/{AggregateId}.", tenantId, domain, aggregateId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<EventDetail> GetEventDetailAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default) {
        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/events/{sequenceNumber}";
        try {
            EventDetail? result = await InvokeEventStoreAsync<EventDetail>(
                HttpMethod.Get, endpoint, ct).ConfigureAwait(false);
            return result ?? throw new KeyNotFoundException("Event not found.");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) {
            throw new KeyNotFoundException("Event not found.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest) {
            throw new ArgumentException("Parameter 'sequenceNumber' must be >= 1.");
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to get event detail at {Sequence} for {TenantId}/{Domain}/{AggregateId} via DAPR service invocation to '{AppId}'.", sequenceNumber, tenantId, domain, aggregateId, _options.EventStoreAppId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<SandboxResult?> SandboxCommandAsync(
        string tenantId,
        string domain,
        string aggregateId,
        SandboxCommandRequest request,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.CommandType)) {
            throw new ArgumentException("CommandType is required.");
        }

        if (request.AtSequence.HasValue && request.AtSequence.Value < 0) {
            throw new ArgumentException("AtSequence must be >= 0 when provided.");
        }

        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/sandbox";

        try {
            SandboxResult? result = await InvokeEventStoreAsync<SandboxCommandRequest, SandboxResult>(
                endpoint, request, ct).ConfigureAwait(false);
            return result;
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Failed to execute sandbox command for {TenantId}/{Domain}/{AggregateId}.", tenantId, domain, aggregateId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<CausationChain> TraceCausationChainAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default) {
        string endpoint = $"api/v1/admin/streams/{E(tenantId)}/{E(domain)}/{E(aggregateId)}/causation?at={sequenceNumber}";
        try {
            CausationChain? result = await InvokeEventStoreAsync<CausationChain>(
                HttpMethod.Get, endpoint, ct).ConfigureAwait(false);
            return result ?? throw new KeyNotFoundException("Causation chain not found.");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) {
            throw new KeyNotFoundException("Causation chain not found.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest) {
            throw new ArgumentException("Invalid sequence for causation chain.");
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to trace causation chain at {Sequence} for {TenantId}/{Domain}/{AggregateId} via DAPR service invocation to '{AppId}'.", sequenceNumber, tenantId, domain, aggregateId, _options.EventStoreAppId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<CorrelationTraceMap> GetCorrelationTraceMapAsync(
        string tenantId,
        string correlationId,
        string? domain,
        string? aggregateId,
        CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);

        string endpoint = $"api/v1/admin/traces/{E(tenantId)}/{E(correlationId)}";
        var queryParams = new List<string>();
        if (!string.IsNullOrEmpty(domain)) {
            queryParams.Add($"domain={E(domain)}");
        }

        if (!string.IsNullOrEmpty(aggregateId)) {
            queryParams.Add($"aggregateId={E(aggregateId)}");
        }

        if (queryParams.Count > 0) {
            endpoint += "?" + string.Join("&", queryParams);
        }

        try {
            // Use 30-second timeout (trace map scans potentially large event streams)
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(30));

            CorrelationTraceMap? result = await InvokeEventStoreAsync<CorrelationTraceMap>(
                HttpMethod.Get, endpoint, cts.Token).ConfigureAwait(false);
            return result ?? new CorrelationTraceMap(correlationId, tenantId, string.Empty, string.Empty, string.Empty, "Unknown", null, null, null, null, [], [], null, "Unable to retrieve trace map from EventStore.", null, 0, false, null);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to get correlation trace map for {TenantId}/{CorrelationId} via DAPR service invocation to '{AppId}'.", tenantId, correlationId, _options.EventStoreAppId);
            throw;
        }
    }

    private static string E(string value) => Uri.EscapeDataString(value);

    private static IEnumerable<CommandSummary> ApplyCommandStatusFilter(
        IEnumerable<CommandSummary> commands,
        string? status) {
        if (string.IsNullOrWhiteSpace(status)) {
            return commands;
        }

        string normalizedStatus = status.Trim().ToLowerInvariant();
        return normalizedStatus switch {
            "completed" => commands.Where(c => c.Status == CommandStatus.Completed),
            "processing" => commands.Where(c => c.Status is CommandStatus.Received
                or CommandStatus.Processing
                or CommandStatus.EventsStored
                or CommandStatus.EventsPublished),
            "rejected" => commands.Where(c => c.Status == CommandStatus.Rejected),
            "failed" => commands.Where(c => c.Status is CommandStatus.PublishFailed
                or CommandStatus.TimedOut),
            _ when Enum.TryParse(status.Trim(), ignoreCase: true, out CommandStatus parsedStatus)
                => commands.Where(c => c.Status == parsedStatus),
            _ => commands,
        };
    }

    private string? ResolvePlatformReadScope(string? tenantId) {
        string? scope = _authContext.GetValidatedPlatformScope();
        if (tenantId is not null && scope is null) {
            return null;
        }

        if (tenantId is null && string.Equals(scope, AdminPlatformScopeCatalog.Namespace, StringComparison.Ordinal)) {
            return scope;
        }

        throw new UnauthorizedAccessException("An explicit tenant or validated Admin platform read scope is required.");
    }

    private async Task<TResponse?> InvokeEventStoreAsync<TResponse>(
        HttpMethod method,
        string endpoint,
        CancellationToken ct,
        int? timeoutSeconds = null,
        string? platformScope = null) {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds ?? _options.ServiceInvocationTimeoutSeconds));

        using HttpRequestMessage request = _daprClient.CreateInvokeMethodRequest(
            method, _options.EventStoreAppId, endpoint)
            ?? new HttpRequestMessage(method, endpoint);

        string? token = _authContext.GetToken();
        if (token is not null) {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (platformScope is not null) {
            _ = request.Headers.TryAddWithoutValidation("X-Hexalith-Scope", platformScope);
        }

        HttpClient httpClient = _httpClientFactory.CreateClient();
        using HttpResponseMessage httpResponse = await httpClient.SendAsync(request, cts.Token).ConfigureAwait(false);
        await EnsureSuccessOrThrowProtectedProblemAsync(httpResponse, cts.Token).ConfigureAwait(false);
        return await httpResponse.Content.ReadFromJsonAsync<TResponse>(cts.Token).ConfigureAwait(false);
    }

    private async Task<TResponse?> InvokeEventStoreAsync<TRequest, TResponse>(
        string endpoint,
        TRequest body,
        CancellationToken ct,
        int? timeoutSeconds = null) {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds ?? _options.ServiceInvocationTimeoutSeconds));

        using HttpRequestMessage request = _daprClient.CreateInvokeMethodRequest(
            HttpMethod.Post, _options.EventStoreAppId, endpoint)
            ?? new HttpRequestMessage(HttpMethod.Post, endpoint);

        string? token = _authContext.GetToken();
        if (token is not null) {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Content = JsonContent.Create(body);

        HttpClient httpClient2 = _httpClientFactory.CreateClient();
        using HttpResponseMessage httpResponse2 = await httpClient2.SendAsync(request, cts.Token).ConfigureAwait(false);
        await EnsureSuccessOrThrowProtectedProblemAsync(httpResponse2, cts.Token).ConfigureAwait(false);
        return await httpResponse2.Content.ReadFromJsonAsync<TResponse>(cts.Token).ConfigureAwait(false);
    }

    private static async Task EnsureSuccessOrThrowProtectedProblemAsync(HttpResponseMessage response, CancellationToken ct) {
        if (response.IsSuccessStatusCode) {
            return;
        }

        AdminUpstreamProblemException? protectedProblem = await TryReadProtectedProblemAsync(response, ct).ConfigureAwait(false);
        if (protectedProblem is not null) {
            throw protectedProblem;
        }

        _ = response.EnsureSuccessStatusCode();
    }

    private static async Task<AdminUpstreamProblemException?> TryReadProtectedProblemAsync(HttpResponseMessage response, CancellationToken ct) {
        string body;
        try {
            body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch {
            return null;
        }

        if (string.IsNullOrWhiteSpace(body)) {
            return null;
        }

        try {
            using var document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("type", out JsonElement typeElement)) {
                return null;
            }

            string? type = typeElement.GetString();
            if (string.IsNullOrWhiteSpace(type) || !ProtectedProblemTypes.Contains(type)) {
                return null;
            }

            var problem = new ProblemDetails {
                Type = type,
                Title = GetOptionalString(root, "title"),
                Status = GetOptionalInt32(root, "status") ?? (int)response.StatusCode,
                Detail = GetOptionalString(root, "detail"),
                Instance = GetOptionalString(root, "instance"),
            };

            foreach (JsonProperty property in root.EnumerateObject()) {
                if (IsStandardProblemDetailsProperty(property.Name) || !SafeProblemExtensions.Contains(property.Name)) {
                    continue;
                }

                if (TryConvertSafeJsonValue(property.Value, out object? safeValue)) {
                    problem.Extensions[property.Name] = safeValue;
                }
            }

            return new AdminUpstreamProblemException(problem, response.StatusCode);
        }
        catch (JsonException) {
            return null;
        }
    }

    private static bool IsStandardProblemDetailsProperty(string name)
        => name is "type" or "title" or "status" or "detail" or "instance";

    private static string? GetOptionalString(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    private static int? GetOptionalInt32(JsonElement root, string name)
        => root.TryGetProperty(name, out JsonElement element) && element.TryGetInt32(out int value)
            ? value
            : null;

    private static bool TryConvertSafeJsonValue(JsonElement value, out object? safeValue) {
        safeValue = value.ValueKind switch {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number when value.TryGetInt64(out long longValue) => longValue,
            JsonValueKind.Number when value.TryGetDouble(out double doubleValue) => doubleValue,
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => null,
        };

        return value.ValueKind is JsonValueKind.String
            or JsonValueKind.Number
            or JsonValueKind.True
            or JsonValueKind.False
            or JsonValueKind.Null;
    }

    private static string BuildQueryString(long? from, long? to, int count) {
        var parts = new List<string>();
        if (from.HasValue) {
            parts.Add($"from={from.Value}");
        }

        if (to.HasValue) {
            parts.Add($"to={to.Value}");
        }

        parts.Add($"count={count}");
        return string.Join("&", parts);
    }
}
