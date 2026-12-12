using System.Net;
using System.Text.RegularExpressions;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Invokes the owning domain service's <c>POST /process/authorize</c> route over Dapr service invocation
/// before durable idempotency admission so denied or unverified callers never consume an idempotency key
/// or observe replay, conflict, or expiry dispositions.
/// </summary>
public sealed partial class DaprCommandPreAdmissionAuthorizer : ICommandPreAdmissionAuthorizer
{
    private const string DefaultVersion = "v1";
    private const string SigningKeyConfigurationPath = "Authentication:HumanAuthorityReceipt:SigningKey";
    private const int StatusServiceUnavailable = 503;

    private readonly DaprClient? _daprClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IDomainServiceResolver? _resolver;
    private readonly IOptions<CommandPreAdmissionAuthorizationOptions> _options;
    private readonly IOptions<DomainServiceOptions> _domainServiceOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DaprCommandPreAdmissionAuthorizer> _logger;
    private readonly IConfiguration? _configuration;
    private readonly IRouteCatalogAuthority? _catalogAuthority;

    /// <summary>
    /// Initializes a new instance of <see cref="DaprCommandPreAdmissionAuthorizer"/>.
    /// </summary>
    /// <param name="daprClient">The optional Dapr client used to create service-invocation requests.</param>
    /// <param name="httpClientFactory">The HTTP client factory providing the workload-authenticated invocation client.</param>
    /// <param name="resolver">The domain-service registration resolver.</param>
    /// <param name="options">Pre-admission authorization options.</param>
    /// <param name="domainServiceOptions">Domain-service invocation options.</param>
    /// <param name="timeProvider">The host time authority.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="configuration">Optional host configuration providing the human authority receipt signing key.</param>
    /// <param name="catalogAuthority">Optional committed route-catalog authority.</param>
    public DaprCommandPreAdmissionAuthorizer(
        DaprClient? daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver? resolver,
        IOptions<CommandPreAdmissionAuthorizationOptions> options,
        IOptions<DomainServiceOptions> domainServiceOptions,
        TimeProvider timeProvider,
        ILogger<DaprCommandPreAdmissionAuthorizer> logger,
        IConfiguration? configuration = null,
        IRouteCatalogAuthority? catalogAuthority = null)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(domainServiceOptions);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _daprClient = daprClient;
        _httpClientFactory = httpClientFactory;
        _resolver = resolver;
        _options = options;
        _domainServiceOptions = domainServiceOptions;
        _timeProvider = timeProvider;
        _logger = logger;
        _configuration = configuration;
        _catalogAuthority = catalogAuthority;
    }

    [GeneratedRegex(@"^v[0-9]+$")]
    private static partial Regex VersionFormatRegex();

    /// <inheritdoc/>
    public async Task AuthorizeAsync(SubmitCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        CommandPreAdmissionAuthorizationOptions options = _options.Value;
        if (!options.IsRequired(command.Domain))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        if (_daprClient is null)
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.Tenant, command.Domain, "MissingDaprClient");
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }

        CommandEnvelope envelope = command.ToCommandEnvelope();
        string? humanAuthorityReceipt = TryIssueHumanAuthorityReceipt(command, envelope);

        int timeoutSeconds = Math.Min(
            options.TimeoutSeconds,
            Math.Max(1, _domainServiceOptions.Value.InvocationTimeoutSeconds));

        using var timeoutCancellation = new CancellationTokenSource(
            TimeSpan.FromSeconds(timeoutSeconds),
            _timeProvider);
        using var invocationCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutCancellation.Token);

        RouteCatalogDispatchLease? catalogLease = null;
        try
        {
            catalogLease = _catalogAuthority is null
                ? null
                : await RouteCatalogAuthority.AcquireOrBorrowScopeAsync(_catalogAuthority, invocationCancellation.Token)
                    .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.Tenant, command.Domain, ex.GetType().Name);
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }

        await using var catalogRelease = new RouteCatalogLeaseReleaser(catalogLease).ConfigureAwait(false);

        string appId;
        try
        {
            appId = await ResolveTargetAppIdAsync(envelope, catalogLease, invocationCancellation.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (DomainServiceSafeDenialException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.Tenant, command.Domain, ex.GetType().Name);
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }

        var authorizationRequest = new DomainServiceRequest(envelope, CurrentState: null)
        {
            HumanAuthorityReceipt = humanAuthorityReceipt,
        };

        try
        {
            using HttpRequestMessage httpRequest = _daprClient.CreateInvokeMethodRequest(
                appId,
                CommandPreAdmissionAuthorizationContract.MethodName,
                authorizationRequest);
            if (CommandActorAuthorityBinding.HasGlobalAdminAssertion(envelope)
                && !string.IsNullOrWhiteSpace(envelope.UserId))
            {
                httpRequest.Options.Set(
                    CommandActorAuthorityBinding.RequestBindings,
                    CommandActorAuthorityBinding.Bind(envelope));
            }
            HttpClient httpClient = _httpClientFactory.CreateClient(DaprDomainServiceInvoker.HttpClientName);
            using HttpResponseMessage httpResponse = await httpClient
                .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, invocationCancellation.Token)
                .ConfigureAwait(false);

            if ((httpResponse.StatusCode == HttpStatusCode.NoContent || httpResponse.StatusCode == HttpStatusCode.OK)
                && httpResponse.Headers.TryGetValues(
                    CommandPreAdmissionAuthorizationContract.DecisionHeaderName,
                    out IEnumerable<string>? decisionValues)
                && decisionValues is not null
                && decisionValues.SequenceEqual(
                    [CommandPreAdmissionAuthorizationContract.AllowedDecisionValue],
                    StringComparer.Ordinal))
            {
                return;
            }

            if ((httpResponse.StatusCode is HttpStatusCode.Unauthorized
                    or HttpStatusCode.Forbidden
                    or HttpStatusCode.NotFound
                    or HttpStatusCode.ServiceUnavailable)
                && httpResponse.Headers.TryGetValues(
                    CommandPreAdmissionAuthorizationContract.DenialHeaderName,
                    out IEnumerable<string>? denialValues)
                && denialValues is not null
                && denialValues.SequenceEqual(
                    [CommandPreAdmissionAuthorizationContract.DenialHeaderValue],
                    StringComparer.Ordinal))
            {
                LogAuthorizationDenied(_logger, command.CorrelationId, command.Tenant, command.Domain, (int)httpResponse.StatusCode);
                throw new DomainServiceSafeDenialException((int)httpResponse.StatusCode);
            }

            LogUnexpectedAuthorizationResponse(_logger, command.CorrelationId, command.Tenant, command.Domain, (int)httpResponse.StatusCode);
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (DomainServiceSafeDenialException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.Tenant, command.Domain, ex.GetType().Name);
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }
    }

    private string? TryIssueHumanAuthorityReceipt(SubmitCommand command, CommandEnvelope envelope)
    {
        if (command.HumanAuthority is not HumanAuthoritySource humanAuthority)
        {
            return null;
        }

        string? key = _configuration?[SigningKeyConfigurationPath];
        if (string.IsNullOrWhiteSpace(key))
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.Tenant, command.Domain, "MissingHumanAuthorityReceiptKey");
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }

        try
        {
            return HumanAuthorityReceiptCodec.Issue(
                envelope,
                humanAuthority.Tenant,
                humanAuthority.Subject,
                humanAuthority.Permissions,
                key,
                _timeProvider.GetUtcNow());
        }
        catch (Exception ex)
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.Tenant, command.Domain, ex.GetType().Name);
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }
    }

    private async Task<string> ResolveTargetAppIdAsync(
        CommandEnvelope command,
        RouteCatalogDispatchLease? catalogLease,
        CancellationToken cancellationToken)
    {
        Hexalith.EventStore.Contracts.Routing.RouteCatalogEntry? committedTarget = catalogLease?.Snapshot
            .Resolve("command", command.TenantId, command.Domain, command.CommandType).Target;

        bool explicitVersion = command.Extensions is not null
            && command.Extensions.TryGetValue(DaprDomainServiceInvoker.DomainServiceVersionExtensionKey, out string? versionOverride)
            && !string.IsNullOrWhiteSpace(versionOverride);
        string version = committedTarget is not null && !explicitVersion
            ? committedTarget.ContractVersion
            : ExtractVersion(command);

        if (committedTarget is not null)
        {
            if (!string.Equals(committedTarget.Method, "process", StringComparison.Ordinal)
                || !string.Equals(version, committedTarget.ContractVersion, StringComparison.Ordinal))
            {
                LogAuthorizationUnavailable(_logger, command.CorrelationId, command.TenantId, command.Domain, "CommittedTargetMismatch");
                throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
            }

            return committedTarget.AppId;
        }

        if (_resolver is null)
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.TenantId, command.Domain, "MissingDomainServiceResolver");
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }

        DomainServiceRegistration? registration = await _resolver
            .ResolveAsync(command.TenantId, command.Domain, version, cancellationToken)
            .ConfigureAwait(false);
        if (registration is null || string.IsNullOrWhiteSpace(registration.AppId))
        {
            LogAuthorizationUnavailable(_logger, command.CorrelationId, command.TenantId, command.Domain, "DomainServiceNotFound");
            throw new DomainServiceSafeDenialException(StatusServiceUnavailable);
        }

        return registration.AppId;
    }

    private static string ExtractVersion(CommandEnvelope command)
    {
        if (command.Extensions is not null
            && command.Extensions.TryGetValue(DaprDomainServiceInvoker.DomainServiceVersionExtensionKey, out string? version)
            && !string.IsNullOrWhiteSpace(version)
            && VersionFormatRegex().IsMatch(version))
        {
            return version;
        }

        return DefaultVersion;
    }

    [LoggerMessage(
        EventId = 1130,
        Level = LogLevel.Warning,
        Message = "Pre-admission domain authorization denied command: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, Tenant={Tenant}, Domain={Domain}, StatusCode={StatusCode}, Stage=PreAdmissionAuthorizationDenied")]
    private static partial void LogAuthorizationDenied(
        ILogger logger,
        string correlationId,
        string tenant,
        string domain,
        int statusCode,
        string securityEvent = "PreAdmissionAuthorizationDenied");

    [LoggerMessage(
        EventId = 1131,
        Level = LogLevel.Error,
        Message = "Pre-admission domain authorization failed closed: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, Tenant={Tenant}, Domain={Domain}, FailureType={FailureType}, Stage=PreAdmissionAuthorizationUnavailable")]
    private static partial void LogAuthorizationUnavailable(
        ILogger logger,
        string correlationId,
        string tenant,
        string domain,
        string failureType,
        string securityEvent = "PreAdmissionAuthorizationUnavailable");

    [LoggerMessage(
        EventId = 1132,
        Level = LogLevel.Warning,
        Message = "Pre-admission domain authorization returned an unrecognized response and failed closed: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, Tenant={Tenant}, Domain={Domain}, StatusCode={StatusCode}, Stage=PreAdmissionAuthorizationUnexpectedResponse")]
    private static partial void LogUnexpectedAuthorizationResponse(
        ILogger logger,
        string correlationId,
        string tenant,
        string domain,
        int statusCode,
        string securityEvent = "PreAdmissionAuthorizationUnexpectedResponse");
}
