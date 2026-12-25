using System.Globalization;
using System.Security.Claims;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.Authorization;

/// <summary>Checks current realm membership before ordinary authorization and the direct staging exception.</summary>
internal sealed class RealmAdmission : IRunTenantAdmission
{
    private const string SyntheticGroup = "hexalith-synthetic-admission";
    private readonly RealmAdmissionProjection _projection;
    private readonly TimeSpan _maximumAge;
    internal string? Issuer { get; }
    private readonly string? _runTenant;
    private readonly string? _fixedTenant;

    /// <summary>Loads one trusted, release-bound realm instance. A missing section never enables synthetic access.</summary>
    public RealmAdmission(IConfiguration configuration, IHostEnvironment? environment, RealmAdmissionProjection projection)
    {
        _projection = projection;
        IConfigurationSection section = configuration.GetSection("EventStore:RealmAdmission");
        if (!section.Exists()) return;
        Issuer = section["Issuer"];
        _fixedTenant = section["syntheticTenantId"];
        string? enabled = section["platform.stagingTenantLifecycle"];
        if (environment is null || section["platform.realmContractVersion"] != "hexalith.realm-contract.v1"
            || !Uri.TryCreate(Issuer, UriKind.Absolute, out Uri? uri) || uri.Scheme != "https"
            || uri.Port == 0 || uri.UserInfo.Length != 0 || uri.GetLeftPart(UriPartial.Path) != Issuer
            || !TenantCanonicalizer.TryCanonicalize(_fixedTenant, out string tenant) || tenant != _fixedTenant
            || !int.TryParse(section["MaximumAgeSeconds"], NumberStyles.None, CultureInfo.InvariantCulture, out int seconds)
            || seconds <= 0 || enabled is not (null or "true" or "false")
            || section.GetChildren().Any(child => child.Key.Equals("platform.stagingTenantLifecycle", StringComparison.OrdinalIgnoreCase)
                && (!environment.IsStaging() || enabled is null || child.GetChildren().Any())))
            throw new InvalidOperationException("Invalid realm admission configuration.");

        _maximumAge = TimeSpan.FromSeconds(seconds);
        if (enabled != "true") return;
        string? run = section["RunId"];
        if (!System.Text.RegularExpressions.Regex.IsMatch(uri.AbsolutePath, @"\A/realms/(?:[a-z][a-z0-9]*-)*staging\z")
            || section["Flow"] != "tenant-run-lifecycle" || section["Surface"] != "tenant-api"
            || section["Operations"] != "create-run-tenant,get-tenant,disable-run-tenant"
            || !TenantCanonicalizer.TryCanonicalize(run, out string canonical) || run != canonical
            || !TenantCanonicalizer.TryCanonicalize("run-" + run, out string target) || target == _fixedTenant)
            throw new InvalidOperationException("Invalid staging tenant lifecycle declaration.");
        _runTenant = target;
    }

    /// <summary>Identifies synthetic credentials even when the flag or client mapping is malformed.</summary>
    internal static bool IsSynthetic(ClaimsPrincipal user) => user.Claims.Any(c =>
        string.Equals(c.Type, "eventstore:synthetic", StringComparison.OrdinalIgnoreCase)
        || c.Type is "azp" or "client_id" && c.Value.StartsWith("synthetic-", StringComparison.OrdinalIgnoreCase));

    /// <summary>Requires a direct validated bearer, exact issuer and client, and a live grant.</summary>
    internal bool Admitted(ClaimsPrincipal user)
    {
        bool synthetic = IsSynthetic(user);
        if (Issuer is null) return !synthetic;
        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(user);
        string? surface = RouteCatalogSurfacePolicy.Surface(user);
        if (!authority.IsValid || !authority.IsHumanBearer || user.Identities.Count() != 1 || user.Identity?.IsAuthenticated != true
            || authority.Subject is not { } actor || !Single(user, "sub", actor) || !Single(user, "iss", Issuer)
            || !Single(user, "aud", "hexalith-eventstore") || surface is null || user.HasClaim(c => c.Type == "act")
            || user.FindAll("azp").ToArray() is not [{ Value: { Length: > 0 } client }]
            || user.HasClaim(c => c.Type == "client_id") && !Single(user, "client_id", client))
            return false;
        if (!synthetic) return _projection.Current(actor, "hexalith-admission", _maximumAge) is not null;
        return client == "synthetic-" + surface && Single(user, "eventstore:synthetic", "true")
            && authority.HasPermissionRestriction && authority.Permissions.Count > 0
            && !authority.IsGlobalAdministrator && !user.HasClaim("global_admin", "true")
            && authority.DirectTenants.SetEquals([_fixedTenant!]) && authority.Tenants.SetEquals([_fixedTenant!]) && Single(user, "eventstore:tenant", _fixedTenant!)
            && _projection.Current(actor, SyntheticGroup, _maximumAge) is not null;
    }

    /// <summary>Returns the current grant for an admitted run command. All other synthetic commands stay on the fixed tenant.</summary>
    internal async Task<string?> AdmitCommandAsync(ClaimsPrincipal user, SubmitCommandRequest request,
        IActorProxyFactory actors, CancellationToken cancellationToken)
    {
        string? operation = RunTenantAdmission.Operation(request.Domain, request.CommandType);
        if (_runTenant is null || request.AggregateId != _runTenant || request.Tenant != "platform:tenants"
            || operation is null || !IsSynthetic(user) || !Admitted(user)
            || !Single(user, "azp", RunTenantAdmission.Client) || request.Extensions is { Count: > 0 }
            || !HasPermission(user, operation == "create-run-tenant" ? "tenants:create-run" : "tenants:cleanup-run")
            || !RunTenantAdmission.ValidPayload(request.Payload, _runTenant, operation == "create-run-tenant"))
            return null;

        string actor = user.FindFirst("sub")!.Value;
        string? grant = _projection.Current(actor, SyntheticGroup, _maximumAge);
        if (grant is null || !await MatchesStreamAsync(actors, actor, operation == "create-run-tenant", cancellationToken).ConfigureAwait(false)
            || grant != _projection.Current(actor, SyntheticGroup, _maximumAge)) return null;
        return grant;
    }

    /// <summary>Admits only a same-actor detail read. The query still requires ordinary RBAC and reader membership.</summary>
    internal async Task<bool> AdmitReadAsync(ClaimsPrincipal user, SubmitQueryRequest request,
        IActorProxyFactory actors, CancellationToken cancellationToken)
    {
        if (_runTenant is null || request.Tenant != _runTenant || request.AggregateId != _runTenant
            || request.EntityId is not null && request.EntityId != _runTenant
            || request.Domain != "tenants" || request.QueryType != "get-tenant"
            || request.ProjectionType is not (null or "tenants") || request.ProjectionActorType is not null
            || request.Paging is not null || request.Search is not null || request.Filters is not null
            || request.OrderBy is not null || request.Freshness is not null || request.AdditionalProperties is { Count: > 0 }
            || request.Payload is { } payload && !RunTenantAdmission.ValidPayload(payload, _runTenant, false)
            || !IsSynthetic(user) || !Admitted(user) || !Single(user, "azp", RunTenantAdmission.Client)
            || !HasPermission(user, "get-tenant")) return false;
        string actor = user.FindFirst("sub")!.Value;
        string? grant = _projection.Current(actor, SyntheticGroup, _maximumAge);
        return grant is not null && await MatchesStreamAsync(actors, actor, false, cancellationToken).ConfigureAwait(false)
            && grant == _projection.Current(actor, SyntheticGroup, _maximumAge);
    }

    /// <summary>Requires the complete owner declaration in the same committed catalog as the dispatch.</summary>
    internal static bool Declared(RouteCatalogEnvelope catalog)
    {
        if (catalog is not { SchemaVersion: 3, Operations: { } operations, AllowRuntimeOverrides: false }) return false;
        return HasOperation("create-run-tenant", "command", "service-only", "tenants:create-run")
            && HasOperation("get-tenant", "query", "agent-eligible", null)
            && HasOperation("disable-run-tenant", "command", "service-only", "tenants:cleanup-run");

        bool HasOperation(string messageType, string kind, string eligibility, string? permission)
        {
            string id = "tenants-" + messageType;
            var declaration = catalog.Declarations.SingleOrDefault(r => r.RouteId == id);
            return declaration is { Domain: "tenants" } && declaration.Kind == kind && declaration.MessageType == messageType
                && (permission is null ? declaration.PlatformAdmission is null
                    : declaration.PlatformAdmission is { Namespace: "platform:tenants" } scope && scope.RequiredHumanPermission == permission)
                && operations.Any(o => o.RouteId == id && o.Ingress == "public" && o.Eligibility == eligibility);
        }
    }

    /// <summary>Determines whether an ordinary target is the one configured synthetic tenant.</summary>
    internal bool IsFixed(string tenant) => _fixedTenant is not null && tenant == _fixedTenant;

    /// <inheritdoc/>
    public bool IsCurrent(CommandEnvelope command)
        => _runTenant is not null && command.AggregateId == _runTenant
        && command.TenantId == TenantCanonicalizer.ReservedStorageTenant
        && RunTenantAdmission.Operation(command.Domain, command.CommandType) is not null
        && command.Extensions?.GetValueOrDefault(RunTenantAdmission.Origin) == RunTenantAdmission.Client
        && _projection.Current(command.UserId, SyntheticGroup, _maximumAge) is string grant
        && command.Extensions.GetValueOrDefault(RunTenantAdmission.Grant) == grant;

    private static bool Single(ClaimsPrincipal user, string type, string value)
        => user.FindAll(type).ToArray() is [var claim] && claim.Type == type
            && claim.ValueType == ClaimValueTypes.String && claim.Value == value;

    private static bool HasPermission(ClaimsPrincipal user, string permission)
    {
        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(user);
        return (!authority.HasDomainRestriction || authority.Domains.Contains("tenants"))
            && authority.Permissions.Contains(permission)
            && authority.Permissions.All(p => p is "get-tenant" or "tenants:create-run" or "tenants:cleanup-run");
    }

    private async Task<bool> MatchesStreamAsync(IActorProxyFactory actors, string actor, bool creation, CancellationToken token)
    {
        var identity = new AggregateIdentity(TenantCanonicalizer.ReservedStorageTenant, "tenants", _runTenant!);
        var source = actors.CreateActorProxy<IAggregateActor>(new ActorId(identity.ActorId), "AggregateActor");
        if (creation)
            return await source.GetStreamMetadataAsync().WaitAsync(token).ConfigureAwait(false) is { CurrentSequence: 0, Erased: false };

        // This direct flow emits precisely creation and reader assignment. A cleanup, extra event,
        // truncated range or changed head invalidates the exception even while a projection lags.
        var batch = await source.ReadNativeSourceBatchAsync(1, 2, 2, 262144, false).WaitAsync(token).ConfigureAwait(false);
        if (batch?.Before is not { Status: SourceProofInspectionStatus.Available, Exists: true, Erased: false,
                CurrentSequence: 2, Proof: { Erased: false, RetainedFloor: 1 } proof }
            || batch.Range is not { ReasonCode: null, Events: [var created, var reader] }
            || created.Identity != identity || reader.Identity != identity || created.SequenceNumber != 1 || reader.SequenceNumber != 2
            || created.UserId != actor || reader.UserId != actor || created.CausationId != reader.CausationId
            || created.EventTypeName != "Hexalith.Tenants.Contracts.Events.TenantCreated"
            || reader.EventTypeName != "Hexalith.Tenants.Contracts.Events.UserAddedToTenant"
            || created.Extensions?.TryGetValue(RunTenantAdmission.Origin, out string? client) != true
            || client != RunTenantAdmission.Client || !SourceProofCodec.IsValid(proof, identity, 2, 1)) return false;
        var seed = SourceProofCodec.CreateSeed(identity, proof.SourceIncarnation);
        return SourceProofCodec.Extend(SourceProofCodec.Extend(seed, created), reader) == proof;
    }
}
