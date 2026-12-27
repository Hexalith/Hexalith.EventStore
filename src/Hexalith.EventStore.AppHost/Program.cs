using System.Collections.Immutable;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Aspire;

using Microsoft.Extensions.Hosting;

PrerequisiteValidator.Validate();

IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);
RouteCatalogTopologyGuard.RefuseUnqualifiedActivation(builder.Configuration);

LocalAuthenticationCredentials? localCredentials = null;
IResourceBuilder<ParameterResource>? localSigningKey = null;
IResourceBuilder<ParameterResource>? localAdminUserId = null;
IResourceBuilder<ParameterResource>? localAdminUsername = null;
IResourceBuilder<ParameterResource>? localAdminPassword = null;
IResourceBuilder<ParameterResource>? localSampleUserId = null;
IResourceBuilder<ParameterResource>? localSampleUsername = null;
IResourceBuilder<ParameterResource>? localSamplePassword = null;
IResourceBuilder<ParameterResource>? localWorkloadClientSecret = null;
IResourceBuilder<ParameterResource>? externalWorkloadClientId = null;
IResourceBuilder<ParameterResource>? externalWorkloadClientSecret = null;
IResourceBuilder<ParameterResource>? externalSampleClientId = null;
IResourceBuilder<ParameterResource>? externalSampleUsername = null;
IResourceBuilder<ParameterResource>? externalSamplePassword = null;
IResourceBuilder<ParameterResource>? externalSampleClientSecret = null;
IResourceBuilder<ParameterResource>? externalAdminClientId = null;
IResourceBuilder<ParameterResource>? externalAdminUsername = null;
IResourceBuilder<ParameterResource>? externalAdminPassword = null;
IResourceBuilder<ParameterResource>? externalAdminClientSecret = null;
string? externalSampleGrantType = null;
string? externalAdminGrantType = null;
string? externalSampleScope = null;
string? externalAdminScope = null;

if (builder.ExecutionContext.IsRunMode) {
    localCredentials = LocalAuthenticationCredentials.Create();
    localSigningKey = builder.AddParameter(
        "local-auth-signing-key",
        () => localCredentials.SigningKey,
        secret: true);
    localAdminUserId = builder.AddParameter(
        "local-auth-admin-user-id",
        () => localCredentials.AdminUserId);
    localAdminUsername = builder.AddParameter(
        "local-auth-admin-username",
        () => localCredentials.AdminUsername);
    localAdminPassword = builder.AddParameter(
        "local-auth-admin-password",
        () => localCredentials.AdminPassword,
        secret: true);
    localSampleUserId = builder.AddParameter(
        "local-auth-sample-user-id",
        () => localCredentials.TenantAUserId);
    localSampleUsername = builder.AddParameter(
        "local-auth-sample-username",
        () => "tenant-a-user");
    localSamplePassword = builder.AddParameter(
        "local-auth-sample-password",
        () => localCredentials.TenantAPassword,
        secret: true);

    // Story 5.5: per-run secret of the local Keycloak `eventstore` workload client. EventStore exchanges it for
    // short-lived workload assertions that prove its identity to domain services.
    localWorkloadClientSecret = builder.AddParameter(
        "local-auth-workload-client-secret",
        () => localCredentials.WorkloadClientSecret,
        secret: true);
}
else if (builder.ExecutionContext.IsPublishMode) {
    externalSampleGrantType = RequireExternalGrantType(
        builder.Configuration["Authentication:JwtBearer:SampleUi:GrantType"],
        "Authentication:JwtBearer:SampleUi:GrantType");
    externalAdminGrantType = RequireExternalGrantType(
        builder.Configuration["Authentication:JwtBearer:AdminUi:GrantType"],
        "Authentication:JwtBearer:AdminUi:GrantType");
    externalSampleScope = RequireExternalText(
        builder.Configuration["Authentication:JwtBearer:SampleUi:Scope"],
        "Authentication:JwtBearer:SampleUi:Scope");
    externalAdminScope = RequireExternalText(
        builder.Configuration["Authentication:JwtBearer:AdminUi:Scope"],
        "Authentication:JwtBearer:AdminUi:Scope");
    // Story 5.5: the external authority's client registration for EventStore's workload identity. Its tokens must
    // carry azp=eventstore, the receiving audiences, and the granted eventstore:operation claims.
    externalWorkloadClientId = builder.AddParameter("external-eventstore-workload-client-id");
    externalWorkloadClientSecret = builder.AddParameter("external-eventstore-workload-client-secret", secret: true);
    externalSampleClientId = builder.AddParameter("external-sample-auth-client-id");
    externalAdminClientId = builder.AddParameter("external-admin-auth-client-id");
    if (externalSampleGrantType == "password") {
        externalSampleUsername = builder.AddParameter("external-sample-auth-username", secret: true);
        externalSamplePassword = builder.AddParameter("external-sample-auth-password", secret: true);
    }
    else {
        externalSampleClientSecret = builder.AddParameter("external-sample-auth-client-secret", secret: true);
    }

    if (externalAdminGrantType == "password") {
        externalAdminUsername = builder.AddParameter("external-admin-auth-username", secret: true);
        externalAdminPassword = builder.AddParameter("external-admin-auth-password", secret: true);
    }
    else {
        externalAdminClientSecret = builder.AddParameter("external-admin-auth-client-secret", secret: true);
    }
}

// The local DAPR runtime can expose placement/scheduler on either the containerized host ports
// (6050/6060) or the native/slim ports (50005/50006). Resolve the actual ports up front and pass
// them to every Aspire-managed sidecar so actor routing does not depend on daprd's default guess.
(string? daprPlacementHostAddress, string? daprSchedulerHostAddress) = AspireDaprLocalServiceEndpoints.Resolve(
    builder.Configuration[AspireDaprLocalServiceEndpoints.PlacementHostAddressKey],
    builder.Configuration[AspireDaprLocalServiceEndpoints.SchedulerHostAddressKey]);

// Resolve DAPR access control, component, and resiliency paths anchored strictly to the
// canonical AppHost DaprComponents tree (R6, AD-5, AD-9, Story 5.6).
string daprComponentsRoot = DaprComponentPathResolver.ResolveDaprComponentsRoot(builder.AppHostDirectory);
string eventStoreAccessControlConfigPath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["EventStore:DaprConfigPath"],
    "accesscontrol.yaml",
    "eventstore",
    "EventStore:DaprConfigPath");
string adminServerAccessControlConfigPath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["AdminServer:DaprConfigPath"],
    "accesscontrol.eventstore-admin.yaml",
    "eventstore-admin",
    "AdminServer:DaprConfigPath");
string sampleAccessControlConfigPath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["Sample:DaprConfigPath"],
    "accesscontrol.sample.yaml",
    "sample",
    "Sample:DaprConfigPath");
string stateStoreSourcePath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["EventStore:StateStoreComponentPath"],
    "statestore.yaml",
    "eventstore",
    "EventStore:StateStoreComponentPath");
string operationalStateStoreSourcePath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["EventStore:OperationalStateStoreComponentPath"],
    "operational-statestore.yaml",
    "eventstore",
    "EventStore:OperationalStateStoreComponentPath");
string pubSubSourcePath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["EventStore:PubSubComponentPath"],
    "pubsub.yaml",
    "eventstore",
    "EventStore:PubSubComponentPath");
string resiliencyConfigPath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
    daprComponentsRoot,
    builder.Configuration["EventStore:ResiliencyConfigPath"],
    "resiliency.yaml",
    "eventstore",
    "EventStore:ResiliencyConfigPath");

bool testSubscriberEnabled = bool.TryParse(builder.Configuration["EnablePubSubTestSubscriber"]?.Trim(), out bool parsed) && parsed;
bool includeTestSubscriber = builder.ExecutionContext.IsRunMode && testSubscriberEnabled && builder.Environment.IsDevelopment();

// Local non-production OpenBao secret store (AD-24, Story 7.6).
// Provisioned in run mode unless EnableOpenBao=false; never provisioned in publish mode.
using HexalithEventStoreOpenBaoResources? openBao = builder.AddHexalithEventStoreOpenBao();
string? openBaoSecretStoreSourcePath = openBao is not null
    ? DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
        daprComponentsRoot,
        builder.Configuration["EventStore:SecretStoreComponentPath"],
        "secretstore-openbao.yaml",
        "eventstore",
        "EventStore:SecretStoreComponentPath")
    : null;

string? tenantsStateStoreSourcePath = builder.ExecutionContext.IsRunMode
    ? DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
        daprComponentsRoot,
        builder.Configuration["Tenants:StateStoreComponentPath"],
        "statestore-tenants.yaml",
        "tenants",
        "Tenants:StateStoreComponentPath")
    : null;
string? subscriberProofStateSourcePath = includeTestSubscriber
    ? DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
        daprComponentsRoot,
        builder.Configuration["TestSubscriber:StateStoreComponentPath"],
        "statestore-subscriber-proof.yaml",
        "eventstore-test-subscriber",
        "TestSubscriber:StateStoreComponentPath")
    : null;

// The legacy manifest publishes references to Dapr files. Keep those files beside the manifest.
string? manifestPath = builder.ExecutionContext.IsPublishMode
    && string.Equals(builder.Configuration["Publishing:Publisher"], "manifest", StringComparison.OrdinalIgnoreCase)
    ? builder.Configuration["Pipeline:OutputPath"]
    : null;
// Keep this owner alive for the AppHost process, not the orchestrator host.
// DistributedApplicationTestingBuilder.BuildAsync continues the entry point into
// RunAsync; a failed DCP start must not delete these directories while another
// AppHost model is still inspecting them.
using DaprResourceDirectory daprResources = DaprResourceDirectory.Create(
    stateStoreSourcePath,
    operationalStateStoreSourcePath,
    pubSubSourcePath,
    resiliencyConfigPath,
    tenantsStateStoreSource: tenantsStateStoreSourcePath,
    subscriberProofStateSource: subscriberProofStateSourcePath,
    openBaoSecretStoreSource: openBaoSecretStoreSourcePath,
    openBaoTokenFilePath: openBao?.TokenFilePath,
    openBaoHttpPort: openBao?.HttpPort,
    manifestPath: manifestPath);

// Add EventStore topology using the isolated actor/operational-store extension overload.
// statestore (actorStateStore=true, Redis DB 0) is scoped strictly to eventstore.
// operational-statestore (actorStateStore=false, Redis DB 1) is scoped to [eventstore, eventstore-admin].
// Tracked pubsub.yaml and resiliency.yaml are mounted from isolated staging directories.
// eventstore-admin-ui mounts EmptyResourcesPath so ambient ~/.dapr/components is never discovered.
IResourceBuilder<ProjectResource> eventStore = builder.AddProject<Projects.Hexalith_EventStore>("eventstore");
IResourceBuilder<ProjectResource> adminServer = builder.AddProject<Projects.Hexalith_EventStore_Admin_Server_Host>("eventstore-admin");
IResourceBuilder<ProjectResource> adminUI = builder.AddProject<Projects.Hexalith_EventStore_Admin_UI>("eventstore-admin-ui");
HexalithEventStoreResources eventStoreResources = builder.AddHexalithEventStore(
    eventStore,
    adminServer,
    adminUI,
    eventStoreAccessControlConfigPath,
    adminServerAccessControlConfigPath,
    resiliencyConfigPath,
    stateStoreComponentPath: daprResources.StateStorePath,
    eventStoreDaprHttpPort: 3501,
    daprPlacementHostAddress: daprPlacementHostAddress,
    daprSchedulerHostAddress: daprSchedulerHostAddress,
    pubSubComponentPath: daprResources.PubSubPath,
    stateStoreComponentName: "statestore",
    pubSubComponentName: "pubsub",
    operationalStateStoreComponentPath: daprResources.OperationalStateStorePath,
    operationalStateStoreComponentName: "operational-statestore",
    resiliencyResourcesPath: daprResources.ResiliencyResourcesPath,
    emptyResourcesPath: daprResources.EmptyResourcesPath);

// Scope the non-production OpenBao DAPR secret-store component strictly to requiring consumers
// (eventstore), waiting for OpenBao health before starting dependent sidecars. Zero-infra sidecars
// (eventstore-admin-ui, sample, sample-api, sample-blazor-ui, tenants-api) remain isolated.
if (openBao is not null && daprResources.OpenBaoSecretStorePath is not null) {
    IResourceBuilder<IDaprComponentResource> openBaoComponent = builder.AddDaprComponent(
        "openbao",
        "secretstores.hashicorp.vault",
        new DaprComponentOptions { LocalPath = daprResources.OpenBaoSecretStorePath });
    _ = eventStore.WithHexalithEventStoreOpenBao(openBao, openBaoComponent);
}

ForwardEventStoreEnvironment("EventStore:Publisher:TestPublishFaultFilePath", "EventStore__Publisher__TestPublishFaultFilePath");
ForwardEventStoreEnvironment("EventStore:Publisher:TestPublishFaultCorrelationIdPrefix", "EventStore__Publisher__TestPublishFaultCorrelationIdPrefix");
ForwardEventStoreEnvironment("EventStore:Drain:InitialDrainDelay", "EventStore__Drain__InitialDrainDelay");
ForwardEventStoreEnvironment("EventStore:Drain:DrainPeriod", "EventStore__Drain__DrainPeriod");
ForwardEventStoreEnvironment("EventStore:Drain:MaxDrainPeriod", "EventStore__Drain__MaxDrainPeriod");
ForwardEventStoreEnvironment("EventStore:Drain:MaxDrainAttempts", "EventStore__Drain__MaxDrainAttempts");
ForwardEventStoreEnvironment("EventStore:Drain:MaxOutstandingPublicationEntries", "EventStore__Drain__MaxOutstandingPublicationEntries");
ForwardEventStoreEnvironment("EventStore:Actors:AggregateActorTypeName", "EventStore__Actors__AggregateActorTypeName");
ForwardEventStoreEnvironment("EventStore:RuntimeProof:ShutdownToken", "EventStore__RuntimeProof__ShutdownToken");

// Keycloak identity provider for E2E security testing (D11, Story 5.1 Task 8).
// Enabled by default for local development with real OIDC token testing.
// Set EnableKeycloak=false in environment or appsettings to run without Keycloak
// (uses a per-run generated symmetric key shared through resource environment).
HexalithEventStoreSecurityResources? security = null;
bool useLocalKeycloak = builder.ExecutionContext.IsRunMode
    && !string.Equals(builder.Configuration["EnableKeycloak"]?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
if (useLocalKeycloak
    && bool.TryParse(builder.Configuration["KeycloakPersistent"]?.Trim(), out bool persistentKeycloak)
    && persistentKeycloak) {
        throw new InvalidOperationException(
            "KeycloakPersistent cannot be enabled because local realm identities and passwords are generated per AppHost run.");
}

using KeycloakRealmTemplate? keycloakRealm = useLocalKeycloak
    ? KeycloakRealmTemplate.Render(
        Path.Combine(builder.AppHostDirectory, "KeycloakRealms"),
        localCredentials!)
    : null;
if (keycloakRealm is not null
    && bool.TryParse(builder.Configuration["AppHostTesting:FailAfterRealmRender"], out bool failAfterRealmRender)
    && failAfterRealmRender) {
    throw new InvalidOperationException("Injected AppHost model-construction failure after local realm rendering.");
}

if (keycloakRealm is not null) {
    security = builder.AddHexalithEventStoreSecurity(
        new HexalithEventStoreSecurityOptions {
            RealmImportPath = keycloakRealm.ImportDirectory,
        });
}

// Explicit source mode keeps generated Projects.* metadata authoritative. Plain local run mode
// resolves the same checked-out hosts by path so runtime topology discovery is independent from
// the repository-wide package/project dependency switch. Publish mode never receives this fallback.
IResourceBuilder<ProjectResource>? tenants = null;
IResourceBuilder<ProjectResource>? tenantsApi = null;
#if HEXALITH_TENANTS_SOURCE
if (builder.ExecutionContext.IsRunMode) {
    tenants = builder.AddProject<Projects.Hexalith_Tenants>("tenants");
    tenantsApi = builder.AddProject<Projects.Hexalith_Tenants_Api>("tenants-api");
}
#else
if (builder.ExecutionContext.IsRunMode) {
    TenantsProjectPaths tenantsProjects = TenantsProjectPaths.Resolve();
    tenants = builder.AddProject("tenants", tenantsProjects.DomainServiceProjectPath);
    tenantsApi = builder.AddProject("tenants-api", tenantsProjects.ApiProjectPath);
}
#endif

if (tenants is not null && tenantsApi is not null) {
    string tenantsAccessControlConfigPath = DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(
        daprComponentsRoot,
        builder.Configuration["Tenants:DaprConfigPath"],
        "accesscontrol.tenants.yaml",
        "tenants",
        "Tenants:DaprConfigPath");
    IResourceBuilder<IDaprComponentResource> tenantsStateStore = builder.AddDaprComponent(
        "tenants-statestore",
        "state.redis",
        new DaprComponentOptions { LocalPath = daprResources.TenantsStateStorePath! });
    IResourceBuilder<ProjectResource> configuredTenants = tenants.AddEventStoreDomainModule(
        eventStoreResources,
        "tenants",
        tenantsAccessControlConfigPath,
        dedicatedStateStore: tenantsStateStore,
        resiliencyResourcesPath: daprResources.ResiliencyResourcesPath,
        daprPlacementHostAddress: daprPlacementHostAddress,
        daprSchedulerHostAddress: daprSchedulerHostAddress);
    if (localAdminUserId is not null) {
        _ = configuredTenants.WithEnvironment("Tenants__BootstrapGlobalAdminUserId", localAdminUserId);
    }

    // Story 5.5: the domain service authenticates EventStore's workload assertions with the shared JWT contract.
    // In this symmetric Development mode the same per-run key lets the Tenants bootstrap sign a short-lived
    // delegated credential for Tenants:BootstrapGlobalAdminUserId (no app-id grant exists); the Keycloak mode below
    // gives it the administrator's own credentials instead.
    if (security is null) {
        ConfigureLocalSymmetricValidation(configuredTenants, localSigningKey!);
        _ = tenantsApi
            .WithEnvironment("EventStore__Authentication__Authority", string.Empty)
            .WithEnvironment("EventStore__Authentication__Issuer", "hexalith-dev")
            .WithEnvironment("EventStore__Authentication__Audience", HexalithEventStoreSecurityOptions.DefaultAudience)
            .WithEnvironment("EventStore__Authentication__AllowedAlgorithms__0", "HS256")
            .WithEnvironment("EventStore__Authentication__SigningKey", localSigningKey!);
    }

    // The external-facing Tenants REST API host reaches EventStore through DAPR service
    // invocation, mounts an isolated empty resources directory, and receives no state-store or pub/sub components.
    _ = tenantsApi
        .WithReference(eventStore)
        .WaitFor(eventStore)
        .WithExternalHttpEndpoints()
        .WithDaprSidecar(sidecar => sidecar
            .WithOptions(new DaprSidecarOptions {
                AppId = "tenants-api",
                PlacementHostAddress = daprPlacementHostAddress,
                SchedulerHostAddress = daprSchedulerHostAddress,
                ResourcesPaths = ImmutableHashSet.Create(StringComparer.Ordinal, daprResources.EmptyResourcesPath),
            }));
}

// Add sample domain service with DAPR sidecar via the platform domain-module extension (A4).
// Passing the empty resources path makes the sample fully isolated: its sidecar does NOT reference
// Redis, StateStore, or PubSub. Domain services have zero infrastructure access (D4, AC #13) —
// not loading these component definitions is stronger isolation than scoping alone.
IResourceBuilder<ProjectResource> sample = builder.AddProject<Projects.Hexalith_EventStore_Sample>("sample")
    .AddEventStoreDomainModule(
        eventStoreResources,
        "sample",
        sampleAccessControlConfigPath,
        isolatedDaprResourcesPath: daprResources.EmptyResourcesPath,
        daprPlacementHostAddress: daprPlacementHostAddress,
        daprSchedulerHostAddress: daprSchedulerHostAddress);

// Add Blazor UI sample — invokes EventStore via DAPR service invocation (mirrors Admin.UI D13).
// Enables SignalR on EventStore so the hub is active when the Blazor UI is running.
_ = eventStore.WithEnvironment("EventStore__SignalR__Enabled", "true");
EndpointReference eventStoreHttps = eventStore.GetEndpoint("https");
EndpointReference adminServerHttps = adminServer.GetEndpoint("https");

// The BlazorUI sidecar references no state store / pub/sub component — service invocation
// only, so it has zero direct infrastructure access (same isolation rationale as the sample
// and admin-ui sidecars). The platform invocation handler owns outbound query calls' final
// `dapr-app-id: eventstore`. WaitFor(eventStore) is retained so the UI starts after its target.
IResourceBuilder<ProjectResource> blazorUi = builder.AddProject<Projects.Hexalith_EventStore_Sample_BlazorUI>("sample-blazor-ui")
    .WithReference(eventStore)
    .WaitFor(eventStore)
    .WithExternalHttpEndpoints()
    .WithDaprSidecar(sidecar => sidecar
        .WithOptions(new DaprSidecarOptions {
            AppId = "sample-blazor-ui",
            PlacementHostAddress = daprPlacementHostAddress,
            SchedulerHostAddress = daprSchedulerHostAddress,
            ResourcesPaths = ImmutableHashSet.Create(StringComparer.Ordinal, daprResources.EmptyResourcesPath),
        }))
    // SignalR HubConnectionBuilder bypasses Aspire service discovery (it doesn't use HttpClientFactory),
    // so we must pass the resolved eventstore endpoint URL explicitly.
    .WithEnvironment("EventStore__SignalR__HubUrl", ReferenceExpression.Create($"{eventStoreHttps}/hubs/projection-changes"));

// Add the external-facing REST API sample host. It hosts the source-generated typed controllers for
// third-party callers and reaches EventStore via DAPR service invocation (dapr-app-id: eventstore),
// forwarding the caller's validated bearer. Like the Blazor UI / admin-ui sidecars it references no
// state store or pub/sub component — service invocation only, so it has zero direct infrastructure access.
IResourceBuilder<ProjectResource> sampleApi = builder.AddProject<Projects.Hexalith_EventStore_Sample_Api>("sample-api")
    .WithReference(eventStore)
    .WaitFor(eventStore)
    .WithExternalHttpEndpoints()
    .WithDaprSidecar(sidecar => sidecar
        .WithOptions(new DaprSidecarOptions {
            AppId = "sample-api",
            PlacementHostAddress = daprPlacementHostAddress,
            SchedulerHostAddress = daprSchedulerHostAddress,
            ResourcesPaths = ImmutableHashSet.Create(StringComparer.Ordinal, daprResources.EmptyResourcesPath),
        }));

string[] configuredValidAudiences = builder.Configuration
        .GetSection("Authentication:JwtBearer:ValidAudiences")
        .GetChildren()
        .Select(static child => child.Value)
        .Where(static value => value is not null)
        .Select(static value => value!)
        .ToArray();
string[] configuredAudiences = ResolveConfiguredAudiences(
    builder.Configuration["Authentication:JwtBearer:Audience"],
    configuredValidAudiences,
    security is not null ? HexalithEventStoreSecurityOptions.DefaultAudience : null);
var jwtAuthentication = new HexalithEventStoreJwtAuthenticationOptions {
    PrimaryAudience = configuredAudiences.FirstOrDefault() ?? string.Empty,
    ValidAudiences = configuredAudiences.Skip(1).ToArray(),
    AllowedAlgorithms = builder.Configuration
        .GetSection("Authentication:JwtBearer:AllowedAlgorithms")
        .GetChildren()
        .Select(static child => child.Value)
        .Where(static value => value is not null)
        .Select(static value => value!)
        .DefaultIfEmpty(security is not null ? "RS256" : string.Empty)
        .Where(static value => !string.IsNullOrEmpty(value))
        .ToArray(),
    ExternalAuthority = builder.Configuration["Authentication:JwtBearer:Authority"],
    ExternalIssuer = builder.Configuration["Authentication:JwtBearer:Issuer"],
};

if (security is not null) {
    ValidateLocalKeycloakAuthenticationContract(
        configuredAudiences,
        jwtAuthentication.AllowedAlgorithms);
}

if (security is not null || builder.ExecutionContext.IsPublishMode) {
    _ = eventStore.WithEventStoreJwtAuthentication(security, jwtAuthentication);
    _ = adminServer.WithEventStoreJwtAuthentication(security, jwtAuthentication);
    _ = sampleApi.WithEventStoreJwtAuthentication(security, jwtAuthentication);

    // Story 5.5: the sample domain service validates EventStore workload assertions with the shared contract;
    // EventStore obtains them from the authority's `eventstore` workload client, one token per (audience,
    // operation) through the client's optional audience and operation scopes. EventStore fails startup in
    // authority mode without this client.
    _ = sample.WithEventStoreJwtAuthentication(security, jwtAuthentication);
    _ = security is not null
        ? eventStore.WithEventStoreWorkloadClientCredentials("eventstore", localWorkloadClientSecret!)
        : eventStore.WithEventStoreWorkloadClientCredentials(externalWorkloadClientId!, externalWorkloadClientSecret!);

    if (security is not null && tenants is not null && tenantsApi is not null) {
        _ = tenants.WithJwtBearerSecurity(security);
        _ = tenantsApi.WithEventStoreAuthenticationValidation(security);

        // Story 5.5: the global-administrator bootstrap is a delegated-human flow. The Tenants bootstrap obtains
        // the configured administrator's own token instead of relying on an app-id allow-list.
        _ = tenants
            .WithEnvironment("EventStore__Authentication__Authority", security.RealmUrl)
            .WithEnvironment("EventStore__Authentication__ClientId", HexalithEventStoreSecurityOptions.DefaultEventStoreClientId)
            .WithEnvironment("EventStore__Authentication__Username", localAdminUsername!)
            .WithEnvironment("EventStore__Authentication__Password", localAdminPassword!);
    }

    if (security is not null) {
        _ = blazorUi.WithEventStoreClientCredentials(
            security,
            HexalithEventStoreSecurityOptions.DefaultEventStoreClientId,
            localSampleUsername!,
            localSamplePassword!);

        _ = adminUI
            .WithEventStoreClientCredentials(
                security,
                HexalithEventStoreSecurityOptions.DefaultEventStoreClientId,
                localAdminUsername!,
                localAdminPassword!);
    }
    else {
        _ = blazorUi.WithExternalEventStoreClientCredentials(
            jwtAuthentication.ExternalAuthority!,
            jwtAuthentication.PrimaryAudience,
            builder.Configuration["Authentication:JwtBearer:TokenEndpoint"],
            externalSampleScope!,
            externalSampleGrantType!,
            externalSampleClientId!,
            externalSampleUsername,
            externalSamplePassword,
            externalSampleClientSecret,
            builder.Configuration["Authentication:JwtBearer:AudienceParameterName"],
            builder.Configuration["Authentication:JwtBearer:AudienceParameterValue"]);
        _ = adminUI.WithExternalEventStoreClientCredentials(
            jwtAuthentication.ExternalAuthority!,
            jwtAuthentication.PrimaryAudience,
            builder.Configuration["Authentication:JwtBearer:TokenEndpoint"],
            externalAdminScope!,
            externalAdminGrantType!,
            externalAdminClientId!,
            externalAdminUsername,
            externalAdminPassword,
            externalAdminClientSecret,
            builder.Configuration["Authentication:JwtBearer:AudienceParameterName"],
            builder.Configuration["Authentication:JwtBearer:AudienceParameterValue"]);
        ConfigureExternalUiAuthenticationValidation(
            blazorUi,
            jwtAuthentication.ExternalIssuer!,
            jwtAuthentication.AllowedAlgorithms);
        ConfigureExternalUiAuthenticationValidation(
            adminUI,
            jwtAuthentication.ExternalIssuer!,
            jwtAuthentication.AllowedAlgorithms);
    }
}
else {
    ConfigureLocalSymmetricValidation(eventStore, localSigningKey!);
    ConfigureLocalSymmetricValidation(adminServer, localSigningKey!);
    ConfigureLocalSymmetricValidation(sampleApi, localSigningKey!);
    ConfigureLocalSymmetricValidation(sample, localSigningKey!);
    ConfigureLocalTokenIssuer(adminUI, localSigningKey!, localAdminUserId!);
    ConfigureLocalTokenIssuer(blazorUi, localSigningKey!, localSampleUserId!);
    _ = sampleApi.WithLocalAuthenticationTokenCommand(localSigningKey!, localSampleUserId!);
}

_ = adminUI.WithEnvironment(
    "EventStore__AdminServer__SwaggerUrl",
    ReferenceExpression.Create($"{adminServerHttps}/swagger/index.html"));

// Story 5.5 (AD-28): every Dapr application endpoint that authenticates internal callers receives a per-run
// app-channel token, shared only with its own sidecar. Publish targets supply APP_API_TOKEN from their own
// secret store (Stories 5.6-5.8 own deployment topology parity).
if (builder.ExecutionContext.IsRunMode) {
    _ = sample.WithGeneratedEventStoreAppChannelToken();
    if (tenants is not null) {
        _ = tenants.WithGeneratedEventStoreAppChannelToken();
    }
}

// Publisher environments (only activate during `aspire publish`).
ConfigurePublishEnvironment(builder);

// EnablePubSubTestSubscriber accepts any value parseable as bool (true/false/1/0, case-insensitive,
// trimmed). The eventstore-test-subscriber app-id grants in DaprComponents/pubsub.yaml are documented
// dev-only -- production deployment overlays (k8s/docker/aca via aspire publish) must strip them.
string testSubscriberTopic = builder.Configuration["EVENTSTORE_TEST_SUBSCRIBER_TOPIC"]?.Trim() ?? "tenant-a.counter.events";
string testSubscriberAuthSecret = builder.Configuration["EVENTSTORE_TEST_SUBSCRIBER_AUTH_SECRET"]?.Trim() ?? Guid.NewGuid().ToString("N");
if (includeTestSubscriber) {
    var testSubscriberChannel = builder.AddParameter("test-subscriber-app-channel", () => testSubscriberAuthSecret, secret: true);
    var subscriberProofState = builder.AddDaprComponent("subscriber-proof-state", "state.redis",
        new DaprComponentOptions { LocalPath = daprResources.SubscriberProofStatePath! });
    IResourceBuilder<ProjectResource> testSubscriber = builder.AddProject<Projects.Hexalith_EventStore_TestSubscriber>("eventstore-test-subscriber")
        .WithDaprSidecar(sidecar => sidecar
            .WithOptions(DaprAppHealth.Receiver(new DaprSidecarOptions {
                AppId = "eventstore-test-subscriber",
                PlacementHostAddress = daprPlacementHostAddress,
                SchedulerHostAddress = daprSchedulerHostAddress,
                ResourcesPaths = ImmutableHashSet.Create(StringComparer.Ordinal, daprResources.ResiliencyResourcesPath!),
            }))
            .WithReference(eventStoreResources.PubSub)
            .WithReference(subscriberProofState))
        .WaitFor(eventStore);

    _ = testSubscriber
        .WithEventStoreAppChannelToken(testSubscriberChannel)
        .WithEnvironment("EVENTSTORE_TEST_SUBSCRIBER_TOPIC", testSubscriberTopic);
}

// Peer applications must start before a shared route catalog can commit. Keep infrastructure
// waits (OpenBao, identity provider) healthy-gated, and report peer readiness independently.
foreach (ProjectResource project in builder.Resources.OfType<ProjectResource>().ToArray())
{
    // mDNS retains the old address when a receiver restarts. Reuse its internal port
    // so callers never alternate between the new sidecar and a dead address.
    if (builder.ExecutionContext.IsRunMode)
    {
        int? receiverPort = project.Name switch
        {
            "eventstore" => 21001,
            "eventstore-admin" => 21002,
            "sample" => 21003,
            "tenants" => 21004,
            "eventstore-test-subscriber" => 21005,
            _ => null,
        };
        if (receiverPort.HasValue)
        {
            var sidecar = project.Annotations.OfType<DaprSidecarAnnotation>().Single().Sidecar;
            var annotation = sidecar.Annotations.OfType<DaprSidecarOptionsAnnotation>().Single();
            sidecar.Annotations[sidecar.Annotations.IndexOf(annotation)] =
                new DaprSidecarOptionsAnnotation(annotation.Options with { DaprInternalGrpcPort = receiverPort });
        }
    }

    var resource = builder.CreateResourceBuilder(project);
    foreach (var wait in project.Annotations.OfType<WaitAnnotation>()
        .Where(static wait => wait.WaitType == WaitType.WaitUntilHealthy && wait.Resource is ProjectResource).ToArray())
    {
        project.Annotations.Remove(wait);
        resource.WaitForStart(builder.CreateResourceBuilder(wait.Resource));
    }
    resource.WithHttpHealthCheck("/ready", statusCode: 200, endpointName: "http");
}

await builder.Build().RunAsync().ConfigureAwait(false);

// Aspire requires exactly one compute environment per resource at publish time.
// Set PUBLISH_TARGET to select the target publisher:
//   PUBLISH_TARGET=docker  -> Docker Compose (docker-compose.yaml + .env)
//   PUBLISH_TARGET=k8s     -> Kubernetes (Helm charts / K8s YAML manifests)
//   PUBLISH_TARGET=aca     -> Azure Container Apps (Bicep modules)
// Example: PUBLISH_TARGET=docker aspire publish -o ./publish-output/docker
static void ConfigurePublishEnvironment(IDistributedApplicationBuilder builder) {
    string? publishTarget = builder.Configuration["PUBLISH_TARGET"];
    if (string.Equals(publishTarget, "docker", StringComparison.OrdinalIgnoreCase)) {
        _ = builder.AddDockerComposeEnvironment("docker");
    }
    else if (string.Equals(publishTarget, "k8s", StringComparison.OrdinalIgnoreCase)) {
        _ = builder.AddKubernetesEnvironment("k8s");
    }
    else if (string.Equals(publishTarget, "aca", StringComparison.OrdinalIgnoreCase)) {
        _ = builder.AddAzureContainerAppEnvironment("aca");
    }
}

void ForwardEventStoreEnvironment(string configurationKey, string environmentKey) {
    string? value = builder.Configuration[configurationKey];
    if (!string.IsNullOrWhiteSpace(value)) {
        _ = eventStore.WithEnvironment(environmentKey, value);
    }
}

static string[] ResolveConfiguredAudiences(
    string? primaryAudience,
    IEnumerable<string> validAudiences,
    string? localDefaultAudience) {
    var audiences = new List<string>();
    var uniqueAudiences = new HashSet<string>(StringComparer.Ordinal);

    Add(primaryAudience);
    foreach (string audience in validAudiences) {
        Add(audience);
    }

    if (audiences.Count == 0) {
        Add(localDefaultAudience);
    }

    return [.. audiences];

    void Add(string? audience) {
        if (!string.IsNullOrWhiteSpace(audience)) {
            string trimmed = audience.Trim();
            if (uniqueAudiences.Add(trimmed)) {
                audiences.Add(trimmed);
            }
        }
    }
}

static void ValidateLocalKeycloakAuthenticationContract(
    IReadOnlyList<string> audiences,
    IReadOnlyList<string> allowedAlgorithms) {
    if (audiences.Count != 1
        || !string.Equals(
            audiences[0],
            HexalithEventStoreSecurityOptions.DefaultAudience,
            StringComparison.Ordinal)) {
        throw new InvalidOperationException(
            $"Local Keycloak supports exactly the '{HexalithEventStoreSecurityOptions.DefaultAudience}' audience. "
            + "Use publish mode with an external identity provider for a different audience contract.");
    }

    string[] effectiveAlgorithms = allowedAlgorithms
        .Select(static algorithm => algorithm?.Trim() ?? string.Empty)
        .Distinct(StringComparer.Ordinal)
        .ToArray();
    if (effectiveAlgorithms.Length != 1
        || !string.Equals(effectiveAlgorithms[0], "RS256", StringComparison.Ordinal)) {
        throw new InvalidOperationException(
            "Local Keycloak supports exactly the RS256 signing algorithm. "
            + "Use publish mode with an external identity provider for a different algorithm contract.");
    }
}

static string RequireExternalGrantType(string? value, string settingName) {
    string grantType = RequireExternalText(value, settingName);
    return grantType is "password" or "client_credentials"
        ? grantType
        : throw new InvalidOperationException($"{settingName} must be either 'password' or 'client_credentials'.");
}

static string RequireExternalText(string? value, string settingName)
    => !string.IsNullOrWhiteSpace(value)
        ? value.Trim()
        : throw new InvalidOperationException($"{settingName} must be configured explicitly for publish mode.");

static void ConfigureLocalSymmetricValidation(
    IResourceBuilder<ProjectResource> resource,
    IResourceBuilder<ParameterResource> signingKey) {
    _ = resource
        .WithEnvironment("Authentication__JwtBearer__Authority", string.Empty)
        .WithEnvironment("Authentication__JwtBearer__Issuer", "hexalith-dev")
        .WithEnvironment("Authentication__JwtBearer__Audience", HexalithEventStoreSecurityOptions.DefaultAudience)
        .WithEnvironment("Authentication__JwtBearer__ValidAudiences__0", HexalithEventStoreSecurityOptions.DefaultAudience)
        .WithEnvironment("Authentication__JwtBearer__AllowedAlgorithms__0", "HS256")
        .WithEnvironment("Authentication__JwtBearer__SigningKey", signingKey)
        .WithEnvironment("Authentication__JwtBearer__RequireHttpsMetadata", "false");
}

static void ConfigureLocalTokenIssuer(
    IResourceBuilder<ProjectResource> resource,
    IResourceBuilder<ParameterResource> signingKey,
    IResourceBuilder<ParameterResource> subject) {
    _ = resource
        .WithEnvironment("EventStore__Authentication__Authority", string.Empty)
        .WithEnvironment("EventStore__Authentication__Issuer", "hexalith-dev")
        .WithEnvironment("EventStore__Authentication__Audience", HexalithEventStoreSecurityOptions.DefaultAudience)
        .WithEnvironment("EventStore__Authentication__AllowedAlgorithms__0", "HS256")
        .WithEnvironment("EventStore__Authentication__SigningKey", signingKey)
        .WithEnvironment("EventStore__Authentication__Subject", subject)
        .WithEnvironment("EventStore__Authentication__Tenants__0", "tenant-a")
        .WithEnvironment("EventStore__Authentication__Domains__0", "counter")
        .WithEnvironment("EventStore__Authentication__Permissions__0", "command:submit")
        .WithEnvironment("EventStore__Authentication__Permissions__1", "query:read");

    if (string.Equals(resource.Resource.Name, "eventstore-admin-ui", StringComparison.Ordinal)) {
        _ = resource
            .WithEnvironment("EventStore__Authentication__GlobalAdmin", "true")
            .WithEnvironment("EventStore__Authentication__Permissions__2", "admin:read")
            .WithEnvironment("EventStore__Authentication__Permissions__3", "admin:write");
    }
}

static void ConfigureExternalUiAuthenticationValidation(
    IResourceBuilder<ProjectResource> resource,
    string issuer,
    IReadOnlyList<string> allowedAlgorithms) {
    _ = resource
        .WithEnvironment("EventStore__Authentication__Issuer", issuer)
        .WithEnvironment("EventStore__Authentication__RequireHttpsMetadata", "true");
    for (int index = 0; index < allowedAlgorithms.Count; index++) {
        _ = resource.WithEnvironment(
            $"EventStore__Authentication__AllowedAlgorithms__{index}",
            allowedAlgorithms[index]);
    }
}
