using System.Buffers;
using System.Net;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Server.Events;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.DomainServices;

/// <summary>
/// Dapr-backed aggregate state reconstructor. Resolves the owning domain service via
/// <see cref="IDomainServiceResolver"/> and invokes its <c>POST /replay-state</c> endpoint
/// so aggregate replay always runs the Apply convention owned by the domain. This is the
/// only entry point allowed for Admin aggregate state inspection per the
/// admin-ui-aggregate-state-replay-correctness story.
/// </summary>
public sealed partial class DaprAggregateStateReconstructor : IAggregateStateReconstructor
{
    /// <summary>The replay endpoint method name registered by domain services.</summary>
    public const string ReplayStateMethodName = "replay-state";

    /// <summary>
    /// The support-safe reason code emitted when a domain service replay HTTP response
    /// exceeds the configured maximum response byte bound.
    /// </summary>
    public const string FinalResponseLimitReasonCode = "FinalResponseLimit";

    private const string DefaultReplayVersion = "v1";
    private const int ReadBufferSize = 16 * 1024;

    private readonly DaprClient _daprClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IDomainServiceResolver _resolver;
    private readonly ILogger<DaprAggregateStateReconstructor> _logger;
    private readonly long _maxReplayResponseBytes;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprAggregateStateReconstructor"/> class
    /// using default <see cref="DomainServiceOptions"/>.
    /// </summary>
    /// <param name="daprClient">The DAPR client used to build invocation requests.</param>
    /// <param name="httpClientFactory">The HTTP client factory used to send replay requests.</param>
    /// <param name="resolver">The domain service registration resolver.</param>
    /// <param name="logger">The logger instance.</param>
    public DaprAggregateStateReconstructor(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        ILogger<DaprAggregateStateReconstructor> logger)
        : this(daprClient, httpClientFactory, resolver, Options.Create(new DomainServiceOptions()), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprAggregateStateReconstructor"/> class
    /// with explicit domain service options.
    /// </summary>
    /// <param name="daprClient">The DAPR client used to build invocation requests.</param>
    /// <param name="httpClientFactory">The HTTP client factory used to send replay requests.</param>
    /// <param name="resolver">The domain service registration resolver.</param>
    /// <param name="options">The domain service options providing replay response bounds.</param>
    /// <param name="logger">The logger instance.</param>
    [ActivatorUtilitiesConstructor]
    public DaprAggregateStateReconstructor(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        IOptions<DomainServiceOptions> options,
        ILogger<DaprAggregateStateReconstructor> logger)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        DomainServiceOptions value = options.Value
            ?? throw new OptionsValidationException(
                Options.DefaultName,
                typeof(DomainServiceOptions),
                ["DomainServiceOptions value cannot be null."]);

        if (value.MaxReplayResponseBytes is < 1 or > DomainServiceOptions.MaximumReplayResponseBytes)
        {
            throw new OptionsValidationException(
                Options.DefaultName,
                typeof(DomainServiceOptions),
                [$"{nameof(DomainServiceOptions.MaxReplayResponseBytes)} must be between 1 and "
                    + $"{DomainServiceOptions.MaximumReplayResponseBytes} bytes."]);
        }

        _daprClient = daprClient;
        _httpClientFactory = httpClientFactory;
        _resolver = resolver;
        _logger = logger;
        _maxReplayResponseBytes = value.MaxReplayResponseBytes;
    }

    /// <inheritdoc/>
    public async Task<AggregateReconstructionResult> ReconstructAsync(
        AggregateIdentity identity,
        string aggregateType,
        IReadOnlyList<EventEnvelope> events,
        long upToSequence,
        bool includeTimeline = false,
        string? requestId = null,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(events);

        if (upToSequence < 0) {
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.Unexpected,
                "UpToSequence must be >= 0.");
        }

        // The domain service resolves known event versions before applying them.
        foreach (EventEnvelope source in events) {
            cancellationToken.ThrowIfCancellationRequested();
            if (source.SequenceNumber <= upToSequence
                && (source.MetadataVersion != 1 || source.EventContractType is not null
                    || source.PayloadVersion is < 1 or > 1024)) {
                return AggregateReconstructionResult.Failed(
                    AggregateReconstructionErrorCategory.UnsupportedVersion,
                    "Replay source has unsupported event metadata.",
                    failedSequenceNumber: source.SequenceNumber);
            }
        }

        string replayVersion;
        try {
            replayVersion = ResolveReplayVersion(events, upToSequence);
        }
        catch (ArgumentException) {
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.UnsupportedVersion,
                "Domain service version metadata is not supported for replay.",
                failedSequenceNumber: upToSequence);
        }

        DomainServiceRegistration? registration;
        try {
            registration = await _resolver
                .ResolveAsync(identity.TenantId, identity.Domain, replayVersion, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DomainServiceException ex) {
            _logger.LogWarning(
                ex,
                "Domain service registration lookup failed during replay: Tenant={TenantId}, Domain={Domain}, AggregateId={AggregateId}",
                identity.TenantId,
                identity.Domain,
                identity.AggregateId);
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.UnknownAggregateType,
                $"Domain service registration for tenant '{identity.TenantId}', domain '{identity.Domain}' is not resolvable.");
        }

        if (registration is null) {
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.UnknownAggregateType,
                $"No domain service is registered for tenant '{identity.TenantId}', domain '{identity.Domain}'.");
        }

        // Build the replay wire payload. Replay envelopes carry only the metadata the Apply
        // path consumes plus diagnostics fields; sensitive fields (UserId) are intentionally
        // omitted so replay traffic does not duplicate identity information.
        var wireEvents = new ReplayEventEnvelope[events.Count];
        for (int i = 0; i < events.Count; i++) {
            EventEnvelope source = events[i];
            wireEvents[i] = new ReplayEventEnvelope(
                SequenceNumber: source.SequenceNumber,
                EventTypeName: source.EventTypeName,
                Payload: source.Payload,
                SerializationFormat: source.SerializationFormat,
                MetadataVersion: source.MetadataVersion,
                MessageId: source.MessageId,
                CorrelationId: string.IsNullOrWhiteSpace(source.CorrelationId) ? null : source.CorrelationId,
                CausationId: string.IsNullOrWhiteSpace(source.CausationId) ? null : source.CausationId)
            {
                StoredPayloadVersion = source.PayloadVersion,
            };
        }

        AggregateReconstructionRequest request = new(
            TenantId: identity.TenantId,
            Domain: identity.Domain,
            AggregateType: aggregateType ?? string.Empty,
            AggregateId: identity.AggregateId,
            UpToSequence: upToSequence,
            Events: wireEvents,
            IncludeTimeline: includeTimeline,
            RequestId: requestId);

        try {
            using HttpRequestMessage httpRequest = _daprClient.CreateInvokeMethodRequest(
                registration.AppId,
                ReplayStateMethodName,
                request);
            HttpClient httpClient = _httpClientFactory.CreateClient();
            using HttpResponseMessage httpResponse = await httpClient
                .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (httpResponse.StatusCode == HttpStatusCode.NotFound) {
                return AggregateReconstructionResult.Failed(
                    AggregateReconstructionErrorCategory.UnknownAggregateType,
                    $"Domain service '{registration.AppId}' has no '{ReplayStateMethodName}' endpoint for tenant '{identity.TenantId}', domain '{identity.Domain}'.");
            }

            if (!httpResponse.IsSuccessStatusCode) {
                long? contentLength = httpResponse.Content.Headers.ContentLength;
                _logger.LogWarning(
                    "Replay invocation returned non-success: AppId={AppId}, Status={StatusCode}, Tenant={TenantId}, Domain={Domain}, RequestId={RequestId}, ContentLength={ContentLength}",
                    registration.AppId,
                    (int)httpResponse.StatusCode,
                    identity.TenantId,
                    identity.Domain,
                    requestId,
                    contentLength);
                return AggregateReconstructionResult.Failed(
                    AggregateReconstructionErrorCategory.Unexpected,
                    $"Replay invocation returned HTTP {(int)httpResponse.StatusCode}.");
            }

            long? declaredContentLength = httpResponse.Content.Headers.ContentLength;
            if (declaredContentLength is long declaredLength && declaredLength > _maxReplayResponseBytes) {
                Log.ReplayResponseContentLengthExceeded(
                    _logger,
                    registration.AppId,
                    identity.TenantId,
                    identity.Domain,
                    requestId,
                    declaredLength,
                    _maxReplayResponseBytes);
                return CreateResponseLimitExceededResult(_maxReplayResponseBytes);
            }

            return await ReadAndDeserializeBoundedResponseAsync(
                httpResponse,
                registration.AppId,
                identity,
                requestId,
                cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex) {
            _logger.LogWarning(
                ex,
                "Replay response could not be deserialized: AppId={AppId}, Tenant={TenantId}, Domain={Domain}, RequestId={RequestId}",
                registration.AppId,
                identity.TenantId,
                identity.Domain,
                requestId);
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.Unexpected,
                "Replay response could not be deserialized.");
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogWarning(
                ex,
                "Replay invocation failed: AppId={AppId}, Tenant={TenantId}, Domain={Domain}, RequestId={RequestId}",
                registration.AppId,
                identity.TenantId,
                identity.Domain,
                requestId);
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.Unexpected,
                "Replay invocation failed.");
        }
    }

    /// <summary>Reconstructs from an addressed actor range only after the shared production reader accepts it.</summary>
    internal async Task<AggregateReconstructionResult> ReconstructAddressedAsync(
        AggregateIdentity identity,
        string aggregateType,
        DaprProductionLogicalEventReader reader,
        SnapshotManager snapshotReplay,
        long upToSequence,
        bool includeTimeline = false,
        string? requestId = null,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateType);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(snapshotReplay);
        if (upToSequence <= 0) {
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.Unexpected,
                "UpToSequence must be positive for an addressed logical replay.");
        }

        if (upToSequence > int.MaxValue) {
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.Unexpected,
                "UpToSequence exceeds the addressed logical page budget.");
        }

        DaprProductionLogicalReplay replay;
        try {
            replay = await snapshotReplay.ReadReplayRangeAsync(
                reader,
                identity,
                aggregateType,
                startSequence: 1,
                count: (int)upToSequence,
                cancellationToken,
                expectedActorHead: upToSequence).ConfigureAwait(false);
            if (replay.Evolved) {
                replay.Dispose();
                throw new InvalidOperationException("CapabilityMismatch: evolved replay requires a verified effective event route.");
            }
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (ProtectedDataUnreadableException) {
            throw;
        }
        catch (MissingEventException exception) {
            return AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.Unexpected,
                "The addressed logical prefix is incomplete.",
                failedSequenceNumber: exception.SequenceNumber);
        }
        catch (InvalidOperationException exception) {
            AggregateReconstructionErrorCategory category = exception.Message.Contains("UnknownEventContract", StringComparison.Ordinal)
                || exception.Message.Contains("CapabilityMismatch", StringComparison.Ordinal)
                || exception.Message.Contains("UpcasterContractViolation", StringComparison.Ordinal)
                || exception.Message.Contains("RollbackReaderCapabilityHold", StringComparison.Ordinal)
                ? AggregateReconstructionErrorCategory.UnsupportedVersion
                : AggregateReconstructionErrorCategory.Unexpected;
            return AggregateReconstructionResult.Failed(category, exception.Message);
        }

        using (replay) {
            return await ReconstructAsync(
                identity,
                aggregateType,
                replay.DomainEvents,
                upToSequence,
                includeTimeline,
                requestId,
                cancellationToken).ConfigureAwait(false);
        }
    }

    private static string ResolveReplayVersion(IReadOnlyList<EventEnvelope> events, long upToSequence) {
        string version = events
            .Where(e => e.SequenceNumber <= upToSequence)
            .OrderBy(e => e.SequenceNumber)
            .LastOrDefault(e => !string.IsNullOrWhiteSpace(e.DomainServiceVersion))
            ?.DomainServiceVersion
            ?? DefaultReplayVersion;

        string normalized = version.ToLowerInvariant();
        DaprDomainServiceInvoker.ValidateVersionFormat(normalized);
        return normalized;
    }

    private async Task<AggregateReconstructionResult> ReadAndDeserializeBoundedResponseAsync(
        HttpResponseMessage httpResponse,
        string appId,
        AggregateIdentity identity,
        string? requestId,
        CancellationToken cancellationToken)
    {
        using Stream responseStream = await httpResponse.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var buffer = new MemoryStream();
        int chunkLength = (int)Math.Min(ReadBufferSize, _maxReplayResponseBytes + 1);
        byte[] chunk = ArrayPool<byte>.Shared.Rent(chunkLength);
        try
        {
            while (true)
            {
                long remainingBudgetPlusOne = _maxReplayResponseBytes - buffer.Length + 1;
                int toRead = (int)Math.Min(chunkLength, remainingBudgetPlusOne);
                int bytesRead = await responseStream
                    .ReadAsync(chunk.AsMemory(0, toRead), cancellationToken)
                    .ConfigureAwait(false);
                if (bytesRead == 0)
                {
                    break;
                }

                if (bytesRead > _maxReplayResponseBytes - buffer.Length)
                {
                    long observedBytes = buffer.Length + bytesRead;
                    Log.ReplayResponseStreamLimitExceeded(
                        _logger,
                        appId,
                        identity.TenantId,
                        identity.Domain,
                        requestId,
                        observedBytes,
                        _maxReplayResponseBytes);
                    return CreateResponseLimitExceededResult(_maxReplayResponseBytes);
                }

                buffer.Write(chunk, 0, bytesRead);
            }

            buffer.Position = 0;
            AggregateReconstructionResult? result = JsonSerializer.Deserialize<AggregateReconstructionResult>(
                buffer,
                JsonSerializerOptions.Web);

            if (result is null)
            {
                return AggregateReconstructionResult.Failed(
                    AggregateReconstructionErrorCategory.Unexpected,
                    $"Replay endpoint returned an empty response (Tenant '{identity.TenantId}', Domain '{identity.Domain}').");
            }

            return result;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk, clearArray: true);
            if (buffer.TryGetBuffer(out ArraySegment<byte> segment) && segment.Array is not null)
            {
                Array.Clear(segment.Array, segment.Offset, segment.Count);
            }
        }
    }

    private static AggregateReconstructionResult CreateResponseLimitExceededResult(long maxResponseBytes) =>
        AggregateReconstructionResult.Failed(
            AggregateReconstructionErrorCategory.Limit,
            $"Replay response exceeded the configured maximum size of {maxResponseBytes} bytes.") with
        {
            ReasonCode = FinalResponseLimitReasonCode,
        };

    private static partial class Log
    {
        [LoggerMessage(
            EventId = 3101,
            Level = LogLevel.Warning,
            Message = "Replay response exceeded maximum allowed size via Content-Length header: AppId={AppId}, Tenant={TenantId}, Domain={Domain}, RequestId={RequestId}, ContentLength={ContentLength}, MaxResponseBytes={MaxResponseBytes}")]
        public static partial void ReplayResponseContentLengthExceeded(
            ILogger logger,
            string appId,
            string tenantId,
            string domain,
            string? requestId,
            long contentLength,
            long maxResponseBytes);

        [LoggerMessage(
            EventId = 3102,
            Level = LogLevel.Warning,
            Message = "Replay response body exceeded maximum allowed size while streaming: AppId={AppId}, Tenant={TenantId}, Domain={Domain}, RequestId={RequestId}, ObservedBytes={ObservedBytes}, MaxResponseBytes={MaxResponseBytes}")]
        public static partial void ReplayResponseStreamLimitExceeded(
            ILogger logger,
            string appId,
            string tenantId,
            string domain,
            string? requestId,
            long observedBytes,
            long maxResponseBytes);
    }
}
