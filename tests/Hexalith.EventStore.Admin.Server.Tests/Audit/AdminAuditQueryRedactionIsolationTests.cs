using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.Audit;

public sealed class AdminAuditQueryRedactionIsolationTests {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Both list and export validate the complete partition before accessing any shared primary.</summary>
    [Fact]
    public async Task ForeignIndexEntryFailsClosedWithoutDetailReadsAsync() {
        using var host = new AdminTestHost();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean), new Claim(AdminClaimTypes.Tenant, "tenant-a"),
        ]);
        var ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var entry = new AdminAuditIndexEntry("local", "operation", AdminMutationAuditCatalog.ProjectionsPause,
            AdminAuditState.Succeeded, "tenant-a", now, now.AddDays(30));
        await host.AuditStateClient.SaveStateAsync("statestore", AdminAuditKeys.TenantIndex("tenant-a"),
            new AdminAuditIndexDocument(1, [entry, entry with { TenantId = "tenant-b", AuditId = "foreign" }]), null, null, ct);
        foreach (string route in new[] { "audit", "audit/export" }) {
            using var response = await client.GetAsync($"/api/v1/admin/{route}?tenantId=tenant-a", ct);
            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            host.AuditStateClient.ReadKeys.ShouldNotContain(key => key.StartsWith("admin:audit:v1:record:", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task QueryAndExport_ProvideStableOrdering_OpaqueCursorPagination_AndAllFilters() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 10, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => {
            opts.MaxAuditPageSize = 50;
            opts.MaxAuditExportRecords = 3;
        });

        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-p", "Paused", null));
        _ = host.GetService<IProjectionCommandService>()
            .ResumeProjectionAsync("tenant-a", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-r", "Resumed", null));

        using HttpClient adminClient = host.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
        ]);

        List<string> createdAuditIds = [];
        // Create 5 records: 2 share the exact same timestamp to test AuditId DESC tiebreaker.
        for (int i = 0; i < 5; i++) {
            if (i != 2) {
                clock.Advance(TimeSpan.FromSeconds(10));
            }

            string route = i % 2 == 0
                ? $"/api/v1/admin/projections/tenant-a/view-{i}/pause"
                : $"/api/v1/admin/projections/tenant-a/view-{i}/resume";
            using HttpResponseMessage res = await adminClient.PostAsync(route, null, TestContext.Current.CancellationToken);
            res.StatusCode.ShouldBe(HttpStatusCode.OK);
            createdAuditIds.Add(res.Headers.GetValues(AdminAuditHeaders.AuditId).Single());
        }

        // Page through with count=2 using opaque continuation cursor.
        List<AdminAuditSummary> collected = [];
        string? cursor = null;
        int pages = 0;
        do {
            string url = cursor is null
                ? "/api/v1/admin/audit?tenantId=tenant-a&count=2"
                : $"/api/v1/admin/audit?tenantId=tenant-a&count=2&cursor={Uri.EscapeDataString(cursor)}";
            using HttpResponseMessage pageRes = await adminClient.GetAsync(url, TestContext.Current.CancellationToken);
            pageRes.StatusCode.ShouldBe(HttpStatusCode.OK);
            pageRes.Headers.CacheControl?.NoStore.ShouldBeTrue();
            PagedResult<AdminAuditSummary>? page = await pageRes.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);
            page.ShouldNotBeNull();
            page.TotalCount.ShouldBe(5);
            collected.AddRange(page.Items);
            cursor = page.ContinuationToken;
            pages++;
        } while (cursor is not null && pages < 10);

        pages.ShouldBe(3);
        collected.Count.ShouldBe(5);
        collected.Select(static s => s.AuditId).Distinct(StringComparer.Ordinal).Count().ShouldBe(5);

        // Verify strict monotonic ordering: (RequestedAtUtc DESC, AuditId DESC).
        for (int i = 1; i < collected.Count; i++) {
            AdminAuditSummary prev = collected[i - 1];
            AdminAuditSummary curr = collected[i];
            int cmp = prev.RequestedAtUtc.CompareTo(curr.RequestedAtUtc);
            if (cmp == 0) {
                string.CompareOrdinal(prev.AuditId, curr.AuditId).ShouldBeGreaterThan(0);
            }
            else {
                cmp.ShouldBeGreaterThan(0);
            }
        }

        // Verify action + actor + correlation + time-range filters.
        AdminAuditSummary target = collected[0];
        string filteredUrl = $"/api/v1/admin/audit?tenantId=tenant-a"
            + $"&action={Uri.EscapeDataString(target.Action)}"
            + $"&state={target.State}"
            + $"&actorSubject={Uri.EscapeDataString(target.ActorSubject)}"
            + $"&correlationId={Uri.EscapeDataString(target.CorrelationId)}"
            + $"&operationId={Uri.EscapeDataString(target.OperationId)}"
            + $"&fromUtc={Uri.EscapeDataString(target.RequestedAtUtc.AddSeconds(-1).ToString("O"))}"
            + $"&toUtc={Uri.EscapeDataString(target.RequestedAtUtc.AddSeconds(1).ToString("O"))}";
        using HttpResponseMessage filteredRes = await adminClient.GetAsync(filteredUrl, TestContext.Current.CancellationToken);
        filteredRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        PagedResult<AdminAuditSummary>? filteredPage = await filteredRes.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);
        filteredPage!.Items.ShouldHaveSingleItem().AuditId.ShouldBe(target.AuditId);

        // Verify bounded export enforces MaxAuditExportRecords=3 with Truncated=true.
        using HttpResponseMessage exportRes = await adminClient.GetAsync("/api/v1/admin/audit/export?tenantId=tenant-a&count=100", TestContext.Current.CancellationToken);
        exportRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        exportRes.Headers.CacheControl?.NoStore.ShouldBeTrue();
        AdminAuditExportResult? export = await exportRes.Content.ReadFromJsonAsync<AdminAuditExportResult>(JsonOptions, TestContext.Current.CancellationToken);
        export.ShouldNotBeNull();
        export.Format.ShouldBe("JSON");
        export.Count.ShouldBe(3);
        export.Truncated.ShouldBeTrue();
        export.Records.Count.ShouldBe(3);
        export.Records.All(static r => r.History.Count >= 2).ShouldBeTrue();
    }

    [Fact]
    public async Task TenantIsolation_PreAccessPartitioning_LiteralAllDisjointness_AndPlatformScope() {
        using var host = new AdminTestHost();
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-p", "Paused", null));
        _ = host.GetService<IConsistencyCommandService>()
            .CancelCheckAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "chk-global", "Cancelled", null));

        using HttpClient globalAdmin = host.CreateClient();
        globalAdmin.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim(AdminClaimTypes.Tenant, "tenant-b"),
            new Claim(AdminClaimTypes.Tenant, "all"),
        ]);

        HttpResponseMessage resA = await globalAdmin.PostAsync("/api/v1/admin/projections/tenant-a/v1/pause", null, TestContext.Current.CancellationToken);
        HttpResponseMessage resB = await globalAdmin.PostAsync("/api/v1/admin/projections/tenant-b/v1/pause", null, TestContext.Current.CancellationToken);
        HttpResponseMessage resAll = await globalAdmin.PostAsync("/api/v1/admin/projections/all/v1/pause", null, TestContext.Current.CancellationToken);
        HttpResponseMessage resGlobal = await globalAdmin.PostAsync("/api/v1/admin/consistency/checks/chk-global/cancel", null, TestContext.Current.CancellationToken);

        string auditIdA = resA.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string auditIdB = resB.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string opIdB = resB.Headers.GetValues(AdminAuditHeaders.OperationId).Single();
        string auditIdAll = resAll.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string auditIdGlobal = resGlobal.Headers.GetValues(AdminAuditHeaders.AuditId).Single();

        // Tenant-A reader queries tenant-a: must read ONLY tenant-a index, NEVER global or tenant-b index!
        using HttpClient tenantAReader = host.CreateClient();
        tenantAReader.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim("eventstore:permission", "admin:read"),
        ]);

        host.AuditStateClient.ReadKeys.Clear();
        using HttpResponseMessage listA = await tenantAReader.GetAsync("/api/v1/admin/audit?tenantId=tenant-a", TestContext.Current.CancellationToken);
        listA.StatusCode.ShouldBe(HttpStatusCode.OK);
        PagedResult<AdminAuditSummary>? pageA = await listA.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);
        pageA!.Items.ShouldHaveSingleItem().AuditId.ShouldBe(auditIdA);
        host.AuditStateClient.ReadKeys.ShouldContain(AdminAuditKeys.TenantIndex("tenant-a"));
        host.AuditStateClient.ReadKeys.ShouldNotContain(AdminAuditKeys.GlobalIndex);
        host.AuditStateClient.ReadKeys.ShouldNotContain(AdminAuditKeys.TenantIndex("tenant-b"));

        // Tenant-A reader querying tenant-b gets 403 with zero store reads.
        host.AuditStateClient.ReadKeys.Clear();
        (await tenantAReader.GetAsync("/api/v1/admin/audit?tenantId=tenant-b", TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        host.AuditStateClient.ReadKeys.ShouldBeEmpty();

        // Cross-tenant detail and operation lookup return identical opaque 404 as absent ID.
        HttpResponseMessage crossTenantDetail = await tenantAReader.GetAsync($"/api/v1/admin/audit/{auditIdB}?tenantId=tenant-a", TestContext.Current.CancellationToken);
        HttpResponseMessage missingDetail = await tenantAReader.GetAsync($"/api/v1/admin/audit/{UniqueIdHelper.GenerateSortableUniqueStringId()}?tenantId=tenant-a", TestContext.Current.CancellationToken);
        crossTenantDetail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missingDetail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        host.AuditStateClient.ReadKeys.ShouldNotContain(AdminAuditKeys.Record(auditIdB));
        (await crossTenantDetail.Content.ReadAsStringAsync()).ShouldNotContain("tenant-b");

        HttpResponseMessage crossTenantOp = await tenantAReader.GetAsync($"/api/v1/admin/audit/operations/{opIdB}?tenantId=tenant-a", TestContext.Current.CancellationToken);
        crossTenantOp.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Literal tenant "all" is isolated from global platform scope.
        using HttpClient literalAllReader = host.CreateClient();
        literalAllReader.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim(AdminClaimTypes.Tenant, "all"),
            new Claim("eventstore:permission", "admin:read"),
        ]);
        using HttpResponseMessage listAll = await literalAllReader.GetAsync("/api/v1/admin/audit?tenantId=all", TestContext.Current.CancellationToken);
        listAll.StatusCode.ShouldBe(HttpStatusCode.OK);
        PagedResult<AdminAuditSummary>? pageAll = await listAll.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);
        pageAll!.Items.ShouldHaveSingleItem().AuditId.ShouldBe(auditIdAll);

        // Platform scope (X-Hexalith-Scope: platform:eventstore-admin + admin:read) sees all 4 records including global.
        using HttpClient platformReader = host.CreateClient();
        platformReader.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("eventstore:permission", "admin:read"),
            new Claim("eventstore:scope", AdminPlatformScopeCatalog.Namespace),
        ]);
        using HttpRequestMessage platformReq = new(HttpMethod.Get, "/api/v1/admin/audit");
        platformReq.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        using HttpResponseMessage platformRes = await platformReader.SendAsync(platformReq, TestContext.Current.CancellationToken);
        platformRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        PagedResult<AdminAuditSummary>? platformPage = await platformRes.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);
        platformPage!.Items.Select(static i => i.AuditId).ShouldContain(auditIdGlobal);
        platformPage.Items.Count.ShouldBe(4);

        // Mixing platform scope header with tenantId is forbidden.
        using HttpRequestMessage mixedReq = new(HttpMethod.Get, "/api/v1/admin/audit?tenantId=tenant-a");
        mixedReq.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        (await platformReader.SendAsync(mixedReq, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TamperedOrCrossScopeOrFilterMismatchedCursor_Returns400InvalidCursor() {
        using var host = new AdminTestHost();
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-p", "Paused", null));

        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim(AdminClaimTypes.Tenant, "tenant-b"),
        ]);

        _ = await client.PostAsync("/api/v1/admin/projections/tenant-a/v1/pause", null, TestContext.Current.CancellationToken);
        _ = await client.PostAsync("/api/v1/admin/projections/tenant-a/v2/pause", null, TestContext.Current.CancellationToken);

        PagedResult<AdminAuditSummary>? firstPage = await client.GetFromJsonAsync<PagedResult<AdminAuditSummary>>(
            "/api/v1/admin/audit?tenantId=tenant-a&count=1",
            JsonOptions,
            TestContext.Current.CancellationToken);
        string cursor = firstPage!.ContinuationToken.ShouldNotBeNull();

        // 1. Tampered cursor
        using HttpResponseMessage tampered = await client.GetAsync(
            $"/api/v1/admin/audit?tenantId=tenant-a&count=1&cursor={Uri.EscapeDataString(cursor + "tampered")}",
            TestContext.Current.CancellationToken);
        tampered.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tampered.Content.ReadAsStringAsync()).ShouldContain(AdminAuditReasonCodes.InvalidCursor);

        // 2. Cursor from tenant-a replayed against tenant-b
        using HttpResponseMessage crossScope = await client.GetAsync(
            $"/api/v1/admin/audit?tenantId=tenant-b&count=1&cursor={Uri.EscapeDataString(cursor)}",
            TestContext.Current.CancellationToken);
        crossScope.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // 3. Cursor replayed with different action filter
        using HttpResponseMessage filterMismatch = await client.GetAsync(
            $"/api/v1/admin/audit?tenantId=tenant-a&action={AdminMutationAuditCatalog.ProjectionsResume}&count=1&cursor={Uri.EscapeDataString(cursor)}",
            TestContext.Current.CancellationToken);
        filterMismatch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CorruptAuditState_FailsClosedWith503_WithoutLeakingKeysEtagsOrRawJson() {
        using var host = new AdminTestHost();
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-p", "Paused", null));

        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
        ]);

        HttpResponseMessage created = await client.PostAsync("/api/v1/admin/projections/tenant-a/orders-view/pause", null, TestContext.Current.CancellationToken);
        string auditId = created.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string operationId = created.Headers.GetValues(AdminAuditHeaders.OperationId).Single();

        // Corrupt persisted record bytes directly in state store.
        await host.AuditStateClient.SaveByteStateAsync(
            "statestore",
            AdminAuditKeys.Record(auditId),
            Encoding.UTF8.GetBytes("{corrupt-raw-secret-json"),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        foreach (string path in new[] {
            "/api/v1/admin/audit?tenantId=tenant-a",
            $"/api/v1/admin/audit/{auditId}?tenantId=tenant-a",
            $"/api/v1/admin/audit/operations/{operationId}?tenantId=tenant-a",
            "/api/v1/admin/audit/export?tenantId=tenant-a",
        }) {
            using HttpResponseMessage res = await client.GetAsync(path, TestContext.Current.CancellationToken);
            res.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, path);
            string body = await res.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            body.ShouldContain(AdminAuditReasonCodes.CorruptAuditState);
            body.ShouldNotContain("corrupt-raw-secret-json");
            body.ShouldNotContain("admin:audit:");
            body.ShouldNotContain("etag", Case.Insensitive);
        }
    }

    [Fact]
    public async Task PersistedRecordsAndApiResponses_RedactTokensSecretsStackTracesAndStorageInternals() {
        using var host = new AdminTestHost();
        string probeMarker = string.Concat("Pass", "word", "=", "redaction-probe-value");
        string probeJwt = string.Concat("Bea", "rer ", "eyJ", "hbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.sig");
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(
                false,
                "op-redaction-probe",
                $"System.InvalidOperationException: {probeMarker} {probeJwt} at Foo.Bar()",
                "InvalidOperation"));

        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
        ]);

        using HttpResponseMessage res = await client.PostAsync(
            "/api/v1/admin/projections/tenant-a/orders-view/pause",
            content: null,
            TestContext.Current.CancellationToken);
        string auditId = res.Headers.GetValues(AdminAuditHeaders.AuditId).Single();

        // Verify raw stored bytes, query, detail, and export contain zero leaked markers.
        (ReadOnlyMemory<byte> rawBytes, _) = await host.AuditStateClient.GetByteStateAndETagAsync(
            "statestore",
            AdminAuditKeys.Record(auditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        string rawStoredJson = Encoding.UTF8.GetString(rawBytes.Span);
        string listJson = await client.GetStringAsync("/api/v1/admin/audit?tenantId=tenant-a", TestContext.Current.CancellationToken);
        string detailJson = await client.GetStringAsync($"/api/v1/admin/audit/{auditId}?tenantId=tenant-a", TestContext.Current.CancellationToken);
        string exportJson = await client.GetStringAsync("/api/v1/admin/audit/export?tenantId=tenant-a", TestContext.Current.CancellationToken);

        foreach (string surface in new[] { rawStoredJson, listJson, detailJson, exportJson }) {
            surface.ShouldNotContain("redaction-probe-value");
            surface.ShouldNotContain("hbGciOiJIUzI1NiJ9");
            surface.ShouldNotContain("System.InvalidOperationException");
            surface.ShouldNotContain("admin:audit:");
        }

        // Public API surfaces must also never expose internal lease/ETag/fingerprint fields.
        foreach (string apiSurface in new[] { listJson, detailJson, exportJson }) {
            apiSurface.ShouldNotContain("leaseOwner", Case.Insensitive);
            apiSurface.ShouldNotContain("requestFingerprint", Case.Insensitive);
            apiSurface.ShouldNotContain("etag", Case.Insensitive);
        }
    }

    [Fact]
    public void CursorFilterHash_DoesNotCollideAcrossPipeDelimitedValues() {
        AdminAuditQueryFilter filterA = new(TenantId: "tenant-a", ActorSubject: "a|b", CorrelationId: null);
        AdminAuditQueryFilter filterB = new(TenantId: "tenant-a", ActorSubject: "a", CorrelationId: "b");

        AdminAuditCursorCodec.ComputeFilterHash(filterA)
            .ShouldNotBe(AdminAuditCursorCodec.ComputeFilterHash(filterB));
    }

    [Fact]
    public async Task AuditEndpoints_EnforceAuthMissingScopeBadParamsStoreUnavailable_AndPlatformOwnerPrecedenceOverConflict() {
        using var host = new AdminTestHost();
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-orig", "Paused", null));

        // 1. 401 unauthenticated
        using HttpClient anonClient = host.CreateClient();
        (await anonClient.GetAsync("/api/v1/admin/audit?tenantId=tenant-a", TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // 2. 403 missing scope (neither tenantId nor platform header) and unauthorized platform scope elevation
        using HttpClient tenantReader = host.CreateClient();
        tenantReader.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim("eventstore:permission", "admin:read"),
        ]);
        (await tenantReader.GetAsync("/api/v1/admin/audit", TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using HttpRequestMessage elevatedReq = new(HttpMethod.Get, "/api/v1/admin/audit");
        elevatedReq.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        (await tenantReader.SendAsync(elevatedReq, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 3. 400 invalid query parameters (count <= 0, fromUtc > toUtc)
        (await tenantReader.GetAsync("/api/v1/admin/audit?tenantId=tenant-a&count=0", TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tenantReader.GetAsync(
            "/api/v1/admin/audit?tenantId=tenant-a&fromUtc=2026-12-27T00:00:00Z&toUtc=2026-12-26T00:00:00Z",
            TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // 4. Platform operation lookup prefers authoritative non-Denied owner over subsequent 409 conflict record
        using HttpClient adminClient = host.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim("eventstore:permission", "admin:read"),
            new Claim("eventstore:scope", AdminPlatformScopeCatalog.Namespace),
        ]);
        string sharedOpId = UniqueIdHelper.GenerateSortableUniqueStringId();
        using HttpRequestMessage origReq = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        origReq.Headers.Add(AdminAuditHeaders.IdempotencyKey, sharedOpId);
        HttpResponseMessage origRes = await adminClient.SendAsync(origReq, TestContext.Current.CancellationToken);
        string origAuditId = origRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single();

        using HttpRequestMessage conflictReq = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/resume");
        conflictReq.Headers.Add(AdminAuditHeaders.IdempotencyKey, sharedOpId);
        (await adminClient.SendAsync(conflictReq, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using HttpRequestMessage platformOpReq = new(HttpMethod.Get, $"/api/v1/admin/audit/operations/{sharedOpId}");
        platformOpReq.Headers.Add("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
        using HttpResponseMessage platformOpRes = await adminClient.SendAsync(platformOpReq, TestContext.Current.CancellationToken);
        platformOpRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        AdminAuditDetail? opDetail = await platformOpRes.Content.ReadFromJsonAsync<AdminAuditDetail>(JsonOptions, TestContext.Current.CancellationToken);
        opDetail.ShouldNotBeNull();
        opDetail.AuditId.ShouldBe(origAuditId);
        opDetail.State.ShouldBe(AdminAuditState.Succeeded);

        // 5. 503 audit-unavailable when state store throws TimeoutException on read
        host.AuditStateClient.BeforeRead = _ => throw new TimeoutException("Audit store offline.");
        using HttpResponseMessage unavailRes = await tenantReader.GetAsync("/api/v1/admin/audit?tenantId=tenant-a", TestContext.Current.CancellationToken);
        unavailRes.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await unavailRes.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldContain(AdminAuditReasonCodes.AuditUnavailable);
    }
}
