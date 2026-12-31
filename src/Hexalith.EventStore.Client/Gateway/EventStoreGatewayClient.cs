using System.Collections.Frozen;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Client.Gateway;

/// <summary>
/// HTTP implementation of <see cref="IEventStoreGatewayClient"/>.
/// </summary>
public sealed class EventStoreGatewayClient : IEventStoreGatewayClient {
    private const int MaxMetadataHeaderValueLength = 4096;
    private const int MaxWarningCodeCount = 16;
    private static readonly TimeSpan QueryResponseBodyTimeout = TimeSpan.FromSeconds(30);

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = {
            new ProjectionLifecycleStateJsonConverter(),
            new QueryResponseProvenanceJsonConverter(),
            new JsonStringEnumConverter(),
        },
    };

    private readonly HttpClient _httpClient;
    private readonly EventStoreGatewayClientOptions _options;
    private readonly IEventStoreGatewayWorkloadAssertionSource? _workloadAssertions;
    private readonly IEventStoreGatewayStreamReadProofSource? _streamReadProofs;
    private readonly TimeProvider _clock;

    /// <summary>
    /// Preserves the published three-argument constructor signature for existing compiled consumers.
    /// </summary>
    /// <param name="httpClient">The HTTP client used to communicate with the EventStore gateway.</param>
    /// <param name="options">The gateway client options.</param>
    /// <param name="workloadAssertions">Optional workload assertion source for workload transport requests.</param>
    public EventStoreGatewayClient(
        HttpClient httpClient,
        IOptions<EventStoreGatewayClientOptions> options,
        IEventStoreGatewayWorkloadAssertionSource? workloadAssertions)
        : this(httpClient, options, workloadAssertions, streamReadProofs: null, TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreGatewayClient"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client used to communicate with the EventStore gateway.</param>
    /// <param name="options">The gateway client options.</param>
    /// <param name="workloadAssertions">Optional workload assertion source for workload transport requests.</param>
    /// <param name="streamReadProofs">Optional stream read proof source for bound workload stream reads.</param>
    /// <remarks>
    /// DEC6: this constructor mutates <see cref="HttpClient.MaxResponseContentBufferSize"/> on
    /// the supplied <paramref name="httpClient"/>. Because <see cref="IHttpClientFactory"/>
    /// instances are commonly shared across consumers, the buffer cap applies to ALL endpoints
    /// invoked via the same client. Configure a typed client per gateway when other endpoints
    /// (e.g., large query responses) need a higher cap.
    /// <para>
    /// P16-8P (pass-8): the buffer cap is now applied min-only — the constructor reduces the cap
    /// when the option is smaller than the caller-configured existing value, but it never raises
    /// a lower caller cap. This restores the pre-DEC6-7P behavior and prevents silent behavior
    /// change when callers pre-size HttpClient.MaxResponseContentBufferSize for narrow workloads.
    /// </para>
    /// <para>
    /// P22-7P (pass-7 MEDIUM): when multiple gateway clients are constructed concurrently against
    /// the same shared <see cref="HttpClient"/> with different
    /// <see cref="EventStoreGatewayClientOptions.MaxStreamReadResponseBytes"/> values, the min-only
    /// assignment is still a race (last-writer-wins on the equal-or-smaller branch). The
    /// recommended deployment pattern is one typed client per gateway via named DI options
    /// (<c>services.AddHttpClient&lt;EventStoreGatewayClient&gt;(...)</c>), giving each gateway
    /// its own HttpClient instance. The shared-HttpClient pattern is supported for compatibility
    /// but not optimal under multi-tenant DI configuration.
    /// </para>
    /// </remarks>
    [ActivatorUtilitiesConstructor]
    public EventStoreGatewayClient(
        HttpClient httpClient,
        IOptions<EventStoreGatewayClientOptions> options,
        IEventStoreGatewayWorkloadAssertionSource? workloadAssertions = null,
        IEventStoreGatewayStreamReadProofSource? streamReadProofs = null)
        : this(httpClient, options, workloadAssertions, streamReadProofs, TimeProvider.System)
    {
    }

    /// <summary>Initializes the gateway with a monotonic clock for query body deadlines.</summary>
    internal EventStoreGatewayClient(
        HttpClient httpClient,
        IOptions<EventStoreGatewayClientOptions> options,
        IEventStoreGatewayWorkloadAssertionSource? workloadAssertions,
        IEventStoreGatewayStreamReadProofSource? streamReadProofs,
        TimeProvider clock) {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _workloadAssertions = workloadAssertions;
        _streamReadProofs = streamReadProofs;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        if (_options.MaxStreamReadResponseBytes <= 0) {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxStreamReadResponseBytes must be greater than zero.");
        }

        // P17/DEC6: HttpClient.MaxResponseContentBufferSize is an int. Validate the option
        // value fits before assignment so misconfiguration surfaces as ArgumentOutOfRange at
        // startup rather than as a runtime exception on the first stream read.
        if (_options.MaxStreamReadResponseBytes > int.MaxValue) {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"MaxStreamReadResponseBytes must be <= {int.MaxValue} (HttpClient.MaxResponseContentBufferSize is int).");
        }

        // P16-8P (pass-8): apply min-only. If the caller pre-configured a lower buffer (e.g.,
        // for a narrow query workload), do NOT raise it. Only lower the cap when the option
        // value is more restrictive than the current setting.
        if (_options.MaxStreamReadResponseBytes < _httpClient.MaxResponseContentBufferSize) {
            _httpClient.MaxResponseContentBufferSize = _options.MaxStreamReadResponseBytes;
        }
    }

    /// <inheritdoc />
    public async Task<SubmitCommandResponse> SubmitWorkloadCommandAsync(
        SubmitCommandRequest request, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);
        ValidateProvisioning(request);
        using HttpResponseMessage response = await SendWorkloadAsync(
            HttpMethod.Post, _options.WorkloadCommandPath, request,
            EventStoreGatewayWorkloadOperations.CommandSubmit, request.Tenant, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        SubmitCommandResponse? result = await response.Content
            .ReadFromJsonAsync<SubmitCommandResponse>(JsonOptions, cancellationToken).ConfigureAwait(false);
        return result is { CorrelationId.Length: > 0, MessageId.Length: > 0 }
            ? result
            : throw new EventStoreGatewayException((int)response.StatusCode, "Invalid workload command receipt");
    }

    /// <inheritdoc />
    public async Task<SubmitCommandResponse> SubmitBoundWorkloadCommandAsync(
        BoundWorkloadCommandRequest request, string proof, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        ArgumentException.ThrowIfNullOrWhiteSpace(proof);
        if (proof.Length > 8192) { throw new ArgumentOutOfRangeException(nameof(proof)); }
        ValidateProvisioning(request.Command);
        using HttpResponseMessage response = await SendWorkloadAsync(
            HttpMethod.Post, _options.BoundWorkloadCommandPath, request,
            EventStoreGatewayWorkloadOperations.CommandSubmit, request.Command.Tenant, cancellationToken,
            boundCommandProof: proof).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }
        SubmitCommandResponse? result = await response.Content.ReadFromJsonAsync<SubmitCommandResponse>(JsonOptions, cancellationToken).ConfigureAwait(false);
        return result is { CorrelationId.Length: > 0, MessageId.Length: > 0 }
            && string.Equals(result.MessageId, request.Command.MessageId, StringComparison.Ordinal)
            ? result : throw new EventStoreGatewayException((int)response.StatusCode, "Invalid bound workload command receipt");
    }

    /// <inheritdoc />
    public async Task<GovernedCommandResponse> SendGovernedCommandAsync(GovernedCommandRequest request, string proof,
        bool lookup = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        ArgumentException.ThrowIfNullOrWhiteSpace(proof);
        if (proof.Length > 8192 || _httpClient.DefaultRequestHeaders.Contains("Authorization")
            || _httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Scope")
            || _httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Tenant")
            || !TenantCanonicalizer.TryCanonicalize(request.Command.Tenant, out string tenant)
            || tenant != request.Command.Tenant)
            throw new InvalidOperationException("Governed command transport requires one exact tenant-bound workload scope.");

        string path = "api/v1/commands/bound/workload/governed" + (lookup ? "/receipt" : "");
        using HttpResponseMessage response = await SendWorkloadAsync(HttpMethod.Post, path, request,
            EventStoreGatewayWorkloadOperations.CommandSubmit, tenant, cancellationToken, governedCommandProof: proof)
            .ConfigureAwait(false);
        var status = (int)response.StatusCode switch
        {
            200 => GovernedCommandStatus.Committed,
            409 => GovernedCommandStatus.Conflict,
            404 => GovernedCommandStatus.NotFound,
            403 => GovernedCommandStatus.Refused,
            503 => GovernedCommandStatus.Unknown,
            _ => (GovernedCommandStatus?)null,
        };
        if (status is null)
        {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
            throw new EventStoreGatewayException((int)response.StatusCode, "Invalid governed reply");
        }
        GovernedCommandResponse? result = await response.Content.ReadFromJsonAsync<GovernedCommandResponse>(
            JsonOptions, cancellationToken).ConfigureAwait(false);
        if (result?.Status != status && !(status == GovernedCommandStatus.Unknown && result?.Status == GovernedCommandStatus.Refused)
            || (status == GovernedCommandStatus.Committed) != (result?.Receipt is not null))
            throw new EventStoreGatewayException((int)response.StatusCode, "Invalid governed reply");
        return result!;
    }

    /// <inheritdoc />
    public Task<CommandStatusQueryResponse?> GetWorkloadCommandStatusAsync(
        string tenant, string messageId, CancellationToken cancellationToken = default)
        => GetWorkloadCommandStatusCoreAsync(tenant, messageId, boundCommandProof: null, cancellationToken);

    /// <inheritdoc />
    public Task<CommandStatusQueryResponse?> GetBoundWorkloadCommandStatusAsync(
        string tenant, string messageId, string proof, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(proof);
        if (proof.Length > 8192) {
            throw new ArgumentOutOfRangeException(nameof(proof));
        }

        return GetWorkloadCommandStatusCoreAsync(tenant, messageId, boundCommandProof: proof, cancellationToken);
    }

    private async Task<CommandStatusQueryResponse?> GetWorkloadCommandStatusCoreAsync(
        string tenant, string messageId, string? boundCommandProof, CancellationToken cancellationToken) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenant);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        if (!TenantCanonicalizer.TryCanonicalize(tenant, out string canonicalTenant))
        {
            throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenant));
        }

        if (_httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Tenant")
            || _httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Scope"))
        {
            throw new InvalidOperationException("The workload status route requires exactly one tenant scope.");
        }

        tenant = canonicalTenant;
        string path = $"{_options.WorkloadCommandStatusPath.TrimEnd('/')}/{Uri.EscapeDataString(tenant)}/{Uri.EscapeDataString(messageId)}";
        using HttpResponseMessage response = await SendWorkloadAsync(
            HttpMethod.Get, path, null, EventStoreGatewayWorkloadOperations.CommandStatus,
            tenant, cancellationToken, boundCommandProof: boundCommandProof).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) {
            return null;
        }

        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        CommandStatusQueryResponse? result = await response.Content
            .ReadFromJsonAsync<CommandStatusQueryResponse>(JsonOptions, cancellationToken).ConfigureAwait(false);
        return IsValidCommandStatus(result, messageId)
            && string.Equals(result!.TenantId, tenant, StringComparison.Ordinal)
                ? result
                : throw new EventStoreGatewayException((int)response.StatusCode, "Invalid workload status receipt");
    }

    /// <inheritdoc />
    public async Task<StreamReadPage> ReadWorkloadStreamAsync(
        StreamReadRequest request, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);
        bool platformSource = LegacyTenantStorageMap.IsPlatformSourceRead(request.Tenant, request.Domain);
        bool conflictingTenant = _httpClient.DefaultRequestHeaders.TryGetValues("X-Hexalith-Tenant", out IEnumerable<string>? tenants)
            && (platformSource || !tenants.SequenceEqual([request.Tenant], StringComparer.Ordinal));
        if (request.Tenant.StartsWith("platform:", StringComparison.Ordinal) && !platformSource
            || _httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Scope")
            || conflictingTenant) {
            throw new InvalidOperationException("The workload stream scope is unsupported or conflicting.");
        }
        string? boundProof = _streamReadProofs is null
            ? null
            : await _streamReadProofs.IssueAsync(request, cancellationToken).ConfigureAwait(false);
        if (_streamReadProofs is not null && string.IsNullOrWhiteSpace(boundProof)) {
            throw new InvalidOperationException("EventStore stream read proof is unavailable.");
        }
        using HttpResponseMessage response = await SendWorkloadAsync(
            HttpMethod.Post, _options.WorkloadStreamReadPath, request,
            EventStoreGatewayWorkloadOperations.StreamRead, request.Tenant, cancellationToken,
            boundProof, explicitScope: platformSource ? request.Tenant : null).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        StreamReadPage? result = await response.Content
            .ReadFromJsonAsync<StreamReadPage>(JsonOptions, cancellationToken).ConfigureAwait(false);
        return result is not null
            && string.Equals(result.Tenant, platformSource ? TenantCanonicalizer.ReservedStorageTenant : request.Tenant, StringComparison.Ordinal)
            && string.Equals(result.Domain, request.Domain, StringComparison.Ordinal)
            && string.Equals(result.AggregateId, request.AggregateId, StringComparison.Ordinal)
            ? result
            : throw new EventStoreGatewayException((int)response.StatusCode, "Invalid workload stream response");
    }

    /// <inheritdoc/>
    public async Task<StreamReadPage> ReadNativeSourceScanPageAsync(StreamReadRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!_options.UseWorkloadTransport || request.Tenant.StartsWith("platform:", StringComparison.Ordinal)
            || _httpClient.DefaultRequestHeaders.Contains("Authorization")
            || _httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Scope")
            || _httpClient.DefaultRequestHeaders.Contains("X-Hexalith-Tenant"))
            throw new InvalidOperationException("Native scan requires an independent exact workload transport.");
        string? proof = _streamReadProofs is null ? null
            : await _streamReadProofs.IssueAsync(request, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(proof)) throw new InvalidOperationException("Native source scan proof is unavailable.");
        using HttpResponseMessage response = await SendWorkloadAsync(HttpMethod.Post, "api/v1/streams/scan/workload", request,
            EventStoreGatewayWorkloadOperations.NativeSourceScan, request.Tenant, cancellationToken, nativeScanProof: proof).ConfigureAwait(false);
        await response.Content.LoadIntoBufferAsync(2_097_152, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        StreamReadPage? page = await response.Content.ReadFromJsonAsync<StreamReadPage>(JsonOptions, cancellationToken).ConfigureAwait(false);
        if (page is null) throw new EventStoreGatewayException((int)response.StatusCode, "Invalid native scan response");
        StreamReadPageValidator.ValidateAndGetNextSequence(request, page);
        return page;
    }

    private async Task<HttpResponseMessage> SendWorkloadAsync(
        HttpMethod method, string path, object? body, string operation, string tenant,
        CancellationToken cancellationToken, string? streamReadProof = null, string? boundCommandProof = null,
        string? explicitScope = null, string? nativeScanProof = null, string? governedCommandProof = null) {
        string? assertion = _workloadAssertions is null
            ? null
            : body switch {
                GovernedCommandRequest governed => await _workloadAssertions.IssueAsync(operation, tenant, governed.Command.Domain, cancellationToken).ConfigureAwait(false),
                BoundWorkloadCommandRequest bound => await _workloadAssertions.IssueAsync(operation, tenant, bound.Command.Domain, cancellationToken).ConfigureAwait(false),
                SubmitCommandRequest command => await _workloadAssertions.IssueAsync(operation, tenant, command.Domain, cancellationToken).ConfigureAwait(false),
                StreamReadRequest stream => await _workloadAssertions.IssueAsync(operation, tenant, stream.Domain, cancellationToken).ConfigureAwait(false),
                _ => await _workloadAssertions.IssueAsync(operation, tenant, cancellationToken).ConfigureAwait(false),
            };
        if (string.IsNullOrWhiteSpace(assertion)) {
            throw new InvalidOperationException("EventStore workload credentials are unavailable.");
        }

        using var request = new HttpRequestMessage(method, CreateRelativeUri(path));
        request.Headers.TryAddWithoutValidation("X-Hexalith-Workload-Assertion", assertion);
        if (explicitScope is not null) {
            request.Headers.Add("X-Hexalith-Scope", explicitScope);
        }
        if (streamReadProof is not null) {
            request.Headers.TryAddWithoutValidation("X-Hexalith-Bound-Stream-Read-Proof", streamReadProof);
        }
        if (nativeScanProof is not null) {
            request.Headers.TryAddWithoutValidation(BoundNativeSourceScanProof.HeaderName, nativeScanProof);
        }
        if (governedCommandProof is not null) {
            request.Options.Set(GovernedCommandRequest.SingleAttempt, true);
            request.Headers.TryAddWithoutValidation(BoundGovernedCommandProof.HeaderName, governedCommandProof);
        }
        if (boundCommandProof is not null) {
            request.Headers.TryAddWithoutValidation(BoundWorkloadCommandProof.HeaderName, boundCommandProof);
        }
        if (body is not null) {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        return await SendTranslatingAsync(
            () => _httpClient.SendAsync(request, nativeScanProof is null ? HttpCompletionOption.ResponseContentRead : HttpCompletionOption.ResponseHeadersRead, cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<CommandStatusQueryResponse?> GetCommandStatusAsync(
        string messageId,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        string? statusPath = _options.CommandStatusPath?.Trim('/');
        ArgumentException.ThrowIfNullOrWhiteSpace(statusPath, nameof(EventStoreGatewayClientOptions.CommandStatusPath));

        using HttpResponseMessage response = await SendTranslatingAsync(
            () => _httpClient.GetAsync(
                CreateRelativeUri($"{statusPath}/{Uri.EscapeDataString(messageId)}"),
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        // A missing status is an ordinary answer, not a fault: the record may not have been written yet.
        if (response.StatusCode == HttpStatusCode.NotFound) {
            return null;
        }

        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        try {
            CommandStatusQueryResponse? result = await response.Content
                .ReadFromJsonAsync<CommandStatusQueryResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            if (!IsValidCommandStatus(result, messageId)) {
                throw new EventStoreGatewayException(
                    (int)response.StatusCode,
                    response.ReasonPhrase ?? "OK",
                    detail: "Command status response body was incomplete or inconsistent.");
            }

            return result;
        }
        catch (JsonException ex) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "OK",
                detail: "Command status response body could not be parsed.",
                innerException: ex);
        }
    }

    private static bool IsValidCommandStatus(CommandStatusQueryResponse? response, string requestedMessageId) {
        if (response is null
            || string.IsNullOrWhiteSpace(response.CorrelationId)
            || (response.MessageId is null
                ? !string.Equals(response.CorrelationId, requestedMessageId, StringComparison.Ordinal)
                : string.IsNullOrWhiteSpace(response.MessageId)
                    || (!string.Equals(response.MessageId, requestedMessageId, StringComparison.Ordinal)
                        && !string.Equals(response.CorrelationId, requestedMessageId, StringComparison.Ordinal)))
            || string.IsNullOrWhiteSpace(response.Status)
            || !Enum.TryParse(response.Status, ignoreCase: false, out CommandStatus parsed)
            || !string.Equals(Enum.GetName(parsed), response.Status, StringComparison.Ordinal)) {
            return false;
        }

        // Publication can fail after the domain has already produced a rejection event.
        return response.StatusCode == (int)parsed
            && (string.IsNullOrWhiteSpace(response.RejectionEventType)
                || parsed is CommandStatus.Rejected or CommandStatus.PublishFailed);
    }

    private static void ValidateProvisioning(SubmitCommandRequest request)
    {
        if (TenantProvisioningGuard.ValidateCommand(request) is string code)
        {
            throw new EventStoreGatewayException(400, "Invalid tenant ID", code: code,
                errors: new Dictionary<string, string> { [TenantProvisioningGuard.Field] = TenantProvisioningGuard.Message });
        }
    }

    /// <inheritdoc />
    public async Task<SubmitCommandResponse> SubmitCommandAsync(
        SubmitCommandRequest request,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);
        if (_options.UseWorkloadTransport) {
            return await SubmitWorkloadCommandAsync(request, cancellationToken).ConfigureAwait(false);
        }

        ValidateProvisioning(request);
        using HttpResponseMessage response = await SendTranslatingAsync(
            () => _httpClient.PostAsJsonAsync(CreateRelativeUri(_options.CommandPath), request, JsonOptions, cancellationToken),
            cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        SubmitCommandResponse? result;
        try {
            result = await response.Content
                .ReadFromJsonAsync<SubmitCommandResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException ex) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "Accepted",
                detail: "Command response body could not be parsed.",
                innerException: ex);
        }

        if (result is null || string.IsNullOrWhiteSpace(result.CorrelationId)) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "Accepted",
                detail: "Command response did not contain a valid correlationId.");
        }

        return result;
    }

    /// <inheritdoc />
    public async Task<EventStoreQueryResult> SubmitQueryAsync(
        SubmitQueryRequest request,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, CreateRelativeUri(_options.QueryPath)) {
            Content = JsonContent.Create(request, options: JsonOptions),
        };

        string? normalizedIfNoneMatch = NormalizeIfNoneMatch(ifNoneMatch);
        if (normalizedIfNoneMatch is not null) {
            _ = httpRequest.Headers.IfNoneMatch.TryParseAdd(normalizedIfNoneMatch);
        }

        long requestStarted = _clock.GetTimestamp();
        using HttpResponseMessage response = await SendTranslatingAsync(
            () => _httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        // P2: check 304 and non-success BEFORE extracting ETag so a weak ETag on an error
        // response does not shadow the real ProblemDetails exception.
        if (response.StatusCode == HttpStatusCode.NotModified) {
            QueryResponseProvenance provenance = GetProvenanceHeader(response);
            string? notModifiedETag = provenance == QueryResponseProvenance.ProjectionBacked
                && response.Headers.ETag is { IsWeak: false }
                ? GetETag(response)
                : null;
            if (string.IsNullOrWhiteSpace(notModifiedETag)) {
                throw new EventStoreGatewayException(
                    StatusCodes.BadGateway,
                    "Bad Gateway",
                    detail: "Not-modified query response requires projection-backed provenance and a strong ETag.");
            }

            ProjectionLifecycleState lifecycle = ProjectionLifecyclePolicy.Normalize(
                GetLifecycleHeader(response),
                provenance);

            return new EventStoreQueryResult(null, null, IsNotModified: true, notModifiedETag) {
                Metadata = new QueryResponseMetadata(
                    ETag: notModifiedETag,
                    IsNotModified: true,
                    IsStale: ProjectionLifecyclePolicy.ProjectIsStale(lifecycle, GetBooleanHeader(response, "X-Hexalith-Is-Stale")),
                    IsDegraded: ProjectionLifecyclePolicy.ProjectIsDegraded(lifecycle, GetBooleanHeader(response, "X-Hexalith-Is-Degraded")),
                    ProjectionVersion: GetBoundedSingleHeaderValue(response, "X-Hexalith-Projection-Version"),
                    ServedAt: GetServedAtHeader(response),
                    WarningCodes: GetWarningCodesHeader(response)) {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = lifecycle,
                },
            };
        }

        SubmitQueryResponse? result = await ReadBoundedQueryResponseAsync(response, requestStarted, cancellationToken)
            .ConfigureAwait(false);

        if (result is null || string.IsNullOrWhiteSpace(result.CorrelationId)) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "OK",
                detail: "Query response did not contain a valid correlationId.");
        }

        if (!result.Success) {
            throw new EventStoreGatewayException(
                StatusCodes.Ok,
                "Query semantic failure",
                detail: result.ErrorMessage,
                correlationId: result.CorrelationId);
        }

        QueryResponseMetadata metadata = NormalizeMetadata(
            result.Metadata,
            GetProvenanceHeader(response),
            GetLifecycleHeader(response));
        if (metadata.Provenance == QueryResponseProvenance.ProjectionBacked) {
            metadata = metadata with { ETag = GetETag(response), IsNotModified = false };
        }

        return new EventStoreQueryResult(result.CorrelationId, result.Payload, IsNotModified: false, metadata.ETag) {
            Metadata = metadata,
        };
    }

    /// <inheritdoc />
    public async Task<EventStoreQueryResult<T>> SubmitQueryAsync<T>(
        SubmitQueryRequest request,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default) {
        EventStoreQueryResult result = await SubmitQueryAsync(request, ifNoneMatch, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsNotModified) {
            return new EventStoreQueryResult<T>(result.CorrelationId, default, IsNotModified: true, result.ETag) {
                Metadata = result.Metadata,
            };
        }

        if (result.Payload is null) {
            throw new EventStoreGatewayException(
                StatusCodes.Ok,
                "OK",
                detail: "Query response did not contain a payload.");
        }

        T? payload;
        try {
            payload = result.Payload.Value.Deserialize<T>(JsonOptions);
        }
        catch (JsonException ex) {
            throw new EventStoreGatewayException(
                StatusCodes.Ok,
                "OK",
                detail: "Query response payload could not be deserialized.",
                innerException: ex);
        }

        if (payload is null) {
            throw new EventStoreGatewayException(
                StatusCodes.Ok,
                "OK",
                detail: "Query response payload could not be deserialized.");
        }

        return new EventStoreQueryResult<T>(result.CorrelationId, payload, IsNotModified: false, result.ETag) {
            Metadata = result.Metadata,
        };
    }

    /// <inheritdoc />
    public async Task<StreamReadPage> ReadStreamAsync(
        StreamReadRequest request,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(request);
        if (_options.UseWorkloadTransport) {
            return await ReadWorkloadStreamAsync(request, cancellationToken).ConfigureAwait(false);
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, CreateRelativeUri(_options.StreamReadPath)) {
            Content = JsonContent.Create(request, options: JsonOptions),
        };
        if (TenantCanonicalizer.IsPlatformScope(request.Tenant)) {
            // A platform scope is always explicit on the request, never inferred from grants.
            message.Headers.TryAddWithoutValidation("X-Hexalith-Scope", request.Tenant);
        }

        using HttpResponseMessage response = await SendTranslatingAsync(
            () => _httpClient.SendAsync(message, cancellationToken),
            cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode) {
            await ThrowGatewayExceptionAsync(response, cancellationToken).ConfigureAwait(false);
        }

        try {
            StreamReadPage? result = await response.Content
                .ReadFromJsonAsync<StreamReadPage>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return result ?? throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "OK",
                detail: "Stream read response body was empty.");
        }
        catch (JsonException ex) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "OK",
                detail: "Stream read response body could not be parsed.",
                innerException: ex);
        }
    }

    // Translates transport-level faults (connection failure, DNS failure, HttpClient timeout) into
    // an EventStoreGatewayException so a gateway outage surfaces as a handled 503 instead of a raw
    // HttpRequestException/timeout escaping into the caller (e.g. a Blazor circuit). Genuine caller
    // cancellation propagates unchanged.
    private static async Task<HttpResponseMessage> SendTranslatingAsync(
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken) {
        try {
            return await send().ConfigureAwait(false);
        }
        catch (HttpRequestException ex) {
            throw CreateTransportException(ex, timedOut: false);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested) {
            throw CreateTransportException(ex, timedOut: true);
        }
    }

    private static EventStoreGatewayException CreateTransportException(Exception inner, bool timedOut)
        => new(
            503,
            "EventStore gateway unavailable",
            detail: timedOut
                ? "The EventStore gateway did not respond before the request timed out."
                : "The EventStore gateway could not be reached.",
            reason: timedOut ? "gateway-timeout" : "gateway-unreachable",
            innerException: inner);

    private static QueryResponseMetadata NormalizeMetadata(
        QueryResponseMetadata? metadata,
        QueryResponseProvenance headerProvenance,
        ProjectionLifecycleState headerLifecycle) {
        QueryResponseProvenance bodyProvenance = metadata?.Provenance ?? QueryResponseProvenance.Unknown;
        QueryResponseProvenance provenance = bodyProvenance == headerProvenance
            ? bodyProvenance
            : QueryResponseProvenance.Unknown;
        ProjectionLifecycleState bodyLifecycle = ProjectionLifecyclePolicy.Normalize(
            metadata?.Lifecycle ?? ProjectionLifecycleState.Unknown,
            provenance);
        ProjectionLifecycleState normalizedHeaderLifecycle = ProjectionLifecyclePolicy.Normalize(
            headerLifecycle,
            provenance);
        ProjectionLifecycleState lifecycle = bodyLifecycle == normalizedHeaderLifecycle
            ? bodyLifecycle
            : ProjectionLifecycleState.Unknown;
        return QueryResponseProvenancePolicy.NormalizeMetadata(metadata, provenance, lifecycle);
    }

    private static QueryResponseProvenance GetProvenanceHeader(HttpResponseMessage response) {
        return QueryResponseProvenancePolicy.Parse(GetBoundedSingleHeaderValue(response, QueryResponseProvenancePolicy.HeaderName));
    }

    private static ProjectionLifecycleState GetLifecycleHeader(HttpResponseMessage response) {
        return GetBoundedSingleHeaderValue(response, ProjectionLifecyclePolicy.HeaderName) switch {
            nameof(ProjectionLifecycleState.Current) => ProjectionLifecycleState.Current,
            nameof(ProjectionLifecycleState.Stale) => ProjectionLifecycleState.Stale,
            nameof(ProjectionLifecycleState.Rebuilding) => ProjectionLifecycleState.Rebuilding,
            nameof(ProjectionLifecycleState.Degraded) => ProjectionLifecycleState.Degraded,
            nameof(ProjectionLifecycleState.Unavailable) => ProjectionLifecycleState.Unavailable,
            nameof(ProjectionLifecycleState.LocalOnly) => ProjectionLifecycleState.LocalOnly,
            _ => ProjectionLifecycleState.Unknown,
        };
    }

    private static string? GetBoundedSingleHeaderValue(HttpResponseMessage response, string name) {
        if (!response.Headers.TryGetValues(name, out IEnumerable<string>? values)) {
            return null;
        }

        using IEnumerator<string> enumerator = values.GetEnumerator();
        if (!enumerator.MoveNext()) {
            return null;
        }

        string value = enumerator.Current;
        return !enumerator.MoveNext()
            && !string.IsNullOrWhiteSpace(value)
            && value.Length <= MaxMetadataHeaderValueLength
            && !value.Any(char.IsControl)
                ? value
                : null;
    }

    private static bool? GetBooleanHeader(HttpResponseMessage response, string name)
        => GetBoundedSingleHeaderValue(response, name) switch {
            "true" => true,
            "false" => false,
            _ => null,
        };

    private static DateTimeOffset? GetServedAtHeader(HttpResponseMessage response)
        => DateTimeOffset.TryParseExact(
            GetBoundedSingleHeaderValue(response, "X-Hexalith-Served-At"),
            "O",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out DateTimeOffset servedAt)
                ? servedAt
                : null;

    private static IReadOnlyList<string>? GetWarningCodesHeader(HttpResponseMessage response) {
        string? value = GetBoundedSingleHeaderValue(response, "X-Hexalith-Warning-Codes");
        if (value is null) {
            return null;
        }

        string[] codes = value.Split(',');
        return codes.Length <= MaxWarningCodeCount
            && codes.All(static code => code.Length > 0
                && code.All(static character => character is >= 'A' and <= 'Z' or >= 'a' and <= 'z'
                    or >= '0' and <= '9' or '-' or '_' or '.'))
                ? codes
                : null;
    }

    private static Uri CreateRelativeUri(string path) {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new Uri(path.TrimStart('/'), UriKind.Relative);
    }

    private static string? GetETag(HttpResponseMessage response) {
        EntityTagHeaderValue? eTag = response.Headers.ETag;
        if (eTag is null) {
            return null;
        }

        if (eTag.IsWeak) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "OK",
                detail: "Query response contained an unsupported weak ETag.");
        }

        if (string.Equals(eTag.Tag, "*", StringComparison.Ordinal)) {
            return null;
        }

        return eTag.Tag.Trim('"');
    }

    private static string? NormalizeIfNoneMatch(string? ifNoneMatch) {
        if (string.IsNullOrWhiteSpace(ifNoneMatch)) {
            return null;
        }

        // Trim HTTP optional whitespace (SP / HTAB) only; edge control characters such as
        // CR/LF must fail validation rather than being stripped silently.
        ReadOnlySpan<char> value = ifNoneMatch.AsSpan().Trim(" \t");
        if (value.IsEmpty) {
            return null;
        }

        // The gateway only revalidates against a single strong ETag. RFC 9110 conditional forms
        // this client cannot express — wildcard ("*"), weak validators (W/…), tag lists,
        // empty/oversized tags, and non-ASCII/control characters — are degraded to an
        // unconditional request (null) rather than raising, so a caching hint never turns a
        // query into a client FormatException or a hard 400. The server responds with the full
        // body, which is always safe.
        if (value.StartsWith("W/", StringComparison.OrdinalIgnoreCase)) {
            return null;
        }

        ReadOnlySpan<char> opaqueTag;
        if (value[0] == '"') {
            if (value.Length < 2 || value[^1] != '"') {
                return null;
            }

            opaqueTag = value[1..^1];
        }
        else {
            opaqueTag = value;
        }

        if (!IsStrongETagOpaqueTag(opaqueTag)) {
            return null;
        }

        string formatted = $"\"{opaqueTag}\"";
        return EntityTagHeaderValue.TryParse(formatted, out EntityTagHeaderValue? parsed)
            && !parsed.IsWeak
            && string.Equals(parsed.Tag, formatted, StringComparison.Ordinal)
                ? parsed.Tag
                : null;
    }

    private static bool IsStrongETagOpaqueTag(ReadOnlySpan<char> opaqueTag) {
        if (opaqueTag.Length == 0
            || opaqueTag.Length > MaxMetadataHeaderValueLength
            || (opaqueTag.Length == 1 && opaqueTag[0] == '*')) {
            return false;
        }

        foreach (char character in opaqueTag) {
            if (character is not ('!' or (>= '#' and <= '~'))) {
                return false;
            }
        }

        return true;
    }

    private async Task<SubmitQueryResponse?> ReadBoundedQueryResponseAsync(
        HttpResponseMessage response,
        long requestStarted,
        CancellationToken cancellationToken) {
        long bodyStarted = _clock.GetTimestamp();
        // The resilience handler's budget ends at headers. Give the body its own bounded
        // phase while retaining the caller's shorter finite HttpClient end-to-end limit.
        TimeSpan budget = QueryResponseBodyTimeout;
        if (_httpClient.Timeout != Timeout.InfiniteTimeSpan) {
            TimeSpan remaining = _httpClient.Timeout - _clock.GetElapsedTime(requestStarted, bodyStarted);
            if (remaining < budget) {
                budget = remaining;
            }
        }

        if (budget <= TimeSpan.Zero) {
            cancellationToken.ThrowIfCancellationRequested();
            throw CreateTransportException(new TimeoutException(), timedOut: true);
        }

        using var deadline = new CancellationTokenSource(budget, _clock);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

        void CheckDeadline() {
            cancellationToken.ThrowIfCancellationRequested();
            if (deadline.IsCancellationRequested || _clock.GetElapsedTime(bodyStarted) >= budget) {
                throw CreateTransportException(new TimeoutException(), timedOut: true);
            }
        }

        try {
            // ResponseHeadersRead bypasses HttpClient's automatic cap. Keep the same
            // minimum buffer limit for successful responses and error response bodies.
            await response.Content.LoadIntoBufferAsync(_httpClient.MaxResponseContentBufferSize, lifetime.Token).ConfigureAwait(false);
            CheckDeadline();
            if (!response.IsSuccessStatusCode) {
                await ThrowGatewayExceptionAsync(response, lifetime.Token).ConfigureAwait(false);
            }

            SubmitQueryResponse? result = await ReadQueryResponseAsync(response, lifetime.Token).ConfigureAwait(false);
            CheckDeadline();
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested) {
            throw CreateTransportException(exception, timedOut: true);
        }
        catch (TaskCanceledException exception) {
            // HttpClient's former automatic buffering used the transport timeout
            // mapping for this exception even without a canceled caller token.
            throw CreateTransportException(exception, timedOut: true);
        }
        catch (EventStoreGatewayException) {
            // Buffered ProblemDetails and malformed success envelopes can fail during
            // parsing. Do not let a mapped response error bypass the body deadline.
            CheckDeadline();
            throw;
        }
        catch (HttpRequestException exception) {
            CheckDeadline();
            throw CreateTransportException(exception, timedOut: false);
        }
    }

    private static async Task<SubmitQueryResponse?> ReadQueryResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken) {
        try {
            return await response.Content
                .ReadFromJsonAsync<SubmitQueryResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException ex) {
            throw new EventStoreGatewayException(
                (int)response.StatusCode,
                response.ReasonPhrase ?? "OK",
                detail: "Query response body could not be parsed.",
                innerException: ex);
        }
    }

    private static async Task ThrowGatewayExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken) {
        string? type = null;
        string? title = null;
        string? detail = null;
        string? correlationId = null;
        string? tenantId = null;
        string? reason = null;
        string? reasonCode = null;
        string? code = null;
        string? category = null;
        bool? retryable = null;
        string? clientAction = null;
        string? retryAfter = response.Headers.RetryAfter?.ToString();
        IReadOnlyDictionary<string, string>? errors = null;
        IReadOnlyDictionary<string, JsonElement>? extensions = null;

        if (IsJsonResponse(response)) {
            Stream content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using JsonDocument document = await JsonDocument.ParseAsync(
                    content, cancellationToken: cancellationToken).ConfigureAwait(false);

                JsonElement root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    // Read retry hints before optional diagnostics that may fail to decode.
                    retryable = GetBoolean(root, GatewayProblemDetailsExtensions.Retryable);
                    string? jsonRetryAfter = GetString(root, GatewayProblemDetailsExtensions.RetryAfter);
                    if (!string.IsNullOrWhiteSpace(jsonRetryAfter))
                    {
                        retryAfter = jsonRetryAfter;
                    }

                    type = GetString(root, "type");
                    title = GetString(root, "title");
                    detail = GetString(root, "detail");
                    correlationId = GetString(root, GatewayProblemDetailsExtensions.CorrelationId);
                    tenantId = GetString(root, GatewayProblemDetailsExtensions.TenantId);
                    reason = GetString(root, GatewayProblemDetailsExtensions.Reason);
                    reasonCode = GetString(root, GatewayProblemDetailsExtensions.ReasonCode);
                    code = GetString(root, GatewayProblemDetailsExtensions.Code);
                    category = GetString(root, GatewayProblemDetailsExtensions.Category);
                    clientAction = GetString(root, GatewayProblemDetailsExtensions.ClientAction);
                    errors = GetErrors(root);
                    extensions = GetExtensions(root);
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                // JsonDocument defers decoding malformed strings until a property is read.
            }
        }

        throw new EventStoreGatewayException(
            (int)response.StatusCode,
            title ?? response.ReasonPhrase ?? "EventStore gateway error",
            type,
            detail,
            correlationId,
            tenantId,
            errors,
            reason,
            retryAfter,
            extensions,
            reasonCode,
            code: code,
            category: category,
            retryable: retryable,
            clientAction: clientAction);
    }

    private static bool IsJsonResponse(HttpResponseMessage response) {
        string? mediaType = response.Content.Headers.ContentType?.MediaType;
        return mediaType is not null
            && (mediaType.Contains("json", StringComparison.OrdinalIgnoreCase)
                || mediaType.Contains("problem+json", StringComparison.OrdinalIgnoreCase));
    }

    private static string? GetString(JsonElement root, string propertyName)
        => root.TryGetProperty(propertyName, out JsonElement property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static bool? GetBoolean(JsonElement root, string propertyName)
        => root.TryGetProperty(propertyName, out JsonElement property)
            && property.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? property.GetBoolean()
                : null;

    private static IReadOnlyDictionary<string, string> GetErrors(JsonElement root) {
        if (!root.TryGetProperty(GatewayProblemDetailsExtensions.Errors, out JsonElement errorsElement)
            || errorsElement.ValueKind != JsonValueKind.Object) {
            return FrozenDictionary<string, string>.Empty;
        }

        var errors = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonProperty property in errorsElement.EnumerateObject()) {
            // P5: fall back to raw JSON when array contains only non-string items so the key is not silently dropped.
            string? value = property.Value.ValueKind switch {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Array => JoinStringArrayOrRaw(property.Value),
                _ => property.Value.GetRawText(),
            };

            if (!string.IsNullOrWhiteSpace(value)) {
                errors[property.Name] = value;
            }
        }

        return errors;
    }

    private static string JoinStringArrayOrRaw(JsonElement arrayElement) {
        string joined = string.Join(
            "; ",
            arrayElement.EnumerateArray()
                .Where(static item => item.ValueKind == JsonValueKind.String)
                .Select(static item => item.GetString())
                .Where(static item => !string.IsNullOrWhiteSpace(item)));
        return string.IsNullOrEmpty(joined) ? arrayElement.GetRawText() : joined;
    }

    private static IReadOnlyDictionary<string, JsonElement> GetExtensions(JsonElement root) {
        var extensions = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (JsonProperty property in root.EnumerateObject()) {
            if (IsKnownProblemDetailsProperty(property.Name)) {
                continue;
            }

            extensions[property.Name] = property.Value.Clone();
        }

        return extensions;
    }

    // P1: exclude both RFC 7807 standard fields AND the stable extension names so they
    // do not appear twice (once as typed properties, once in Extensions).
    private static bool IsKnownProblemDetailsProperty(string propertyName)
        => propertyName is "type" or "title" or "status" or "detail" or "instance"
            or GatewayProblemDetailsExtensions.CorrelationId
            or GatewayProblemDetailsExtensions.TenantId
            or GatewayProblemDetailsExtensions.Errors
            or GatewayProblemDetailsExtensions.Reason
            or GatewayProblemDetailsExtensions.ReasonCode
            or GatewayProblemDetailsExtensions.RetryAfter;

    private static class StatusCodes {
        public const int Ok = 200;
        public const int BadGateway = 502;
    }
}
