using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Projections;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Helpers;
using Hexalith.EventStore.Admin.Server.Models;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.Audit;

public sealed class AdminAuditLifecycleConcurrencyCrashTests {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task PostSideEffectAuditTerminalizationFailure_Returns202Indeterminate_NeverClaimsSuccess_AndRetryDoesNotDuplicate() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        int businessCalls = 0;
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(_ => {
                Interlocked.Increment(ref businessCalls);
                return new AdminOperationResult(true, "op-pause", "Paused", null);
            });

        // Allow preflight creation (1st write to record key), fail post-side-effect terminalization write (2nd write).
        int recordWrites = 0;
        host.AuditStateClient.BeforeWrite = key => {
            if (key.StartsWith("admin:audit:v1:record:", StringComparison.Ordinal) && Interlocked.Increment(ref recordWrites) == 2) {
                throw new TimeoutException("Simulated audit store outage after side effect.");
            }
        };

        string idempotencyKey = UniqueIdHelper.GenerateSortableUniqueStringId();
        using HttpRequestMessage first = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        first.Headers.Add(AdminAuditHeaders.IdempotencyKey, idempotencyKey);

        using HttpResponseMessage firstResponse = await client.SendAsync(first, TestContext.Current.CancellationToken);

        firstResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        AdminOperationResult? firstPayload = await firstResponse.Content.ReadFromJsonAsync<AdminOperationResult>(JsonOptions, TestContext.Current.CancellationToken);
        firstPayload.ShouldNotBeNull();
        firstPayload.Success.ShouldBeFalse();
        firstPayload.State.ShouldBe("indeterminate");
        firstPayload.ErrorCode.ShouldBe(AdminAuditReasonCodes.AuditTerminalizationAmbiguous);
        firstPayload.AuditId.ShouldNotBeNullOrWhiteSpace();
        businessCalls.ShouldBe(1);

        // Record stays open for reconciliation.
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        (await store.GetOpenAuditIdsAsync(TestContext.Current.CancellationToken)).ShouldContain(firstPayload.AuditId);

        // Retry after store recovers must NOT re-execute mutation when absence of effect is unproven.
        host.AuditStateClient.BeforeWrite = null;
        using HttpRequestMessage retry = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        retry.Headers.Add(AdminAuditHeaders.IdempotencyKey, idempotencyKey);

        using HttpResponseMessage retryResponse = await client.SendAsync(retry, TestContext.Current.CancellationToken);
        retryResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        retryResponse.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(firstPayload.AuditId);
        AdminOperationResult? retryPayload = await retryResponse.Content.ReadFromJsonAsync<AdminOperationResult>(JsonOptions, TestContext.Current.CancellationToken);
        retryPayload.ShouldNotBeNull();
        retryPayload.Success.ShouldBeFalse();
        retryPayload.State.ShouldBeOneOf("accepted", "indeterminate");
        businessCalls.ShouldBe(1);
    }

    [Fact]
    public async Task UpstreamTimeoutAfterAdmission_AdvancesToIndeterminate_AndStaysInReconciliationIndex() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns<Task<AdminOperationResult>>(_ => throw new TimeoutException("Downstream timeout."));

        using HttpResponseMessage response = await client.PostAsync(
            "/api/v1/admin/projections/tenant-a/orders-view/pause",
            content: null,
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string auditId = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        AdminAuditRecord? record = await host.AuditStateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            AdminAuditKeys.Record(auditId),
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        record.ShouldNotBeNull();
        record.State.ShouldBe(AdminAuditState.Indeterminate);
        record.ReasonCode.ShouldBe(AdminAuditReasonCodes.UpstreamAmbiguous);
        record.CompletedAtUtc.ShouldBeNull();
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        (await store.GetOpenAuditIdsAsync(TestContext.Current.CancellationToken)).ShouldContain(auditId);
    }

    [Fact]
    public async Task CallerCancellationAfterAdmission_DurablyRecordsCancelledAudit() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        using CancellationTokenSource callerCts = new();
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(async callInfo => {
                CancellationToken ct = callInfo.Arg<CancellationToken>();
                await callerCts.CancelAsync();
                ct.ThrowIfCancellationRequested();
                return new AdminOperationResult(true, "op-never", "Never", null);
            });

        _ = await Should.ThrowAsync<OperationCanceledException>(async () =>
            await client.PostAsync("/api/v1/admin/projections/tenant-a/orders-view/pause", null, callerCts.Token));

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

        record.ShouldNotBeNull();
        record.State.ShouldBe(AdminAuditState.Cancelled);
        record.CompletedAtUtc.ShouldNotBeNull();
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        (await store.GetOpenAuditIdsAsync(TestContext.Current.CancellationToken)).ShouldNotContain(record.AuditId);
    }

    [Fact]
    public async Task DuplicateIdempotentRequest_ConvergesOnce_WhileConflictingActionOrTargetReturns409() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        int pauseCalls = 0;
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(_ => {
                Interlocked.Increment(ref pauseCalls);
                return new AdminOperationResult(true, "op-pause-1", "Paused", null);
            });
        _ = host.GetService<IProjectionCommandService>()
            .ResumeProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-resume", "Resumed", null));

        string key = UniqueIdHelper.GenerateSortableUniqueStringId();

        // 1. Original execution
        using HttpRequestMessage req1 = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        req1.Headers.Add(AdminAuditHeaders.IdempotencyKey, key);
        using HttpResponseMessage res1 = await client.SendAsync(req1, TestContext.Current.CancellationToken);
        res1.StatusCode.ShouldBe(HttpStatusCode.OK);
        string auditId1 = res1.Headers.GetValues(AdminAuditHeaders.AuditId).Single();

        // 2. Exact duplicate retry converges without re-executing
        using HttpRequestMessage req2 = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        req2.Headers.Add(AdminAuditHeaders.IdempotencyKey, key);
        using HttpResponseMessage res2 = await client.SendAsync(req2, TestContext.Current.CancellationToken);
        res2.StatusCode.ShouldBe(HttpStatusCode.OK);
        res2.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(auditId1);
        res2.Headers.GetValues(AdminAuditHeaders.OperationId).Single().ShouldBe(key);
        pauseCalls.ShouldBe(1);

        // 3. Reusing the same operationId for a DIFFERENT action returns 409 Conflict with zero side effects
        using HttpRequestMessage conflictReq = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/resume");
        conflictReq.Headers.Add(AdminAuditHeaders.IdempotencyKey, key);
        using HttpResponseMessage conflictRes = await client.SendAsync(conflictReq, TestContext.Current.CancellationToken);
        conflictRes.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _ = await host.GetService<IProjectionCommandService>().DidNotReceiveWithAnyArgs()
            .ResumeProjectionAsync(default!, default!, default);

        using JsonDocument conflictProblem = JsonDocument.Parse(await conflictRes.Content.ReadAsStringAsync());
        conflictProblem.RootElement.GetProperty(AdminAuditProblem.ExtensionReasonCode).GetString()
            .ShouldBe(AdminAuditReasonCodes.OperationIdentityConflict);
        string conflictAuditId = conflictProblem.RootElement.GetProperty(AdminAuditProblem.ExtensionAuditId).GetString().ShouldNotBeNull();
        conflictAuditId.ShouldNotBe(auditId1);

        // Original operation link still resolves to original Succeeded audit record.
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        (AdminAuditRecord Record, string ETag)? original = await store.GetByOperationAsync(
            AdminAuditScopeKind.Tenant,
            "tenant-a",
            key,
            TestContext.Current.CancellationToken);
        original.ShouldNotBeNull();
        original.Value.Record.AuditId.ShouldBe(auditId1);
        original.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
    }

    [Theory]
    [InlineData("__bearer_probe__", null)]
    [InlineData("bad key with spaces", null)]
    [InlineData("-starts-with-dash", null)]
    [InlineData("key-a", "key-b")]
    public async Task MalformedOrConflictingIdempotencyHeaders_Return400_PersistDeniedAudit_AndDoZeroWork(
        string customHeader,
        string? conflictingStandardHeader) {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        string headerValue = customHeader == "__bearer_probe__"
            ? string.Concat("Bea", "rer ", "probe-token-value")
            : customHeader;
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        _ = request.Headers.TryAddWithoutValidation(AdminAuditHeaders.IdempotencyKey, headerValue);
        if (conflictingStandardHeader is not null) {
            _ = request.Headers.TryAddWithoutValidation(AdminAuditHeaders.StandardIdempotencyKey, conflictingStandardHeader);
        }

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain("probe-token-value");
        body.ShouldNotContain(headerValue);
        _ = await host.GetService<IProjectionCommandService>().DidNotReceiveWithAnyArgs()
            .PauseProjectionAsync(default!, default!, default);

        string recordKey = host.AuditStateClient.WrittenKeys
            .Where(k => k.StartsWith("admin:audit:v1:record:", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ShouldHaveSingleItem();
        AdminAuditRecord? denial = await host.AuditStateClient.GetStateAsync<AdminAuditRecord>(
            "statestore",
            recordKey,
            consistencyMode: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        denial.ShouldNotBeNull();
        denial.State.ShouldBe(AdminAuditState.Denied);
        denial.Action.ShouldBe(AdminMutationAuditCatalog.ProjectionsPause);
        denial.ReasonCode.ShouldBe(AdminAuditReasonCodes.ValidationFailed);
        denial.TargetIdentity.ShouldBe("[redacted-scope]");
        string persistedJson = JsonSerializer.Serialize(denial, JsonOptions);
        persistedJson.ShouldNotContain("probe-token-value");
        persistedJson.ShouldNotContain(headerValue);
    }

    [Fact]
    public async Task MultiHostConcurrentRace_ExecutesOnce_PreservesImmutableIdentity_AndRejectsTerminalOverwrite() {
        using var host = new AdminTestHost(new FakeTimeProvider(), opts => opts.AuditReconciliationMinAgeSeconds = 0);
        using HttpClient clientA = host.CreateClient();
        using HttpClient clientB = host.CreateClient();
        clientA.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        clientB.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        TaskCompletionSource enteredBusiness = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseBusiness = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int businessCalls = 0;

        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "orders-view", Arg.Any<CancellationToken>())
            .Returns(async callInfo => {
                _ = callInfo;
                Interlocked.Increment(ref businessCalls);
                _ = enteredBusiness.TrySetResult();
                await releaseBusiness.Task;
                return new AdminOperationResult(true, "op-race", "Paused", null);
            });

        string sharedOpId = UniqueIdHelper.GenerateSortableUniqueStringId();
        using HttpRequestMessage reqA = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        reqA.Headers.Add(AdminAuditHeaders.IdempotencyKey, sharedOpId);
        using HttpRequestMessage reqB = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        reqB.Headers.Add(AdminAuditHeaders.IdempotencyKey, sharedOpId);

        Task<HttpResponseMessage> taskA = clientA.SendAsync(reqA, TestContext.Current.CancellationToken);
        await enteredBusiness.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Second host races while first host holds execution lease.
        HttpResponseMessage resB = await clientB.SendAsync(reqB, TestContext.Current.CancellationToken);
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(TestContext.Current.CancellationToken);
        releaseBusiness.SetResult();
        HttpResponseMessage resA = await taskA;

        resA.StatusCode.ShouldBe(HttpStatusCode.OK);
        resB.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string auditIdA = resA.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        string auditIdB = resB.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        auditIdB.ShouldBe(auditIdA);
        businessCalls.ShouldBe(1);

        // Direct CAS check: terminal Succeeded record can NEVER be overwritten by a stale ETag or non-terminal transition.
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        (AdminAuditRecord Record, string ETag)? current = await store.GetRecordAsync(auditIdA, TestContext.Current.CancellationToken);
        current.ShouldNotBeNull();
        current.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);

        AdminAuditRecord conflictingUpdate = current.Value.Record with {
            State = AdminAuditState.Failed,
            ReasonCode = "stale-overwrite",
            History = [.. current.Value.Record.History, new AdminAuditTransition(AdminAuditState.Succeeded, AdminAuditState.Failed, DateTimeOffset.UtcNow, "stale-overwrite", null)],
        };
        AdminAuditTransitionOutcome rejected = await store.TryAdvanceAsync(
            auditIdA,
            current.Value.ETag,
            conflictingUpdate,
            TestContext.Current.CancellationToken);
        rejected.Committed.ShouldBeFalse();
        rejected.Record.State.ShouldBe(AdminAuditState.Succeeded);

        // Distinct operation IDs produce distinct attributable records.
        using HttpRequestMessage distinctReq = new(HttpMethod.Post, "/api/v1/admin/projections/tenant-a/orders-view/pause");
        distinctReq.Headers.Add(AdminAuditHeaders.IdempotencyKey, UniqueIdHelper.GenerateSortableUniqueStringId());
        using HttpResponseMessage distinctRes = await clientA.SendAsync(distinctReq, TestContext.Current.CancellationToken);
        distinctRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        distinctRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldNotBe(auditIdA);
        businessCalls.ShouldBe(2);
    }

    [Fact]
    public async Task CrashAfterAcceptedLeaseExpiry_SingleTakeoverResumesOnce_PreservingOriginalAttribution() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => opts.AuditExecutionLeaseSeconds = 10);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        string admissionId = UniqueIdHelper.GenerateSortableUniqueStringId();
        DateTimeOffset now = clock.GetUtcNow();
        RestoredBackupAdmissionRequest payload = new(
            admissionId, "tenant-a", "orders", "order-1", 1, 5, "manifest-1",
            now.AddHours(-1), now, 1, KeyReferencePolicy.NoKeyReference, null, null, null, "operator-1");

        // Seed crashed Accepted record (before any business write happened -> NoEffectObserved).
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        string originalAuditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string originalCorrelation = UniqueIdHelper.GenerateSortableUniqueStringId();
        string target = AdminAuditSanitizer.BuildTargetIdentity("admission", admissionId);
        string fingerprint = AdminAuditSanitizer.ComputeRequestFingerprint(
            AdminMutationAuditCatalog.BackupsAdmissionSubmit, AdminAuditScopeKind.Tenant, "tenant-a", target,
            JsonSerializer.Serialize(payload with { OperatorActorId = string.Empty, CorrelationId = null }));

        AdminAuditRecord crashed = new(
            originalAuditId, admissionId, AdminMutationAuditCatalog.BackupsAdmissionSubmit, AdminAuditState.Accepted,
            "original-operator", "AdminFull:global_admin", AdminAuditScopeKind.Tenant, "tenant-a", target,
            originalCorrelation, fingerprint, now, now, null, AdminAuditReasonCodes.Accepted, target,
            now.AddDays(90), "crashed-host", now.AddSeconds(10), 0, null, null,
            [new AdminAuditTransition(null, AdminAuditState.Accepted, now, AdminAuditReasonCodes.Accepted, target)]);
        _ = await store.TryAdmitAsync(crashed, TestContext.Current.CancellationToken);

        int calls = 0;
        _ = host.GetService<IBackupCommandService>()
            .AdmitRestoredBackupAsync(Arg.Any<RestoredBackupAdmissionRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => {
                Interlocked.Increment(ref calls);
                return new RestoredBackupAdmissionResult(
                    admissionId,
                    RestoredBackupAdmissionState.Accepted,
                    "tenant-a",
                    "orders",
                    "order-1",
                    1,
                    5,
                    "manifest-1",
                    1,
                    KeyReferencePolicy.NoKeyReference,
                    null,
                    null,
                    RestoredBackupAdmissionResult.AcceptedCode,
                    CryptoShreddingNextAction.None,
                    null,
                    null,
                    "operator-1",
                    clock.GetUtcNow(),
                    IdempotentReplay: false);
            });

        // Advance past execution lease expiration so fenced crash takeover is permitted.
        clock.Advance(TimeSpan.FromSeconds(15));
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(TestContext.Current.CancellationToken);

        using HttpResponseMessage retryRes = await client.PostAsJsonAsync(
            "/api/v1/admin/backups/admissions",
            payload,
            TestContext.Current.CancellationToken);

        retryRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        retryRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(originalAuditId);
        calls.ShouldBe(1);

        (AdminAuditRecord Record, string ETag)? finalTuple = await store.GetRecordAsync(originalAuditId, TestContext.Current.CancellationToken);
        finalTuple.ShouldNotBeNull();
        finalTuple.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
        finalTuple.Value.Record.ActorSubject.ShouldBe("original-operator");
        finalTuple.Value.Record.CorrelationId.ShouldBe(originalCorrelation);
        finalTuple.Value.Record.RequestedAtUtc.ShouldBe(now);
        finalTuple.Value.Record.ReconciliationAttempts.ShouldBe(1);
    }

    [Fact]
    public async Task BackgroundReconciler_ResolvesAuthoritativeBusinessEvidence_AndRetainsAbandonedUnresolvedRecordsPastRetention() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => {
            opts.AuditExecutionLeaseSeconds = 10;
            opts.AuditReconciliationMinAgeSeconds = 5;
            opts.AuditRetentionDays = 30;
        });
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        AdminAuditReconciliationService reconciler = host.GetService<AdminAuditReconciliationService>();
        DateTimeOffset now = clock.GetUtcNow();

        // 1. Consistency check completed in DAPR state -> reconciles Pending -> Succeeded.
        string checkId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string checkAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.ConsistencyCheckTrigger, AdminAuditScopeKind.Tenant, "tenant-a",
            $"consistency-check:orders", $"consistency-check:{checkId}", AdminAuditState.Pending, now);
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            $"admin:consistency:{checkId}",
            new ConsistencyCheckResult(
                checkId, ConsistencyCheckStatus.Completed, "tenant-a", "orders",
                [ConsistencyCheckType.SequenceContinuity], now, now.AddSeconds(2), now.AddMinutes(30), 3, 0, [], false, null),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        // 2. Tenant command created via REAL POST /api/v1/admin/tenants -> EventStore writes CommandStatusKey("system", opId) -> reconciles Pending -> Succeeded.
        string tenantCmdId = UniqueIdHelper.GenerateSortableUniqueStringId();
        _ = host.GetService<ITenantCommandService>()
            .CreateTenantAsync(Arg.Any<CreateTenantRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, tenantCmdId, "Tenant creation queued.", null));
        using HttpClient adminClient = host.CreateClient();
        adminClient.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        using HttpResponseMessage createTenantRes = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/tenants",
            new CreateTenantRequest("tenant-a", "Tenant A", "Created"),
            TestContext.Current.CancellationToken);
        createTenantRes.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string tenantAuditId = createTenantRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            AdminStateStoreKeys.CommandStatusKey("system", tenantCmdId),
            new CommandStatusRecord(CommandStatus.Completed, now.AddSeconds(1), "tenant-a", 1, null, null, null),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        // 3. Snapshot job Done in DAPR storage index -> reconciles Accepted -> Succeeded.
        string snapOpId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string snapAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.StorageSnapshotCreate, AdminAuditScopeKind.Tenant, "tenant-a",
            "stream:orders/order-1", $"snapshot-job:{snapOpId}", AdminAuditState.Accepted, now, operationId: snapOpId);
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            StorageIndexKeys.TenantSnapshotJobs("tenant-a"),
            ScopedStorageIndex<SnapshotJob>.ForTenant("tenant-a", [
                new SnapshotJob(snapOpId, "tenant-a", "orders", "order-1", 5, SnapshotJobStatus.Done, now, now.AddSeconds(2), null, null, null),
            ]),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        // 4. A matching original receipt can establish submission success.
        string admissionId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string admissionAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.BackupsAdmissionSubmit, AdminAuditScopeKind.Tenant, "tenant-a",
            $"admission:{admissionId}", $"admission:{admissionId}", AdminAuditState.Accepted, now, operationId: admissionId);
        var submission = (await store.GetRecordAsync(admissionAuditId, TestContext.Current.CancellationToken))!.Value.Record;
        var accepted = new RestoredBackupAdmissionResult(admissionId, RestoredBackupAdmissionState.Accepted, "tenant-a", "orders",
            "order-1", 1, 5, "manifest-1", 1, KeyReferencePolicy.NoKeyReference, null, null, RestoredBackupAdmissionResult.AcceptedCode,
            CryptoShreddingNextAction.None, submission.CorrelationId, null, submission.ActorSubject, now, false);
        var receipt = new BackupAdmissionReceipt(submission.AuditId, admissionId, submission.Action, submission.RequestFingerprint, null, accepted);
        await host.AuditStateClient.SaveStateAsync("statestore", BackupAdmissionReceipt.Key(submission), receipt,
            stateOptions: null, metadata: null, cancellationToken: TestContext.Current.CancellationToken);

        // 5. Abandoned unresolved record with NO business evidence -> advances to Indeterminate and survives retention!
        string abandonedAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant, "tenant-a",
            "projection:abandoned-view", "projection-rebuild:tenant-a/abandoned-view", AdminAuditState.Accepted, now);

        // Advance clock past lease expiry + min reconciliation age, run sweep.
        clock.Advance(TimeSpan.FromSeconds(20));
        int processed = await reconciler.RunSweepOnceAsync(TestContext.Current.CancellationToken);
        processed.ShouldBe(5);

        (await store.GetRecordAsync(checkAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
        (await store.GetRecordAsync(tenantAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
        (await store.GetRecordAsync(snapAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
        (await store.GetRecordAsync(admissionAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);

        AdminAuditRecord abandoned = (await store.GetRecordAsync(abandonedAuditId, TestContext.Current.CancellationToken))!.Value.Record;
        abandoned.State.ShouldBe(AdminAuditState.Indeterminate);
        abandoned.ReasonCode.ShouldBe(AdminAuditReasonCodes.AbandonedUnresolved);
        abandoned.ReconciliationAttempts.ShouldBe(1);
        (await store.GetOpenAuditIdsAsync(TestContext.Current.CancellationToken)).ShouldBe([abandonedAuditId]);

        // Advance clock well beyond RetentionDays (60 days > 30 days) and confirm abandoned unresolved record is STILL discoverable with AgeSeconds.
        clock.Advance(TimeSpan.FromDays(60));
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        using HttpResponseMessage queryRes = await client.GetAsync(
            "/api/v1/admin/audit?tenantId=tenant-a&state=Indeterminate",
            TestContext.Current.CancellationToken);
        queryRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        PagedResult<AdminAuditSummary>? page = await queryRes.Content.ReadFromJsonAsync<PagedResult<AdminAuditSummary>>(JsonOptions, TestContext.Current.CancellationToken);
        page.ShouldNotBeNull();
        AdminAuditSummary item = page.Items.ShouldHaveSingleItem();
        item.AuditId.ShouldBe(abandonedAuditId);
        item.AgeSeconds.ShouldNotBeNull();
        item.AgeSeconds!.Value.ShouldBeGreaterThan(TimeSpan.FromDays(59).TotalSeconds);
    }

    [Fact]
    public async Task TimedOutTenantCreate_PreservesSystemEvidenceRef_AndReconcilesToSucceeded() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => opts.AuditReconciliationMinAgeSeconds = 0);
        string cmdId = UniqueIdHelper.GenerateSortableUniqueStringId();
        _ = host.GetService<ITenantCommandService>()
            .CreateTenantAsync(Arg.Any<CreateTenantRequest>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(false, cmdId, "Timed out", "timeout"));

        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        using HttpResponseMessage res = await client.PostAsJsonAsync(
            "/api/v1/admin/tenants",
            new CreateTenantRequest("tenant-a", "Tenant A", "Created"),
            TestContext.Current.CancellationToken);

        res.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string auditId = res.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        AdminAuditRecord initial = (await store.GetRecordAsync(auditId, TestContext.Current.CancellationToken))!.Value.Record;
        initial.State.ShouldBe(AdminAuditState.Indeterminate);
        initial.EvidenceReference.ShouldBe($"command:system:{cmdId}");

        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            AdminStateStoreKeys.CommandStatusKey("system", cmdId),
            new CommandStatusRecord(CommandStatus.Completed, clock.GetUtcNow().AddSeconds(1), "tenant-a", 1, null, null, null),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(TestContext.Current.CancellationToken);
        (await store.GetRecordAsync(auditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
    }

    [Fact]
    public async Task BackupEndpoints_DuplicateReplayPreservesDomainContract_DecisionDoesNotMisclassifyDeferred_AndCompletedCryptoShreddingReconcilesSucceeded() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => opts.AuditReconciliationMinAgeSeconds = 0);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        // Colon inside AdmissionId must survive evidence resolution cleanly.
        const string admissionId = "adm:2026:1";
        DateTimeOffset now = clock.GetUtcNow();
        RestoredBackupAdmissionRequest payload = new(
            admissionId, "tenant-a", "orders", "order-1", 1, 5, "manifest-1",
            now.AddHours(-1), now, 1, KeyReferencePolicy.NoKeyReference, null, null, null, "operator-1");
        RestoredBackupAdmissionResult acceptedResult = new(
            admissionId, RestoredBackupAdmissionState.Accepted, "tenant-a", "orders", "order-1", 1, 5, "manifest-1",
            1, KeyReferencePolicy.NoKeyReference, null, null, RestoredBackupAdmissionResult.AcceptedCode,
            CryptoShreddingNextAction.None, null, "domain-audit-1", "operator-1", now, IdempotentReplay: false);

        int submitCalls = 0;
        _ = host.GetService<IBackupCommandService>()
            .AdmitRestoredBackupAsync(Arg.Any<RestoredBackupAdmissionRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => {
                Interlocked.Increment(ref submitCalls);
                var admitted = call.Arg<RestoredBackupAdmissionRequest>();
                acceptedResult = acceptedResult with { DecisionActorId = admitted.OperatorActorId, CorrelationId = admitted.CorrelationId };
                return acceptedResult;
            });
        _ = host.GetService<IBackupQueryService>()
            .GetRestoreAdmissionAsync("tenant-a", admissionId, Arg.Any<CancellationToken>())
            .Returns(_ => acceptedResult);

        using HttpResponseMessage first = await client.PostAsJsonAsync("/api/v1/admin/backups/admissions", payload, TestContext.Current.CancellationToken);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpResponseMessage duplicate = await client.PostAsJsonAsync("/api/v1/admin/backups/admissions", payload, TestContext.Current.CancellationToken);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.OK);
        submitCalls.ShouldBe(1);

        RestoredBackupAdmissionResult? replayed = await duplicate.Content.ReadFromJsonAsync<RestoredBackupAdmissionResult>(JsonOptions, TestContext.Current.CancellationToken);
        replayed.ShouldNotBeNull();
        replayed.AdmissionId.ShouldBe(admissionId);
        replayed.BackupManifestId.ShouldBe("manifest-1");
        replayed.IdempotentReplay.ShouldBeTrue();
        using var conflict = await client.PostAsJsonAsync("/api/v1/admin/backups/admissions",
            payload with { BackupManifestId = "different-manifest" }, TestContext.Current.CancellationToken);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        submitCalls.ShouldBe(1);

        // Decision on pre-existing DeferredValidation must NOT be prematurely marked Failed by evidence resolver.
        const string decisionAdmissionId = "adm:2026:2";
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            DaprBackupCommandService.AdmissionKey("tenant-a", decisionAdmissionId),
            acceptedResult with { AdmissionId = decisionAdmissionId, State = RestoredBackupAdmissionState.DeferredValidation, AuditId = null },
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        string decisionAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.BackupsAdmissionDecision, AdminAuditScopeKind.Tenant, "tenant-a",
            $"admission:{decisionAdmissionId}/Quarantined", $"admission:{decisionAdmissionId}", AdminAuditState.Accepted, now);
        IAdminAuditEvidenceResolver resolver = host.GetService<IAdminAuditEvidenceResolver>();
        AdminAuditRecord decisionRec = (await store.GetRecordAsync(decisionAuditId, TestContext.Current.CancellationToken))!.Value.Record;
        (await resolver.ResolveAsync(decisionRec, TestContext.Current.CancellationToken))
            .Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);

        // A recent matching state with another decision ID cannot confirm our own operation.
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            DaprBackupCommandService.AdmissionKey("tenant-a", decisionAdmissionId),
            acceptedResult with { AdmissionId = decisionAdmissionId, State = RestoredBackupAdmissionState.Quarantined, AuditId = "dec-audit-9", DecidedAtUtc = now.AddSeconds(1) },
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        (await resolver.ResolveAsync(decisionRec, TestContext.Current.CancellationToken))
            .Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);

        var decision = acceptedResult with {
            AdmissionId = decisionAdmissionId, State = RestoredBackupAdmissionState.Quarantined, AuditId = decisionRec.AuditId,
            CorrelationId = decisionRec.CorrelationId, DecisionActorId = decisionRec.ActorSubject,
            ReasonCode = RestoredBackupAdmissionResult.QuarantinedCode, NextAction = CryptoShreddingNextAction.SubmitOperatorDecision,
        };
        var receipt = new BackupAdmissionReceipt(decisionRec.AuditId, decisionRec.OperationId, decisionRec.Action,
            decisionRec.RequestFingerprint, RestoredBackupAdmissionState.DeferredValidation, decision);
        var ct = TestContext.Current.CancellationToken;
        await host.AuditStateClient.SaveStateAsync("statestore", BackupAdmissionReceipt.Key(decisionRec), receipt, null, null, ct);
        (await resolver.ResolveAsync(decisionRec, ct)).Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);
        var transition = BackupAdmissionReceipt.DecisionEvent(decision, RestoredBackupAdmissionState.DeferredValidation);
        string eventKey = DaprBackupCommandService.AuditKey(decisionRec.AuditId);
        await host.AuditStateClient.SaveStateAsync("statestore", eventKey, transition with { CorrelationId = "other" }, null, null, ct);
        (await resolver.ResolveAsync(decisionRec, ct)).Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);
        await host.AuditStateClient.SaveStateAsync("statestore", eventKey, transition, null, null, ct);
        (await resolver.ResolveAsync(decisionRec, ct)).Disposition.ShouldBe(AdminAuditEvidenceDisposition.Succeeded);

        // Completed crypto-shredding workflow resolves to Succeeded (NOT Failed despite HTTP 409 resubmission status).
        const string wfId = "wf:2026:1";
        string wfAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.BackupsCryptoShreddingSubmit, AdminAuditScopeKind.Tenant, "tenant-a",
            $"crypto-shredding:{wfId}", $"workflow:{wfId}", AdminAuditState.Pending, now, operationId: wfId);
        CryptoShreddingWorkflowIdentity wfIdentity = new(wfId, "tenant-a", "orders", CryptoShreddingWorkflowScope.Aggregate, "order-1", null, null, KeyReferencePolicy.NoKeyReference, null);
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            DaprBackupCommandService.WorkflowIdKey("tenant-a", wfId),
            new CryptoShreddingWorkflowDecision(
                wfIdentity, CryptoShreddingWorkflowState.Completed, "completed", CryptoShreddingNextAction.None,
                null, "wf-audit-1", "operator-1", now.AddSeconds(2), true, false),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        AdminAuditRecord wfRec = (await store.GetRecordAsync(wfAuditId, TestContext.Current.CancellationToken))!.Value.Record;
        (await resolver.ResolveAsync(wfRec, TestContext.Current.CancellationToken))
            .Disposition.ShouldBe(AdminAuditEvidenceDisposition.Succeeded);
    }

    [Fact]
    public async Task ConsistencyCheckCrashWithNullEvidence_DoesNotDuplicateOnExpiredLeaseRetry() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => opts.AuditExecutionLeaseSeconds = 10);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        int triggerCalls = 0;
        _ = host.GetService<IConsistencyCommandService>()
            .TriggerCheckAsync("tenant-a", "orders", Arg.Any<IReadOnlyList<ConsistencyCheckType>>(), Arg.Any<CancellationToken>())
            .Returns(_ => {
                Interlocked.Increment(ref triggerCalls);
                return new AdminOperationResult(true, "chk-1", "Started", null);
            });

        // Fail post-side-effect terminalization write so audit record remains Accepted with null EvidenceReference.
        int recordWrites = 0;
        host.AuditStateClient.BeforeWrite = key => {
            if (key.StartsWith("admin:audit:v1:record:", StringComparison.Ordinal) && Interlocked.Increment(ref recordWrites) == 2) {
                throw new TimeoutException("Audit terminalization outage.");
            }
        };

        string key = UniqueIdHelper.GenerateSortableUniqueStringId();
        ConsistencyCheckRequest body = new("tenant-a", "orders", [ConsistencyCheckType.SequenceContinuity]);
        using HttpRequestMessage req1 = new(HttpMethod.Post, "/api/v1/admin/consistency/checks") { Content = JsonContent.Create(body) };
        req1.Headers.Add(AdminAuditHeaders.IdempotencyKey, key);
        (await client.SendAsync(req1, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        triggerCalls.ShouldBe(1);

        // Advance past lease expiry, clear outage, retry: MUST NOT re-execute TriggerCheckAsync!
        host.AuditStateClient.BeforeWrite = null;
        clock.Advance(TimeSpan.FromSeconds(15));
        using HttpRequestMessage req2 = new(HttpMethod.Post, "/api/v1/admin/consistency/checks") { Content = JsonContent.Create(body) };
        req2.Headers.Add(AdminAuditHeaders.IdempotencyKey, key);
        using HttpResponseMessage res2 = await client.SendAsync(req2, TestContext.Current.CancellationToken);

        res2.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        AdminOperationResult? payload2 = await res2.Content.ReadFromJsonAsync<AdminOperationResult>(JsonOptions, TestContext.Current.CancellationToken);
        payload2.ShouldNotBeNull();
        payload2.Success.ShouldBeFalse();
        payload2.State.ShouldBe("indeterminate");
        triggerCalls.ShouldBe(1);
    }

    [Fact]
    public async Task ReusedOperationIdWithDifferentMutatingParameters_Returns409ConflictWithZeroSideEffects() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        // 1. Dead-letters retry: same ActionId, same count=1, DIFFERENT messageIds -> 409 Conflict!
        _ = host.GetService<IDeadLetterCommandService>()
            .RetryDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "act-dl", "Retried", null));
        using HttpResponseMessage dl1 = await client.PostAsJsonAsync(
            "/api/v1/admin/dead-letters/tenant-a/retry",
            new DeadLetterActionRequest { MessageIds = ["msg-A"], ActionId = "act-dl-1" },
            TestContext.Current.CancellationToken);
        dl1.StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpResponseMessage dl2 = await client.PostAsJsonAsync(
            "/api/v1/admin/dead-letters/tenant-a/retry",
            new DeadLetterActionRequest { MessageIds = ["msg-B"], ActionId = "act-dl-1" },
            TestContext.Current.CancellationToken);
        dl2.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _ = await host.GetService<IDeadLetterCommandService>().Received(1)
            .RetryDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), "act-dl-1", Arg.Any<CancellationToken>());

        // 2. Tenant user add: same X-Idempotency-Key, same role, DIFFERENT UserId -> 409 Conflict!
        _ = host.GetService<ITenantCommandService>()
            .AddUserToTenantAsync("tenant-a", Arg.Any<string>(), "TenantReader", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-user", "Queued", null));
        using HttpRequestMessage u1 = new(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/users") { Content = JsonContent.Create(new AddTenantUserRequest("alice", "TenantReader")) };
        u1.Headers.Add(AdminAuditHeaders.IdempotencyKey, "key-user-1");
        (await client.SendAsync(u1, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using HttpRequestMessage u2 = new(HttpMethod.Post, "/api/v1/admin/tenants/tenant-a/users") { Content = JsonContent.Create(new AddTenantUserRequest("bob", "TenantReader")) };
        u2.Headers.Add(AdminAuditHeaders.IdempotencyKey, "key-user-1");
        (await client.SendAsync(u2, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _ = await host.GetService<ITenantCommandService>().Received(1)
            .AddUserToTenantAsync("tenant-a", Arg.Any<string>(), "TenantReader", Arg.Any<CancellationToken>());

        // 3. Snapshot policy set: same X-Idempotency-Key, DIFFERENT intervalEvents -> 409 Conflict!
        _ = host.GetService<IStorageCommandService>()
            .SetSnapshotPolicyAsync("tenant-a", "orders", "Order", Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-pol", "Set", null));
        using HttpRequestMessage p1 = new(HttpMethod.Put, "/api/v1/admin/storage/tenant-a/orders/Order/snapshot-policy?intervalEvents=100");
        p1.Headers.Add(AdminAuditHeaders.IdempotencyKey, "key-pol-1");
        (await client.SendAsync(p1, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using HttpRequestMessage p2 = new(HttpMethod.Put, "/api/v1/admin/storage/tenant-a/orders/Order/snapshot-policy?intervalEvents=500");
        p2.Headers.Add(AdminAuditHeaders.IdempotencyKey, "key-pol-1");
        (await client.SendAsync(p2, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _ = await host.GetService<IStorageCommandService>().Received(1)
            .SetSnapshotPolicyAsync("tenant-a", "orders", "Order", Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeadLetterPendingRetryPoll_AndProjectionRebuildReconciliation_AdvanceToSucceeded() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => opts.AuditReconciliationMinAgeSeconds = 0);
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        // 1. DeadLettersRetry returns Pending (Success=false) on 1st call, Succeeded on 2nd poll with same ActionId.
        int call = 0;
        _ = host.GetService<IDeadLetterCommandService>()
            .RetryDeadLettersAsync("tenant-a", Arg.Any<IReadOnlyList<string>>(), "act-poll-1", Arg.Any<CancellationToken>())
            .Returns(_ => Interlocked.Increment(ref call) == 1
                ? new AdminOperationResult(false, "act-poll-1", "Pending replay", null) { State = "pending" }
                : new AdminOperationResult(true, "act-poll-1", "Completed replay", null) { State = "completed" });

        DeadLetterActionRequest dlReq = new() { MessageIds = ["msg-1"], ActionId = "act-poll-1" };
        using HttpResponseMessage r1 = await client.PostAsJsonAsync("/api/v1/admin/dead-letters/tenant-a/retry", dlReq, TestContext.Current.CancellationToken);
        r1.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string dlAuditId = r1.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        r1.Headers.GetValues(AdminAuditHeaders.AuditState).Single().ShouldBe("pending");

        using var other = host.CreateClient();
        other.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean), new Claim(AdminClaimTypes.Tenant, "tenant-a"),
        ], subject: "another-operator");
        using var conflict = await other.PostAsJsonAsync("/api/v1/admin/dead-letters/tenant-a/retry", dlReq, TestContext.Current.CancellationToken);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await conflict.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        string deniedId = problem.GetProperty(AdminAuditProblem.ExtensionAuditId).GetString().ShouldNotBeNull();
        var denied = (await host.GetService<IAdminAuditStore>().GetRecordAsync(deniedId, TestContext.Current.CancellationToken))!.Value.Record;
        denied.ActorSubject.ShouldBe("another-operator");
        denied.State.ShouldBe(AdminAuditState.Denied);
        denied.ReasonCode.ShouldBe(AdminAuditReasonCodes.OperationIdentityConflict);
        call.ShouldBe(1);

        using HttpResponseMessage r2 = await client.PostAsJsonAsync("/api/v1/admin/dead-letters/tenant-a/retry", dlReq, TestContext.Current.CancellationToken);
        r2.StatusCode.ShouldBe(HttpStatusCode.OK);
        r2.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(dlAuditId);
        r2.Headers.GetValues(AdminAuditHeaders.AuditState).Single().ShouldBe("succeeded");
        call.ShouldBe(2);

        // 2. ProjectionReset reconciles Pending -> Succeeded only with the matching rebuild checkpoint.
        _ = host.GetService<IProjectionCommandService>()
            .ResetProjectionAsync("tenant-a", "orders-view", 0, Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "op-reset", "Reset queued", null));
        using HttpResponseMessage resetRes = await client.PostAsJsonAsync(
            "/api/v1/admin/projections/tenant-a/orders-view/reset",
            new Models.ProjectionResetRequest(0),
            TestContext.Current.CancellationToken);
        resetRes.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string resetAuditId = resetRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single();

        // Stale pre-request projection status does NOT falsely complete the reset.
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            "admin:projections:tenant-a",
            new List<ProjectionStatus> { new("orders-view", "tenant-a", ProjectionStatusType.Running, 0, 1.0, 0, 10, clock.GetUtcNow().AddMinutes(-5)) },
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(TestContext.Current.CancellationToken);
        (await store.GetRecordAsync(resetAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Pending);

        // Fresh activity on the projection is not evidence that this operation finished.
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            "admin:projections:tenant-a",
            new List<ProjectionStatus> { new("orders-view", "tenant-a", ProjectionStatusType.Running, 0, 1.0, 0, 10, clock.GetUtcNow().AddSeconds(5)) },
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(TestContext.Current.CancellationToken);
        (await store.GetRecordAsync(resetAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Pending);
        foreach (string operation in new[] { "other-operation", "op-reset" }) {
            await host.AuditStateClient.SaveStateAsync(
                "statestore",
                "projection-rebuild-checkpoints:tenant-a:orders-view:orders-view:*",
                new ProjectionRebuildCheckpoint("tenant-a", "orders-view", "orders-view", null, operation, 10,
                    ProjectionRebuildStatus.Succeeded, clock.GetUtcNow(), null),
                stateOptions: null,
                metadata: null,
                cancellationToken: TestContext.Current.CancellationToken);
            _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(TestContext.Current.CancellationToken);
            (await store.GetRecordAsync(resetAuditId, TestContext.Current.CancellationToken))!.Value.Record.State
                .ShouldBe(operation == "op-reset" ? AdminAuditState.Succeeded : AdminAuditState.Pending);
        }
    }

    [Fact]
    public async Task SnapshotRetry_FingerprintsTheFullAggregateIdentifier() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        client.DefaultRequestHeaders.Add(AdminAuditHeaders.IdempotencyKey, "snapshot-full-key");
        _ = host.GetService<IStorageCommandService>()
            .CreateSnapshotAsync("tenant-a", "orders", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "snapshot-job-1", "Queued", null));
        string prefix = new('a', 128);
        foreach (string suffix in new[] { "a", "b" }) {
            using HttpResponseMessage response = await client.PostAsync(
                $"/api/v1/admin/storage/tenant-a/orders/{prefix}{suffix}/snapshot", null, TestContext.Current.CancellationToken);
            if (suffix == "a") {
                response.IsSuccessStatusCode.ShouldBeTrue();
            }
            else {
                response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            }
        }
    }

    [Fact]
    public async Task ConsistencyRetry_DistinguishesUnrestrictedDomainFromLiteralAll() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        client.DefaultRequestHeaders.Add(AdminAuditHeaders.IdempotencyKey, "check-all-key");
        _ = host.GetService<IConsistencyCommandService>()
            .TriggerCheckAsync("tenant-a", Arg.Any<string?>(), Arg.Any<IReadOnlyList<ConsistencyCheckType>>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(true, "check-1", "Queued", null));
        foreach (string? domain in new string?[] { null, "all" }) {
            using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/admin/consistency/checks",
                new ConsistencyCheckRequest("tenant-a", domain, [ConsistencyCheckType.SequenceContinuity]), TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(domain is null ? HttpStatusCode.Accepted : HttpStatusCode.Conflict);
        }
    }

    [Fact]
    public async Task MismatchedFenceCannotServeOrAdmitARequest() {
        using var host = new AdminTestHost();
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        CancellationToken ct = TestContext.Current.CancellationToken;
        string id = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant,
            "tenant-a", "projection:orders-view", "projection:orders-view", AdminAuditState.Accepted, DateTimeOffset.UtcNow);
        AdminAuditRecord record = (await store.GetRecordAsync(id, ct))!.Value.Record;
        var link = new AdminAuditOperationLink(id, record.OperationId, record.Action, record.ScopeKind, record.TenantId,
            "mismatched", record.RequestedAtUtc);
        await host.AuditStateClient.SaveStateAsync("statestore", AdminAuditKeys.Operation(record.ScopeKind, record.TenantId, record.OperationId),
            link, stateOptions: null, metadata: null, cancellationToken: ct);
        _ = await Should.ThrowAsync<AdminAuditStoreCorruptException>(() =>
            store.GetByOperationAsync(record.ScopeKind, record.TenantId, record.OperationId, ct));
        _ = await Should.ThrowAsync<AdminAuditStoreCorruptException>(() =>
            store.TryAdmitAsync(record with { AuditId = UniqueIdHelper.GenerateSortableUniqueStringId() }, ct));
    }

    [Fact]
    public async Task CapacityCannotEvictEvidenceStillWithinRetention() {
        using var host = new AdminTestHost();
        CancellationToken ct = TestContext.Current.CancellationToken;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var entries = Enumerable.Range(0, 2000).Select(i => new AdminAuditIndexEntry(
            $"audit-{i}", $"op-{i}", AdminMutationAuditCatalog.ProjectionsPause, AdminAuditState.Succeeded,
            "tenant-a", now.AddSeconds(-i - 1), now.AddDays(30))).ToArray();
        await host.AuditStateClient.SaveStateAsync("statestore", AdminAuditKeys.GlobalIndex,
            new AdminAuditIndexDocument(1, entries), stateOptions: null, metadata: null, cancellationToken: ct);
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        _ = await Should.ThrowAsync<AdminAuditStoreUnavailableException>(() => SeedOpenAuditAsync(store,
            AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant, "tenant-a",
            "projection:orders-view", "projection:orders-view", AdminAuditState.Accepted, now));
        var index = await host.AuditStateClient.GetStateAsync<AdminAuditIndexDocument>(
            "statestore", AdminAuditKeys.GlobalIndex, consistencyMode: null, metadata: null, cancellationToken: ct);
        index.Entries.ShouldBe(entries);
        (await store.GetOpenAuditIdsAsync(ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task PreflightPartialIndexRollback_DoesNotOrphanGlobalIndex_AndReconcilerPrunesAndRotatesBeyondFiftyRecords() {
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        using var host = new AdminTestHost(clock, opts => {
            opts.AuditExecutionLeaseSeconds = 5;
            opts.AuditReconciliationMinAgeSeconds = 0;
        });
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, "tenant-a"),
            new Claim("eventstore:permission", "admin:read"),
            new Claim("eventstore:scope", Hexalith.EventStore.Contracts.Routing.AdminPlatformScopeCatalog.Namespace),
        ]);

        // 1. Fail TenantIndex write AFTER GlobalIndex + OpenReconciliationIndex succeeded -> must roll back cleanly.
        host.AuditStateClient.BeforeWrite = key => {
            if (key == AdminAuditKeys.TenantIndex("tenant-a")) {
                throw new TimeoutException("Tenant index write failed.");
            }
        };
        using HttpResponseMessage failedRes = await client.PostAsync(
            "/api/v1/admin/projections/tenant-a/orders-view/pause",
            content: null,
            TestContext.Current.CancellationToken);
        failedRes.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);

        host.AuditStateClient.BeforeWrite = null;
        using HttpRequestMessage globalQuery = new(HttpMethod.Get, "/api/v1/admin/audit");
        globalQuery.Headers.Add("X-Hexalith-Scope", Hexalith.EventStore.Contracts.Routing.AdminPlatformScopeCatalog.Namespace);
        using HttpResponseMessage globalRes = await client.SendAsync(globalQuery, TestContext.Current.CancellationToken);
        globalRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await host.GetService<IAdminAuditStore>().GetOpenAuditIdsAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();

        // 2. Seed 52 unresolved records + 1 reconcilable consistency check at #53, plus a stale terminal ID in open index.
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        DateTimeOffset now = clock.GetUtcNow();
        for (int i = 0; i < 52; i++) {
            _ = await SeedOpenAuditAsync(
                store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant, "tenant-a",
                $"projection:stuck-{i}", $"projection-rebuild:tenant-a/stuck-{i}", AdminAuditState.Accepted, now);
        }

        string checkId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string lateAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.ConsistencyCheckTrigger, AdminAuditScopeKind.Tenant, "tenant-a",
            "consistency-check:orders", $"consistency-check:{checkId}", AdminAuditState.Pending, now);
        await host.AuditStateClient.SaveStateAsync(
            "statestore",
            $"admin:consistency:{checkId}",
            new ConsistencyCheckResult(checkId, ConsistencyCheckStatus.Completed, "tenant-a", "orders",
                [ConsistencyCheckType.SequenceContinuity], now, now.AddSeconds(1), now.AddMinutes(30), 1, 0, [], false, null),
            stateOptions: null,
            metadata: null,
            cancellationToken: TestContext.Current.CancellationToken);

        clock.Advance(TimeSpan.FromSeconds(10));
        AdminAuditReconciliationService reconciler = host.GetService<AdminAuditReconciliationService>();
        _ = await reconciler.RunSweepOnceAsync(TestContext.Current.CancellationToken);
        _ = await reconciler.RunSweepOnceAsync(TestContext.Current.CancellationToken);

        // Sweep rotation must have reached record #53 and reconciled + pruned it!
        (await store.GetRecordAsync(lateAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Succeeded);
        (await store.GetOpenAuditIdsAsync(TestContext.Current.CancellationToken)).ShouldNotContain(lateAuditId);
    }

    [Fact]
    public async Task BlankErrorCode_DaprException_HttpRequestExceptionErrorCode_StaleEtag_AndOptionsValidator_AreEnforced() {
        using var host = new AdminTestHost();
        using HttpClient client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");

        // 1. Blank ErrorCode ("") on failed AdminOperationResult must not cause HTTP 500 or strand record in Accepted.
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "blank-err", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(false, "op-blank", "Rejected", string.Empty));
        using HttpResponseMessage blankRes = await client.PostAsync(
            "/api/v1/admin/projections/tenant-a/blank-err/pause", null, TestContext.Current.CancellationToken);
        string blankAuditId = blankRes.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        IAdminAuditStore store = host.GetService<IAdminAuditStore>();
        (await store.GetRecordAsync(blankAuditId, TestContext.Current.CancellationToken))!.Value.Record.State.ShouldBe(AdminAuditState.Failed);

        // 2. Service returning "HttpRequestException" or "504" ErrorCode classifies as Indeterminate (HTTP 202), not terminal Failed.
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "net-err", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(false, "op-net", "Connection reset", "HttpRequestException"));
        using HttpResponseMessage netRes = await client.PostAsync(
            "/api/v1/admin/projections/tenant-a/net-err/pause", null, TestContext.Current.CancellationToken);
        netRes.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        netRes.Headers.GetValues(AdminAuditHeaders.AuditState).Single().ShouldBe("indeterminate");

        // 3. DaprException wrapping Grpc.Core.RpcException(Unavailable) classifies as Indeterminate (HTTP 202).
        _ = host.GetService<IProjectionCommandService>()
            .PauseProjectionAsync("tenant-a", "dapr-err", Arg.Any<CancellationToken>())
            .Returns<Task<AdminOperationResult>>(_ => throw new Dapr.DaprException(
                "Dapr call failed",
                new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unavailable, "sidecar busy"))));
        using HttpResponseMessage daprRes = await client.PostAsync(
            "/api/v1/admin/projections/tenant-a/dapr-err/pause", null, TestContext.Current.CancellationToken);
        daprRes.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        daprRes.Headers.GetValues(AdminAuditHeaders.AuditState).Single().ShouldBe("indeterminate");

        // 4. Direct store CAS rejects stale ETag on non-terminal record and throws InvalidOperationException on mutated immutable field.
        string openAuditId = await SeedOpenAuditAsync(
            store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant, "tenant-a",
            "projection:cas", "projection-rebuild:tenant-a/cas", AdminAuditState.Accepted, DateTimeOffset.UtcNow);
        (AdminAuditRecord Record, string ETag) loaded = (await store.GetRecordAsync(openAuditId, TestContext.Current.CancellationToken))!.Value;
        AdminAuditRecord nextSucceeded = loaded.Record with {
            State = AdminAuditState.Succeeded,
            CompletedAtUtc = loaded.Record.RequestedAtUtc,
            History = [.. loaded.Record.History, new AdminAuditTransition(AdminAuditState.Accepted, AdminAuditState.Succeeded, loaded.Record.RequestedAtUtc, AdminAuditReasonCodes.Completed, null)],
        };
        (await store.TryAdvanceAsync(openAuditId, "stale-etag", nextSucceeded, TestContext.Current.CancellationToken))
            .Committed.ShouldBeFalse();
        _ = await Should.ThrowAsync<InvalidOperationException>(() => store.TryAdvanceAsync(
            openAuditId,
            loaded.ETag,
            nextSucceeded with { ActorSubject = "tampered-actor" },
            TestContext.Current.CancellationToken));

        // 5. AdminServerOptionsValidator enforces audit bounds.
        AdminServerOptionsValidator validator = new();
        validator.Validate(null, new AdminServerOptions { AuditRetentionDays = 7 }).Failed.ShouldBeTrue();
        validator.Validate(null, new AdminServerOptions { AuditPersistenceTimeoutSeconds = 0 }).Failed.ShouldBeTrue();
        validator.Validate(null, new AdminServerOptions { AuditExecutionLeaseSeconds = 1 }).Failed.ShouldBeTrue();
        validator.Validate(null, new AdminServerOptions { MaxAuditPageSize = 0 }).Failed.ShouldBeTrue();
        validator.Validate(null, new AdminServerOptions { MaxAuditExportRecords = 0 }).Failed.ShouldBeTrue();
        validator.Validate(null, new AdminServerOptions()).Succeeded.ShouldBeTrue();
    }

    /// <summary>A lost fence acknowledgement may already have published our own admission.</summary>
    [Fact]
    public async Task FenceAcknowledgementLossKeepsWinningPrimaryAndRepairsReferencesAsync() {
        using var host = new AdminTestHost();
        var store = host.GetService<IAdminAuditStore>();
        var ct = TestContext.Current.CancellationToken;
        var state = host.AuditStateClient;
        string original = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant,
            "tenant-a", "projection:orders", "projection:orders", AdminAuditState.Accepted, DateTimeOffset.UtcNow);
        var intent = (await store.GetRecordAsync(original, ct))!.Value.Record with {
            AuditId = UniqueIdHelper.GenerateSortableUniqueStringId(), OperationId = "ambiguous-fence",
        };
        string key = AdminAuditKeys.Operation(intent.ScopeKind, intent.TenantId, intent.OperationId);
        var link = new AdminAuditOperationLink(intent.AuditId, intent.OperationId, intent.Action, intent.ScopeKind, intent.TenantId,
            intent.RequestFingerprint, intent.RequestedAtUtc);
        state.BeforeWrite = candidate => {
            if (candidate == key) {
                state.BeforeWrite = null;
                state.WrittenKeys.Count(k => k == AdminAuditKeys.OpenReconciliationIndex).ShouldBe(2);
                state.SaveStateAsync("statestore", key, link, null, null, ct).IsCompletedSuccessfully.ShouldBeTrue();
                throw new Dapr.DaprException("Lost acknowledgement", new TimeoutException());
            }
        };
        (await store.TryAdmitAsync(intent, ct)).IsNewAdmission.ShouldBeTrue();
        (await store.GetByOperationAsync(intent.ScopeKind, intent.TenantId, intent.OperationId, ct))!.Value.Record.AuditId.ShouldBe(intent.AuditId);
        await state.SaveStateAsync("statestore", AdminAuditKeys.OpenReconciliationIndex, new AdminAuditOpenIndexDocument(1, [original]), null, null, ct);
        await state.SaveStateAsync("statestore", AdminAuditKeys.GlobalIndex, new AdminAuditIndexDocument(1, []), null, null, ct);
        await state.SaveStateAsync("statestore", AdminAuditKeys.TenantIndex("tenant-a"), new AdminAuditIndexDocument(1, []), null, null, ct);
        var loser = intent with { AuditId = UniqueIdHelper.GenerateSortableUniqueStringId() };
        var duplicate = await store.TryAdmitAsync(loser, ct);
        duplicate.IsNewAdmission.ShouldBeFalse();
        duplicate.Record.AuditId.ShouldBe(intent.AuditId);
        (await store.GetOpenAuditIdsAsync(ct)).ShouldContain(intent.AuditId);
        (await store.GetIndexEntriesAsync("tenant-a", ct)).Single().AuditId.ShouldBe(intent.AuditId);
        (await store.GetIndexEntriesAsync(null, ct)).Single().AuditId.ShouldBe(intent.AuditId);

        await state.SaveStateAsync("statestore", AdminAuditKeys.Record(loser.AuditId), loser, null, null, ct);
        await state.SaveStateAsync("statestore", AdminAuditKeys.OpenReconciliationIndex,
            new AdminAuditOpenIndexDocument(1, [original, intent.AuditId, loser.AuditId]), null, null, ct);
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(ct);
        (await store.GetRecordAsync(loser.AuditId, ct)).ShouldBeNull();
        (await store.GetOpenAuditIdsAsync(ct)).ShouldBe([original, intent.AuditId]);
    }

    /// <summary>Unsupported discovery state must remain byte-for-byte unchanged on failed admission.</summary>
    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public async Task CorruptOpenIndexIsNeverReplacedAsync(int version, bool nullIds) {
        using var host = new AdminTestHost();
        var ct = TestContext.Current.CancellationToken;
        var state = host.AuditStateClient;
        string key = AdminAuditKeys.OpenReconciliationIndex;
        await state.SaveStateAsync("statestore", key, new AdminAuditOpenIndexDocument(version, nullIds ? null! : ["existing"]), null, null, ct);
        var store = host.GetService<IAdminAuditStore>();
        _ = await Should.ThrowAsync<AdminAuditStoreUnavailableException>(() => SeedOpenAuditAsync(store,
            AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant, "tenant-a",
            "projection:orders", "projection:orders", AdminAuditState.Accepted, DateTimeOffset.UtcNow));
        state.WrittenKeys.Count(k => k == key).ShouldBe(1);
        state.WrittenKeys.ShouldNotContain(k => k.StartsWith("admin:audit:v1:op:", StringComparison.Ordinal));
        _ = await Should.ThrowAsync<AdminAuditStoreCorruptException>(() => store.GetOpenAuditIdsAsync(ct));
    }

    /// <summary>A terminal primary remains discoverable while either query projection is stale.</summary>
    [Fact]
    public async Task SweepRepairsStaleTerminalIndexesBeforePruningAsync() {
        using var host = new AdminTestHost();
        var ct = TestContext.Current.CancellationToken;
        var store = host.GetService<IAdminAuditStore>();
        string id = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant,
            "tenant-a", "projection:orders", "projection:orders", AdminAuditState.Accepted, DateTimeOffset.UtcNow);
        var (record, etag) = (await store.GetRecordAsync(id, ct))!.Value;
        host.AuditStateClient.BeforeWrite = key => {
            if (key == AdminAuditKeys.TenantIndex("tenant-a")) {
                throw new TimeoutException();
            }
        };
        var terminal = record with {
            State = AdminAuditState.Succeeded, CompletedAtUtc = record.RequestedAtUtc,
            History = [.. record.History, new AdminAuditTransition(record.State, AdminAuditState.Succeeded,
                record.RequestedAtUtc, AdminAuditReasonCodes.Completed, null)],
        };
        (await store.TryAdvanceAsync(id, etag, terminal, ct)).Committed.ShouldBeTrue();
        var sweep = host.GetService<AdminAuditReconciliationService>();
        _ = await sweep.RunSweepOnceAsync(ct);
        (await store.GetIndexEntriesAsync("tenant-a", ct)).Single().State.ShouldBe(AdminAuditState.Accepted);
        (await store.GetOpenAuditIdsAsync(ct)).ShouldContain(id);
        host.AuditStateClient.BeforeWrite = null;
        _ = await sweep.RunSweepOnceAsync(ct);
        (await store.GetOpenAuditIdsAsync(ct)).ShouldBeEmpty();
        (await store.GetIndexEntriesAsync("tenant-a", ct)).Single().State.ShouldBe(AdminAuditState.Succeeded);
        (await store.GetIndexEntriesAsync(null, ct)).Single().State.ShouldBe(AdminAuditState.Succeeded);
    }

    /// <summary>An earlier cancellation cannot establish the outcome of another cancel request.</summary>
    [Fact]
    public async Task ExistingCancellationCannotProveAnotherRequestAsync() {
        using var host = new AdminTestHost();
        var ct = TestContext.Current.CancellationToken;
        var store = host.GetService<IAdminAuditStore>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await host.AuditStateClient.SaveStateAsync("statestore", "admin:consistency:check-1",
            new ConsistencyCheckResult("check-1", ConsistencyCheckStatus.Cancelled, "tenant-a", "orders", [],
                now.AddMinutes(-2), now.AddMinutes(-1), now.AddMinutes(1), 0, 0, [], false, null), null, null, ct);
        string id = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.ConsistencyCheckCancel, AdminAuditScopeKind.Global,
            null, "consistency-check:check-1", "consistency-check:check-1", AdminAuditState.Accepted, now);
        var record = (await store.GetRecordAsync(id, ct))!.Value.Record;
        (await host.GetService<IAdminAuditEvidenceResolver>().ResolveAsync(record, ct)).Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);
    }

    /// <summary>A later admission decision cannot override the submission or supply missing attribution.</summary>
    [Fact]
    public async Task SubmissionRecoveryRequiresOriginalReceiptAsync() {
        using var host = new AdminTestHost();
        var ct = TestContext.Current.CancellationToken;
        var store = host.GetService<IAdminAuditStore>();
        var resolver = host.GetService<IAdminAuditEvidenceResolver>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string id = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.BackupsAdmissionSubmit, AdminAuditScopeKind.Tenant,
            "tenant-a", "admission:backup-1", "admission:backup-1", AdminAuditState.Accepted, now, "backup-1");
        var record = (await store.GetRecordAsync(id, ct))!.Value.Record;
        var accepted = new RestoredBackupAdmissionResult("backup-1", RestoredBackupAdmissionState.Accepted, "tenant-a", "orders",
            "order-1", 1, 5, "manifest-1", 1, KeyReferencePolicy.NoKeyReference, null, null, RestoredBackupAdmissionResult.AcceptedCode,
            CryptoShreddingNextAction.None, record.CorrelationId, "later-decision", record.ActorSubject, now, false);
        await host.AuditStateClient.SaveStateAsync("statestore", DaprBackupCommandService.AdmissionKey("tenant-a", "backup-1"), accepted, null, null, ct);
        (await resolver.ResolveAsync(record, ct)).Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);
        var deferred = accepted with {
            State = RestoredBackupAdmissionState.DeferredValidation, AuditId = null, NextAction = CryptoShreddingNextAction.ProvideRestoreEvidence,
            ReasonCode = RestoredBackupAdmissionResult.DeferredValidationCode,
        };
        var receipt = new BackupAdmissionReceipt(id, record.OperationId, record.Action, record.RequestFingerprint, null, deferred);
        foreach (var wrong in new[] {
            receipt with { OperationId = "wrong" }, receipt with { RequestFingerprint = "wrong" },
            receipt with { Result = deferred with { TenantId = "tenant-b" } },
            receipt with { Result = deferred with { CorrelationId = "other" } },
            receipt with { Result = deferred with { DecisionActorId = "other" } },
            receipt with { Result = deferred with { State = RestoredBackupAdmissionState.Accepted } },
        }) {
            await host.AuditStateClient.SaveStateAsync("statestore", BackupAdmissionReceipt.Key(record), wrong, null, null, ct);
            (await resolver.ResolveAsync(record, ct)).Disposition.ShouldBe(AdminAuditEvidenceDisposition.Unknown);
        }

        await host.AuditStateClient.SaveStateAsync("statestore", BackupAdmissionReceipt.Key(record), receipt, null, null, ct);
        var resolved = await resolver.ResolveAsync(record, ct);
        resolved.Disposition.ShouldBe(AdminAuditEvidenceDisposition.Failed);
        resolved.CachedOutcome!.HttpStatusCode.ShouldBe(503);
    }

    /// <summary>Publication failures remain recoverable unless the status proves there will be no retry.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(null)]
    [InlineData(false)]
    public async Task PublishFailureRequiresExplicitFinalDispositionAsync(bool? retryable) {
        using var host = new AdminTestHost(configureOptions: opts => opts.AuditReconciliationMinAgeSeconds = 0);
        var store = host.GetService<IAdminAuditStore>();
        var sweep = host.GetService<AdminAuditReconciliationService>();
        var ct = TestContext.Current.CancellationToken;
        string commandId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string key = AdminStateStoreKeys.CommandStatusKey("system", commandId);
        string id = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.TenantsCreate, AdminAuditScopeKind.Tenant,
            "tenant-a", "tenant:tenant-a", $"command:system:{commandId}", AdminAuditState.Pending, DateTimeOffset.UtcNow);
        var status = new CommandStatusRecord(CommandStatus.PublishFailed, DateTimeOffset.UtcNow, "tenant-a",
            null, null, null, null, Retryable: retryable);
        await host.AuditStateClient.SaveStateAsync("statestore", key, status, null, null, ct);
        _ = await sweep.RunSweepOnceAsync(ct);
        (await store.GetRecordAsync(id, ct))!.Value.Record.State.ShouldBe(retryable is false ? AdminAuditState.Failed : AdminAuditState.Pending);

        await host.AuditStateClient.SaveStateAsync("statestore", key,
            status with { Status = CommandStatus.Completed, Retryable = null, EventCount = 1 }, null, null, ct);
        _ = await sweep.RunSweepOnceAsync(ct);
        (await store.GetRecordAsync(id, ct))!.Value.Record.State.ShouldBe(retryable is false ? AdminAuditState.Failed : AdminAuditState.Succeeded);
    }

    /// <summary>A later snapshot of the same stream and sequence cannot prove a prior ambiguous attempt.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SnapshotJobReplacementCannotConfirmLostEvidenceAsync(bool reuseJobKey) {
        using var host = new AdminTestHost(configureOptions: opts => opts.AuditReconciliationMinAgeSeconds = 0);
        var ct = TestContext.Current.CancellationToken;
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        string digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("tenant-a|orders|order-1|5"u8));
        string jobId = reuseJobKey ? $"manual-snapshot-{digest}" : UniqueIdHelper.GenerateSortableUniqueStringId();
        if (reuseJobKey) {
            client.DefaultRequestHeaders.Add(AdminAuditHeaders.IdempotencyKey, jobId);
        }

        _ = host.GetService<IStorageCommandService>().CreateSnapshotAsync("tenant-a", "orders", "order-1", Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(false, jobId, "Lost job evidence", "JobEvidenceWriteFailed"));
        using var response = await client.PostAsync("/api/v1/admin/storage/tenant-a/orders/order-1/snapshot", null, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string id = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        var store = host.GetService<IAdminAuditStore>();
        var record = (await store.GetRecordAsync(id, ct))!.Value.Record;
        record.EvidenceReference.ShouldBe($"snapshot-job:{jobId}");
        var later = record.RequestedAtUtc.AddSeconds(1);
        await host.AuditStateClient.SaveStateAsync("statestore", StorageIndexKeys.TenantSnapshotJobs("tenant-a"),
            ScopedStorageIndex<SnapshotJob>.ForTenant("tenant-a", [
                new SnapshotJob(jobId, "tenant-a", "orders", "order-1", 5, SnapshotJobStatus.Done, later, later, null, null, null),
            ]), null, null, ct);
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(ct);
        (await store.GetRecordAsync(id, ct))!.Value.Record.State.ShouldBe(AdminAuditState.Indeterminate);
        (await store.GetOpenAuditIdsAsync(ct)).ShouldContain(id);
    }

    /// <summary>Only a valid generated check identifier survives a timeout and permits recovery.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TimedOutConsistencyCheckRecoversByGeneratedIdAsync(bool valid) {
        using var host = new AdminTestHost(configureOptions: opts => opts.AuditReconciliationMinAgeSeconds = 0);
        var ct = TestContext.Current.CancellationToken;
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        string checkId = valid ? UniqueIdHelper.GenerateSortableUniqueStringId() : "error-no-operation";
        _ = host.GetService<IConsistencyCommandService>()
            .TriggerCheckAsync("tenant-a", "orders", Arg.Any<IReadOnlyList<ConsistencyCheckType>>(), Arg.Any<CancellationToken>())
            .Returns(new AdminOperationResult(false, checkId, "Timed out", "TIMEOUT"));
        using var response = await client.PostAsJsonAsync("/api/v1/admin/consistency/checks",
            new ConsistencyCheckRequest("tenant-a", "orders", [ConsistencyCheckType.SequenceContinuity]), ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string id = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        var store = host.GetService<IAdminAuditStore>();
        var record = (await store.GetRecordAsync(id, ct))!.Value.Record;
        record.State.ShouldBe(AdminAuditState.Indeterminate);
        record.EvidenceReference.ShouldBe(valid ? $"consistency-check:{checkId}" : null);
        var now = DateTimeOffset.UtcNow;
        await host.AuditStateClient.SaveStateAsync("statestore", $"admin:consistency:{checkId}",
            new ConsistencyCheckResult(checkId, ConsistencyCheckStatus.Completed, "tenant-a", "orders",
                [ConsistencyCheckType.SequenceContinuity], now, now, now.AddMinutes(30), 1, 0, [], false, null), null, null, ct);
        _ = await host.GetService<AdminAuditReconciliationService>().RunSweepOnceAsync(ct);
        (await store.GetRecordAsync(id, ct))!.Value.Record.State.ShouldBe(valid ? AdminAuditState.Succeeded : AdminAuditState.Indeterminate);
    }

    /// <summary>Internal cancellation produces a safe unavailable response. Caller disconnects still propagate.</summary>
    [Fact]
    public async Task RecordReadDistinguishesStoreTimeoutFromCallerCancellationAsync() {
        using var host = new AdminTestHost();
        var store = host.GetService<IAdminAuditStore>();
        var ct = TestContext.Current.CancellationToken;
        string id = await SeedOpenAuditAsync(store, AdminMutationAuditCatalog.ProjectionsPause, AdminAuditScopeKind.Tenant,
            "tenant-a", "projection:orders", "projection:orders", AdminAuditState.Accepted, DateTimeOffset.UtcNow);
        host.AuditStateClient.BeforeRead = key => {
            if (key == AdminAuditKeys.Record(id)) {
                throw new OperationCanceledException("internal diagnostic");
            }
        };
        _ = await Should.ThrowAsync<AdminAuditStoreUnavailableException>(() => store.GetRecordAsync(id, ct));
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = CreateGlobalAdminHeader("tenant-a");
        using var response = await client.GetAsync($"/api/v1/admin/audit/{id}?tenantId=tenant-a", ct);
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        string body = await response.Content.ReadAsStringAsync(ct);
        body.ShouldContain(AdminAuditReasonCodes.AuditUnavailable);
        body.ShouldNotContain("internal diagnostic");
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();
        _ = await Should.ThrowAsync<OperationCanceledException>(() => store.GetRecordAsync(id, caller.Token));
    }

    private static async Task<string> SeedOpenAuditAsync(
        IAdminAuditStore store,
        string action,
        AdminAuditScopeKind scopeKind,
        string? tenantId,
        string target,
        string evidenceRef,
        AdminAuditState state,
        DateTimeOffset now,
        string? operationId = null) {
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string opId = operationId ?? UniqueIdHelper.GenerateSortableUniqueStringId();
        string corrId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string fingerprint = AdminAuditSanitizer.ComputeRequestFingerprint(action, scopeKind, tenantId, target);

        AdminAuditRecord accepted = new(
            auditId, opId, action, AdminAuditState.Accepted, "operator-1", "AdminFull:global_admin",
            scopeKind, tenantId, target, corrId, fingerprint, now, now, null, AdminAuditReasonCodes.Accepted, evidenceRef,
            now.AddDays(30), "host-1", now.AddSeconds(10), 0, null, null,
            [new AdminAuditTransition(null, AdminAuditState.Accepted, now, AdminAuditReasonCodes.Accepted, evidenceRef)]);

        AdminAuditAdmissionOutcome admitted = await store.TryAdmitAsync(accepted, TestContext.Current.CancellationToken);
        if (state == AdminAuditState.Pending) {
            AdminAuditRecord pending = admitted.Record with {
                State = AdminAuditState.Pending,
                ReasonCode = AdminAuditReasonCodes.PendingEvidence,
                LeaseOwner = null,
                LeaseExpiresAtUtc = null,
                History = [.. admitted.Record.History, new AdminAuditTransition(AdminAuditState.Accepted, AdminAuditState.Pending, now, AdminAuditReasonCodes.PendingEvidence, evidenceRef)],
            };
            _ = await store.TryAdvanceAsync(auditId, admitted.ETag, pending, TestContext.Current.CancellationToken);
        }

        return auditId;
    }

    private static System.Net.Http.Headers.AuthenticationHeaderValue CreateGlobalAdminHeader(string tenantId)
        => AdminTestBearer.Header([
            new Claim("global_admin", "true", ClaimValueTypes.Boolean),
            new Claim(AdminClaimTypes.Tenant, tenantId),
        ]);
}
