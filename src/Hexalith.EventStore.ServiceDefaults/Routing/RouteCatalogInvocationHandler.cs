using System.Net;
using System.Reflection;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Diagnostics;

namespace Hexalith.EventStore.ServiceDefaults.Routing;

/// <summary>Fences every Dapr HTTP invocation, including inventoried auxiliary replay and reconstruction calls.</summary>
public sealed class RouteCatalogInvocationHandler : HttpMessageHandler
{
    /// <summary>The exact SDK page transport. This operation always needs a durable lease.</summary>
    internal const string NativeScanMethod = "api/v1/streams/scan/workload";

    /// <summary>Names the additional page proof required by the native scan receiver.</summary>
    internal const string NativeScanProofHeader = "X-Hexalith-Native-Source-Scan-Proof";

    private const string InvokePrefix = "/v1.0/invoke/";
    private static readonly Uri RelativeProbeBaseUri = new("http://relative.invalid/", UriKind.Absolute);
    private static readonly MethodInfo? DisableAuthenticationOnRedirect = typeof(HttpRequestMessage).GetMethod(
        "DisableAuth", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly IRouteCatalogAuthority _authority;
    private readonly RouteCatalogInvocationScope? _nativeReadScope;
    private readonly Microsoft.Extensions.Options.IOptions<RouteCatalogHostOptions>? _options;
    private readonly HttpMessageInvoker _transport;
    private readonly HttpMessageInvoker? _invocationTransport;
    private readonly HttpMessageInvoker? _ordinaryRedirectTransport;
    private readonly bool _authorityStateClient;
    private readonly bool _requireTechnicalHttpBinding;
    private readonly bool _followOrdinaryRedirects;
    private readonly int _maxAutomaticRedirections;
    private readonly bool _disableRedirectAuthentication;
    private readonly IServiceProvider? _diagnosticServices;
    internal HttpMessageHandler Transport { get; }

    /// <summary>Creates the guard with independently owned ordinary and invocation primary transports.</summary>
    public RouteCatalogInvocationHandler(IRouteCatalogAuthority authority, HttpMessageHandler transport,
        Microsoft.Extensions.Options.IOptions<RouteCatalogHostOptions>? options = null)
        : this(authority, transport, options, false, null) { }

    /// <summary>Also isolates this SDK's authoritative state client from redirects.</summary>
    internal RouteCatalogInvocationHandler(IRouteCatalogAuthority authority, HttpMessageHandler transport,
        Microsoft.Extensions.Options.IOptions<RouteCatalogHostOptions>? options, bool authorityStateClient,
        RouteCatalogInvocationScope? nativeReadScope = null, IServiceProvider? diagnosticServices = null)
    {
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(transport);
        _authority = authority;
        _nativeReadScope = nativeReadScope;
        _diagnosticServices = diagnosticServices;
        _options = options;
        Transport = transport;
        _transport = new(transport);
        _authorityStateClient = authorityStateClient;
        _requireTechnicalHttpBinding = options?.Value.RequireTechnicalHttpBinding == true;
        HttpMessageHandler? guarded = null;
        try
        {
            guarded = options?.Value.InvocationTransportFactory is { } factory
                ? factory(transport) : RouteCatalogInvocationTransport.Create(transport);
            if (guarded is null || ReferencesTransport(guarded, transport)) _invocationTransport = null;
            else
            {
                // This is the separate owned transport, so enforcing native redirect refusal
                // cannot change ordinary HTTP even when an owner factory supplied it.
                if (guarded is SocketsHttpHandler sockets) sockets.AllowAutoRedirect = false;
                if (guarded is HttpClientHandler client) client.AllowAutoRedirect = false;
                if (AllowsNativeAutoRedirect(guarded))
                {
                    guarded.Dispose();
                    _invocationTransport = null;
                }
                else
                {
                    _invocationTransport = new(guarded);
                }
            }
        }
        catch (Exception)
        {
            // A custom invocation factory cannot prevent unrelated ordinary HTTP client creation.
            if (guarded is not null && !ReferencesTransport(guarded, transport)) guarded.Dispose();
            _invocationTransport = null;
        }

        // Snapshot the owner's redirect policy without writing AllowAutoRedirect back onto that handler.
        HttpMessageHandler? nativeTransport = FindNativeTransport(transport);
        _followOrdinaryRedirects = AllowsNativeAutoRedirect(transport);
        _maxAutomaticRedirections = nativeTransport switch
        {
            SocketsHttpHandler sockets => sockets.MaxAutomaticRedirections,
            HttpClientHandler client => client.MaxAutomaticRedirections,
            _ => 50,
        };
        _disableRedirectAuthentication = nativeTransport switch
        {
            SocketsHttpHandler sockets => sockets.Credentials is not CredentialCache,
            HttpClientHandler client => client.Credentials is not CredentialCache,
            _ => true,
        };
        _ordinaryRedirectTransport = CreateOrdinaryRedirectTransport(transport, _followOrdinaryRedirects, _invocationTransport);
    }

    /// <summary>Copies native settings onto a redirect-disabled transport used only to observe ordinary hops.</summary>
    private static HttpMessageInvoker? CreateOrdinaryRedirectTransport(
        HttpMessageHandler transport,
        bool followRedirects,
        HttpMessageInvoker? invocationTransport)
    {
        if (!followRedirects) return null;
        HttpMessageHandler? copy = null;
        try
        {
            copy = RouteCatalogInvocationTransport.Create(transport);
            if (copy is not null && !ReferenceEquals(copy, transport)) return new HttpMessageInvoker(copy);
        }
        catch (Exception)
        {
            if (copy is not null && !ReferenceEquals(copy, transport)) copy.Dispose();
        }

        // When native cloning cannot reproduce a derived or wrapped redirecting handler, reuse the
        // owner-configured redirect-disabled invocation transport if available; otherwise fail closed.
        return invocationTransport;
    }

    private static HttpMessageHandler? FindNativeTransport(HttpMessageHandler? transport)
    {
        HttpMessageHandler? current = transport;
        for (int depth = 0; current is not null && depth < 16; depth++)
        {
            if (current is SocketsHttpHandler or HttpClientHandler) return current;
            if (current is not DelegatingHandler delegating) return null;
            current = delegating.InnerHandler;
        }

        return null;
    }

    private static bool AllowsNativeAutoRedirect(HttpMessageHandler? transport)
    {
        HttpMessageHandler? current = transport;
        for (int depth = 0; current is not null && depth < 16; depth++)
        {
            if (current is SocketsHttpHandler { AllowAutoRedirect: true }
                || current is HttpClientHandler { AllowAutoRedirect: true })
                return true;
            if (current is not DelegatingHandler delegating) return false;
            current = delegating.InnerHandler;
        }

        return current is not null;
    }

    private static bool ReferencesTransport(HttpMessageHandler candidate, HttpMessageHandler transport)
    {
        HttpMessageHandler? current = candidate;
        for (int depth = 0; current is not null && depth < 16; depth++)
        {
            if (ReferenceEquals(current, transport)) return true;
            if (current is not DelegatingHandler delegating) return false;
            current = delegating.InnerHandler;
        }

        return current is not null;
    }

    /// <summary>Header binding a downstream call to exact retained bytes.</summary>
    public const string RootHeader = "X-Hexalith-Route-Catalog-Root";
    /// <summary>Header binding opt-in v2 dispatch to the complete run-specific activation, including peer observations.</summary>
    public const string BindingHeader = "X-Hexalith-Route-Catalog-Binding";
    /// <summary>Header binding a downstream call to its monotonic commit/rollback fence.</summary>
    public const string EpochHeader = "X-Hexalith-Route-Catalog-Epoch";
    /// <summary>Optional SDK-owned complete activation proof for refusal-only process decisions.</summary>
    internal const string ProcessBindingHeader = "X-Hexalith-Route-Catalog-Process-Binding";

    /// <inheritdoc/>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Existing synchronous SDK clients must traverse the same redirect checks and durable
        // dispatch scope. A separate worker avoids blocking a caller's synchronization context;
        // ExecutionContext still carries the actual enclosing catalog lease.
        return Task.Run(() => SendAsync(request, cancellationToken), cancellationToken).GetAwaiter().GetResult();
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_options?.Value is { DevelopmentFixture: true, Profile: "Development" } && DevelopmentActorStateTransport.GetOwner(request) is { } owner)
            return await SendOwnerReadAsync(request, owner, cancellationToken).ConfigureAwait(false);
        if (IsUnsupportedBasicInvocation(request))
            throw new RouteCatalogUnavailableException("The Basic Dapr invocation form is unsupported.");
        if (!TryGetRequestPath(request.RequestUri, out string? path))
            throw new RouteCatalogUnavailableException("The relative request URI cannot be resolved safely.");
        if (path is not null && Uri.UnescapeDataString(path).StartsWith("/v1.0/actors/", StringComparison.OrdinalIgnoreCase))
            throw new RouteCatalogUnavailableException("Raw actor invocation has no proven typed catalog scope.");
        bool pathInvocation = path?.StartsWith(InvokePrefix, StringComparison.Ordinal) == true;
        if (_requireTechnicalHttpBinding && !pathInvocation
            && path?.Contains(InvokePrefix, StringComparison.OrdinalIgnoreCase) == true)
            throw new RouteCatalogUnavailableException("The v2 service invocation URI has an unsupported base path.", RouteCatalogRefusalReason.Configuration);
        string[] targets = request.Headers.TryGetValues("dapr-app-id", out var headerTargets) ? headerTargets.ToArray() : [];
        if (!pathInvocation && targets.Length == 0)
            return await SendOrdinaryAsync(request, cancellationToken).ConfigureAwait(false);
        if (request.RequestUri is not { IsAbsoluteUri: true } || path is null)
            throw new RouteCatalogUnavailableException("Dapr invocation requires an absolute request URI.");
        if (targets.Length > 1) throw new RouteCatalogUnavailableException("Ambiguous Dapr invocation target.");
        int separator = pathInvocation ? path.IndexOf("/method/", InvokePrefix.Length, StringComparison.Ordinal) : -1;
        if (pathInvocation && separator < 0) throw new RouteCatalogUnavailableException("Malformed Dapr invocation target.");
        if (!pathInvocation && (path.Length == 0 || path[0] != '/'))
            throw new RouteCatalogUnavailableException("Malformed Dapr invocation target.");
        string appId = pathInvocation ? Uri.UnescapeDataString(path[InvokePrefix.Length..separator]) : targets.Single();
        string rawMethod = pathInvocation ? path[(separator + 8)..] : path[1..];
        if (!DevelopmentTechnicalHttpTransport.CanonicalPath(rawMethod)) throw new RouteCatalogUnavailableException("The invocation method contains ambiguous escaped path structure.");
        string method = Uri.UnescapeDataString(rawMethod);
        if (pathInvocation && targets.Length == 1 && targets[0] != appId)
            throw new RouteCatalogUnavailableException("Conflicting Dapr invocation targets.");
        if (rawMethod == method && RouteCatalogEndpointExtensions.IsControlMethod(method, request.Method))
        {
            if (_options?.Value.ControlPlaneAppIds.Contains(appId, StringComparer.Ordinal) != true)
                throw new RouteCatalogUnavailableException("The catalog control recipient is not independently configured.");
            request.Headers.Remove(RootHeader);
            request.Headers.Remove(EpochHeader);
            request.Headers.Remove(BindingHeader);
            request.Headers.Remove(ProcessBindingHeader);
            return await InvocationTransport().SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        HttpMessageInvoker invocation = InvocationTransport();
        DispatchDiagnostics? diagnostics = _diagnosticServices is null ? null
            : DispatchDiagnostics.Create<RouteCatalogInvocationHandler>(_diagnosticServices, cancellationToken);
        RouteCatalogDispatchLease? borrowed = _nativeReadScope?.LeaseFor(_authority, appId, method, request.Method);
        if (borrowed is not null)
        {
            if (_authority is not RouteCatalogAuthority catalogAuthority)
                throw new RouteCatalogUnavailableException("The native source read scope has no owning catalog authority.");
            using (var stage = diagnostics?.Start(DispatchStageName.InvocationAcquire))
            {
                await catalogAuthority.ValidateNativeReadLeaseAsync(borrowed, cancellationToken).ConfigureAwait(false);
                stage?.Complete();
            }
            return await SendLeasedAsync(request, appId, method, rawMethod, invocation, borrowed, cancellationToken, diagnostics).ConfigureAwait(false);
        }
        // A private held metadata dispatch borrows its genuine receiver scope; it never owns or releases that lease.
        using RouteCatalogHeldMetadataDispatch? held = _authority is RouteCatalogAuthority issuer
            ? await issuer.GetHeldMetadataDispatchAsync(request, appId, rawMethod, cancellationToken).ConfigureAwait(false) : null;
        if (held is not null)
            return await SendLeasedAsync(held.Request!, appId, method, rawMethod, invocation, held.Lease, cancellationToken, diagnostics, held).ConfigureAwait(false);
        RouteCatalogDispatchLease lease;
        using (var stage = diagnostics?.Start(DispatchStageName.InvocationAcquire))
        {
            if (_authority is RouteCatalogAuthority concrete && IsReadOnlyStreamWorkloadRequest(method, request.Method))
            {
                RouteCatalogDispatchLease readOnly = await concrete.AcquireReadOnlyAsync(cancellationToken).ConfigureAwait(false);
                if (RouteCatalogMetadataRequest.IsGateway(readOnly.Snapshot, appId, method, request.Method))
                {
                    lease = readOnly;
                }
                else
                {
                    await readOnly.DisposeAsync().ConfigureAwait(false);
                    lease = await _authority.AcquireAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            else if (_authority is RouteCatalogAuthority activeAuthority
                && request.Method == HttpMethod.Post
                && (string.Equals(method, "process", StringComparison.Ordinal)
                    || string.Equals(method, Hexalith.EventStore.Contracts.Commands.CommandPreAdmissionAuthorizationContract.MethodName, StringComparison.Ordinal)
                    || IsNativeScan(request, rawMethod)))
            {
                lease = await activeAuthority.AcquireActiveGenerationAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                lease = await _authority.AcquireAsync(cancellationToken).ConfigureAwait(false);
            }
            stage?.Complete();
        }
        try
        {
            return await SendLeasedAsync(request, appId, method, rawMethod, invocation, lease, cancellationToken, diagnostics).ConfigureAwait(false);
        }
        finally
        {
            using var stage = diagnostics?.Start(DispatchStageName.InvocationRelease, CancellationToken.None);
            await lease.DisposeAsync().ConfigureAwait(false);
            stage?.Complete();
        }
    }

    private static async Task<HttpResponseMessage> SendLeasedAsync(HttpRequestMessage request, string appId, string method,
        string rawMethod, HttpMessageInvoker invocation, RouteCatalogDispatchLease lease, CancellationToken cancellationToken,
        DispatchDiagnostics? diagnostics, RouteCatalogHeldMetadataDispatch? held = null)
    {
        using (var stage = diagnostics?.Start(DispatchStageName.InvocationValidation))
        {
            if (lease.Snapshot.TechnicalHttpReceivers.Count > 0 && (!OwnedEndpoint(lease.Snapshot, request.RequestUri!)
                || !DevelopmentTechnicalHttpTransport.CanonicalPath(rawMethod)))
                throw new RouteCatalogUnavailableException("The v2 invocation uses a different Dapr runtime endpoint.", RouteCatalogRefusalReason.Configuration);
            if (!lease.Snapshot.Envelope.Routes.Any(r => r.AppId == appId
                    && (r.Method == method
                        || (string.Equals(method, Hexalith.EventStore.Contracts.Commands.CommandPreAdmissionAuthorizationContract.MethodName, StringComparison.Ordinal)
                            && string.Equals(r.Method, "process", StringComparison.Ordinal))))
                && !lease.Snapshot.AuxiliaryOperations.Any(auxiliary => auxiliary.NativeActor is null && auxiliary.DaprCallback is null && auxiliary.Sidecar is null && auxiliary.Http is null
                    && auxiliary.AppId == appId && auxiliary.Method == method)
                && !(lease.Snapshot.TechnicalHttpReceivers.All(receiver => receiver.AppId != appId)
                    && lease.Snapshot.AuxiliaryOperations.Any(auxiliary => auxiliary.NativeActor is null && auxiliary.DaprCallback is null && auxiliary.Sidecar is null
                        && auxiliary.AppId == appId && auxiliary.Http is not null
                        && DevelopmentTechnicalHttpTransport.Matches(auxiliary, rawMethod, request.Method.Method)))
                && !(lease.Snapshot.Envelope.Profile == "Development" && lease.Snapshot.LocalAppId is { } replayCaller
                    && request.Method == HttpMethod.Post && rawMethod == method
                    && lease.Snapshot.AuxiliaryOperations.Any(auxiliary => auxiliary.AppId == appId && auxiliary.Method == method
                        && auxiliary.Operation == "sdk-sidecar:domain-events" && auxiliary.Sidecar?.DevelopmentReplayAppId == replayCaller))
                && !TechnicalHttpCatalogBinding.Matches(lease.Snapshot.TechnicalHttpReceivers, appId, method, request.Method.Method, lease.Snapshot.LocalAppId))
                throw new RouteCatalogUnavailableException("The Dapr invocation target is outside the committed catalog and auxiliary inventory.");
            request.Headers.Remove(RootHeader);
            request.Headers.Remove(EpochHeader);
            request.Headers.Remove(BindingHeader);
            request.Headers.Remove(ProcessBindingHeader);
            if (lease.Snapshot.TechnicalHttpReceivers.Count > 0)
                request.Headers.TryAddWithoutValidation(BindingHeader, lease.Snapshot.ActivationBindingDigest);
            if (method == "process" && lease.Snapshot.Envelope.SchemaVersion == 3
                && lease.Snapshot.CompleteActivationBindingDigest is { } processBinding)
                request.Headers.TryAddWithoutValidation(ProcessBindingHeader, processBinding);
            request.Headers.TryAddWithoutValidation(RootHeader, lease.Snapshot.RootDigest);
            request.Headers.TryAddWithoutValidation(EpochHeader, lease.Snapshot.Epoch.ToString(System.Globalization.CultureInfo.InvariantCulture));
            stage?.Complete();
        }
        async Task<HttpResponseMessage> SendTransportAsync(CancellationToken token)
        {
            using var stage = diagnostics?.Start(DispatchStageName.InvocationTransport);
            HttpResponseMessage response = await invocation.SendAsync(request, token).ConfigureAwait(false);
            stage?.Complete();
            return response;
        }
        return held is not null
            ? await held.InvokeAsync(SendTransportAsync).ConfigureAwait(false)
            : await lease.InvokeRemoteAsync(() => SendTransportAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
    }

    // Header presence selects the acquisition strategy only. SendLeasedAsync still
    // enforces the committed destination and the gateway verifies both credentials.
    private bool IsNativeScan(HttpRequestMessage request, string rawMethod)
        => _options?.Value is { DevelopmentFixture: true, Profile: "Development", RequireTechnicalHttpBinding: true }
            && rawMethod == NativeScanMethod && request.RequestUri is { Query.Length: 0, Fragment.Length: 0 }
            && request.Headers.Contains(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName)
            && request.Headers.Contains(NativeScanProofHeader);

    internal static bool IsReadOnlyStreamWorkloadRequest(string method, HttpMethod httpMethod)
        => httpMethod == HttpMethod.Post
            && string.Equals(method.Trim('/'), RouteCatalogMetadataRequest.Method, StringComparison.Ordinal);

    private async Task<HttpResponseMessage> SendOwnerReadAsync(HttpRequestMessage request, string appId, CancellationToken token)
    {
        var options = _options?.Value;
        if (options?.ActorStateOwnerBoundary is not { } boundary)
            throw new RouteCatalogUnavailableException("Owner sidecar reads require the independent selected-owner handoff.", RouteCatalogRefusalReason.Configuration);
        boundary.RequireUnchanged(options.DevelopmentActorStateOwners);
        var owners = options?.DevelopmentActorStateOwners.Where(owner => owner.AppId == appId).ToArray() ?? [];
        if (request.Headers.Contains("dapr-app-id") || IsUnsupportedBasicInvocation(request)
            || options is not { DevelopmentFixture: true, Profile: "Development" } || owners.Length != 1
            || request.Method != HttpMethod.Get || request.RequestUri is not { IsAbsoluteUri: true } uri
            || string.IsNullOrWhiteSpace(owners[0].ApiToken)
            || !Uri.TryCreate(owners[0].HttpEndpoint.TrimEnd('/') + "/", UriKind.Absolute, out var endpoint)
            || endpoint.Scheme is not ("http" or "https") || endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0
            || uri.Scheme != endpoint.Scheme || uri.Authority != endpoint.Authority || uri.UserInfo.Length != 0
            || uri.Query.Length != 0 || uri.Fragment.Length != 0 || !uri.AbsolutePath.StartsWith(endpoint.AbsolutePath, StringComparison.Ordinal))
            throw new RouteCatalogUnavailableException("The actual owner sidecar read coordinates are not independently qualified.");
        string path = uri.AbsolutePath[endpoint.AbsolutePath.Length..];
        bool metadata = path == "v1.0/metadata";
        string[] pieces = path.Split('/');
        if (!metadata && (pieces.Length != 6 || pieces[0] != "v1.0" || pieces[1] != "actors" || pieces[4] != "state"
            || pieces.Any(string.IsNullOrEmpty) || !DevelopmentTechnicalHttpTransport.CanonicalPath(path)))
            throw new RouteCatalogUnavailableException("Only the existing exact owner actor-state GET shape is supported.");
        // Actor state has six path segments: v1.0/actors/type/id/state/key.
        if (!metadata && pieces.Length != 6) throw new RouteCatalogUnavailableException("The owner state key must be one scalar segment.");
        if (!metadata && !RouteCatalogRemoteCall.Current.Any(lease => lease.Snapshot.Envelope.SchemaVersion == 3
            && lease.Snapshot.Envelope.Profile == "Development" && lease.Snapshot.ActivationBindingDigest is not null
            && lease.Snapshot.TechnicalHttpReceivers.Any(receiver => receiver.AppId == lease.Snapshot.LocalAppId
                && receiver.Endpoints.Any(action => action.ActionIdentity.StartsWith("Hexalith.EventStore.Admin.Server,", StringComparison.Ordinal)))
            && (lease.Snapshot.Envelope.Routes.Any(route => route.AppId == appId)
                || lease.Snapshot.AuxiliaryOperations.Any(operation => operation.AppId == appId))))
            throw new RouteCatalogUnavailableException("Owner actor-state reads require the actual enrolled Admin receiver scope.");
        request.Headers.Remove("dapr-api-token");
        request.Headers.TryAddWithoutValidation("dapr-api-token", owners[0].ApiToken);
        return await RouteCatalogRemoteCall.InvokeAsync(() => InvocationTransport().SendAsync(request, token), token).ConfigureAwait(false);
    }

    private static bool OwnedEndpoint(CommittedRouteCatalogSnapshot snapshot, Uri request)
    {
        if (!request.IsAbsoluteUri || snapshot.AuthorityCoordinates is null || snapshot.ActivationBindingDigest is null) return false;
        var owned = new Uri(snapshot.AuthorityCoordinates.HttpEndpoint, UriKind.Absolute);
        return request.Scheme == owned.Scheme && request.IdnHost.Equals(owned.IdnHost, StringComparison.OrdinalIgnoreCase)
            && request.Port == owned.Port && request.UserInfo.Length == 0 && request.Fragment.Length == 0
            && owned.AbsolutePath == "/" && (request.AbsolutePath.StartsWith(InvokePrefix, StringComparison.Ordinal)
                || !request.AbsolutePath.Contains(InvokePrefix, StringComparison.OrdinalIgnoreCase));
    }

    private HttpMessageInvoker InvocationTransport() => _invocationTransport
        ?? throw new RouteCatalogUnavailableException("A configured redirect-disabled invocation transport is required.", RouteCatalogRefusalReason.Configuration);

    /// <summary>
    /// Follows configured ordinary redirects itself so a later Dapr hop cannot run beneath this guard.
    /// Disabled redirects and the authoritative state client keep their existing direct transports,
    /// while redirecting transports without an isolated redirect-disabled copy fail closed.
    /// </summary>
    private async Task<HttpResponseMessage> SendOrdinaryAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_authorityStateClient)
            return await InvocationTransport().SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!_followOrdinaryRedirects && !AllowsNativeAutoRedirect(Transport))
            return await _transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        HttpMessageInvoker transport = _ordinaryRedirectTransport
            ?? throw new RouteCatalogUnavailableException(
                "A configured redirect-disabled transport is required to observe ordinary redirects.",
                RouteCatalogRefusalReason.Configuration);
        (byte[] Bytes, KeyValuePair<string, string[]>[] Headers)? replayable =
            await CaptureReplayableContentAsync(request, cancellationToken).ConfigureAwait(false);
        HttpResponseMessage response = await transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        uint redirectCount = 0;
        while (TryGetRedirectUri(request.RequestUri, response) is Uri redirectUri)
        {
            redirectCount++;
            if (redirectCount > _maxAutomaticRedirections) break;
            bool forceGet = RequiresForceGet(response.StatusCode, request.Method);
            response.Dispose();
            ClearRedirectAuthentication(request);
            request.RequestUri = redirectUri;
            if (forceGet)
            {
                request.Method = HttpMethod.Get;
                request.Content?.Dispose();
                request.Content = null;
                replayable = null;
                if (request.Headers.TransferEncodingChunked == true) request.Headers.TransferEncodingChunked = false;
            }
            else if (replayable is { } captured)
            {
                request.Content?.Dispose();
                request.Content = CreateReplayableContent(captured.Bytes, captured.Headers);
            }
            if (RequiresCatalogFence(request))
                return await SendAsync(request, cancellationToken).ConfigureAwait(false);
            response = await transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        return response;
    }

    /// <summary>Matches the ordinary-branch exclusions above, including Basic app-id and raw actor forms.</summary>
    private bool RequiresCatalogFence(HttpRequestMessage request)
    {
        if (IsUnsupportedBasicInvocation(request)) return true;
        if (!TryGetRequestPath(request.RequestUri, out string? path)) return true;
        if (path is not null && Uri.UnescapeDataString(path).StartsWith("/v1.0/actors/", StringComparison.OrdinalIgnoreCase))
            return true;
        if (path?.StartsWith(InvokePrefix, StringComparison.Ordinal) == true) return true;
        if (_requireTechnicalHttpBinding && path?.Contains(InvokePrefix, StringComparison.OrdinalIgnoreCase) == true)
            return true;
        return request.Headers.TryGetValues("dapr-app-id", out IEnumerable<string>? targets) && targets.Any();
    }

    private static bool TryGetRequestPath(Uri? requestUri, out string? path)
    {
        if (requestUri is null)
        {
            path = null;
            return true;
        }

        if (requestUri.IsAbsoluteUri)
        {
            path = requestUri.AbsolutePath;
            return true;
        }

        if (Uri.TryCreate(RelativeProbeBaseUri, requestUri, out Uri? resolved))
        {
            path = resolved.AbsolutePath;
            return true;
        }

        path = null;
        return false;
    }

    /// <summary>
    /// Mirrors native <see cref="SocketsHttpHandler"/> redirect handling by clearing request
    /// authentication headers on every followed redirect (including same-host hops) and disabling
    /// non-cache handler credentials.
    /// </summary>
    private void ClearRedirectAuthentication(HttpRequestMessage request)
    {
        request.Headers.Authorization = null;
        request.Headers.ProxyAuthorization = null;
        if (_disableRedirectAuthentication) DisableAuthenticationOnRedirect?.Invoke(request, null);
    }

    private static async Task<(byte[] Bytes, KeyValuePair<string, string[]>[] Headers)?> CaptureReplayableContentAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Content is null) return null;
        HttpContent original = request.Content;
        byte[] bytes = await original.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var headers = original.Headers.Select(header => new KeyValuePair<string, string[]>(header.Key, header.Value.ToArray())).ToArray();
        request.Content = CreateReplayableContent(bytes, headers);
        original.Dispose();
        return (bytes, headers);
    }

    private static ByteArrayContent CreateReplayableContent(byte[] bytes, KeyValuePair<string, string[]>[] headers)
    {
        var content = new ByteArrayContent(bytes);
        foreach (var header in headers)
        {
            if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
            content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return content;
    }

    private static Uri? TryGetRedirectUri(Uri? requestUri, HttpResponseMessage response)
    {
        if (requestUri is not { IsAbsoluteUri: true }) return null;
        if (response.StatusCode is not (HttpStatusCode.MultipleChoices or HttpStatusCode.Moved or HttpStatusCode.Found
            or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect))
            return null;
        Uri? location = response.Headers.Location;
        if (location is null) return null;
        if (!location.IsAbsoluteUri) location = new Uri(requestUri, location);
        if (!string.IsNullOrEmpty(requestUri.Fragment) && string.IsNullOrEmpty(location.Fragment))
            location = new UriBuilder(location) { Fragment = requestUri.Fragment }.Uri;
        if (IsSecureScheme(requestUri.Scheme) && !IsSecureScheme(location.Scheme)) return null;
        return location;
    }

    private static bool IsSecureScheme(string scheme) =>
        scheme.Equals("https", StringComparison.OrdinalIgnoreCase) || scheme.Equals("wss", StringComparison.OrdinalIgnoreCase);

    private static bool RequiresForceGet(HttpStatusCode statusCode, HttpMethod requestMethod) => statusCode switch
    {
        HttpStatusCode.Moved or HttpStatusCode.Found or HttpStatusCode.MultipleChoices => requestMethod == HttpMethod.Post,
        HttpStatusCode.SeeOther => requestMethod != HttpMethod.Get && requestMethod != HttpMethod.Head,
        _ => false,
    };

    private static bool IsUnsupportedBasicInvocation(HttpRequestMessage request)
    {
        if (request.Headers.Authorization is not { } authorization
            || !authorization.Scheme.Equals("Basic", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is null) return false;
        try
        {
            string credentials = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(authorization.Parameter));
            int separator = credentials.IndexOf(':');
            return separator >= 0 && credentials[..separator].Equals("dapr-app-id", StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException) { return false; }
    }
    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _transport.Dispose();
            _invocationTransport?.Dispose();
            if (!ReferenceEquals(_ordinaryRedirectTransport, _invocationTransport))
            {
                _ordinaryRedirectTransport?.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
