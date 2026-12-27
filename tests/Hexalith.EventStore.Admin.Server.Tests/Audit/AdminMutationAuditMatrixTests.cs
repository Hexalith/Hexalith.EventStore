using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.EventStore.Admin.Server.Models;
using Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.Audit;

public sealed class AdminMutationAuditMatrixTests {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static TheoryData<string> AllStateMutatingActions() {
        TheoryData<string> data = [];
        foreach (AdminMutationAuditCatalogEntry entry in AdminMutationAuditCatalog.StateMutatingEntries) {
            data.Add(entry.ActionName);
        }

        return data;
    }

    [Fact]
    public void MatrixCoversAllTwentyOneStateMutatingActions() {
        AdminMutationAuditCatalog.StateMutatingEntries.Count.ShouldBe(21);
        AllStateMutatingActions().Count.ShouldBe(21);
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task AuthorizedStateMutatingAction_PersistsAndReadsBackVerifiedAuditRecord(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: true);
        using HttpRequestMessage request = scenario.CreateRequest();

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(scenario.ExpectedSuccessStatus, $"Action '{actionName}' failed with body: {await response.Content.ReadAsStringAsync()}");
        string auditId = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string operationId = response.Headers.GetValues(AdminAuditHeaders.OperationId).Single();
        string headerState = response.Headers.GetValues(AdminAuditHeaders.AuditState).Single();

        AdminAuditRecord? persisted = await host.AuditStateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            AdminAuditKeys.Record(auditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        persisted.ShouldNotBeNull($"Persisted audit record missing for action '{actionName}'.");
        persisted.TryValidate(out string? validationError).ShouldBeTrue(validationError);
        persisted.AuditId.ShouldBe(auditId);
        persisted.OperationId.ShouldBe(operationId);
        persisted.Action.ShouldBe(actionName);
        persisted.ActorSubject.ShouldBe("admin-test-user");
        persisted.PermissionContext.ShouldNotBeNullOrWhiteSpace();
        persisted.ScopeKind.ShouldBe(scenario.ExpectedScopeKind);
        persisted.TenantId.ShouldBe(scenario.ExpectedTenantId);
        MessageIdGrammar.IsValid(persisted.CorrelationId, 2).ShouldBeTrue();
        persisted.State.ShouldBe(scenario.ExpectedSuccessAuditState);
        headerState.ShouldBe(scenario.ExpectedSuccessAuditState.ToString().ToLowerInvariant());
        persisted.History.Count.ShouldBeGreaterThanOrEqualTo(2);
        persisted.History[0].ToState.ShouldBe(AdminAuditState.Accepted);
        persisted.History[^1].ToState.ShouldBe(scenario.ExpectedSuccessAuditState);

        if (AdminAuditStateTransitions.IsTerminal(persisted.State)) {
            persisted.CompletedAtUtc.ShouldNotBeNull();
        }
        else {
            persisted.CompletedAtUtc.ShouldBeNull();
        }

        // Verify durable operation-identity fence was persisted in the matching partition.
        string expectedOpKey = AdminAuditKeys.Operation(scenario.ExpectedScopeKind, scenario.ExpectedTenantId, operationId);
        host.AuditStateClient.WrittenKeys.ShouldContain(expectedOpKey);
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task DomainFailedStateMutatingAction_PersistsTerminalFailedAuditRecord(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: false);
        using HttpRequestMessage request = scenario.CreateRequest();

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.Headers.Contains(AdminAuditHeaders.AuditId).ShouldBeTrue($"Missing audit header on failure for '{actionName}'.");
        string auditId = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();

        AdminAuditRecord? persisted = await host.AuditStateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            AdminAuditKeys.Record(auditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        persisted.ShouldNotBeNull();
        persisted.TryValidate(out string? err).ShouldBeTrue(err);
        persisted.Action.ShouldBe(actionName);
        persisted.State.ShouldBe(AdminAuditState.Failed);
        persisted.CompletedAtUtc.ShouldNotBeNull();
        persisted.History[0].ToState.ShouldBe(AdminAuditState.Accepted);
        persisted.History[^1].ToState.ShouldBe(AdminAuditState.Failed);
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task AuditIntentOutage_FailsClosedWith503AndZeroSideEffects_EvenWithBypassHeaders(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: true);
        host.AuditStateClient.BeforeWrite = key => {
            if (key.StartsWith("admin:audit:", StringComparison.Ordinal)) {
                throw new TimeoutException("Simulated audit state store outage.");
            }
        };

        using HttpRequestMessage request = scenario.CreateRequest();
        // Untrusted client bypass flags must never weaken fail-closed durable audit.
        _ = request.Headers.TryAddWithoutValidation("X-Skip-Audit", "true");
        _ = request.Headers.TryAddWithoutValidation("X-Audit-Bypass", "1");

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable, $"Action '{actionName}' must fail closed on audit outage.");
        response.Headers.RetryAfter.ShouldNotBeNull();
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty(AdminAuditProblem.ExtensionReasonCode).GetString().ShouldBe(AdminAuditReasonCodes.AuditUnavailable);
        doc.RootElement.GetProperty(AdminAuditProblem.ExtensionAction).GetString().ShouldBe(actionName);

        await scenario.AssertZeroSideEffectsAsync();
    }

    [Fact]
    public async Task PreflightReadbackCorruption_FailsClosedWith503AndZeroSideEffects() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        MutationScenario scenario = ConfigureScenario(host, AdminMutationAuditCatalog.ProjectionsPause, succeed: true);
        host.AuditStateClient.BeforeRead = key => {
            if (key.StartsWith("admin:audit:v1:record:", StringComparison.Ordinal)) {
                throw new JsonException("Corrupt audit record payload.");
            }
        };

        using HttpRequestMessage request = scenario.CreateRequest();
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty(AdminAuditProblem.ExtensionReasonCode).GetString().ShouldBe(AdminAuditReasonCodes.CorruptAuditState);
        await scenario.AssertZeroSideEffectsAsync();
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task UnauthenticatedMutation_Returns401_PersistsBoundedDeniedAudit_AndExecutesZeroWork(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: true);

        using HttpRequestMessage request = scenario.CreateRequest();
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await scenario.AssertZeroSideEffectsAsync();

        AdminAuditRecord denial = await ReadSingleAuditRecordAsync(host);
        denial.State.ShouldBe(AdminAuditState.Denied);
        denial.Action.ShouldBe(actionName);
        denial.ActorSubject.ShouldBe("unauthenticated");
        denial.ScopeKind.ShouldBe(AdminAuditScopeKind.Unscoped);
        denial.TenantId.ShouldBeNull();
        denial.TargetIdentity.ShouldBe("[redacted-scope]");
        denial.ReasonCode.ShouldBe(AdminAuditReasonCodes.Unauthenticated);
        host.AuditStateClient.WrittenKeys.ShouldNotContain(k => k.StartsWith("admin:audit:v1:op:", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task PolicyDeniedAndCrossTenantMutation_Returns403_PersistsRedactedDeniedAudit_WithZeroSideEffects(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        // ReadOnly caller with access only to tenant-other cannot mutate tenant-a.
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim(AdminClaimTypes.Tenant, "tenant-other"),
            new Claim("eventstore:permission", "admin:read"),
        ]);

        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: true);
        using HttpRequestMessage request = scenario.CreateRequest();
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await scenario.AssertZeroSideEffectsAsync();

        AdminAuditRecord denial = await ReadSingleAuditRecordAsync(host);
        denial.State.ShouldBe(AdminAuditState.Denied);
        denial.Action.ShouldBe(actionName);
        denial.ScopeKind.ShouldBe(AdminAuditScopeKind.Unscoped);
        denial.TenantId.ShouldBeNull();
        denial.TargetIdentity.ShouldBe("[redacted-scope]");
        denial.ReasonCode.ShouldBeOneOf(AdminAuditReasonCodes.ForbiddenPolicy, AdminAuditReasonCodes.ForbiddenTenantScope);
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task InvalidOperationIdentity_DeniesBeforeDispatch(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: true);
        using var request = scenario.CreateRequest();
        request.Headers.Add(AdminAuditHeaders.IdempotencyKey, "invalid key");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await scenario.AssertZeroSideEffectsAsync();
        AdminAuditRecord denied = await ReadSingleAuditRecordAsync(host);
        denied.Action.ShouldBe(actionName);
        denied.State.ShouldBe(AdminAuditState.Denied);
        JsonSerializer.Serialize(denied).ShouldNotContain("invalid key");
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task CallerCancellationAfterAdmission_IsDurable(string actionName) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        MutationScenario scenario = ConfigureScenario(host, actionName, succeed: true, async token => {
            await caller.CancelAsync();
            token.ThrowIfCancellationRequested();
        });
        using var request = scenario.CreateRequest();

        _ = await Should.ThrowAsync<OperationCanceledException>(() => client.SendAsync(request, caller.Token));

        AdminAuditRecord cancelled = await ReadSingleAuditRecordAsync(host);
        cancelled.Action.ShouldBe(actionName);
        cancelled.State.ShouldBe(AdminAuditState.Cancelled);
        cancelled.History.Select(x => x.ToState).ShouldBe([AdminAuditState.Accepted, AdminAuditState.Cancelled]);
        cancelled.CompletedAtUtc.ShouldNotBeNull();
    }

    [Theory]
    [MemberData(nameof(AllStateMutatingActions))]
    public async Task RaceAndLostTerminalWrite_RestartRetainsOneIntentAndDoesNotRedispatch(string actionName) {
        var ct = TestContext.Current.CancellationToken;
        var state = new InMemoryDaprStateClient();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int effects = 0;
        AdminAuditRecord intent;
        MutationScenario scenario;
        using (var host = new AdminTestHost(state: state))
        using (var peer = new AdminTestHost(state: state))
        using (var first = host.CreateClient())
        using (var second = peer.CreateClient()) {
            first.DefaultRequestHeaders.Authorization = second.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
            scenario = ConfigureScenario(host, actionName, succeed: true, async token => {
                entered.SetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(15), token);
                Interlocked.Increment(ref effects);
            });
            MutationScenario rival = ConfigureScenario(peer, actionName, succeed: true);
            using var request = scenario.CreateRequest();
            Task<HttpResponseMessage> inFlight = first.SendAsync(request, ct);
            try {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
                intent = await ReadSingleAuditRecordAsync(host);
                intent.State.ShouldBe(AdminAuditState.Accepted);
                intent.Action.ShouldBe(actionName);
                intent.ActorSubject.ShouldBe("admin-test-user");
                intent.TenantId.ShouldBe(scenario.ExpectedTenantId);
                using var race = scenario.CreateRequest();
                race.Headers.Add(AdminAuditHeaders.IdempotencyKey, intent.OperationId);
                using var duplicate = await second.SendAsync(race, ct);
                duplicate.StatusCode.ShouldBe(HttpStatusCode.Accepted);
                duplicate.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(intent.AuditId);
                await rival.AssertZeroSideEffectsAsync();
                state.BeforeWrite = key => {
                    if (key == AdminAuditKeys.Record(intent.AuditId)) {
                        throw new TimeoutException("Lost terminal write.");
                    }
                };
            }
            finally {
                release.TrySetResult();
            }

            using var ambiguous = await inFlight;
            ambiguous.StatusCode.ShouldBe(HttpStatusCode.Accepted);
            var outcome = await ambiguous.Content.ReadFromJsonAsync<AdminOperationResult>(ct);
            outcome.ShouldNotBeNull().Success.ShouldBeFalse();
            outcome.State.ShouldBe("indeterminate");
            outcome.AuditId.ShouldBe(intent.AuditId);
            effects.ShouldBe(1);
        }

        state.BeforeWrite = _ => { };
        using var restarted = new AdminTestHost(state: state);
        using var retry = restarted.CreateClient();
        retry.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        MutationScenario resumed = ConfigureScenario(restarted, actionName, succeed: true);
        using var replay = scenario.CreateRequest();
        replay.Headers.Add(AdminAuditHeaders.IdempotencyKey, intent.OperationId);
        using var response = await retry.SendAsync(replay, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        response.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(intent.AuditId);
        await resumed.AssertZeroSideEffectsAsync();
        var store = restarted.GetService<IAdminAuditStore>();
        var current = (await store.GetRecordAsync(intent.AuditId, ct)).ShouldNotBeNull().Record;
        current.HasSameImmutableIdentity(intent).ShouldBeTrue();
        current.State.ShouldBe(AdminAuditState.Accepted);
        (await store.GetOpenAuditIdsAsync(ct)).ShouldContain(intent.AuditId);
    }

    [Fact]
    public async Task CrossTenantOperatorMutation_Returns403_AndRedactsHiddenTenantFromDeniedAudit() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim(AdminClaimTypes.Tenant, "tenant-allowed"),
            new Claim("eventstore:permission", "command:replay"),
        ]);

        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-1", "Paused", null));

        using HttpResponseMessage response = await client.PostAsync(
            "/api/v1/admin/projections/secret-hidden-tenant/orders-view/pause",
            content: null,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _ = await host.GetService<IProjectionCommandService>().DidNotReceiveWithAnyArgs()
            .PauseProjectionAsync(default!, default!, default);

        AdminAuditRecord denial = await ReadSingleAuditRecordAsync(host);
        denial.State.ShouldBe(AdminAuditState.Denied);
        denial.ReasonCode.ShouldBe(AdminAuditReasonCodes.ForbiddenTenantScope);
        denial.TenantId.ShouldBeNull();
        denial.TargetIdentity.ShouldBe("[redacted-scope]");
        JsonSerializer.Serialize(denial, JsonOptions).ShouldNotContain("secret-hidden-tenant");
    }

    [Theory]
    [InlineData("/api/v1/admin/tenants/tenant-a/users", "role")]
    [InlineData("/api/v1/admin/tenants/tenant-a/change-role", "newRole")]
    [InlineData("/api/v1/admin/consistency/checks", "checkTypes")]
    public async Task InvalidMutationParameters_AreDeniedBeforeDispatch(string path, string field) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        object payload = field == "checkTypes"
            ? new ConsistencyCheckRequest("tenant-a", null, [])
            : new Dictionary<string, string> { ["userId"] = "alice", [field] = "invalid-private-role" };
        using var response = await client.PostAsJsonAsync(path, payload, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        AdminAuditRecord denial = await ReadSingleAuditRecordAsync(host);
        denial.State.ShouldBe(AdminAuditState.Denied);
        denial.TargetIdentity.ShouldBe("[redacted-scope]");
        JsonSerializer.Serialize(denial, JsonOptions).ShouldNotContain("invalid-private-role");
        host.GetService<ITenantCommandService>().ReceivedCalls().ShouldBeEmpty();
        host.GetService<IConsistencyCommandService>().ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ValidationFailureOnStateMutatingRoute_PersistsBoundedDeniedAudit_AndExecutesZeroWork() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        // Reserved tenant "system" fails validation at the tenant filter boundary.
        using HttpResponseMessage reservedResponse = await client.PostAsJsonAsync(
            "/api/v1/admin/tenants",
            new CreateTenantRequest("system", "System", "invalid-reserved-payload"),
            TestContext.Current.CancellationToken);

        reservedResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _ = await host.GetService<ITenantCommandService>().DidNotReceiveWithAnyArgs()
            .CreateTenantAsync(default!, default);

        AdminAuditRecord denial = await ReadSingleAuditRecordAsync(host);
        denial.State.ShouldBe(AdminAuditState.Denied);
        denial.Action.ShouldBe(AdminMutationAuditCatalog.TenantsCreate);
        denial.ReasonCode.ShouldBe(AdminAuditReasonCodes.ValidationFailed);
        denial.TenantId.ShouldBeNull();
        JsonSerializer.Serialize(denial, JsonOptions).ShouldNotContain("invalid-reserved-payload");
    }

    [Fact]
    public async Task Deferred501AndReadOnlyPostEndpoints_NeverAdmitOrPersistMutationAuditRecords() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        _ = host.GetService<IBackupCommandService>()
            .ExportStreamAsync(Arg.Any<StreamExportRequest>(), Arg.Any<CancellationToken>())
            .Returns(new StreamExportResult(true, "tenant-a", "orders", "order-1", 0, "[]", "export.json", null));
        _ = host.GetService<IStreamQueryService>()
            .SandboxCommandAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<SandboxCommandRequest>(), Arg.Any<CancellationToken>())
            .Returns((SandboxResult?)null);

        // 5 Deferred 501 routes
        (await client.PostAsync("/api/v1/admin/backups/tenant-a", null)).StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        (await client.PostAsync("/api/v1/admin/backups/bak-1/validate?tenantId=tenant-a", null)).StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        (await client.PostAsync("/api/v1/admin/backups/bak-1/restore?tenantId=tenant-a", null)).StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        (await client.PostAsync("/api/v1/admin/backups/import-stream?tenantId=tenant-a", new StringContent("\"events\"", Encoding.UTF8, "application/json"))).StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        (await client.PostAsync("/api/v1/admin/storage/tenant-a/compact", null)).StatusCode.ShouldBe(HttpStatusCode.NotImplemented);

        // 2 Read-Only POST routes (ExportStream + SandboxCommandAsync)
        (await client.PostAsJsonAsync("/api/v1/admin/backups/export-stream", new StreamExportRequest("tenant-a", "orders", "order-1")))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/v1/admin/streams/tenant-a/orders/order-1/sandbox", new SandboxCommandRequest("Test.Cmd", "{}", null, null, null)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        host.AuditStateClient.WrittenKeys.ShouldNotContain(k => k.StartsWith("admin:audit:", StringComparison.Ordinal));
    }

    private static async Task<AdminAuditRecord> ReadSingleAuditRecordAsync(AdminTestHost host) {
        string recordKey = host.AuditStateClient.WrittenKeys
            .Where(k => k.StartsWith("admin:audit:v1:record:", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ShouldHaveSingleItem();
        AdminAuditRecord? record = await host.AuditStateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            recordKey,
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        return record.ShouldNotBeNull();
    }

    private static System.Net.Http.Headers.AuthenticationHeaderValue CreateGlobalAdminHeader(string tenantId)
        => AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, tenantId),
        ]);

    private static MutationScenario ConfigureScenario(AdminTestHost host, string actionName, bool succeed, Func<CancellationToken, Task>? onDispatch = null) {
        async Task<T> DispatchAsync<T>(T value, CancellationToken token) {
            if (onDispatch is not null) {
                await onDispatch(token);
            }
            return value;
        }

        string opId = UniqueIdHelper.GenerateSortableUniqueStringId();
        AdminOperationResult opResult = succeed
            ? new AdminOperationResult(true, opId, "Operation completed.", null)
            : new AdminOperationResult(false, opId, "Domain rule rejected operation.", "InvalidOperation");

        switch (actionName) {
            case AdminMutationAuditCatalog.ProjectionsPause: {
                IProjectionCommandService svc = host.GetService<IProjectionCommandService>();
                _ = svc.PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().PauseProjectionAsync(default!, default!, default));
            }
            case AdminMutationAuditCatalog.ProjectionsResume: {
                IProjectionCommandService svc = host.GetService<IProjectionCommandService>();
                _ = svc.ResumeProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/resume"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().ResumeProjectionAsync(default!, default!, default));
            }
            case AdminMutationAuditCatalog.ProjectionsReset: {
                IProjectionCommandService svc = host.GetService<IProjectionCommandService>();
                _ = svc.ResetProjectionAsync("tenant-a", "orders-view", 10, Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/reset") {
                        Content = JsonContent.Create(new ProjectionResetRequest(10)),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().ResetProjectionAsync(default!, default!, default, default));
            }
            case AdminMutationAuditCatalog.ProjectionsReplay: {
                IProjectionCommandService svc = host.GetService<IProjectionCommandService>();
                _ = svc.ReplayProjectionAsync("tenant-a", "orders-view", 1, 50, Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/replay") {
                        Content = JsonContent.Create(new ProjectionReplayRequest(1, 50)),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().ReplayProjectionAsync(default!, default!, default, default, default));
            }
            case AdminMutationAuditCatalog.StorageSnapshotCreate: {
                IStorageCommandService svc = host.GetService<IStorageCommandService>();
                _ = svc.CreateSnapshotAsync("tenant-a", "orders", "order-1", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/storage/tenant-a/orders/order-1/snapshot"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().CreateSnapshotAsync(default!, default!, default!, default));
            }
            case AdminMutationAuditCatalog.StorageSnapshotPolicySet: {
                IStorageCommandService svc = host.GetService<IStorageCommandService>();
                _ = svc.SetSnapshotPolicyAsync("tenant-a", "orders", "Order", 100, Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Put, "/api/v1/admin/storage/tenant-a/orders/Order/snapshot-policy?intervalEvents=100"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().SetSnapshotPolicyAsync(default!, default!, default!, default, default));
            }
            case AdminMutationAuditCatalog.StorageSnapshotPolicyDelete: {
                IStorageCommandService svc = host.GetService<IStorageCommandService>();
                _ = svc.DeleteSnapshotPolicyAsync("tenant-a", "orders", "Order", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Delete, "/api/v1/admin/storage/tenant-a/orders/Order/snapshot-policy"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().DeleteSnapshotPolicyAsync(default!, default!, default!, default));
            }
            case AdminMutationAuditCatalog.DeadLettersRetry: {
                IDeadLetterCommandService svc = host.GetService<IDeadLetterCommandService>();
                _ = svc.RetryDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/dead-letters/tenant-a/retry") {
                        Content = JsonContent.Create(new DeadLetterActionRequest { MessageIds = ["msg-1"] }),
                    },
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().RetryDeadLettersAsync(default!, default!, default));
            }
            case AdminMutationAuditCatalog.DeadLettersSkip: {
                IDeadLetterCommandService svc = host.GetService<IDeadLetterCommandService>();
                _ = svc.SkipDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/dead-letters/tenant-a/skip") {
                        Content = JsonContent.Create(new DeadLetterActionRequest { MessageIds = ["msg-1"] }),
                    },
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().SkipDeadLettersAsync(default!, default!, default));
            }
            case AdminMutationAuditCatalog.DeadLettersArchive: {
                IDeadLetterCommandService svc = host.GetService<IDeadLetterCommandService>();
                _ = svc.ArchiveDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/dead-letters/tenant-a/archive") {
                        Content = JsonContent.Create(new DeadLetterActionRequest { MessageIds = ["msg-1"] }),
                    },
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().ArchiveDeadLettersAsync(default!, default!, default));
            }
            case AdminMutationAuditCatalog.TenantsCreate: {
                ITenantCommandService svc = host.GetService<ITenantCommandService>();
                _ = svc.CreateTenantAsync(Arg.Any<CreateTenantRequest>(), Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/tenants") {
                        Content = JsonContent.Create(new CreateTenantRequest("tenant-a", "Tenant A", "Created")),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().CreateTenantAsync(default!, default));
            }
            case AdminMutationAuditCatalog.TenantsDisable: {
                ITenantCommandService svc = host.GetService<ITenantCommandService>();
                _ = svc.DisableTenantAsync("tenant-a", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/disable"),
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().DisableTenantAsync(default!, default));
            }
            case AdminMutationAuditCatalog.TenantsEnable: {
                ITenantCommandService svc = host.GetService<ITenantCommandService>();
                _ = svc.EnableTenantAsync("tenant-a", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/enable"),
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().EnableTenantAsync(default!, default));
            }
            case AdminMutationAuditCatalog.TenantsUserAdd: {
                ITenantCommandService svc = host.GetService<ITenantCommandService>();
                _ = svc.AddUserToTenantAsync("tenant-a", "user-1", "TenantReader", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/users") {
                        Content = JsonContent.Create(new AddTenantUserRequest("user-1", "TenantReader")),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().AddUserToTenantAsync(default!, default!, default!, default));
            }
            case AdminMutationAuditCatalog.TenantsUserRemove: {
                ITenantCommandService svc = host.GetService<ITenantCommandService>();
                _ = svc.RemoveUserFromTenantAsync("tenant-a", "user-1", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/remove-user") {
                        Content = JsonContent.Create(new RemoveTenantUserRequest("user-1")),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().RemoveUserFromTenantAsync(default!, default!, default));
            }
            case AdminMutationAuditCatalog.TenantsUserChangeRole: {
                ITenantCommandService svc = host.GetService<ITenantCommandService>();
                _ = svc.ChangeUserRoleAsync("tenant-a", "user-1", "TenantOwner", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/change-role") {
                        Content = JsonContent.Create(new ChangeTenantUserRoleRequest("user-1", "TenantOwner")),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().ChangeUserRoleAsync(default!, default!, default!, default));
            }
            case AdminMutationAuditCatalog.ConsistencyCheckTrigger: {
                IConsistencyCommandService svc = host.GetService<IConsistencyCommandService>();
                _ = svc.TriggerCheckAsync("tenant-a", "orders", Arg.Any<IReadOnlyList<ConsistencyCheckType>>(), Arg.Any<CancellationToken>())
                    .Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/consistency/checks") {
                        Content = JsonContent.Create(new ConsistencyCheckRequest("tenant-a", "orders", [ConsistencyCheckType.SequenceContinuity])),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().TriggerCheckAsync(default, default, default!, default));
            }
            case AdminMutationAuditCatalog.ConsistencyCheckCancel: {
                IConsistencyCommandService svc = host.GetService<IConsistencyCommandService>();
                _ = svc.CancelCheckAsync("chk-1", Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(opResult, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/consistency/checks/chk-1/cancel"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Global,
                    null,
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().CancelCheckAsync(default!, default));
            }
            case AdminMutationAuditCatalog.BackupsAdmissionSubmit: {
                IBackupCommandService svc = host.GetService<IBackupCommandService>();
                string admissionId = UniqueIdHelper.GenerateSortableUniqueStringId();
                DateTimeOffset now = DateTimeOffset.UtcNow;
                RestoredBackupAdmissionRequest payload = new(
                    admissionId, "tenant-a", "orders", "order-1", 1, 10, "manifest-1",
                    now.AddHours(-1), now, 1, KeyReferencePolicy.NoKeyReference, null, null, null, "operator-1");
                RestoredBackupAdmissionResult result = new(
                    admissionId,
                    succeed ? RestoredBackupAdmissionState.Accepted : RestoredBackupAdmissionState.Quarantined,
                    "tenant-a",
                    "orders",
                    "order-1",
                    1,
                    10,
                    "manifest-1",
                    1,
                    KeyReferencePolicy.NoKeyReference,
                    null,
                    succeed ? null : "watermark-conflict",
                    succeed ? RestoredBackupAdmissionResult.AcceptedCode : RestoredBackupAdmissionResult.QuarantinedCode,
                    succeed ? CryptoShreddingNextAction.None : CryptoShreddingNextAction.SubmitOperatorDecision,
                    null,
                    null,
                    "operator-1",
                    now,
                    IdempotentReplay: false);
                _ = svc.AdmitRestoredBackupAsync(Arg.Any<RestoredBackupAdmissionRequest>(), Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(result, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/backups/admissions") {
                        Content = JsonContent.Create(payload),
                    },
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().AdmitRestoredBackupAsync(default!, default));
            }
            case AdminMutationAuditCatalog.BackupsAdmissionDecision: {
                IBackupCommandService svc = host.GetService<IBackupCommandService>();
                string admissionId = UniqueIdHelper.GenerateSortableUniqueStringId();
                DateTimeOffset now = DateTimeOffset.UtcNow;
                if (succeed) {
                    RestoredBackupAdmissionResult result = new(
                        admissionId,
                        RestoredBackupAdmissionState.Accepted,
                        "tenant-a",
                        "orders",
                        "order-1",
                        1,
                        10,
                        "manifest-1",
                        1,
                        KeyReferencePolicy.NoKeyReference,
                        null,
                        null,
                        RestoredBackupAdmissionResult.AcceptedCode,
                        CryptoShreddingNextAction.None,
                        null,
                        "dec-1",
                        "operator-1",
                        now,
                        IdempotentReplay: false);
                    _ = svc.SubmitRestoreAdmissionDecisionAsync("tenant-a", admissionId, RestoredBackupAdmissionState.Accepted, Arg.Any<string>(), Arg.Any<CancellationToken>())
                        .Returns(call => DispatchAsync(result, call.Arg<CancellationToken>()));
                }
                else {
                    _ = svc.SubmitRestoreAdmissionDecisionAsync("tenant-a", admissionId, RestoredBackupAdmissionState.Accepted, Arg.Any<string>(), Arg.Any<CancellationToken>())
                        .Returns<Task<RestoredBackupAdmissionResult>>(_ => throw new InvalidOperationException("Already finalized."));
                }

                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/backups/admissions/tenant-a/{admissionId}/decision?decision=Accepted"),
                    HttpStatusCode.OK,
                    AdminAuditState.Succeeded,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().SubmitRestoreAdmissionDecisionAsync(default!, default!, default, default!, default));
            }
            case AdminMutationAuditCatalog.BackupsCryptoShreddingSubmit: {
                IBackupCommandService svc = host.GetService<IBackupCommandService>();
                string workflowId = UniqueIdHelper.GenerateSortableUniqueStringId();
                DateTimeOffset now = DateTimeOffset.UtcNow;
                CryptoShreddingWorkflowIdentity identity = new(
                    workflowId, "tenant-a", "orders", CryptoShreddingWorkflowScope.Aggregate, "order-1", null, null, KeyReferencePolicy.NoKeyReference, null);
                CryptoShreddingWorkflowRequest payload = new(identity, CryptoShreddingWorkflowState.Deleted, "operator-1", null, now);
                CryptoShreddingWorkflowDecision result = new(
                    identity,
                    succeed ? CryptoShreddingWorkflowState.Requested : CryptoShreddingWorkflowState.Rejected,
                    succeed ? CryptoShreddingWorkflowDecision.ReasonCodeFor(CryptoShreddingWorkflowState.Requested) : CryptoShreddingWorkflowDecision.ReasonCodeFor(CryptoShreddingWorkflowState.Rejected),
                    succeed ? CryptoShreddingNextAction.SubmitOperatorDecision : CryptoShreddingNextAction.None,
                    CorrelationId: null,
                    AuditId: "wf-audit-1",
                    DecisionActorId: "operator-1",
                    DecidedAtUtc: now,
                    IrreversibleDecisionRecorded: false,
                    IdempotentReplay: false);
                _ = svc.SubmitCryptoShreddingWorkflowAsync(Arg.Any<CryptoShreddingWorkflowRequest>(), Arg.Any<CancellationToken>()).Returns(call => DispatchAsync(result, call.Arg<CancellationToken>()));
                return new(
                    () => new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/backups/crypto-shredding/workflows") {
                        Content = JsonContent.Create(payload),
                    },
                    HttpStatusCode.Accepted,
                    AdminAuditState.Pending,
                    AdminAuditScopeKind.Tenant,
                    "tenant-a",
                    async () => _ = await svc.DidNotReceiveWithAnyArgs().SubmitCryptoShreddingWorkflowAsync(default!, default));
            }
            default:
                throw new InvalidOperationException($"Unhandled action in matrix: '{actionName}'.");
        }
    }

    private sealed record MutationScenario(
        Func<HttpRequestMessage> CreateRequest,
        HttpStatusCode ExpectedSuccessStatus,
        AdminAuditState ExpectedSuccessAuditState,
        AdminAuditScopeKind ExpectedScopeKind,
        string? ExpectedTenantId,
        Func<Task> AssertZeroSideEffectsAsync);
}
