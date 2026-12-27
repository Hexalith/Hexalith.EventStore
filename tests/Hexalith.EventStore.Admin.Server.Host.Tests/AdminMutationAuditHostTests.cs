using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Host.Middleware;
using Hexalith.EventStore.Admin.Server.Models;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Host.Tests;

public sealed class AdminMutationAuditHostTests {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ProductionHost_RealDaprStateStore_PersistsAgreeingBusinessAndAuditState_EndToEnd() {
        await using var factory = new AuditStateHostFactory();
        using HttpClient client = CreateAdminClient(factory);

        AdminClient typed = new(client);
        AdminResult<AdminOperationResult> deferred = await typed.Backups.TriggerBackupAsync(
            "tenant-a", ct: TestContext.Current.CancellationToken);
        deferred.Status.ShouldBe(501);
        deferred.Outcome.ShouldBe(AdminOutcome.Deferred);
        deferred.Fields["capabilityId"].ShouldBe("backup-create");

        // 1. Submit restored-backup admission (persists BOTH admission record + durable audit record in same store).
        string admissionId = UniqueIdHelper.GenerateSortableUniqueStringId();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        RestoredBackupAdmissionRequest admissionRequest = new(
            admissionId,
            "tenant-a",
            "orders",
            "order-1",
            1,
            5,
            "manifest-prod-1",
            now.AddHours(-1),
            now,
            1,
            KeyReferencePolicy.NoKeyReference,
            null,
            null,
            null,
            "host-admin");

        using HttpResponseMessage submitRes = await client.PostAsJsonAsync(
            "/api/v1/admin/backups/admissions",
            admissionRequest,
            TestContext.Current.CancellationToken);

        // DaprBackupCommandService returns DeferredValidation (HTTP 503) while persisting the admission record.
        submitRes.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        string submitAuditId = submitRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string submitOpId = submitRes.Headers.GetValues(AdminAuditHeaders.OperationId).Single();
        submitOpId.ShouldBe(admissionId);

        // Verify persisted business state AND persisted audit record agree directly in state store.
        RestoredBackupAdmissionResult? persistedAdmission = await factory.StateClient.GetStateAsync<RestoredBackupAdmissionResult>(
            "statestore",
            $"admin:restore-admissions:tenant-a:{admissionId}",
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        persistedAdmission.ShouldNotBeNull();
        persistedAdmission.AdmissionId.ShouldBe(admissionId);
        persistedAdmission.State.ShouldBe(RestoredBackupAdmissionState.DeferredValidation);

        AdminAuditRecord? persistedAudit = await factory.StateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            AdminAuditKeys.Record(submitAuditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        persistedAudit.ShouldNotBeNull();
        persistedAudit.Action.ShouldBe(AdminMutationAuditCatalog.BackupsAdmissionSubmit);
        persistedAudit.TenantId.ShouldBe("tenant-a");
        persistedAudit.OperationId.ShouldBe(admissionId);
        persistedAudit.State.ShouldBe(AdminAuditState.Failed);

        for (int i = 0; i < 2; i++)
        {
            AdminResult<AdminAuditDetail> failed = await typed.Audit.GetAuditRecordByOperationAsync(
                admissionId, "tenant-a", TestContext.Current.CancellationToken);
            failed.Status.ShouldBe(200);
            failed.Outcome.ShouldBe(AdminOutcome.Failed);
            failed.AuditId.ShouldBe(submitAuditId);
            failed.Value.ShouldNotBeNull().History.Count.ShouldBe(persistedAudit.History.Count);
        }

        // Follow up with operator decision transition (DeferredValidation -> Quarantined) and verify audit + business state agree.
        using HttpResponseMessage decisionRes = await client.PostAsync(
            $"/api/v1/admin/backups/admissions/tenant-a/{admissionId}/decision?decision=Quarantined",
            content: null,
            TestContext.Current.CancellationToken);
        decisionRes.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        string decisionAuditId = decisionRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        AdminAuditRecord? decisionAudit = await factory.StateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            AdminAuditKeys.Record(decisionAuditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        decisionAudit.ShouldNotBeNull();
        decisionAudit.State.ShouldBe(AdminAuditState.Succeeded);

        AdminResult<AdminAuditDetail> confirmed = await typed.Audit.GetAuditRecordAsync(
            decisionAuditId, "tenant-a", TestContext.Current.CancellationToken);
        confirmed.Outcome.ShouldBe(AdminOutcome.Succeeded);
        confirmed.OperationId.ShouldBe(decisionAudit.OperationId);

        // Verify persisted admission business state updated to Quarantined in agreement with audit.
        RestoredBackupAdmissionResult? updatedAdmission = await factory.StateClient.GetStateAsync<RestoredBackupAdmissionResult>(
            "statestore",
            $"admin:restore-admissions:tenant-a:{admissionId}",
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        updatedAdmission.ShouldNotBeNull();
        updatedAdmission.State.ShouldBe(RestoredBackupAdmissionState.Quarantined);
        updatedAdmission.AuditId.ShouldNotBeNullOrWhiteSpace();

        // 2. Query back via real HTTP Audit API endpoints (list, detail, operation lookup, export).
        PagedResult<AdminAuditSummary>? listPage = await client.GetFromJsonAsync<PagedResult<AdminAuditSummary>>(
            "/api/v1/admin/audit?tenantId=tenant-a",
            JsonOptions,
            TestContext.Current.CancellationToken);
        listPage.ShouldNotBeNull();
        listPage.Items.ShouldContain(item => item.AuditId == submitAuditId);

        AdminAuditDetail? detail = await client.GetFromJsonAsync<AdminAuditDetail>(
            $"/api/v1/admin/audit/{submitAuditId}?tenantId=tenant-a",
            JsonOptions,
            TestContext.Current.CancellationToken);
        detail.ShouldNotBeNull();
        detail.AuditId.ShouldBe(submitAuditId);
        detail.History.Count.ShouldBeGreaterThanOrEqualTo(2);

        AdminAuditDetail? byOp = await client.GetFromJsonAsync<AdminAuditDetail>(
            $"/api/v1/admin/audit/operations/{admissionId}?tenantId=tenant-a",
            JsonOptions,
            TestContext.Current.CancellationToken);
        byOp.ShouldNotBeNull();
        byOp.AuditId.ShouldBe(submitAuditId);

        AdminAuditExportResult? exported = await client.GetFromJsonAsync<AdminAuditExportResult>(
            "/api/v1/admin/audit/export?tenantId=tenant-a",
            JsonOptions,
            TestContext.Current.CancellationToken);
        exported.ShouldNotBeNull();
        exported.Records.ShouldContain(item => item.AuditId == submitAuditId);

        // 3. Trigger consistency check + cancel check -> verify reconciliation advances parent TriggerCheck audit.
        AdminResult<AdminOperationResult> trigger = await typed.Consistency.TriggerCheckAsync(
            "tenant-a", "orders", [ConsistencyCheckType.SequenceContinuity], TestContext.Current.CancellationToken);
        trigger.Status.ShouldBe(202);
        trigger.Outcome.ShouldBe(AdminOutcome.EvidencePending);
        string triggerAuditId = trigger.AuditId.ShouldNotBeNull();
        AdminOperationResult? triggerOp = trigger.Value;
        triggerOp.ShouldNotBeNull().Success.ShouldBeFalse();
        triggerOp.AuditId.ShouldBe(triggerAuditId);

        // Background scan completes against empty stream activity -> run reconciler once and verify Succeeded.
        await WaitForCheckTerminalAsync(factory.StateClient, triggerOp.OperationId);
        AdminAuditReconciliationService reconciler = factory.Services
            .GetServices<Microsoft.Extensions.Hosting.IHostedService>()
            .OfType<AdminAuditReconciliationService>()
            .Single();
        _ = await reconciler.RunSweepOnceAsync(TestContext.Current.CancellationToken);

        AdminAuditRecord? reconciledTrigger = await factory.StateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            AdminAuditKeys.Record(triggerAuditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        reconciledTrigger.ShouldNotBeNull();
        AdminResult<AdminAuditDetail> refreshed = await typed.Audit.GetAuditRecordByOperationAsync(
            trigger.OperationId!, "tenant-a", TestContext.Current.CancellationToken);
        refreshed.Outcome.ShouldBe(AdminOutcome.Succeeded);
        refreshed.AuditId.ShouldBe(triggerAuditId);
        reconciledTrigger.State.ShouldBe(AdminAuditState.Succeeded);
    }

    [Fact]
    public async Task ProductionHost_PersistsBoundedDenialAudits_For401_403_400_And413() {
        await using var factory = new AuditStateHostFactory();

        // 1. 401 Unauthenticated on state-mutating route
        using HttpClient anonClient = factory.CreateClient();
        using HttpResponseMessage res401 = await anonClient.PostAsync(
            "/api/v1/admin/projections/tenant-a/orders/pause",
            content: null,
            TestContext.Current.CancellationToken);
        res401.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // 2. 403 Forbidden (cross-tenant) on state-mutating route
        using HttpClient tenantBClient = factory.CreateClient();
        tenantBClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(
                new Claim("sub", "tenant-b-op"),
                new Claim(AdminClaimTypes.Tenant, "tenant-b"),
                new Claim("eventstore:permission", "command:replay")));
        using HttpResponseMessage res403 = await tenantBClient.PostAsync(
            "/api/v1/admin/projections/tenant-a/orders/pause",
            content: null,
            TestContext.Current.CancellationToken);
        res403.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 3. 400 MVC Model Validation failure on state-mutating route (InvalidModelStateResponseFactory async denial audit)
        using HttpClient adminClient = CreateAdminClient(factory);
        using HttpResponseMessage res400 = await adminClient.PostAsync(
            "/api/v1/admin/dead-letters/tenant-a/retry",
            new StringContent("{\"messageIds\":[]}", Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        res400.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        string body400 = await res400.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body400.ShouldContain(AdminAuditReasonCodes.ValidationFailed);
        body400.ShouldNotContain("messageIds");

        // 4. 413 Payload Too Large on state-mutating route (CreateTenant > 1 MiB)
        string oversized = "{\"tenantId\":\"tenant-a\",\"name\":\"A\",\"description\":\"" + new string('x', (int)AdminRequestSizeLimits.OrdinaryJsonBody + 10) + "\"}";
        const string correlation413 = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        using HttpRequestMessage req413 = new(HttpMethod.Post, "/api/v1/admin/tenants") {
            Content = new StringContent(oversized, Encoding.UTF8, "application/json"),
        };
        req413.Headers.Add(CorrelationIdMiddleware.HeaderName, correlation413);
        using HttpResponseMessage res413 = await adminClient.SendAsync(req413, TestContext.Current.CancellationToken);
        res413.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        res413.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single().ShouldBe(correlation413);

        // Read all denials via platform scope query.
        using HttpClient platformClient = factory.CreateClient();
        platformClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(
                new Claim("sub", "platform-auditor"),
                new Claim("eventstore:permission", "admin:read"),
                new Claim("eventstore:scope", AdminPlatformScopeCatalog.Namespace)));
        using HttpRequestMessage query = new(HttpMethod.Get, "/api/v1/admin/audit?state=Denied");
        query.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        using HttpResponseMessage queryRes = await platformClient.SendAsync(query, TestContext.Current.CancellationToken);
        queryRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        PagedResult<AdminAuditSummary>? denials = await queryRes.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);

        denials.ShouldNotBeNull();
        denials.Items.ShouldContain(d => d.ReasonCode == AdminAuditReasonCodes.Unauthenticated);
        denials.Items.ShouldContain(d => d.ReasonCode == AdminAuditReasonCodes.ForbiddenTenantScope);
        denials.Items.ShouldContain(d => d.ReasonCode == AdminAuditReasonCodes.ValidationFailed
            && d.Action == AdminMutationAuditCatalog.DeadLettersRetry
            && d.TenantId == "tenant-a");
        denials.Items.ShouldContain(d => d.ReasonCode == AdminAuditReasonCodes.PayloadTooLarge && d.CorrelationId == correlation413);
        denials.Items.All(static d => d.TargetIdentity == "[redacted-scope]").ShouldBeTrue();
        denials.Items
            .Where(static d => d.ReasonCode != AdminAuditReasonCodes.ValidationFailed)
            .All(static d => d.TenantId is null)
            .ShouldBeTrue();
    }

    [Fact]
    public async Task ProductionHost_AuditStoreOutage_FailsClosedWith503_AndPersistsZeroBusinessState() {
        await using var factory = new AuditStateHostFactory();
        using HttpClient client = CreateAdminClient(factory);

        factory.StateClient.BeforeWrite = key => {
            if (key.StartsWith("admin:audit:", StringComparison.Ordinal)) {
                throw new TimeoutException("Audit store unavailable.");
            }
        };

        string admissionId = UniqueIdHelper.GenerateSortableUniqueStringId();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        RestoredBackupAdmissionRequest request = new(
            admissionId, "tenant-a", "orders", "order-1", 1, 5, "manifest-outage",
            now.AddHours(-1), now, 1, KeyReferencePolicy.NoKeyReference, null, null, null, "host-admin");

        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/admin/backups/admissions",
            request,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        factory.StateClient.WrittenKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task DevelopmentOpenApiDocument_IncludesAllFourAdminAuditEndpoints() {
        await using var factory = new AuditStateHostFactory();
        using HttpClient client = CreateAdminClient(factory);

        using HttpResponseMessage res = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        res.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement paths = doc.RootElement.GetProperty("paths");

        paths.TryGetProperty("/api/v1/admin/audit", out _).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/admin/audit/{auditId}", out _).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/admin/audit/operations/{operationId}", out _).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/admin/audit/export", out _).ShouldBeTrue();
    }

    private static async Task WaitForCheckTerminalAsync(InMemoryDaprStateClient stateClient, string checkId) {
        DateTime deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline) {
            ConsistencyCheckResult? check = await stateClient.GetStateAsync<ConsistencyCheckResult>(
                "statestore",
                $"admin:consistency:{checkId}",
                consistencyMode: null,
                metadata: null,
                cancellationToken: TestContext.Current.CancellationToken);
            if (check is not null && check.Status is ConsistencyCheckStatus.Completed or ConsistencyCheckStatus.Failed or ConsistencyCheckStatus.Cancelled) {
                return;
            }

            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
    }

    private static HttpClient CreateAdminClient(AuditStateHostFactory factory) {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateToken(
                new Claim("sub", "host-admin"),
                new Claim("global_admin", "true", ClaimValueTypes.Boolean),
                new Claim(AdminClaimTypes.Tenant, "tenant-a")));
        return client;
    }

    private static string CreateToken(params Claim[] claims) {
        var descriptor = new SecurityTokenDescriptor {
            Issuer = "hexalith-dev",
            Audience = "hexalith-eventstore",
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(30),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AuthenticationTestEnvironment.SigningKey)),
                SecurityAlgorithms.HmacSha256Signature),
        };
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityTokenHandler().CreateToken(descriptor));
    }

    private sealed class AuditStateHostFactory : CompatibilityHostFactory {
        public InMemoryDaprStateClient StateClient { get; } = new();

        public IStreamQueryService StreamQueryService { get; } = Substitute.For<IStreamQueryService>();

        protected override void ConfigureWebHost(IWebHostBuilder builder) {
            ArgumentNullException.ThrowIfNull(builder);
            _ = StreamQueryService.GetRecentlyActiveStreamsAsync(
                    Arg.Any<string?>(),
                    Arg.Any<string?>(),
                    Arg.Any<int>(),
                    Arg.Any<CancellationToken>())
                .Returns(new PagedResult<StreamSummary>([], 0, null));

            _ = builder.ConfigureServices(services => {
                _ = services.AddSingleton<DaprClient>(StateClient);
                _ = services.AddSingleton(StreamQueryService);
                _ = services.PostConfigure<AdminServerOptions>(opts => {
                    opts.AuditReconciliationMinAgeSeconds = 0;
                    opts.AuditReconciliationEnabled = false;
                });
            });
        }
    }
}
