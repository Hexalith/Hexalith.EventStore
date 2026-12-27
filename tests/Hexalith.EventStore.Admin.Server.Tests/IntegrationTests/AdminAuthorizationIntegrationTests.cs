using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Contracts.Routing;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;

public class AdminAuthorizationIntegrationTests : IDisposable {
    private readonly AdminTestHost _host;
    private readonly HttpClient _client;

    public AdminAuthorizationIntegrationTests() {
        _host = new AdminTestHost();
        _client = _host.CreateClient();
    }

    [Fact]
    public async Task NoAuth_Returns401() {
        // No claims header → auth handler returns Fail → 401.
        // Route renamed in 48d5126e: the stream list endpoint is now
        // /api/v1/admin/streams/GetRecentlyActiveStreams (was bare /api/v1/admin/streams).
        HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/streams/GetRecentlyActiveStreams");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ReadOnlyRole_GetStreams_NotForbiddenOrUnauthorized() {
        SetClaims(
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim("eventstore:permission", "admin:read"));
        _client.DefaultRequestHeaders.Add("X-Hexalith-Scope", "platform:eventstore-admin");

        HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/streams/GetRecentlyActiveStreams");

        // Authorization should pass (mock service returns null → 200/204, not 401/403)
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ReadOnlyRole_GlobalHealthRequiresExplicitOperationScope(bool includeScope, bool includePermission) {
        SetClaims(includePermission
            ? [new Claim("roles", "irrelevant"), new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)]
            : [new Claim("roles", "irrelevant")]);
        if (includeScope) {
            _client.DefaultRequestHeaders.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        }

        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/health");

        bool allowed = includeScope && includePermission;
        if (allowed) response.IsSuccessStatusCode.ShouldBeTrue();
        else response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _ = _host.GetService<IHealthQueryService>().Received(allowed ? 1 : 0).GetSystemHealthAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GlobalHealth_RejectsTenantScopeBeforeServiceAccess(bool includePlatformScope) {
        SetClaims(new Claim("roles", "irrelevant"), new Claim(AdminClaimTypes.Tenant, "acme"),
            new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        if (includePlatformScope) {
            _client.DefaultRequestHeaders.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        }

        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/health?tenantId=acme");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _ = _host.GetService<IHealthQueryService>().DidNotReceive().GetSystemHealthAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReadOnlyRole_PostProjectionPause_Returns403() {
        SetClaims(
            new Claim("eventstore:permission", "admin:read"),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"));

        HttpResponseMessage response = await _client.PostAsync(
            "/api/v1/admin/projections/tenant-a/proj1/pause",
            null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OperatorRole_PostProjectionPause_NotForbiddenOrUnauthorized() {
        SetClaims(
            new Claim("eventstore:permission", "command:replay"),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"));

        using var content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        HttpResponseMessage response = await _client.PostAsync(
            "/api/v1/admin/projections/tenant-a/proj1/pause",
            content);

        // Authorization should pass (mock service may cause 500 — but NOT 401/403)
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OperatorRole_GetTenants_ReturnsForbidden() {
        SetClaims(
            new Claim("eventstore:permission", "command:replay"),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"));

        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/tenants");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminRole_GetTenants_ReturnsOk() {
        ITenantQueryService tenantQueryService = _host.GetService<ITenantQueryService>();
        IReadOnlyList<TenantSummary> expectedTenants =
        [
            new("tenant-a", "Tenant A", TenantStatusType.Active),
        ];
        _ = tenantQueryService
            .ListTenantsAsync(Arg.Any<CancellationToken>())
            .Returns(expectedTenants);

        SetClaims(
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"));

        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/tenants");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        IReadOnlyList<TenantSummary>? tenants = await response.Content
            .ReadFromJsonAsync<IReadOnlyList<TenantSummary>>();
        tenants.ShouldNotBeNull();
        tenants.Count.ShouldBe(1);
        tenants[0].ShouldBe(expectedTenants[0]);
        _ = tenantQueryService.Received(1).ListTenantsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminRole_PostTenant_ReturnsAccepted() {
        ITenantCommandService tenantCommandService = _host.GetService<ITenantCommandService>();
        _ = tenantCommandService
            .CreateTenantAsync(Arg.Any<CreateTenantRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "01JAXYZ1234567890ABCDEFGH", "Accepted", null));

        SetClaims(
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"));

        var request = new CreateTenantRequest("TENANT-A", "Tenant A", "Test tenant");
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/v1/admin/tenants", request);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _ = tenantCommandService.Received(1).CreateTenantAsync(
            Arg.Is<CreateTenantRequest>(value =>
                value.TenantId == "tenant-a"
                && value.Name == request.Name
                && value.Description == request.Description),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidRole_WrongTenantClaim_Returns403() {
        SetClaims(
            new Claim("eventstore:permission", "command:replay"),
            new Claim(AdminClaimTypes.Tenant, "tenant-b"));

        HttpResponseMessage response = await _client.PostAsync(
            "/api/v1/admin/storage/tenant-a/compact",
            null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdminRole_TenantScopedEndpoint_NotBlockedByTenantFilter() {
        // An admin with an explicit tenant grant may access that tenant's stream.
        SetClaims(
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "any-tenant"));

        HttpResponseMessage response = await _client.GetAsync(
            "/api/v1/admin/streams/any-tenant/domain/agg/timeline");

        // The matching tenant grant admits the request.
        response.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UndocumentedSingularPermissionDoesNotGrantAdminAuthority()
    {
        SetClaims(new Claim("tenant_id", "tenant-a"), new Claim("permission", "admin:read"));
        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/backups?tenantId=tenant-a");

        await AssertDeniedAsync(response, "tenant-a");
        _host.GetService<IBackupQueryService>().ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("?tenantId=tenant-c")]
    [InlineData("?tenantId=tenant-a&tenantId=tenant-a")]
    [InlineData("?tenantId=system")]
    [InlineData("?tenantId=tenant-a&tenant=tenant-b")]
    public async Task DeniedBackupScopeDoesNoReadWork(string scope)
    {
        SetClaims(new Claim("tenants", "tenant-a tenant-b"), new Claim("permissions", "admin:read"));
        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/backups" + scope);

        await AssertDeniedAsync(response, "tenant-a", "tenant-c", "system");
        _host.GetService<IBackupQueryService>().ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task BackupReadReceivesCanonicalSelectedTenant()
    {
        SetClaims(new Claim("tenants", "tenant-a tenant-b"), new Claim("permissions", "admin:read"));

        using HttpResponseMessage response = await _client.GetAsync("/api/v1/admin/backups?tenantId=TENANT-B");

        response.IsSuccessStatusCode.ShouldBeTrue();
        _ = _host.GetService<IBackupQueryService>().Received(1).GetBackupJobsAsync("tenant-b", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("""{"domain":"secret","checkTypes":[]}""")]
    [InlineData("""{"tenantId":"tenant-c","checkTypes":[]}""")]
    [InlineData("""{"tenantId":"tenant-a","TenantId":"tenant-b","checkTypes":[]}""")]
    [InlineData("""{"tenantId":"system","checkTypes":[]}""")]
    public async Task OperatorInvalidBodyScopeDoesNoMutationWork(string json)
    {
        SetClaims(new Claim("tenants", "tenant-a tenant-b"), new Claim("permissions", "command:replay"));
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _client.PostAsync("/api/v1/admin/consistency/checks", content);

        await AssertDeniedAsync(response, "tenant-a", "tenant-c", "secret", "system");
        _host.GetService<IConsistencyCommandService>().ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task OperatorExplicitBodyScopeArrivesCanonical()
    {
        SetClaims(new Claim("tenants", "tenant-a tenant-b"), new Claim("permissions", "command:replay"));
        IConsistencyCommandService commands = _host.GetService<IConsistencyCommandService>();
        _ = commands.TriggerCheckAsync("tenant-b", null, Arg.Any<IReadOnlyList<ConsistencyCheckType>>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "check-1", "Accepted", null));
        using var content = new StringContent("""{"tenantId":"TENANT-B","checkTypes":[0]}""", Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _client.PostAsync("/api/v1/admin/consistency/checks", content);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _ = commands.Received(1).TriggerCheckAsync("tenant-b", null, Arg.Is<IReadOnlyList<ConsistencyCheckType>>(types => types.Count == 1 && types[0] == ConsistencyCheckType.SequenceContinuity), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("/api/v1/admin/backups/export-stream", """{"tenantId":"tenant-a","domain":"private-domain","aggregateId":"private-stream"}""")]
    [InlineData("/api/v1/admin/backups/import-stream?tenantId=tenant-a", "\"private-export\"")]
    [InlineData("/api/v1/admin/backups/crypto-shredding/workflows", """{"identity":{"tenantId":"tenant-a"}}""")]
    public async Task ForgedAdminRoleDoesNotReachBackupMutationOrAuditSeam(string route, string body)
    {
        SetClaims(new Claim(AdminClaimTypes.AdminRole, "Admin"), new Claim("tenants", "tenant-a"),
            new Claim("permissions", "command:replay"));
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _client.PostAsync(route, content);

        await AssertDeniedAsync(response, "tenant-a", "private-domain", "private-stream", "private-export");
        _host.GetService<IBackupCommandService>().ReceivedCalls().ShouldBeEmpty();
        _host.GetService<IBackupQueryService>().ReceivedCalls().ShouldBeEmpty();
        _host.GetService<DaprClient>().ReceivedCalls().ShouldNotContain(call =>
            call.GetMethodInfo().Name.Contains("State", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GlobalAdminRequiresExplicitScopeBeforeOpaqueBackupLookupWithTenantRoute()
    {
        SetClaims(new Claim("global_admin", "true", ClaimValueTypes.Boolean));
        using HttpResponseMessage response = await _client.GetAsync(
            "/api/v1/admin/backups/admissions/SYSTEM/private-id");

        await AssertDeniedAsync(response, "SYSTEM", "private-id");
        _host.GetService<IBackupQueryService>().ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/admin/storage/overview")]
    [InlineData("/api/v1/admin/storage/hot-streams")]
    [InlineData("/api/v1/admin/storage/snapshot-policies")]
    [InlineData("/api/v1/admin/storage/compaction-jobs")]
    public async Task StorageGlobalReads_RequireExplicitPlatformScopeAndAdminReadPermission(string route)
    {
        // Unscoped without header -> 403
        SetClaims(new Claim("roles", "irrelevant"), new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        using (HttpResponseMessage unscoped = await _client.GetAsync(route))
        {
            unscoped.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Mixed platform scope + tenantId -> 403
        _client.DefaultRequestHeaders.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        using (HttpResponseMessage mixed = await _client.GetAsync($"{route}?tenantId=all"))
        {
            mixed.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Missing admin:read permission with platform scope -> 403
        SetClaims(new Claim("roles", "irrelevant"));
        using (HttpResponseMessage noPerm = await _client.GetAsync(route))
        {
            noPerm.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        _host.GetService<IStorageQueryService>().ReceivedCalls().ShouldBeEmpty();

        // Authorized platform scope -> 200 and delegates with null tenant
        SetClaims(new Claim("roles", "irrelevant"), new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        using (HttpResponseMessage authorized = await _client.GetAsync(route))
        {
            authorized.IsSuccessStatusCode.ShouldBeTrue();
        }
    }

    [Theory]
    [InlineData("/api/v1/admin/storage/overview?tenantId=ALL")]
    [InlineData("/api/v1/admin/storage/hot-streams?tenantId=ALL")]
    [InlineData("/api/v1/admin/storage/snapshot-policies?tenantId=ALL")]
    [InlineData("/api/v1/admin/storage/compaction-jobs?tenantId=ALL")]
    public async Task StorageTenantAllReads_AdmitLiteralAllGrantAndDenyForeignTenantGrant(string route)
    {
        // Foreign tenant grant cannot read literal tenant "all"
        SetClaims(new Claim(AdminClaimTypes.Tenant, "tenant-a"), new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        using (HttpResponseMessage denied = await _client.GetAsync(route))
        {
            denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        _host.GetService<IStorageQueryService>().ReceivedCalls().ShouldBeEmpty();

        // Explicit grant for literal tenant "all" succeeds and canonicalizes to "all"
        SetClaims(new Claim(AdminClaimTypes.Tenant, "all"), new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        using (HttpResponseMessage allowed = await _client.GetAsync(route))
        {
            allowed.IsSuccessStatusCode.ShouldBeTrue();
        }
    }

    private static async Task AssertDeniedAsync(HttpResponseMessage response, params string[] protectedValues)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync();
        body.Length.ShouldBeLessThan(512);
        foreach (string value in protectedValues)
        {
            body.ShouldNotContain(value);
        }

        string correlation = response.Headers.GetValues("X-Correlation-ID").ShouldHaveSingleItem();
        Hexalith.EventStore.Contracts.Identity.CorrelationIdGrammar.IsValid(correlation).ShouldBeTrue();
        using JsonDocument document = JsonDocument.Parse(body);
        document.RootElement.GetProperty("correlationId").GetString().ShouldBe(correlation);
        document.RootElement.TryGetProperty("instance", out _).ShouldBeFalse();
    }

    /// <summary>Returns a single safe field error only for unambiguous reserved identifiers.</summary>
    [Theory]
    [InlineData("""{"tenantId":"system","name":"Example"}""", 400, false)]
    [InlineData("""{"TenantId":"SyStEm","name":"Example"}""", 400, false)]
    [InlineData("""{"tenant\u0049d":"s\u0079stem","name":"Example"}""", 400, false)]
    [InlineData("""{"tenantId":"system","name":"Example"}""", 400, true)]
    [InlineData("""{"TenantId":"SyStEm","name":"Example"}""", 400, true)]
    [InlineData("""{"tenantId":"system","TenantId":"systemic","name":"Example"}""", 403, false)]
    [InlineData("""{"tenantId":"system","TenantId":"systemic","name":"Example"}""", 403, true)]
    [InlineData("""{"tenantId":"systemic","tenant\u0049d":"system","name":"Example"}""", 403, false)]
    [InlineData("""{"tenantId":"system ","name":"Example"}""", 403, false)]
    [InlineData("""{"tenantId":"system\n","name":"Example"}""", 403, false)]
    [InlineData("""{"tenantId":"systеm","name":"Example"}""", 403, false)]
    [InlineData("""{"tenantId":"%73ystem","name":"Example"}""", 403, false)]
    public async Task ProvisioningRefusalPrecedesSubmission(string body, int expected, bool unicode)
    {
        SetClaims(new Claim("global_admin", "true", ClaimValueTypes.Boolean));
        Encoding encoding = unicode ? Encoding.Unicode : Encoding.UTF8;
        using var content = new StringContent(body, encoding, "application/json");
        using var response = await _client.PostAsync("/api/v1/admin/tenants", content);

        ((int)response.StatusCode).ShouldBe(expected);
        _host.GetService<ITenantCommandService>().ReceivedCalls().ShouldBeEmpty();
        string json = await response.Content.ReadAsStringAsync();
        json.ShouldNotContain("system", Case.Insensitive);
        if (expected == 400)
        {
            using var problem = JsonDocument.Parse(json);
            problem.RootElement.GetProperty("code").GetString().ShouldBe("tenant-id-reserved");
            problem.RootElement.GetProperty("errors").GetProperty("tenantId")[0].GetString()
                .ShouldBe("This tenant ID cannot be used.");
        }
    }

    /// <summary>Admits valid UTF-16LE neighbor provisioning requests with canonicalized tenant IDs.</summary>
    [Fact]
    public async Task ProvisioningAdmitsValidUtf16Neighbor()
    {
        ITenantCommandService tenantCommandService = _host.GetService<ITenantCommandService>();
        _ = tenantCommandService
            .CreateTenantAsync(Arg.Any<CreateTenantRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-utf16", "Accepted.", null));
        SetClaims(new Claim("global_admin", "true", ClaimValueTypes.Boolean));
        using var content = new StringContent("""{"tenantId":"System-1","name":"Example"}""", Encoding.Unicode, "application/json");
        using var response = await _client.PostAsync("/api/v1/admin/tenants", content);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _ = await tenantCommandService.Received(1).CreateTenantAsync(
            Arg.Is<CreateTenantRequest>(r => r.TenantId == "system-1" && r.Name == "Example"),
            Arg.Any<CancellationToken>());
    }

    private void SetClaims(params Claim[] claims) =>
        _client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header(claims);

    public void Dispose() {
        _client?.Dispose();
        _host?.Dispose();
        GC.SuppressFinalize(this);
    }
}
