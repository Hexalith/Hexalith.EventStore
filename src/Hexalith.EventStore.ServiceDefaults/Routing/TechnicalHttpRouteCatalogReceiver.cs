using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Diagnostics;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Hexalith.EventStore.ServiceDefaults.Routing;

/// <summary>Explicit technical MVC composite, preserving separate core, workload, channel and probe authorization.</summary>
public sealed class TechnicalHttpRouteCatalogReceiver
{
    private readonly Dictionary<RouteEndpoint, string> _captured = new(ReferenceEqualityComparer.Instance);
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Func<IEnumerable<Endpoint>>? _endpoints;
    private readonly List<EndpointDataSource> _mvcSources = [];
    private ICollection<EndpointDataSource>? _sources;
    private Func<RouteEndpoint, string?>? _core;
    private IServiceProvider? _services;
    private IDevelopmentNativeActorReceiver? _native;
    private IDevelopmentDaprCallbackReceiver? _callbacks;
    private readonly object _privateImageOwnerGate = new();
    private RouteCatalogAuthority? _privateImageOwner;
    private bool _privateImageOwnerAmbiguous;

    /// <summary>Connects the default factory's existing owner without resolving or validating authority during receiver checks.</summary>
    internal void AttachPrivateImageOwner(RouteCatalogAuthority owner)
    {
        lock (_privateImageOwnerGate)
        {
            if (_privateImageOwnerAmbiguous) return;
            if (_privateImageOwner is null) _privateImageOwner = owner;
            else if (!ReferenceEquals(_privateImageOwner, owner))
            {
                _privateImageOwner = null;
                _privateImageOwnerAmbiguous = true;
            }
        }
    }

    private RouteCatalogImageDigestScope? BeginPrivateImagePrecheck()
    {
        lock (_privateImageOwnerGate) return _privateImageOwner?.BeginPrivateReceiverImageScope();
    }

    /// <summary>Tests the exact explicit profile; an unknown configured family refuses rather than falling back.</summary>
    public static bool IsEnabled(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        string? profile = configuration["EventStore:RouteCatalog:DevelopmentBootstrap:ReceiverProfile"];
        return profile is null ? false : profile == RouteCatalogTechnicalHttpPolicy.FenceVersion ? true
            : throw new RouteCatalogUnavailableException("The configured Development receiver profile is unsupported.");
    }

    /// <summary>Installs only the opted-in composite. Direct HTTP and all actual MVC action guards retain their normal behavior.</summary>
    public static WebApplication UseDevelopmentTechnicalHttpCatalogReceiver(WebApplication app, Func<RouteEndpoint, string?> core)
        => UseDevelopmentTechnicalHttpCatalogReceiver(app, core, null);

    /// <summary>Refuses observer substitution before either supported technical receiver can enroll its startup handshake.</summary>
    internal static void RequireClosedSdkObservers(IDevelopmentNativeActorReceiver? native, IDevelopmentDaprCallbackReceiver? callbacks)
    {
        if (native is not null && (native.GetType().FullName != "Hexalith.EventStore.Server.Routing.DevelopmentNativeActorReceiver"
                || native.GetType().Assembly.GetName().Name != "Hexalith.EventStore.Server")
            || callbacks is not null && (callbacks.GetType().FullName != "Hexalith.EventStore.Routing.DevelopmentDaprCallbackReceiver"
                || callbacks.GetType().Assembly.GetName().Name != "Hexalith.EventStore.Gateway"))
            throw new RouteCatalogUnavailableException("The installed native observers must be the actual closed SDK implementations.", RouteCatalogRefusalReason.Inventory);
    }

    internal static WebApplication UseDevelopmentTechnicalHttpCatalogReceiver(WebApplication app, Func<RouteEndpoint, string?> core, TechnicalHttpRouteCatalogReceiver? instance)
    {
        ArgumentNullException.ThrowIfNull(app); ArgumentNullException.ThrowIfNull(core);
        if (!IsEnabled(app.Configuration)) throw new RouteCatalogUnavailableException("The technical receiver requires explicit versioned opt-in.");
        if (!app.Environment.IsDevelopment() || string.IsNullOrEmpty(app.Configuration["EventStore:RouteCatalog:DevelopmentBootstrap:Directory"])
            || string.IsNullOrEmpty(app.Configuration[DaprAppChannelToken.ConfigurationKey]))
            throw new RouteCatalogUnavailableException("The technical receiver requires an owned Development composition and actual channel credential.");
        var fence = instance ?? app.Services.GetRequiredService<TechnicalHttpRouteCatalogReceiver>();
        fence._services = app.Services; fence._core = core;
        fence._native = app.Services.GetService<IDevelopmentNativeActorReceiver>();
        fence._callbacks = app.Services.GetService<IDevelopmentDaprCallbackReceiver>();
        RequireClosedSdkObservers(fence._native, fence._callbacks);
        app.Use(next =>
        {
            ICollection<EndpointDataSource> sources = ((IEndpointRouteBuilder)app).DataSources;
            foreach (EndpointDataSource source in sources.ToArray())
            {
                sources.Remove(source);
                var cached = new FiniteRouteCatalogEndpointDataSource(source);
                sources.Add(cached);
                if (source.GetType().Assembly == typeof(ControllerBase).Assembly
                    && source.GetType().FullName == "Microsoft.AspNetCore.Mvc.Routing.ControllerActionEndpointDataSource")
                    fence._mvcSources.Add(cached);
            }
            Volatile.Write(ref fence._sources, sources);
            fence._endpoints = () => sources.SelectMany(source => source.Endpoints);
            return next;
        });
        app.Use(async (context, next) =>
        {
            bool channel = context.Request.Headers.ContainsKey(DaprAppChannelToken.HeaderName);
            var selectedAction = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
            bool markedSdkAction = selectedAction?.ControllerTypeInfo.Assembly.GetName().Name is "Hexalith.EventStore.Gateway" or "Hexalith.EventStore.Admin.Server"
                && TechnicalHttpActionObservation.IsMarked(selectedAction);
            if (!channel && !markedSdkAction) { await next(context).ConfigureAwait(false); return; }
            if (channel && !DaprAppChannelToken.IsAdmitted(DaprAppChannelToken.Verify(context.Request, app.Configuration, app.Environment)))
            { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
            RouteCatalogNativeActorTransport? native = null;
            if (context.GetEndpoint() is RouteEndpoint nativeEndpoint)
            {
                bool discovery;
                using (var imageBoundary = RouteCatalogImageDigestScope.Suppress())
                using (var images = fence.BeginPrivateImagePrecheck())
                {
                    var nativePass = new TechnicalHttpObservationPass(app.Services);
                    native = fence._native?.Observe(nativeEndpoint, nativePass);
                    var callback = fence._callbacks?.Observe(nativeEndpoint, nativePass);
                    string? nativeFingerprint = native is not null || callback is not null ? fence.Fingerprint(nativeEndpoint, nativePass, out _) : null;
                    nativePass.Complete();
                    if (native is not null && (!fence._native!.Allows(context) || nativeFingerprint is null || native.Verbs != context.Request.Method)
                        || callback is not null && (nativeFingerprint is null || callback.Verbs != context.Request.Method))
                    { context.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
                    // This exact SDK action is retired. Refusal needs no catalog authority or dispatch lease.
                    if (callback?.Kind == "projection-notification")
                    { context.Response.StatusCode = StatusCodes.Status404NotFound; return; }
                    discovery = native?.Kind is "config" or "health" || callback?.Kind == "subscribe";
                }
                // These real sidecar handshake/discovery protocols must work before catalog activation.
                if (discovery)
                { await next(context).ConfigureAwait(false); return; }
            }
            RouteCatalogTechnicalHttpEndpoint? description = null;
            if (!fence._ready.Task.IsCompletedSuccessfully || context.GetEndpoint() is not RouteEndpoint endpoint
                || !fence._captured.TryGetValue(endpoint, out string? captured) || fence.RequestFingerprint(endpoint, out description) != captured
                || endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is { } methods && !methods.HttpMethods.Contains(context.Request.Method, StringComparer.Ordinal)
                || captured.StartsWith("probe:", StringComparison.Ordinal) && !HttpMethods.IsGet(context.Request.Method))
            {
                // An absent declarative discovery route is a closed refusal, never an
                // alternative that can skip the authentication of an admitted action.
                context.Response.StatusCode = fence._callbacks?.IsAbsentDiscovery(context) == true
                    ? StatusCodes.Status404NotFound : StatusCodes.Status403Forbidden;
                return;
            }
            if (native is not null)
            {
                await fence.InvokeNativeAsync(context, next, endpoint, native).ConfigureAwait(false); return;
            }
            if (captured.StartsWith("technical:", StringComparison.Ordinal))
            {
                bool workload = description?.CredentialKind == "workload";
                string scheme = workload ? "DaprInternal" : JwtBearerDefaults.AuthenticationScheme;
                AuthenticateResult human = await context.AuthenticateAsync(scheme).ConfigureAwait(false);
                if (!human.Succeeded || human.Principal is null) { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return; }
                AuthorizationResult authorized = await context.RequestServices.GetRequiredService<IAuthorizationService>()
                    .AuthorizeAsync(human.Principal, context, workload ? description!.Policies.Single() : EventStoreHttpHostSecurityExtensions.HumanPolicy).ConfigureAwait(false);
                if (!authorized.Succeeded)
                { context.Response.StatusCode = StatusCodes.Status403Forbidden; return; }
            }
            if (captured.StartsWith("technical:", StringComparison.Ordinal) || captured.StartsWith("core:", StringComparison.Ordinal)
                && !RouteCatalogEndpointExtensions.IsControlMethod(context.Request.Path.Value!.TrimStart('/'), new HttpMethod(context.Request.Method)))
            {
                DispatchDiagnostics? diagnostics = DispatchDiagnostics.Create<TechnicalHttpRouteCatalogReceiver>(context.RequestServices, context.RequestAborted);
                RouteCatalogDispatchLease? lease = null;
                try
                {
                    using (var stage = diagnostics?.Start(DispatchStageName.ReceiverAcquire))
                    {
                        var authority = context.RequestServices.GetRequiredService<IRouteCatalogAuthority>();
                        bool commandSubmit = selectedAction?.ControllerTypeInfo.FullName == "Hexalith.EventStore.Controllers.CommandsController"
                            && selectedAction.ActionName is "Submit" or "SubmitWorkload" or "SubmitBoundWorkload";
                        // The captured core action retains its workload policy, bound proof
                        // and peer validation. A scan is never a read-only metadata lease.
                        bool nativeScan = captured.StartsWith("core:", StringComparison.Ordinal)
                            && context.Request.Method == HttpMethods.Post
                            && context.Request.Path.Value == "/" + RouteCatalogInvocationHandler.NativeScanMethod
                            && !context.Request.QueryString.HasValue
                            && context.Request.Headers.ContainsKey(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName)
                            && context.Request.Headers.ContainsKey(RouteCatalogInvocationHandler.NativeScanProofHeader)
                            && selectedAction?.ControllerTypeInfo.FullName == "Hexalith.EventStore.Controllers.StreamsController"
                            && selectedAction.MethodInfo.Name == "ReadNativeSourceScanPageAsync";
                        bool readOnly = await IsReadOnlyStreamWorkloadEndpointAsync(
                            context, description, captured, selectedAction, context.RequestAborted).ConfigureAwait(false);
                        lease = await AcquireDispatchAsync(authority, readOnly,
                            commandSubmit || nativeScan, context.RequestAborted).ConfigureAwait(false);
                        stage?.Complete();
                    }
                    var snapshot = lease.Snapshot;
                    if (snapshot.ActivationBindingDigest is null || string.IsNullOrEmpty(snapshot.LocalAppId)
                        || description is not null && !TechnicalHttpCatalogBinding.Contains(snapshot.TechnicalHttpReceivers, snapshot.LocalAppId, description))
                        throw new RouteCatalogUnavailableException("The installed technical receiver is absent from this committed v2 activation.", RouteCatalogRefusalReason.Inventory);
                    if (channel && description is not null && !snapshot.TechnicalHttpReceivers.Any(receiver => receiver.AppId == snapshot.LocalAppId
                        && receiver.Invocations?.Any(invocation => invocation.HttpMethods.Contains(context.Request.Method, StringComparer.Ordinal)
                            && DevelopmentTechnicalHttpTransport.GrantAllows(invocation.Method, context.Request.Path.Value!)) == true))
                    {
                        using (var stage = diagnostics?.Start(DispatchStageName.ReceiverRelease, CancellationToken.None))
                        {
                            await lease.DisposeAsync().ConfigureAwait(false);
                            stage?.Complete();
                        }
                        lease = null;
                        context.Response.StatusCode = StatusCodes.Status403Forbidden; return;
                    }
                    // The external UI technical proxy has its existing human/channel ingress. Any
                    // supplied peer identity must be complete; enrolled business dispatch always binds.
                    if ((description is null || description.CredentialKind == "workload" || context.Request.Headers.ContainsKey(RouteCatalogInvocationHandler.RootHeader)
                        || context.Request.Headers.ContainsKey(RouteCatalogInvocationHandler.EpochHeader)
                        || context.Request.Headers.ContainsKey(RouteCatalogInvocationHandler.BindingHeader))
                        && !RouteCatalogPeerBinding.Matches(context.Request.Headers, snapshot))
                        throw new RouteCatalogUnavailableException("The incoming peer does not bind this complete committed run.");
                }
                catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { throw; }
                catch (RouteCatalogUnavailableException)
                {
                    if (lease is not null)
                    {
                        using var stage = diagnostics?.Start(DispatchStageName.ReceiverRelease, CancellationToken.None);
                        await lease.DisposeAsync().ConfigureAwait(false);
                        stage?.Complete();
                    }
                    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable; return;
                }
                try
                {
                    using var remote = RouteCatalogRemoteCall.EnterReceiver(lease, context.RequestAborted);
                    RouteCatalogRemoteExecution.Current = new RouteCatalogBackgroundBoundary(RouteCatalogRemoteExecution.Current!,
                        context.RequestServices.GetRequiredService<IRouteCatalogAuthority>(), lease);
                    using var stage = diagnostics?.Start(DispatchStageName.ReceiverNext);
                    await next(context).ConfigureAwait(false);
                    stage?.Complete();
                    return;
                }
                finally
                {
                    using var stage = diagnostics?.Start(DispatchStageName.ReceiverRelease, CancellationToken.None);
                    await lease!.DisposeAsync().ConfigureAwait(false);
                    stage?.Complete();
                }
            }
            // Controls retain dedicated workload/preactivation authorization; probes and channel
            // callbacks retain their own existing guards without catalog execution membership.
            await next(context).ConfigureAwait(false);
        });
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            try
            {
                var pass = new TechnicalHttpObservationPass(app.Services);
                foreach (var endpoint in fence.Current())
                {
                    string? fingerprint = fence.Fingerprint(endpoint, pass, out _);
                    var action = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
                    if (fence.IsActualMvcEndpoint(endpoint)
                        && action?.ControllerTypeInfo.Assembly.GetName().Name is "Hexalith.EventStore.Gateway" or "Hexalith.EventStore.Admin.Server"
                        && (TechnicalHttpActionObservation.IsMarked(action) || TechnicalHttpActionObservation.IsCoreAction(action))
                        && fingerprint is null)
                    {
                        string reason = "technical-http-mvc-delegate";
                        try { _ = TechnicalHttpActionObservation.Describe(endpoint, app.Services, pass, required: true); }
                        catch (Exception failure) { reason = failure is RouteCatalogUnavailableException ? failure.Message : failure.GetType().Name; }
                        throw new RouteCatalogUnavailableException($"SDK technical action did not qualify: {action.ControllerTypeInfo.FullName}.{action.MethodInfo.Name} ({TechnicalHttpActionObservation.Pattern(endpoint)}): {reason}.");
                    }
                    if (fence.IsOwnedNativePath(endpoint) && fingerprint is null)
                        throw new RouteCatalogUnavailableException("The installed SDK native endpoint did not qualify: " + TechnicalHttpActionObservation.Pattern(endpoint), RouteCatalogRefusalReason.Inventory);
                    if (endpoint.Metadata.GetMetadata<RouteCatalogControlEndpointMetadata>() is not null && fingerprint is null)
                        throw new RouteCatalogUnavailableException("The installed SDK control endpoint has changed dedicated authorization: " + TechnicalHttpActionObservation.Pattern(endpoint), RouteCatalogRefusalReason.Inventory);
                    if (fingerprint is not null)
                    {
                        fence._captured.Add(endpoint, fingerprint);
                    }
                }
                if (!fence._captured.Values.Any(value => value.StartsWith("technical:", StringComparison.Ordinal)))
                    throw new RouteCatalogUnavailableException("No installed SDK technical MVC action qualifies this receiver.");
                pass.Complete();
                fence._ready.TrySetResult();
            }
            catch (Exception failure) { fence._ready.TrySetException(failure); throw; }
        });
        return app;
    }

    /// <summary>Waits within the owning startup bound for real installed endpoint capture.</summary>
    public Task WaitForCaptureAsync(CancellationToken token) => _ready.Task.WaitAsync(token);

    /// <summary>Returns a change token that signals whenever any installed endpoint data source changes.</summary>
    internal Microsoft.Extensions.Primitives.IChangeToken? GetChangeToken()
    {
        ICollection<EndpointDataSource>? liveSources = Volatile.Read(ref _sources);
        if (liveSources is null) return null;
        EndpointDataSource[] sources = [.. liveSources];
        if (sources.Length == 0) return null;
        Microsoft.Extensions.Primitives.IChangeToken[] tokens = sources.Select(source => source.GetChangeToken()).ToArray();
        return tokens.Length == 1 ? tokens[0] : new Microsoft.Extensions.Primitives.CompositeChangeToken(tokens);
    }

    /// <summary>Recaptures every real endpoint, retaining admission only for unchanged installed action identities.</summary>
    public RouteCatalogReceiverSurface Observe()
    {
        if (!_ready.Task.IsCompletedSuccessfully) throw new RouteCatalogUnavailableException("The technical receiver has not captured its actual endpoint source.");
        List<RouteCatalogReceiverEndpoint> endpoints = []; List<RouteCatalogTechnicalHttpEndpoint> technical = [];
        var pass = new TechnicalHttpObservationPass(_services!);
        foreach (var endpoint in Current())
        {
            string? current = Fingerprint(endpoint, pass, out var currentDescription);
            bool admitted = current is not null && _captured.TryGetValue(endpoint, out string? captured) && current == captured;
            var installedAction = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
            if (IsActualMvcEndpoint(endpoint) && installedAction?.ControllerTypeInfo.Assembly.GetName().Name is "Hexalith.EventStore.Gateway" or "Hexalith.EventStore.Admin.Server"
                && (TechnicalHttpActionObservation.IsMarked(installedAction) || TechnicalHttpActionObservation.IsCoreAction(installedAction)) && !admitted)
                throw new RouteCatalogUnavailableException($"The installed SDK technical action changed: {installedAction.ControllerTypeInfo.FullName}.{installedAction.MethodInfo.Name} ({TechnicalHttpActionObservation.Pattern(endpoint)}).");
            if (IsOwnedNativePath(endpoint) && !admitted)
                throw new RouteCatalogUnavailableException("The installed SDK native endpoint changed: " + TechnicalHttpActionObservation.Pattern(endpoint), RouteCatalogRefusalReason.Inventory);
            if (endpoint.Metadata.GetMetadata<RouteCatalogControlEndpointMetadata>() is not null && !admitted)
                throw new RouteCatalogUnavailableException("The installed SDK control endpoint changed: " + TechnicalHttpActionObservation.Pattern(endpoint), RouteCatalogRefusalReason.Inventory);
            var description = admitted && current!.StartsWith("technical:", StringComparison.Ordinal)
                ? currentDescription : null;
            if (description is not null) technical.Add(description);
            string? operation = description is not null ? RouteCatalogTechnicalHttpPolicy.Operation
                : admitted && current!.StartsWith("core:", StringComparison.Ordinal) ? _core!(endpoint) : null;
            var native = _native?.Observe(endpoint, pass); var callback = _callbacks?.Observe(endpoint, pass);
            if (admitted && native is not null) operation = "sdk-native-actor:" + native.Kind;
            if (admitted && callback is not null) operation = "sdk-dapr-callback:" + callback.Kind;
            endpoints.Add(new(TechnicalHttpActionObservation.Pattern(endpoint), native?.Kind == "health" ? ["GET"] : Methods(endpoint), operation, Policies(endpoint),
                endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null, endpoint.RoutePattern.Parameters.Count > 0, admitted && operation is not null)
                { NativeActor = native, DaprCallback = callback, TechnicalGrants = description is null ? null : ConcreteGrants(description, pass) });
        }
        pass.Complete();
        return new(RouteCatalogTechnicalHttpPolicy.FenceVersion, endpoints.OrderBy(endpoint => endpoint.Pattern, StringComparer.Ordinal).ToArray())
        { TechnicalHttp = technical.OrderBy(endpoint => endpoint.Pattern, StringComparer.Ordinal).ToArray() };
    }

    private IReadOnlyList<RouteCatalogHttpGrant> ConcreteGrants(RouteCatalogTechnicalHttpEndpoint endpoint, TechnicalHttpObservationPass pass)
    {
        string? json = _services!.GetRequiredService<IConfiguration>()["EventStore:RouteCatalog:DevelopmentBootstrap:DeclaredInvocations"];
        var invocations = pass.DeclaredInvocations(json);
        return invocations.Where(invocation => !invocation.Method.Contains('*', StringComparison.Ordinal)
            && invocation.HttpMethods.Any(verb => endpoint.Methods.Contains(verb, StringComparer.Ordinal)
                && pass.MatchesTemplate(endpoint.Pattern, invocation.Method.Trim('/'), verb)))
            .Select(invocation => new RouteCatalogHttpGrant(invocation.Method, string.Join(' ', invocation.HttpMethods.Intersect(endpoint.Methods, StringComparer.Ordinal).Order(StringComparer.Ordinal))))
            .Distinct().OrderBy(grant => grant.Method, StringComparer.Ordinal).ThenBy(grant => grant.Verbs, StringComparer.Ordinal).ToArray();
    }

    /// <summary>Executes the native actor dispatch seam for an accepted catalog route.</summary>
    /// <param name="context">The routed HTTP context.</param>
    /// <param name="next">The downstream callback delegate.</param>
    /// <param name="endpoint">The selected route endpoint.</param>
    /// <param name="native">The native actor transport descriptor.</param>
    /// <returns>A task representing the asynchronous dispatch operation.</returns>
    internal async Task InvokeNativeAsync(HttpContext context, RequestDelegate next, RouteEndpoint endpoint,
        RouteCatalogNativeActorTransport native)
    {
        DispatchDiagnostics? diagnostics = DispatchDiagnostics.Create<TechnicalHttpRouteCatalogReceiver>(context.RequestServices, context.RequestAborted);
        RouteCatalogDispatchLease? lease = null;
        try
        {
            using (var stage = diagnostics?.Start(DispatchStageName.NativeAcquire))
            {
                var authority = context.RequestServices.GetRequiredService<IRouteCatalogAuthority>();
                lease = await AcquireDispatchAsync(authority, IsReadOnlyAggregateActorMethod(context, native),
                    true, context.RequestAborted).ConfigureAwait(false);
                stage?.Complete();
            }
            var snapshot = lease.Snapshot;
            if (snapshot.Envelope.SchemaVersion != 3 || snapshot.Envelope.Profile != "Development" || snapshot.ActivationBindingDigest is null
                || !_native!.AllowsSnapshot(context, snapshot)
                || !snapshot.AuxiliaryOperations.Any(operation => operation.AppId == snapshot.LocalAppId
                    && operation.Method == endpoint.RoutePattern.RawText!.Trim('/')
                    && operation.NativeActor == native))
                throw new RouteCatalogUnavailableException("The actual SDK native callback code and runtime inventory is not committed.", RouteCatalogRefusalReason.Inventory);
        }
        catch (RouteCatalogUnavailableException)
        {
            if (lease is not null)
            {
                using var stage = diagnostics?.Start(DispatchStageName.NativeRelease, CancellationToken.None);
                await lease.DisposeAsync().ConfigureAwait(false);
                stage?.Complete();
            }
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable; return;
        }
        try
        {
            using var scope = RouteCatalogRemoteCall.EnterReceiver(lease, context.RequestAborted);
            try
            {
                using (var stage = diagnostics?.Start(DispatchStageName.NativeCallback))
                {
                    await next(context).ConfigureAwait(false);
                    stage?.Complete();
                }
                if (native is not null && context.Response.Headers.ContainsKey("X-Daprerrorresponseheader")) lease.Retain();
            }
            catch { lease.Retain(); throw; }
        }
        finally
        {
            using var stage = diagnostics?.Start(DispatchStageName.NativeRelease, CancellationToken.None);
            await lease.DisposeAsync().ConfigureAwait(false);
            stage?.Complete();
        }
    }

    private static Task<RouteCatalogDispatchLease> AcquireDispatchAsync(IRouteCatalogAuthority authority, bool readOnly, bool shareActiveGeneration,
        CancellationToken cancellationToken)
    {
        if (authority is not RouteCatalogAuthority concrete) return authority.AcquireAsync(cancellationToken);
        if (readOnly) return concrete.AcquireReadOnlyAsync(cancellationToken);
        return shareActiveGeneration ? concrete.AcquireActiveGenerationAsync(cancellationToken) : concrete.AcquireAsync(cancellationToken);
    }

    private IEnumerable<RouteEndpoint> Current() => (_endpoints?.Invoke() ?? throw new RouteCatalogUnavailableException("The technical receiver endpoint source is unavailable."))
        .Select(endpoint => endpoint as RouteEndpoint ?? throw new RouteCatalogUnavailableException("The technical receiver encountered an unknown endpoint type."));

    private bool IsOwnedNativePath(RouteEndpoint endpoint)
    {
        string path = TechnicalHttpActionObservation.Pattern(endpoint);
        return _native is not null && (path is "/dapr/config" or "/healthz" || path.StartsWith("/actors/", StringComparison.Ordinal))
            || _callbacks is not null && path is "/dapr/subscribe" or "/projections/changed";
    }

    private bool IsActualMvcEndpoint(RouteEndpoint endpoint) => _mvcSources.SelectMany(source => source.Endpoints).Any(actual => ReferenceEquals(actual, endpoint));

    private string? RequestFingerprint(RouteEndpoint endpoint, out RouteCatalogTechnicalHttpEndpoint? description)
    {
        using var imageBoundary = RouteCatalogImageDigestScope.Suppress();
        using var images = BeginPrivateImagePrecheck();
        var pass = new TechnicalHttpObservationPass(_services!);
        string? fingerprint = Fingerprint(endpoint, pass, out description);
        pass.Complete(); return fingerprint;
    }

    private string? Fingerprint(RouteEndpoint endpoint, TechnicalHttpObservationPass pass, out RouteCatalogTechnicalHttpEndpoint? description)
    {
        description = null;
        var native = _native?.Observe(endpoint, pass); var callback = _callbacks?.Observe(endpoint, pass);
        if (native is not null || callback is not null)
        {
            var channel = pass.Policy(EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy);
            if (channel is null || !channel.AuthenticationSchemes.SequenceEqual([EventStoreWorkloadAuthenticationDefaults.SidecarChannelScheme], StringComparer.Ordinal)
                || channel.Requirements.Count != 2 || !channel.Requirements.Any(requirement => requirement is DenyAnonymousAuthorizationRequirement)
                || !channel.Requirements.OfType<ClaimsAuthorizationRequirement>().Any(claim => claim.ClaimType == EventStoreWorkloadAuthenticationDefaults.ChannelClaimType && claim.AllowedValues is null)) return null;
            if (native is not null) pass.RequireUnchanged(() => TechnicalHttpActionObservation.Hash(_native!.Observe(endpoint, pass)), TechnicalHttpActionObservation.Hash(native));
            if (callback is not null) pass.RequireUnchanged(() => TechnicalHttpActionObservation.Hash(_callbacks!.Observe(endpoint, pass)), TechnicalHttpActionObservation.Hash(callback));
            return native is not null ? "native:" + TechnicalHttpActionObservation.Hash(native) : "callback:" + TechnicalHttpActionObservation.Hash(callback);
        }
        if (IsOwnedNativePath(endpoint)) return null;
        if (IsActualMvcEndpoint(endpoint)
            && endpoint.RequestDelegate?.Method.Module.Assembly == typeof(ControllerBase).Assembly
            && TechnicalHttpActionObservation.Describe(endpoint, _services!, pass) is { } action)
        {
            description = action;
            return "technical:" + TechnicalHttpActionObservation.Hash(action);
        }
        var selectedAction = endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
        if (selectedAction is not null && TechnicalHttpActionObservation.IsMarked(selectedAction)) return null;
        string path = TechnicalHttpActionObservation.Pattern(endpoint); string[] methods = Methods(endpoint); string[] policies = Policies(endpoint);
        bool anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        if (endpoint.RoutePattern.Parameters.Count == 0 && anonymous && policies.Length == 0 && EventStoreHttpEndpointInventory.IsProbe(path)
            && (methods.Length == 0 || methods.SequenceEqual(["GET"], StringComparer.Ordinal)))
            return "probe:" + TechnicalHttpActionObservation.Hash(new { path, methods, policies });
        if (anonymous || (EventStoreHttpEndpointInventory.ValidateAsync([endpoint], _services!).GetAwaiter().GetResult()).Count != 0) return null;
        bool protocol = path is "/dapr/subscribe" or "/dapr/config" or "/healthz" || path.StartsWith("/actors/", StringComparison.Ordinal)
            || endpoint.Metadata.Any(item => item.GetType().GetInterfaces().Any(type => type.FullName == "Dapr.ITopicMetadata"));
        if (protocol && policies.SequenceEqual([EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy], StringComparer.Ordinal))
            return "channel:" + TechnicalHttpActionObservation.Hash(new { path, methods, policies });
        if (endpoint.RoutePattern.Parameters.Count != 0 || methods.Length != 1 || _core!(endpoint) is not { } operation) return null;
        if (operation is not (EventStoreOperationIdentifiers.RouteCatalogActivate or EventStoreOperationIdentifiers.RouteCatalogRead)
            && (!IsActualMvcEndpoint(endpoint) || selectedAction?.ControllerTypeInfo.Assembly.GetName().Name != "Hexalith.EventStore.Gateway"
                || !DevelopmentTechnicalHttpTransport.ExecutesAction(endpoint.RequestDelegate, selectedAction))) return null;
        var effective = policies.Select(name => pass.Policy(name)).ToArray();
        if (effective.Any(policy => policy is null)) return null;
        string? source = null;
        if (selectedAction is not null)
        {
            if (!TechnicalHttpActionObservation.IsCoreAction(selectedAction) || selectedAction.MethodInfo.DeclaringType != selectedAction.ControllerTypeInfo.AsType()
                || endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Count != 0) return null;
            string Authorization(IAuthorizeData value) => $"{value.Policy}|{value.Roles}|{value.AuthenticationSchemes}";
            var declared = selectedAction.ControllerTypeInfo.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Cast<IAuthorizeData>()
                .Concat(selectedAction.MethodInfo.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Cast<IAuthorizeData>());
            if (!endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(Authorization).Order(StringComparer.Ordinal)
                .SequenceEqual(declared.Select(Authorization).Order(StringComparer.Ordinal), StringComparer.Ordinal)) return null;
            foreach (string policy in policies.Where(policy => policy.StartsWith("DaprInternal:", StringComparison.Ordinal)))
                if (!TechnicalHttpActionObservation.DedicatedWorkloadPolicy(pass.Policy(policy), "DaprInternal", policy["DaprInternal:".Length..])) return null;
            source = pass.AssemblyIdentity(selectedAction.ControllerTypeInfo.Assembly) + ":" + selectedAction.MethodInfo.MetadataToken;
        }
        if (operation is EventStoreOperationIdentifiers.RouteCatalogActivate or EventStoreOperationIdentifiers.RouteCatalogRead)
        {
            string required = EventStoreWorkloadAuthenticationDefaults.OperationPolicy(RouteCatalogEndpointExtensions.WorkloadScheme, operation);
            if (endpoint.Metadata.GetMetadata<RouteCatalogControlEndpointMetadata>() is null
                || !RouteCatalogEndpointExtensions.IsControlMethod(path.TrimStart('/'), new HttpMethod(methods[0]))
                || !policies.SequenceEqual([required], StringComparer.Ordinal)
                || effective[0]!.AuthenticationSchemes.SequenceEqual([RouteCatalogEndpointExtensions.WorkloadScheme], StringComparer.Ordinal) != true
                || effective[0]!.Requirements.Count != 3
                || !effective[0]!.Requirements.Any(requirement => requirement is DenyAnonymousAuthorizationRequirement)
                || !effective[0]!.Requirements.OfType<ClaimsAuthorizationRequirement>().Any(claim =>
                    claim.ClaimType == EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType && claim.AllowedValues is null)
                || !effective[0]!.Requirements.OfType<ClaimsAuthorizationRequirement>().Any(claim =>
                    claim.ClaimType == EventStoreWorkloadAuthenticationDefaults.OperationClaimType && claim.AllowedValues?.SequenceEqual([operation], StringComparer.Ordinal) == true)) return null;
        }
        return "core:" + TechnicalHttpActionObservation.Hash(new { path, methods, policies, operation, source,
            effective = effective.Select(policy => new { policy!.AuthenticationSchemes, requirements = policy.Requirements.Select(requirement =>
                requirement is ClaimsAuthorizationRequirement claim ? $"claim:{claim.ClaimType}:{string.Join(',', (claim.AllowedValues ?? []).Order(StringComparer.Ordinal))}"
                    : requirement.GetType().AssemblyQualifiedName).Order(StringComparer.Ordinal).ToArray() }).ToArray() });
    }

    private static string[] Methods(RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.Order(StringComparer.Ordinal).ToArray() ?? [];
    private static string[] Policies(RouteEndpoint endpoint) => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy ?? string.Empty).Order(StringComparer.Ordinal).ToArray();

    internal static bool IsReadOnlyStreamWorkloadEndpoint(
        HttpContext context,
        RouteCatalogTechnicalHttpEndpoint? description)
        => HttpMethods.IsPost(context.Request.Method)
            && string.Equals(context.Request.Path.Value?.Trim('/'), RouteCatalogMetadataRequest.Method, StringComparison.Ordinal)
            && description is { CredentialKind: "workload" }
            && description.ActionIdentity.StartsWith("Hexalith.EventStore.Gateway,", StringComparison.Ordinal);

    internal static async Task<bool> IsReadOnlyStreamWorkloadEndpointAsync(
        HttpContext context,
        RouteCatalogTechnicalHttpEndpoint? description,
        string? captured,
        Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor? selectedAction,
        CancellationToken cancellationToken = default)
    {
        if (!HttpMethods.IsPost(context.Request.Method)
            || !string.Equals(context.Request.Path.Value?.Trim('/'), RouteCatalogMetadataRequest.Method, StringComparison.Ordinal))
        {
            return false;
        }

        if (IsReadOnlyStreamWorkloadEndpoint(context, description))
        {
            return true;
        }

        if (!IsCoreGatewayReadWorkloadStreamAction(captured, selectedAction))
        {
            return false;
        }

        return await HasBoundedNativeProofTrueBodyAsync(context, cancellationToken).ConfigureAwait(false);
    }

    internal static bool IsCoreGatewayReadWorkloadStreamAction(
        string? captured,
        Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor? selectedAction)
        => captured is not null
            && captured.StartsWith("core:", StringComparison.Ordinal)
            && selectedAction is not null
            && selectedAction.MethodInfo.DeclaringType == selectedAction.ControllerTypeInfo.AsType()
            && string.Equals(selectedAction.ControllerTypeInfo.Assembly.GetName().Name, "Hexalith.EventStore.Gateway", StringComparison.Ordinal)
            && string.Equals(selectedAction.ControllerTypeInfo.FullName, "Hexalith.EventStore.Controllers.StreamsController", StringComparison.Ordinal)
            && string.Equals(selectedAction.MethodInfo.Name, "ReadWorkloadStreamAsync", StringComparison.Ordinal);

    private static async Task<bool> HasBoundedNativeProofTrueBodyAsync(HttpContext context, CancellationToken cancellationToken)
    {
        const int maximumBodyBytes = 32768;
        if (context.Request.Headers.ContainsKey("Content-Encoding") || context.Request.ContentLength is > maximumBodyBytes)
        {
            return false;
        }

        string? contentType = context.Request.ContentType;
        if (string.IsNullOrWhiteSpace(contentType)
            || !System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
            || !string.Equals(mediaType.MediaType, "application/json", StringComparison.OrdinalIgnoreCase)
            || mediaType.CharSet is not null && !string.Equals(mediaType.CharSet.Trim('"'), "utf-8", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        context.Request.EnableBuffering(bufferThreshold: maximumBodyBytes + 1, bufferLimit: maximumBodyBytes + 1);
        Stream body = context.Request.Body;
        if (!body.CanSeek)
        {
            return false;
        }

        byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(maximumBodyBytes + 1);
        try
        {
            body.Position = 0;
            int totalRead = 0;
            while (totalRead <= maximumBodyBytes)
            {
                int read = await body.ReadAsync(buffer.AsMemory(totalRead, (maximumBodyBytes + 1) - totalRead), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
            }

            if (totalRead is 0 or > maximumBodyBytes)
            {
                return false;
            }

            using var document = System.Text.Json.JsonDocument.Parse(
                buffer.AsMemory(0, totalRead),
                new System.Text.Json.JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                return false;
            }

            int matches = 0;
            bool isTrue = false;
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, "requireNativeProof", StringComparison.OrdinalIgnoreCase))
                {
                    matches++;
                    if (matches > 1)
                    {
                        return false;
                    }

                    isTrue = property.Value.ValueKind == System.Text.Json.JsonValueKind.True;
                }
            }

            return matches == 1 && isTrue;
        }
        catch (Exception failure) when (failure is System.Text.Json.JsonException or IOException or BadHttpRequestException)
        {
            return false;
        }
        finally
        {
            System.Buffers.ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
            if (body.CanSeek)
            {
                body.Position = 0;
            }
        }
    }

    internal static bool IsReadOnlyAggregateActorMethod(HttpContext context, RouteCatalogNativeActorTransport? native)
    {
        if (!HttpMethods.IsPut(context.Request.Method) || native is not { Kind: "method" })
        {
            return false;
        }

        if (!string.Equals(context.Request.RouteValues["actorTypeName"] as string, "AggregateActor", StringComparison.Ordinal))
        {
            return false;
        }

        // Only native source-proof probes that explicitly reject pending finalizer/count recovery
        // mutations before EnsureStateCacheBarrierAsync are strictly side-effect-free.
        return context.Request.RouteValues["methodName"] as string is
            "InspectSourceProofAsync"
            or "InspectSourceMetadataPairAsync"
            or "ReadNativeSourceBatchAsync"
            or "ReadNativeEventsBoundedRangeAsync";
    }
}
