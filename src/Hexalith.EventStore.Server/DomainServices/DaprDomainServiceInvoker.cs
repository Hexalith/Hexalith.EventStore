using System.Text.Json;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.Events;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.DomainServices;

/// <summary>
/// DAPR-based domain service invoker. Uses DaprClient.InvokeMethodAsync for service invocation (D7).
/// Created per-actor-call (same pattern as IdempotencyChecker, TenantValidator, EventStreamReader).
/// No custom retry logic — DAPR resiliency handles transient failures (enforcement rule #4).
/// </summary>
public partial class DaprDomainServiceInvoker : IDomainServiceInvoker {
    private DaprClient daprClient { get; }
    private IHttpClientFactory httpClientFactory { get; }
    private IDomainServiceResolver resolver { get; }
    private IOptions<DomainServiceOptions> options { get; }
    private TimeProvider timeProvider { get; }
    private ILogger<DaprDomainServiceInvoker> logger { get; }
    private Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority { get; }

    /// <summary>Creates a catalog-enforced runtime entry point.</summary>
    public DaprDomainServiceInvoker(
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority authority,
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        IOptions<DomainServiceOptions> options,
        TimeProvider timeProvider,
        ILogger<DaprDomainServiceInvoker> logger)
        : this(daprClient, httpClientFactory, resolver, options, timeProvider, logger, authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
    }

    /// <summary>Explicit friend-only composition seam for existing isolated protocol tests.</summary>
    internal DaprDomainServiceInvoker(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        IOptions<DomainServiceOptions> options,
        TimeProvider timeProvider,
        ILogger<DaprDomainServiceInvoker> logger,
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority = null)
    {
        this.daprClient = daprClient;
        this.httpClientFactory = httpClientFactory;
        this.resolver = resolver;
        this.options = options;
        this.timeProvider = timeProvider;
        this.logger = logger;
        this.catalogAuthority = catalogAuthority;
        _options = ValidateOptions(options);
    }

    /// <summary>
    /// The command extension key used to specify the domain service version.
    /// </summary>
    public const string DomainServiceVersionExtensionKey = "domain-service-version";

    /// <summary>
    /// Gets the named HTTP client whose timeout is owned exclusively by
    /// <see cref="DomainServiceOptions.InvocationTimeoutSeconds"/> and DAPR resiliency.
    /// </summary>
    internal const string HttpClientName = "domain-service-invocation";

    private const string DefaultVersion = "v1";
    private readonly DomainServiceOptions _options;

    /// <summary>
    /// Initializes an invoker using the system time provider.
    /// </summary>
    /// <param name="daprClient">The DAPR client used to build invocation requests.</param>
    /// <param name="httpClientFactory">The HTTP client factory used to send invocation requests.</param>
    /// <param name="resolver">The domain-service registration resolver.</param>
    /// <param name="options">The domain-service invocation options.</param>
    /// <param name="logger">The invocation logger.</param>
    internal DaprDomainServiceInvoker(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        IOptions<DomainServiceOptions> options,
        ILogger<DaprDomainServiceInvoker> logger)
        : this(daprClient, httpClientFactory, resolver, options, TimeProvider.System, logger) {
    }

    [GeneratedRegex(@"^v[0-9]+$")]
    private static partial Regex VersionFormatRegex();

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, CancellationToken cancellationToken = default)
        => InvokeAsync(command, currentState, includePostCommandState: false, cancellationToken);

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, bool includePostCommandState, CancellationToken cancellationToken = default)
        => InvokeAsync(command, currentState, includePostCommandState, null, cancellationToken);

    /// <inheritdoc/>
    public async Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, CancellationToken cancellationToken = default)
        => await InvokeAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, null, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, string? humanAuthorityReceipt, CancellationToken cancellationToken = default)
        => await InvokeCoreAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, humanAuthorityReceipt, null, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc/>
    public Task<DomainResult> InvokeTrustedEffectAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, Hexalith.EventStore.Contracts.Effects.TrustedEffectOrigin origin, CancellationToken cancellationToken = default)
        => InvokeCoreAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, null, origin, cancellationToken);

    /// <inheritdoc/>
    public Task<DomainResult> InvokeCompleteSourceAsync(CommandEnvelope command, object currentState, CompleteCommandSource source,
        string? humanAuthorityReceipt, Hexalith.EventStore.Contracts.Effects.TrustedEffectOrigin? origin,
        CancellationToken cancellationToken = default)
        => InvokeCoreAsync(command, currentState, false, null, humanAuthorityReceipt, origin, cancellationToken, source);

    private async Task<DomainResult> InvokeCoreAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, string? humanAuthorityReceipt,
        Hexalith.EventStore.Contracts.Effects.TrustedEffectOrigin? origin, CancellationToken cancellationToken,
        CompleteCommandSource? completeSource = null) {
        ArgumentNullException.ThrowIfNull(command);

        var catalogLease = catalogAuthority is null ? null : await Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogAuthority.AcquireOrBorrowScopeAsync(catalogAuthority, cancellationToken).ConfigureAwait(false);
        await using var catalogRelease = new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogLeaseReleaser(catalogLease).ConfigureAwait(false);
        (Hexalith.EventStore.Contracts.Routing.RouteContractDeclaration Declaration, Hexalith.EventStore.Contracts.Routing.RouteCatalogEntry Target)? committedRoute = catalogLease?.Snapshot
            .Resolve("command", command.TenantId, command.Domain, command.CommandType);
        Hexalith.EventStore.Contracts.Routing.RouteCatalogEntry? committedTarget = committedRoute?.Target;

        // Extract version from command extensions, default to "v1" (AC #7, ADR-4)
        bool explicitVersion = command.Extensions is not null
            && command.Extensions.TryGetValue(DomainServiceVersionExtensionKey, out string? versionOverride)
            && !string.IsNullOrWhiteSpace(versionOverride);
        string version = committedTarget is not null && !explicitVersion ? committedTarget.ContractVersion : ExtractVersion(command, logger);
        if (committedTarget is not null && version != committedTarget.ContractVersion)
            throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("A command version override disagrees with the committed target.");

        DomainServiceRegistration? registration = null;
        DomainServiceWireResult wireResult;
        using var timeoutCancellation = new CancellationTokenSource(
            TimeSpan.FromSeconds(_options.InvocationTimeoutSeconds),
            timeProvider);
        using var invocationCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCancellation.Token);
        try {
            // Registration lookup can call the DAPR configuration store, so it shares the
            // configured operation budget with the subsequent service invocation.
            registration = committedTarget is not null
                ? new DomainServiceRegistration(
                    committedTarget.AppId,
                    committedTarget.Method,
                    command.TenantId,
                    command.Domain,
                    committedTarget.ContractVersion)
                {
                    SupportsSafeDenial = committedRoute!.Value.Declaration.Execution?.SupportsSafeDenial == true,
                }
                : await resolver
                .ResolveAsync(command.TenantId, command.Domain, version, invocationCancellation.Token)
                .ConfigureAwait(false)
                ?? throw new DomainServiceNotFoundException(command.TenantId, command.Domain, version);
            Log.InvokingDomainService(logger, registration.AppId, registration.MethodName, command.TenantId, command.Domain, command.CorrelationId);

            // Invoke via DAPR service invocation (D7)
            // DAPR resiliency policies handle retries and circuit breaking (rule #4).
            var request = new DomainServiceRequest(command, currentState)
            {
                IncludePostCommandState = includePostCommandState,
                SnapshotCaptureProfileId = includePostCommandState ? snapshotCaptureProfileId : null,
                HumanAuthorityReceipt = humanAuthorityReceipt,
                TrustedEffectOrigin = origin,
                CompleteSource = completeSource,
            };
            using HttpRequestMessage httpRequest = daprClient.CreateInvokeMethodRequest(
                registration.AppId,
                registration.MethodName,
                request);
            if (completeSource is not null)
            {
                httpRequest.Options.Set(Hexalith.EventStore.ServiceDefaults.Authentication.CommandSourceAuthorityBinding.RequestBindings,
                    Hexalith.EventStore.ServiceDefaults.Authentication.CommandSourceAuthorityBinding.Bind(request));
            }
            else if (Hexalith.EventStore.ServiceDefaults.Authentication.CommandActorAuthorityBinding.HasGlobalAdminAssertion(command)
                && !string.IsNullOrWhiteSpace(command.UserId))
            {
                httpRequest.Options.Set(
                    Hexalith.EventStore.ServiceDefaults.Authentication.CommandActorAuthorityBinding.RequestBindings,
                    Hexalith.EventStore.ServiceDefaults.Authentication.CommandActorAuthorityBinding.Bind(command));
            }
            HttpClient httpClient = httpClientFactory.CreateClient(HttpClientName);
            using HttpResponseMessage httpResponse = await httpClient
                .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, invocationCancellation.Token)
                .ConfigureAwait(false);
            if (httpResponse.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable
                && registration.AppId == "conversation" && registration.MethodName == "process" && command.Domain == "conversation"
                && command.CommandType is "CreateHumanConversation" or "AppendMessage"
                && httpResponse.Content.Headers.ContentLength == 0
                && httpResponse.Headers.TryGetValues(DomainServiceAdmissionDeferredException.Header, out var deferred)
                && deferred.SequenceEqual(["before-processing-v1"], StringComparer.Ordinal))
                throw new DomainServiceAdmissionDeferredException();

            if (!httpResponse.IsSuccessStatusCode
                && registration.SupportsSafeDenial
                && (httpResponse.StatusCode is System.Net.HttpStatusCode.Unauthorized
                    or System.Net.HttpStatusCode.Forbidden
                    or System.Net.HttpStatusCode.NotFound
                    or System.Net.HttpStatusCode.ServiceUnavailable)
                && httpResponse.Headers.TryGetValues(
                    CommandPreAdmissionAuthorizationContract.DenialHeaderName,
                    out IEnumerable<string>? denialVersions)
                && denialVersions is not null
                && denialVersions.SequenceEqual(
                    [CommandPreAdmissionAuthorizationContract.DenialHeaderValue],
                    StringComparer.Ordinal)) {
                throw new DomainServiceSafeDenialException((int)httpResponse.StatusCode);
            }

            _ = httpResponse.EnsureSuccessStatusCode();
            const long maximumLegacyResultBytes = 128L * 1024 * 1024;
            if (httpResponse.Content.Headers.ContentLength is long declaredLength && declaredLength > maximumLegacyResultBytes) {
                throw new InvalidOperationException("ResultLimit: declared domain result exceeds the implicit V1 cap.");
            }
            if (httpResponse.Content.Headers.ContentEncoding.Any(encoding => !string.Equals(encoding, "identity", StringComparison.OrdinalIgnoreCase))) {
                throw new InvalidOperationException("CapabilityMismatch: domain result compression lacks admitted independent bounds.");
            }

            Stream responseStream = await httpResponse.Content.ReadAsStreamAsync(invocationCancellation.Token).ConfigureAwait(false);
            using var boundedResponse = new BoundedDomainServiceResponseStream(responseStream, maximumLegacyResultBytes, invocationCancellation.Token);
            using var parser = new BoundedV1DomainResponseParser(boundedResponse, invocationCancellation.Token,
                Math.Min(_options.MaxEventSizeBytes, 1024 * 1024), Math.Min(_options.MaxEventsPerResult, 1000));
            wireResult = await parser.ParseAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested) {
            bool configuredTimeoutElapsed = timeoutCancellation.IsCancellationRequested;
            string appId = registration?.AppId ?? command.Domain;
            string methodName = registration?.MethodName ?? "registration-resolution";
            string reason = configuredTimeoutElapsed
                ? $"Invocation timed out after {_options.InvocationTimeoutSeconds}s while resolving or invoking service "
                    + $"'{appId}/{methodName}'."
                : $"Invocation of service '{appId}/{methodName}' was canceled before completion.";
            Log.DomainServiceInvocationCanceled(
                logger,
                ex,
                configuredTimeoutElapsed,
                _options.InvocationTimeoutSeconds,
                appId,
                methodName,
                command.TenantId,
                command.Domain,
                command.CorrelationId);

            throw new DomainServiceException(
                command.TenantId,
                command.Domain,
                reason,
                ex);
        }
        catch (DomainServiceException) when (registration is null) {
            // Preserve configuration-store corruption diagnostics from the resolver.
            throw;
        }
        catch (DomainServiceAdmissionDeferredException) { throw; }
        catch (DomainServiceSafeDenialException) {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException
            and not DomainServiceNotFoundException) {
            string appId = registration?.AppId ?? command.Domain;
            string methodName = registration?.MethodName ?? "registration-resolution";
            Log.DomainServiceInvocationFailed(
                logger,
                ex,
                appId,
                methodName,
                command.TenantId,
                command.Domain,
                command.CorrelationId);

            string detail = ex.InnerException?.Message ?? ex.Message;
            throw new DomainServiceException(
                $"Domain service invocation failed for tenant '{command.TenantId}', domain '{command.Domain}', service '{appId}/{methodName}': {detail}",
                ex);
        }

        DomainServiceRegistration resolvedRegistration = registration
            ?? throw new InvalidOperationException("Domain-service invocation completed without a resolved registration.");
        ValidateLegacyWriterResponse(wireResult, command);
        DomainResult result = ToDomainResult(wireResult);
        if (!includePostCommandState) { result = result with { PostCommandStateJson = null }; }

        // Validate response size limits (AC #6)
        ValidateResponseLimits(result, command.TenantId, command.Domain, _options);

        // Log no-op results as warning for telemetry (silent failure detection)
        if (result.IsNoOp) {
            Log.DomainServiceNoOp(logger, resolvedRegistration.AppId, command.TenantId, command.Domain, command.CorrelationId);
        }

        string causationId = command.CausationId ?? command.CorrelationId;
        string resultType = result.IsSuccess ? "Success" : result.IsRejection ? "Rejection" : "NoOp";

        Log.DomainServiceCompleted(
            logger,
            resolvedRegistration.AppId,
            resultType,
            result.Events.Count,
            command.TenantId,
            command.Domain,
            version,
            command.CorrelationId,
            causationId);

        return result;
    }

    private static void ValidateLegacyWriterResponse(DomainServiceWireResult wireResult, CommandEnvelope command) {
        // This production route sends an implicit V1 request. No registry/provider
        // qualification exists here to authorize a negotiated V2 response.
        if (wireResult.WriterMode is not null || wireResult.RegistryFingerprint is not null
            || wireResult.Events.Any(static item => item.MetadataVersion is not (null or 1)
                || item.EventContractType is not null || item.PayloadVersion is < 1 or > 1024
                || (item.PayloadVersion is not null && !string.Equals(item.SerializationFormat, "json", StringComparison.OrdinalIgnoreCase)))) {
            throw new DomainServiceException(command.TenantId, command.Domain,
                "CapabilityMismatch: an implicit V1 invocation cannot admit a versioned writer response.");
        }
    }

    internal static DomainResult ToDomainResult(DomainServiceWireResult wireResult) {
        ArgumentNullException.ThrowIfNull(wireResult);

        if (wireResult.Events.Count == 0) {
            return (string.IsNullOrWhiteSpace(wireResult.ResultPayload)
                ? DomainResult.NoOp()
                : new PayloadDomainResult(Array.Empty<IEventPayload>(), wireResult.ResultPayload))
                with { PostCommandStateJson = wireResult.PostCommandStateJson };
        }

        var events = new IEventPayload[wireResult.Events.Count];
        for (int i = 0; i < wireResult.Events.Count; i++) {
            DomainServiceWireEvent wireEvent = wireResult.Events[i];
            events[i] = wireResult.IsRejection
                ? new SerializedDomainRejectionEventPayload(
                    wireEvent.EventTypeName,
                    wireEvent.Payload,
                    wireEvent.SerializationFormat,
                    wireEvent.MetadataVersion,
                    wireEvent.EventContractType,
                    wireEvent.PayloadVersion)
                : new SerializedDomainEventPayload(
                    wireEvent.EventTypeName,
                    wireEvent.Payload,
                    wireEvent.SerializationFormat,
                    wireEvent.MetadataVersion,
                    wireEvent.EventContractType,
                    wireEvent.PayloadVersion);
        }

        DomainResult result = new(events);
        return (result.IsSuccess && !string.IsNullOrWhiteSpace(wireResult.ResultPayload)
            ? new PayloadDomainResult(events, wireResult.ResultPayload)
            : result) with { PostCommandStateJson = wireResult.PostCommandStateJson };
    }

    private static DomainServiceOptions ValidateOptions(IOptions<DomainServiceOptions> configuredOptions) {
        ArgumentNullException.ThrowIfNull(configuredOptions);
        DomainServiceOptions value = configuredOptions.Value;
        if (value.InvocationTimeoutSeconds <= 0
            || value.InvocationTimeoutSeconds > DomainServiceOptions.MaximumInvocationTimeoutSeconds) {
            throw new OptionsValidationException(
                Microsoft.Extensions.Options.Options.DefaultName,
                typeof(DomainServiceOptions),
                [$"{nameof(DomainServiceOptions.InvocationTimeoutSeconds)} must be between 1 and "
                    + $"{DomainServiceOptions.MaximumInvocationTimeoutSeconds} seconds."]);
        }

        if (value.MaxEventsPerResult < 0 || value.MaxEventSizeBytes < 0) {
            throw new OptionsValidationException(Microsoft.Extensions.Options.Options.DefaultName, typeof(DomainServiceOptions),
                ["MaxEventsPerResult and MaxEventSizeBytes must be nonnegative; zero admits only an empty boundary."]);
        }
        return value;
    }

    private static partial class Log {
        [LoggerMessage(
            EventId = 3000,
            Level = LogLevel.Debug,
            Message = "Invoking domain service: AppId={AppId}, Method={MethodName}, Tenant={TenantId}, Domain={Domain}, CorrelationId={CorrelationId}")]
        public static partial void InvokingDomainService(
            ILogger logger,
            string appId,
            string methodName,
            string tenantId,
            string domain,
            string correlationId);

        [LoggerMessage(
            EventId = 3001,
            Level = LogLevel.Warning,
            Message = "Domain service returned no-op (empty events): AppId={AppId}, Tenant={TenantId}, Domain={Domain}, CorrelationId={CorrelationId}")]
        public static partial void DomainServiceNoOp(
            ILogger logger,
            string appId,
            string tenantId,
            string domain,
            string correlationId);

        [LoggerMessage(
            EventId = 3002,
            Level = LogLevel.Information,
            Message = "Domain service completed: AppId={AppId}, ResultType={ResultType}, EventCount={EventCount}, TenantId={TenantId}, Domain={Domain}, DomainServiceVersion={DomainServiceVersion}, CorrelationId={CorrelationId}, CausationId={CausationId}, Stage=DomainServiceInvoked")]
        public static partial void DomainServiceCompleted(
            ILogger logger,
            string appId,
            string resultType,
            int eventCount,
            string tenantId,
            string domain,
            string domainServiceVersion,
            string correlationId,
            string causationId);

        [LoggerMessage(
            EventId = 3003,
            Level = LogLevel.Information,
            Message = "Domain service version not specified in command extensions, defaulting to {Version}: Tenant={TenantId}, Domain={Domain}, CorrelationId={CorrelationId}")]
        public static partial void DefaultVersionUsed(
            ILogger logger,
            string version,
            string tenantId,
            string domain,
            string correlationId);

        [LoggerMessage(
            EventId = 3004,
            Level = LogLevel.Error,
            Message = "Domain service invocation was canceled: ConfiguredTimeoutElapsed={ConfiguredTimeoutElapsed}, TimeoutSeconds={TimeoutSeconds}, AppId={AppId}, Method={MethodName}, TenantId={TenantId}, Domain={Domain}, CorrelationId={CorrelationId}")]
        public static partial void DomainServiceInvocationCanceled(
            ILogger logger,
            Exception exception,
            bool configuredTimeoutElapsed,
            int timeoutSeconds,
            string appId,
            string methodName,
            string tenantId,
            string domain,
            string correlationId);

        [LoggerMessage(
            EventId = 3005,
            Level = LogLevel.Error,
            Message = "Domain service invocation failed: AppId={AppId}, Method={MethodName}, TenantId={TenantId}, Domain={Domain}, CorrelationId={CorrelationId}")]
        public static partial void DomainServiceInvocationFailed(
            ILogger logger,
            Exception exception,
            string appId,
            string methodName,
            string tenantId,
            string domain,
            string correlationId);
    }

    /// <summary>
    /// Extracts and validates the domain service version from the command envelope extensions.
    /// Returns "v1" if not specified in extensions.
    /// </summary>
    /// <param name="command">The command envelope.</param>
    /// <param name="log">The logger for audit trail.</param>
    /// <returns>The validated, lowercase-normalized version string.</returns>
    /// <exception cref="ArgumentException">Thrown when the version format is invalid.</exception>
    public static string ExtractVersion(CommandEnvelope command, ILogger log) {
        ArgumentNullException.ThrowIfNull(command);

        if (command.Extensions is null ||
            !command.Extensions.TryGetValue(DomainServiceVersionExtensionKey, out string? versionValue) ||
            string.IsNullOrWhiteSpace(versionValue)) {
            Log.DefaultVersionUsed(log, DefaultVersion, command.TenantId, command.Domain, command.CorrelationId);
            return DefaultVersion;
        }

        return DomainServiceVersion.Resolve(command);
    }

    /// <summary>
    /// Validates that a version string matches the required format: v followed by one or more digits (e.g., "v1", "v2", "v10").
    /// </summary>
    /// <param name="version">The version string to validate.</param>
    /// <exception cref="ArgumentException">Thrown when the version format is invalid.</exception>
    public static void ValidateVersionFormat(string version) {
        if (!VersionFormatRegex().IsMatch(version)) {
            throw new ArgumentException(
                $"Invalid domain service version format '{version}'. Version must match pattern 'v{{number}}' (e.g., v1, v2, v10).",
                nameof(version));
        }
    }

    /// <summary>
    /// Validates that a domain service response does not exceed configured limits (AC #6).
    /// </summary>
    /// <param name="result">The domain result to validate.</param>
    /// <param name="tenantId">The tenant identifier for error reporting.</param>
    /// <param name="domain">The domain name for error reporting.</param>
    /// <param name="opts">The domain service options with configured limits.</param>
    /// <exception cref="DomainServiceException">Thrown when the response exceeds configured limits.</exception>
    public static void ValidateResponseLimits(DomainResult result, string tenantId, string domain, DomainServiceOptions opts) {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(opts);

        // Check event count limit
        if (result.Events.Count > opts.MaxEventsPerResult) {
            throw new DomainServiceException(
                tenantId,
                domain,
                $"Response contains {result.Events.Count} events, exceeding maximum of {opts.MaxEventsPerResult}",
                eventCount: result.Events.Count);
        }

        // Check individual event payload size (reuse stream to avoid per-event byte[] allocations)
        using var sizeStream = new MemoryStream();
        foreach (IEventPayload eventPayload in result.Events) {
            long payloadSize;
            if (eventPayload is ISerializedEventPayload serializedPayload) {
                payloadSize = serializedPayload.PayloadBytes.Length;
            }
            else {
                sizeStream.SetLength(0);
                JsonSerializer.Serialize(sizeStream, eventPayload, eventPayload.GetType());
                payloadSize = sizeStream.Length;
            }

            if (payloadSize > opts.MaxEventSizeBytes) {
                throw new DomainServiceException(
                    tenantId,
                    domain,
                    $"Event payload of type '{GetEventTypeName(eventPayload)}' is {payloadSize} bytes, exceeding maximum of {opts.MaxEventSizeBytes} bytes",
                    eventSizeBytes: (int)payloadSize);
            }
        }
    }

    private static string GetEventTypeName(IEventPayload eventPayload) =>
        eventPayload is ISerializedEventPayload serializedPayload
            ? serializedPayload.EventTypeName
            : eventPayload.GetType().FullName ?? eventPayload.GetType().Name;

    private sealed record PayloadDomainResult(IReadOnlyList<IEventPayload> Events, string Payload) : DomainResult(Events) {
        public override string? ResultPayload => Payload;
    }
}
