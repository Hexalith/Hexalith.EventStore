using Dapr.Client;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using System.Net;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Queries;

namespace Hexalith.EventStore.Queries;

/// <summary>
/// DAPR-based <see cref="IDomainQueryInvoker"/>. Resolves the domain service registration (for its DAPR
/// app id) and invokes its <c>/query</c> endpoint via DAPR service invocation — the query-side counterpart
/// of <c>DaprDomainServiceInvoker</c>. No custom retry; DAPR resiliency owns transient failures.
/// </summary>
/// <remarks>
/// The caller's human bearer is never forwarded to a domain service (FR28). The platform outbound handler attaches
/// EventStore's own short-lived workload assertion for the <c>query</c> operation; the acting user travels only as
/// <see cref="QueryEnvelope.UserId"/>, and any administrator flag is re-verified by the domain-service boundary.
/// The named resilience policy handles dispatch through headers. The invoker gives parsed response bodies an
/// independent deadline with the same configured duration and does not retry an interrupted body.
/// </remarks>
public sealed class DaprDomainQueryInvoker : IDomainQueryInvoker {
    /// <summary>The independently bounded HTTP client used only for domain queries.</summary>
    public const string HttpClientName = "domain-query-invocation";

    private DaprClient daprClient { get; }
    private IHttpClientFactory httpClientFactory { get; }
    private IDomainServiceResolver resolver { get; }
    private ILogger<DaprDomainQueryInvoker> logger { get; }
    private Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority { get; }
    private readonly TimeSpan _bodyBudget;
    private readonly TimeProvider _clock;

    /// <summary>Creates a catalog-enforced runtime entry point.</summary>
    public DaprDomainQueryInvoker(
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority authority,
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        ILogger<DaprDomainQueryInvoker> logger)
        : this(daprClient, httpClientFactory, resolver, logger, authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
    }

    /// <summary>Explicit friend-only composition seam for existing isolated protocol tests.</summary>
    internal DaprDomainQueryInvoker(
        DaprClient daprClient,
        IHttpClientFactory httpClientFactory,
        IDomainServiceResolver resolver,
        ILogger<DaprDomainQueryInvoker> logger,
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority = null,
        TimeSpan? bodyBudget = null,
        TimeProvider? clock = null)
    {
        this.daprClient = daprClient;
        this.httpClientFactory = httpClientFactory;
        this.resolver = resolver;
        this.logger = logger;
        this.catalogAuthority = catalogAuthority;
        _bodyBudget = bodyBudget ?? GetInvocationTimeout(new DomainServiceOptions());
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>The domain-service method name for handler-based queries (the SDK's <c>/query</c> endpoint).</summary>
    public const string QueryMethodName = "query";

    /// <summary>Uses the validated domain invocation policy for each independently bounded HTTP phase.</summary>
    internal static TimeSpan GetInvocationTimeout(DomainServiceOptions options)
        => TimeSpan.FromSeconds(Math.Max(30, options.InvocationTimeoutSeconds));

    /// <inheritdoc/>
    public async Task<QueryResult> InvokeAsync(QueryEnvelope query, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(query);

        var catalogLease = catalogAuthority is null ? null : await catalogAuthority.AcquireAsync(cancellationToken).ConfigureAwait(false);
        await using var catalogRelease = new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogLeaseReleaser(catalogLease).ConfigureAwait(false);
        var committed = catalogLease?.Snapshot.Resolve("query", query.TenantId, query.Domain, query.QueryType);
        if (committed is { } route)
        {
            if (route.Declaration.Execution is not { } execution)
                throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("The committed declaration has no execution metadata.");
            if (execution.TargetKind != "domain-service" || execution.RequiresDelegatedContext && query.CallerAuthority is null)
                throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("Direct query invocation disagrees with the committed handler target or authority binding.");
        }

        DomainServiceRegistration? registration = committed is { } target
            ? new DomainServiceRegistration(target.Target.AppId, target.Target.Method, query.TenantId, query.Domain, target.Target.ContractVersion)
            : await resolver
            .ResolveAsync(query.TenantId, query.Domain, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (registration is null) {
            return QueryResult.Failure(QueryAdapterFailureReason.ReadModelUnavailable);
        }

        try {
            // Invoke the domain service's "query" method (not registration.MethodName, which is the command
            // "process" method). DAPR resiliency policies own retries/circuit-breaker/timeout.
            using HttpRequestMessage httpRequest = daprClient.CreateInvokeMethodRequest(
                registration.AppId,
                committed?.Target.Method ?? QueryMethodName,
                query);
            if (query.CallerAuthority is not null)
            {
                httpRequest.Options.Set(QueryCallerAuthorityBinding.RequestBindings, QueryCallerAuthorityBinding.Bind(query));
            }
            else if (query.IsGlobalAdmin && !string.IsNullOrWhiteSpace(query.UserId))
            {
                httpRequest.Options.Set(QueryActorAuthorityBinding.RequestBindings, QueryActorAuthorityBinding.Bind(query));
            }
            HttpClient httpClient = httpClientFactory.CreateClient(HttpClientName);
            long requestStarted = _clock.GetTimestamp();
            using HttpResponseMessage httpResponse = await httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (httpResponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) return QueryResult.Failure("safe-denial");
            if (committed is not null && httpResponse.StatusCode == HttpStatusCode.ServiceUnavailable)
                throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("The committed query receiver refused catalog authority.");
            if (!httpResponse.IsSuccessStatusCode && httpResponse.StatusCode != HttpStatusCode.BadRequest)
                return QueryResult.Failure(QueryAdapterFailureReason.QueryExecutionFailure);
            QueryResult? result = await ReadBodyAsync(httpClient, httpResponse.Content, requestStarted, cancellationToken)
                .ConfigureAwait(false);
            if (httpResponse.StatusCode == HttpStatusCode.BadRequest)
            {
                var failure = QueryAdapterFailureClassifier.Classify(result is { Success: false } ? result.ErrorMessage : null);
                return QueryResult.Failure(failure.StatusCode == StatusCodes.Status400BadRequest && failure.AdapterFailureReason is { } reason
                    ? reason
                    : QueryAdapterFailureReason.QueryExecutionFailure);
            }
            if (committed is { } captured && result is { Success: true } && result.ProjectionType != captured.Declaration.ProjectionType)
                throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("The query response disagrees with its committed projection identity.");
            return result ?? QueryResult.Failure(QueryAdapterFailureReason.ResponseMismatch);
        }
        catch (Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException) {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            logger.LogError(
                "Domain query invocation failed: ExceptionType={ExceptionType}, AppId={AppId}, Tenant={TenantId}, Domain={Domain}, QueryType={QueryType}, CorrelationId={CorrelationId}",
                ex.GetType().Name,
                registration.AppId,
                query.TenantId,
                query.Domain,
                query.QueryType,
                query.CorrelationId);
            return QueryResult.Failure(QueryAdapterFailureReason.QueryExecutionFailure);
        }
    }

    private async Task<QueryResult?> ReadBodyAsync(HttpClient client, HttpContent content, long requestStarted, CancellationToken cancellationToken)
    {
        long bodyStarted = _clock.GetTimestamp();
        TimeSpan budget = _bodyBudget;
        if (client.Timeout != Timeout.InfiniteTimeSpan)
        {
            TimeSpan remaining = client.Timeout - _clock.GetElapsedTime(requestStarted, bodyStarted);
            if (remaining < budget) budget = remaining;
        }

        if (budget <= TimeSpan.Zero)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException();
        }

        using var deadline = new CancellationTokenSource(budget, _clock);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);

        void CheckDeadline()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (deadline.IsCancellationRequested || _clock.GetElapsedTime(bodyStarted) >= budget)
                throw new TimeoutException();
        }

        try
        {
            // ResponseHeadersRead deliberately leaves consumption outside resilience retries.
            await content.LoadIntoBufferAsync(client.MaxResponseContentBufferSize, lifetime.Token).ConfigureAwait(false);
            CheckDeadline();
            QueryResult? result = await content.ReadFromJsonAsync<QueryResult>(lifetime.Token).ConfigureAwait(false);
            CheckDeadline();
            return result;
        }
        catch (OperationCanceledException exception) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The domain query response body exceeded its invocation budget.", exception);
        }
    }
}
