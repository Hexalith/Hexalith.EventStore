using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;

/// <summary>
/// Full HTTP pipeline verification for deferred Admin endpoints:
/// 401/403/400 precedence before 501, exact typed 501 wire shape with ULID correlation,
/// and zero downstream service invocations.
/// </summary>
public class AdminDeferredOperationsHostTests {
    public static TheoryData<string, string, string?, string, string, string> AlwaysDeferredRoutes => new() {
        { "/api/v1/admin/backups/tenant-a", "Admin", null, DeferredCapabilityCatalog.BackupCreate, "NFR15", "7.22" },
        { "/api/v1/admin/backups/backup-123/validate?tenantId=tenant-a", "Admin", null, DeferredCapabilityCatalog.BackupValidate, "NFR15", "7.22" },
        { "/api/v1/admin/backups/backup-123/restore?tenantId=tenant-a", "Admin", null, DeferredCapabilityCatalog.BackupRestore, "NFR15", "7.22" },
        { "/api/v1/admin/backups/import-stream?tenantId=tenant-a", "Admin", "\"{}\"", DeferredCapabilityCatalog.StreamImport, "NFR15", "7.22" },
        { "/api/v1/admin/storage/tenant-a/compact", "Operator", null, DeferredCapabilityCatalog.CompactionTrigger, "NFR15 / BACKLOG-COMPACTION", "BACKLOG-COMPACTION" },
    };

    [Theory]
    [MemberData(nameof(AlwaysDeferredRoutes))]
    public async Task DeferredRoutes_AuthorizedValidRequest_ReturnsTyped501WithoutCallingServices(
        string route,
        string role,
        string? jsonBody,
        string expectedCapabilityId,
        string expectedArtifact,
        string expectedStory) {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = CreateRequest(HttpMethod.Post, route, role, "tenant-a", jsonBody);

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        string headerCorrelation = response.Headers.GetValues("X-Correlation-ID").Single();
        MessageIdGrammar.IsValid(headerCorrelation, 2).ShouldBeTrue();

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement root = doc.RootElement;
        root.GetProperty("type").GetString().ShouldBe(AdminDeferredOperationProblem.TypeUri);
        root.GetProperty("title").GetString().ShouldBe(AdminDeferredOperationProblem.DefaultTitle);
        root.GetProperty("status").GetInt32().ShouldBe(501);
        root.GetProperty("detail").GetString().ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        root.GetProperty("correlationId").GetString().ShouldBe(headerCorrelation);
        root.GetProperty("reasonCode").GetString().ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
        root.GetProperty("capabilityId").GetString().ShouldBe(expectedCapabilityId);
        root.GetProperty("trackingArtifact").GetString().ShouldBe(expectedArtifact);
        root.GetProperty("trackingStory").GetString().ShouldBe(expectedStory);

        AssertZeroDownstreamCalls(host);
    }

    [Theory]
    [MemberData(nameof(AlwaysDeferredRoutes))]
    public async Task DeferredRoutes_Unauthenticated_Returns401Before501(
        string route,
        string role,
        string? jsonBody,
        string expectedCapabilityId,
        string expectedArtifact,
        string expectedStory) {
        _ = (role, expectedCapabilityId, expectedArtifact, expectedStory);
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, route);
        if (jsonBody is not null) {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        AssertZeroDownstreamCalls(host);
    }

    [Theory]
    [InlineData("/api/v1/admin/backups/tenant-a", "ReadOnly", null)]
    [InlineData("/api/v1/admin/backups/tenant-a", "Operator", null)]
    [InlineData("/api/v1/admin/backups/backup-123/validate?tenantId=tenant-a", "Operator", null)]
    [InlineData("/api/v1/admin/backups/backup-123/restore?tenantId=tenant-a", "Operator", null)]
    [InlineData("/api/v1/admin/backups/import-stream?tenantId=tenant-a", "Operator", "\"{}\"")]
    [InlineData("/api/v1/admin/storage/tenant-a/compact", "ReadOnly", null)]
    public async Task DeferredRoutes_UnderPrivileged_Returns403Before501(string route, string role, string? jsonBody) {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = CreateRequest(HttpMethod.Post, route, role, "tenant-a", jsonBody);

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        AssertZeroDownstreamCalls(host);
    }

    [Theory]
    [InlineData("/api/v1/admin/backups/system", "Admin", null)]
    [InlineData("/api/v1/admin/backups/backup-123/validate", "Admin", null)]
    [InlineData("/api/v1/admin/backups/backup-123/validate?tenantId=system", "Admin", null)]
    [InlineData("/api/v1/admin/backups/backup-123/restore", "Admin", null)]
    [InlineData("/api/v1/admin/backups/backup-123/restore?tenantId=system", "Admin", null)]
    [InlineData("/api/v1/admin/backups/import-stream?tenantId=system", "Admin", "\"{}\"")]
    [InlineData("/api/v1/admin/storage/system/compact", "Operator", null)]
    [InlineData("/api/v1/admin/storage/tenant-other/compact", "Operator", null)]
    public async Task DeferredRoutes_ReservedMissingOrCrossTenant_Returns403Before501(string route, string role, string? jsonBody) {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = CreateRequest(HttpMethod.Post, route, role, "tenant-a", jsonBody);

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        string body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain("Unavailable in this release.");
        AssertZeroDownstreamCalls(host);
    }

    [Fact]
    public async Task DeferredRoutes_MalformedInputs_Return400Before501WithoutEchoingInput() {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();

        string sentinelDescription = "SECRET_DESCRIPTION_" + new string('x', 260);
        using (HttpRequestMessage req = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/admin/backups/tenant-a?description={Uri.EscapeDataString(sentinelDescription)}",
            "Admin",
            "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(req);
            res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            string body = await res.Content.ReadAsStringAsync();
            body.ShouldNotContain("SECRET_DESCRIPTION_");
            body.ShouldNotContain("Unavailable in this release.");
        }

        string sentinelBackupId = "BAD_ID$" + new string('z', 140);
        using (HttpRequestMessage req = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/admin/backups/{Uri.EscapeDataString(sentinelBackupId)}/validate?tenantId=tenant-a",
            "Admin",
            "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(req);
            res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            string body = await res.Content.ReadAsStringAsync();
            body.ShouldNotContain("BAD_ID$");
        }

        string sentinelDomain = "BAD$DOMAIN";
        using (HttpRequestMessage req = CreateRequest(
            HttpMethod.Post,
            $"/api/v1/admin/storage/tenant-a/compact?domain={Uri.EscapeDataString(sentinelDomain)}",
            "Operator",
            "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(req);
            res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            string body = await res.Content.ReadAsStringAsync();
            body.ShouldNotContain("BAD$DOMAIN");
        }

        using (HttpRequestMessage req = CreateRequest(
            HttpMethod.Post,
            "/api/v1/admin/backups/import-stream?tenantId=tenant-a",
            "Admin",
            "tenant-a",
            "\"   \"")) {
            using HttpResponseMessage res = await client.SendAsync(req);
            res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        AssertZeroDownstreamCalls(host);
    }

    [Theory]
    [InlineData("POST", "/api/v1/admin/backups/backup-123/restore?tenantId=tenant-a&pointInTime=SENTINEL_BAD_PIT", "Admin", null, "SENTINEL_BAD_PIT")]
    [InlineData("POST", "/api/v1/admin/backups/backup-123/restore?tenantId=tenant-a&dryRun=SENTINEL_BAD_DRYRUN", "Admin", null, "SENTINEL_BAD_DRYRUN")]
    [InlineData("POST", "/api/v1/admin/backups/tenant-a?includeSnapshots=SENTINEL_BAD_SNAP", "Admin", null, "SENTINEL_BAD_SNAP")]
    [InlineData("GET", "/api/v1/admin/health/dapr/history?from=SENTINEL_BAD_FROM", "ReadOnly", null, "SENTINEL_BAD_FROM")]
    [InlineData("POST", "/api/v1/admin/backups/import-stream?tenantId=tenant-a", "Admin", "{\"broken\":\"SENTINEL_BAD_JSON\"", "SENTINEL_BAD_JSON")]
    [InlineData("POST", "/api/v1/admin/backups/import-stream?tenantId=tenant-a", "Admin", "", "SENTINEL_EMPTY_BODY")]
    [InlineData("POST", "/api/v1/admin/backups/import-stream?tenantId=tenant-a", "Admin", "\"   \"", "SENTINEL_BLANK_BODY")]
    public async Task DeferredRoutes_ModelBindingAndInvalidJson_ReturnSupportSafe400WithUlidCorrelationAndNoEcho(
        string httpMethod,
        string route,
        string role,
        string? rawJsonBody,
        string sentinel) {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = CreateRequest(new HttpMethod(httpMethod), route, role, "tenant-a", rawJsonBody);

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        string headerCorrelation = response.Headers.GetValues("X-Correlation-ID").Single();
        MessageIdGrammar.IsValid(headerCorrelation, 2).ShouldBeTrue();

        string body = await response.Content.ReadAsStringAsync();
        body.ShouldNotContain(sentinel);
        body.ShouldNotContain("Unavailable in this release.");

        using JsonDocument doc = JsonDocument.Parse(body);
        JsonElement root = doc.RootElement;
        root.GetProperty("status").GetInt32().ShouldBe(400);
        root.GetProperty("correlationId").GetString().ShouldBe(headerCorrelation);
        root.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();

        AssertZeroDownstreamCalls(host);
        host.GetService<IHealthQueryService>().ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task EnabledHealthHistory_WithPlatformReadScope_ReturnsTimeline() {
        using AdminTestHost host = new();
        IHealthQueryService service = host.GetService<IHealthQueryService>();
        _ = service.GetComponentHealthHistoryAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(DaprComponentHealthTimeline.Empty);
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = CreateRequest(HttpMethod.Get, "/api/v1/admin/health/dapr/history", "ReadOnly", "tenant-a");
        using HttpResponseMessage response = await client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        service.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public async Task DisabledHealthHistory_EnforcesAuthAndValidationBefore501() {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        _ = builder.Services.AddAdminApi(builder.Configuration);
        _ = builder.Services.AddAuthentication(AdminTestBearer.Scheme).AddJwtBearer(AdminTestBearer.Configure);
        _ = builder.Services.AddAuthorization(options => options.AddPolicy("EventStoreHuman", policy =>
            policy.AddAuthenticationSchemes(AdminTestBearer.Scheme).RequireAuthenticatedUser()));
        _ = builder.Services.AddControllers().AddApplicationPart(typeof(AdminHealthController).Assembly);
        IHealthQueryService healthService = Substitute.For<IHealthQueryService>();
        _ = builder.Services.AddSingleton(healthService);
        DaprClient dapr = Substitute.For<DaprClient>();
        IHttpClientFactory http = Substitute.For<IHttpClientFactory>();
        _ = builder.Services.AddSingleton(dapr);
        _ = builder.Services.AddSingleton(http);
        _ = builder.Services.AddSingleton(Options.Create(new AdminServerOptions { HealthHistoryEnabled = false }));
        _ = builder.WebHost.UseTestServer();

        await using WebApplication app = builder.Build();
        _ = app.UseAuthentication();
        _ = app.UseAuthorization();
        _ = app.MapControllers();
        await app.StartAsync();

        using HttpClient client = app.GetTestClient();

        // 1. Unauthenticated -> 401 before 501
        using (HttpResponseMessage unauth = await client.GetAsync("/api/v1/admin/health/dapr/history")) {
            unauth.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        foreach (string conflict in new[] { "missing", "permission", "duplicate", "wrong", "header", "?tenant=tenant-a", "?tenantId=tenant-a" }) {
            string query = conflict.StartsWith('?') ? conflict : string.Empty;
            using HttpRequestMessage denied = CreateRequest(HttpMethod.Get, "/api/v1/admin/health/dapr/history" + query,
                conflict == "permission" ? "Operator" : "ReadOnly", "tenant-a");
            if (conflict is "missing" or "wrong") {
                _ = denied.Headers.Remove("X-Hexalith-Scope");
            }

            if (conflict is "duplicate" or "wrong") {
                denied.Headers.Add("X-Hexalith-Scope", "platform:other");
            }

            if (conflict == "header") {
                denied.Headers.Add("X-Hexalith-Tenant", "tenant-a");
            }

            using HttpResponseMessage response = await client.SendAsync(denied);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, conflict);
            (await response.Content.ReadAsStringAsync()).ShouldNotContain("health-history-disabled");
        }

        foreach (string query in new[] { "from=", "to=%20", "from=2026-01-01&from=SENTINEL", "to=2026-01-02&to=SENTINEL" }) {
            using HttpRequestMessage invalid = CreateRequest(HttpMethod.Get, "/api/v1/admin/health/dapr/history?" + query, "ReadOnly", "tenant-a");
            using HttpResponseMessage response = await client.SendAsync(invalid);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            string body = await response.Content.ReadAsStringAsync();
            body.ShouldNotContain("SENTINEL");
            body.ShouldNotContain("health-history-disabled");
        }

        // 2. >7d range -> 400 before 501
        DateTimeOffset now = DateTimeOffset.UtcNow;
        using (HttpRequestMessage invalidRange = CreateRequest(
            HttpMethod.Get,
            $"/api/v1/admin/health/dapr/history?from={Uri.EscapeDataString(now.AddDays(-10).ToString("O"))}&to={Uri.EscapeDataString(now.ToString("O"))}",
            "ReadOnly",
            "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(invalidRange);
            res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        // 2b. Whitespace-only, invalid-character, and 129-char component filters -> safe 400 before 501
        foreach (string componentQuery in new[] {
            string.Empty,
            "%20%20",
            Uri.EscapeDataString("bad$comp"),
            new string('a', 129),
        }) {
            using HttpRequestMessage invalidComponent = CreateRequest(
                HttpMethod.Get,
                $"/api/v1/admin/health/dapr/history?component={componentQuery}",
                "ReadOnly",
                "tenant-a");
            using HttpResponseMessage res = await client.SendAsync(invalidComponent);
            res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            string body = await res.Content.ReadAsStringAsync();
            body.ShouldNotContain("bad$comp");
            body.ShouldNotContain(new string('a', 129));
            body.ShouldNotContain("Unavailable in this release.");
            using JsonDocument problemDoc = JsonDocument.Parse(body);
            MessageIdGrammar.IsValid(problemDoc.RootElement.GetProperty("correlationId").GetString(), 2).ShouldBeTrue();
        }

        // 3. Valid authorized request -> typed 501 with health-history-disabled
        using (HttpRequestMessage valid = CreateRequest(
            HttpMethod.Get,
            "/api/v1/admin/health/dapr/history",
            "ReadOnly",
            "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(valid);
            res.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
            res.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
            using JsonDocument doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            JsonElement root = doc.RootElement;
            root.GetProperty("type").GetString().ShouldBe(AdminDeferredOperationProblem.TypeUri);
            root.GetProperty("detail").GetString().ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
            root.GetProperty("reasonCode").GetString().ShouldBe(AdminDeferredOperationProblem.ReasonCodeHealthHistoryDisabled);
            root.GetProperty("capabilityId").GetString().ShouldBe(DeferredCapabilityCatalog.HealthHistory);
            root.GetProperty("trackingArtifact").GetString().ShouldBe("FR34 / NFR15");
            root.GetProperty("trackingStory").GetString().ShouldBe("7.19");
            MessageIdGrammar.IsValid(root.GetProperty("correlationId").GetString(), 2).ShouldBeTrue();
        }

        dapr.ReceivedCalls().ShouldBeEmpty();
        http.ReceivedCalls().ShouldBeEmpty();
        _ = await healthService.DidNotReceiveWithAnyArgs().GetComponentHealthHistoryAsync(default, default, default, default);
    }

    [Fact]
    public async Task DeferredRoutes_WhitespaceAndDuplicateOptionalQueryParams_Return400Before501() {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();

        string spaces257 = Uri.EscapeDataString(new string(' ', 257));
        (string Route, string Role)[] invalidCases = [
            ("/api/v1/admin/backups/tenant-a?includeSnapshots=true&includeSnapshots=SENTINEL", "Admin"),
            ("/api/v1/admin/backups/tenant-a?includeSnapshots=", "Admin"),
            ("/api/v1/admin/backups/bk/restore?tenantId=tenant-a&pointInTime=%20", "Admin"),
            ("/api/v1/admin/backups/bk/restore?tenantId=tenant-a&pointInTime=2025-01-01&pointInTime=SENTINEL", "Admin"),
            ("/api/v1/admin/backups/bk/restore?tenantId=tenant-a&dryRun=", "Admin"),
            ("/api/v1/admin/backups/bk/restore?tenantId=tenant-a&dryRun=true&dryRun=SENTINEL", "Admin"),
            ($"/api/v1/admin/backups/tenant-a?description={spaces257}", "Admin"),
            ("/api/v1/admin/backups/tenant-a?description=", "Admin"),
            ("/api/v1/admin/backups/tenant-a?description=a&description=b", "Admin"),
            ("/api/v1/admin/storage/tenant-a/compact?domain=", "Operator"),
            ("/api/v1/admin/storage/tenant-a/compact?domain=%20%20", "Operator"),
            ("/api/v1/admin/storage/tenant-a/compact?domain=a&domain=b", "Operator"),
        ];

        foreach ((string route, string role) in invalidCases) {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Post, route, role, "tenant-a");
            using HttpResponseMessage response = await client.SendAsync(request);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, $"Expected 400 for {route}");
            string body = await response.Content.ReadAsStringAsync();
            body.ShouldNotContain("SENTINEL");
            body.ShouldNotContain("Unavailable in this release.");
            using JsonDocument doc = JsonDocument.Parse(body);
            MessageIdGrammar.IsValid(doc.RootElement.GetProperty("correlationId").GetString(), 2).ShouldBeTrue();
        }

        AssertZeroDownstreamCalls(host);
    }

    [Fact]
    public async Task DeferredRoutes_NonUlidInboundCorrelationId_IsReplacedWithValidUlidOn501() {
        using AdminTestHost host = new();
        using HttpClient client = host.CreateClient();
        using HttpRequestMessage request = CreateRequest(
            HttpMethod.Post,
            "/api/v1/admin/backups/tenant-a",
            "Admin",
            "tenant-a");
        request.Headers.Add("X-Correlation-ID", "request-123");

        using HttpResponseMessage response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        string headerCorrelation = response.Headers.GetValues("X-Correlation-ID").Single();
        headerCorrelation.ShouldNotBe("request-123");
        MessageIdGrammar.IsValid(headerCorrelation, 2).ShouldBeTrue();
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("correlationId").GetString().ShouldBe(headerCorrelation);
    }

    [Fact]
    public async Task CoHostedNonDeferredController_PreservesDefaultValidationProblemDetails() {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        _ = builder.Services.AddAdminApi(builder.Configuration);
        _ = builder.Services.AddAuthentication(AdminTestBearer.Scheme).AddJwtBearer(AdminTestBearer.Configure);
        _ = builder.Services.AddAuthorization(options => options.AddPolicy("EventStoreHuman", policy =>
            policy.AddAuthenticationSchemes(AdminTestBearer.Scheme).RequireAuthenticatedUser()));
        _ = builder.Services.AddControllers()
            .AddApplicationPart(typeof(AdminBackupsController).Assembly)
            .ConfigureApplicationPartManager(manager => manager.FeatureProviders.Add(new CoHostedValidationFeatureProvider()));
        _ = builder.Services.AddSingleton(Substitute.For<DaprClient>());
        _ = builder.Services.AddSingleton(Substitute.For<IBackupQueryService>());
        _ = builder.Services.AddSingleton(Substitute.For<IBackupCommandService>());
        _ = builder.WebHost.UseTestServer();

        await using WebApplication app = builder.Build();
        _ = app.UseAuthentication();
        _ = app.UseAuthorization();
        _ = app.MapControllers();
        await app.StartAsync();

        using HttpClient client = app.GetTestClient();

        // Co-hosted non-deferred controller retains default ValidationProblemDetails with field errors
        using (HttpResponseMessage response = await client.GetAsync("/api/test/cohosted/echo?count=not-a-number")) {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            doc.RootElement.TryGetProperty("errors", out JsonElement errors).ShouldBeTrue();
            errors.TryGetProperty("count", out _).ShouldBeTrue();
        }

        // Deferred endpoint still uses support-safe 400 without echoing caller input
        using (HttpRequestMessage deferredRequest = CreateRequest(
            HttpMethod.Post,
            "/api/v1/admin/backups/tenant-a?includeSnapshots=SENTINEL_BAD_BOOL",
            "Admin",
            "tenant-a")) {
            using HttpResponseMessage deferredResponse = await client.SendAsync(deferredRequest);
            deferredResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            string body = await deferredResponse.Content.ReadAsStringAsync();
            body.ShouldNotContain("SENTINEL_BAD_BOOL");
            using JsonDocument doc = JsonDocument.Parse(body);
            doc.RootElement.TryGetProperty("errors", out _).ShouldBeFalse();
            MessageIdGrammar.IsValid(doc.RootElement.GetProperty("correlationId").GetString(), 2).ShouldBeTrue();
        }
    }

    [Theory]
    [InlineData("/api/v1/admin/backups")]
    [InlineData("/api/v1/admin/storage/compaction-jobs")]
    public async Task HistoryReads_RequireExplicitTenantAndReturn200WhenScoped(string baseRoute) {
        using AdminTestHost host = new();
        _ = host.GetService<IBackupQueryService>()
            .GetBackupJobsAsync("tenant-a", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BackupJob>>([]));
        _ = host.GetService<IStorageQueryService>()
            .GetCompactionJobsAsync("tenant-a", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CompactionJob>>([]));
        using HttpClient client = host.CreateClient();

        // Unscoped history read -> 403 Forbidden
        using (HttpRequestMessage unscoped = CreateRequest(HttpMethod.Get, baseRoute, "ReadOnly", "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(unscoped);
            res.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // Tenant-scoped history read -> 200 OK
        using (HttpRequestMessage scoped = CreateRequest(HttpMethod.Get, $"{baseRoute}?tenantId=tenant-a", "ReadOnly", "tenant-a")) {
            using HttpResponseMessage res = await client.SendAsync(scoped);
            res.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public void AlwaysDeferredControllerActions_Advertise501And400AndNever200Or202() {
        (Type Controller, string Action)[] deferredActions = [
            (typeof(AdminBackupsController), nameof(AdminBackupsController.TriggerBackup)),
            (typeof(AdminBackupsController), nameof(AdminBackupsController.ValidateBackup)),
            (typeof(AdminBackupsController), nameof(AdminBackupsController.TriggerRestore)),
            (typeof(AdminBackupsController), nameof(AdminBackupsController.ImportStream)),
            (typeof(AdminStorageController), nameof(AdminStorageController.TriggerCompaction)),
        ];

        deferredActions.Length.ShouldBe(DeferredCapabilityCatalog.AlwaysDeferredServerEndpoints.Count);

        foreach ((Type controller, string actionName) in deferredActions) {
            System.Reflection.MethodInfo method = controller.GetMethod(actionName).ShouldNotBeNull();
            ProducesResponseTypeAttribute[] attrs = method
                .GetCustomAttributes(typeof(ProducesResponseTypeAttribute), inherit: true)
                .Cast<ProducesResponseTypeAttribute>()
                .ToArray();

            attrs.Any(a => a.StatusCode == StatusCodes.Status501NotImplemented).ShouldBeTrue($"{controller.Name}.{actionName} must advertise 501");
            attrs.Any(a => a.StatusCode == StatusCodes.Status400BadRequest).ShouldBeTrue($"{controller.Name}.{actionName} must advertise 400");
            attrs.Any(a => a.StatusCode is StatusCodes.Status200OK or StatusCodes.Status202Accepted).ShouldBeFalse($"{controller.Name}.{actionName} must not advertise 200/202");
        }
    }

    [Fact]
    public void DeferredCapabilityCatalog_ServerRoutesAndVerbs_MatchInstalledControllerEndpoints() {
        using AdminTestHost host = new();
        EndpointDataSource dataSource = host.GetService<EndpointDataSource>();
        Dictionary<string, RouteEndpoint> endpointsByAction = dataSource.Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (Endpoint: e, Descriptor: e.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(pair => pair.Descriptor is not null)
            .ToDictionary(
                pair => $"{pair.Descriptor!.ControllerTypeInfo.Name}.{pair.Descriptor.MethodInfo.Name}",
                pair => pair.Endpoint,
                StringComparer.Ordinal);

        foreach (DeferredCapabilityEntry entry in DeferredCapabilityCatalog.Entries) {
            if (entry.ControllerAction is null) {
                continue;
            }

            endpointsByAction.ShouldContainKey(entry.ControllerAction);
            RouteEndpoint endpoint = endpointsByAction[entry.ControllerAction];
            string[] verbs = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods.ToArray() ?? [];
            verbs.ShouldBe([entry.HttpMethod!], entry.ControllerAction);

            string normalizedPattern = "/" + string.Join(
                '/',
                endpoint.RoutePattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(part => part switch {
                    Microsoft.AspNetCore.Routing.Patterns.RoutePatternLiteralPart literal => literal.Content,
                    Microsoft.AspNetCore.Routing.Patterns.RoutePatternParameterPart parameter => "{" + parameter.Name + "}",
                    _ => string.Empty,
                }))));
            normalizedPattern.ShouldBe(entry.ServerRoute, entry.ControllerAction);
        }
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string route,
        string role,
        string tenant,
        string? jsonBody = null) {
        HttpRequestMessage request = new(method, route);
        Claim[] claims = role switch {
            "Admin" => [
                new Claim("global_admin", "true", ClaimValueTypes.Boolean),
                new Claim(AdminClaimTypes.Tenant, tenant),
            ],
            "Operator" => [
                new Claim("eventstore:permission", "command:replay"),
                new Claim(AdminClaimTypes.Tenant, tenant),
            ],
            _ => [
                new Claim("eventstore:permission", "admin:read"),
                new Claim(AdminClaimTypes.Tenant, tenant),
            ],
        };
        request.Headers.Authorization = AdminTestBearer.Header(claims);
        if (route?.StartsWith("/api/v1/admin/health/dapr/history", StringComparison.Ordinal) == true) {
            request.Headers.Add("X-Hexalith-Scope", "platform:eventstore-admin");
        }
        if (jsonBody is not null) {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        return request;
    }

    private static void AssertZeroDownstreamCalls(AdminTestHost host) {
        // DAPR owns the audit/admission state writes and job side effects. HTTP covers sidecar and provider calls.
        host.GetService<DaprClient>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IHttpClientFactory>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IDaprInfrastructureQueryService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IBackupCommandService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IBackupQueryService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IStorageCommandService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IStorageQueryService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IHealthQueryService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IStreamQueryService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IProjectionCommandService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<ITenantCommandService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IDeadLetterCommandService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IConsistencyCommandService>().ReceivedCalls().ShouldBeEmpty();
    }
}
