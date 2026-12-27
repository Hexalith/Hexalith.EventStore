using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Exercises the Admin HTTP pipeline against two daprd processes sharing one owned Redis store.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class AdminMutationAuditLiveSidecarTests
{
    private const string Store = "statestore";
    private const string Tenant = "tenant-a";

    /// <summary>One dispatch survives a race, Redis restart, competing reconcilers and a duplicate HTTP request.</summary>
    [Fact]
    public async Task ConcurrentProvisioningSurvivesRestartAndReconcilesOnce()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var redis = new RouteCatalogDevelopmentRedis();
        await redis.StartAsync(persistent: true);
        string operation = UniqueIdHelper.GenerateSortableUniqueStringId();
        string appId = $"audit-{operation.ToLowerInvariant()}";
        string auditId;
        string messageId;
        string receiptTag;
        string pendingTag;
        AdminAuditRecord pending;
        await using (var first = new DaprStateSidecarFixture { AppId = appId, RedisEndpoint = redis.Endpoint })
        await using (var second = new DaprStateSidecarFixture { AppId = appId, RedisEndpoint = redis.Endpoint })
        {
            await Task.WhenAll(first.InitializeAsync().AsTask(), second.InitializeAsync().AsTask());
            using var a = Connect(first);
            using var b = Connect(second);
            await using var issuer = new ActivityOwnerFactory(a);
            await using var hostA = new ProvisioningAdminFactory(a, issuer.Settings);
            await using var hostB = new ProvisioningAdminFactory(b, issuer.Settings);
            using var clientA = CreateClient(hostA, issuer, operation);
            using var clientB = CreateClient(hostB, issuer, operation);
            var results = await Task.WhenAll(SubmitAsync(clientA, ct), SubmitAsync(clientB, ct));
            auditId = results.Distinct().ShouldHaveSingleItem();
            var receipt = await b.GetStateAndETagAsync<JsonElement>(Store, "provisioning-receipt", cancellationToken: ct);
            receipt.Item1.GetProperty("aggregateId").GetString().ShouldBe(Tenant);
            messageId = receipt.Item1.GetProperty("messageId").GetString().ShouldNotBeNull();
            receiptTag = receipt.Item2;
            receiptTag.ShouldNotBeNullOrWhiteSpace();
            (hostA.Dispatches + hostB.Dispatches).ShouldBe(1);
            (pending, pendingTag) = await b.GetStateAndETagAsync<AdminAuditRecord>(Store, AdminAuditKeys.Record(auditId), cancellationToken: ct);
            pending.State.ShouldBe(AdminAuditState.Pending);
            pending.OperationId.ShouldBe(operation);
            pending.EvidenceReference.ShouldBe($"command:system:{messageId}");
            pending.History[0].EvidenceReference.ShouldBe($"command:system:{messageId}");
            pending.ActorSubject.ShouldBe("alice");
            pending.TenantId.ShouldBe(Tenant);
            pending.Action.ShouldBe(AdminMutationAuditCatalog.TenantsCreate);
            pending.History.Select(x => x.ToState).ShouldBe([AdminAuditState.Accepted, AdminAuditState.Pending]);
        }

        await redis.RestartAsync();
        await using var left = new DaprStateSidecarFixture { AppId = appId, RedisEndpoint = redis.Endpoint };
        await using var right = new DaprStateSidecarFixture { AppId = appId, RedisEndpoint = redis.Endpoint };
        await Task.WhenAll(left.InitializeAsync().AsTask(), right.InitializeAsync().AsTask());
        using var state = Connect(left);
        using var peer = Connect(right);
        await using var identity = new ActivityOwnerFactory(state);
        await using var restarted = new ProvisioningAdminFactory(state, identity.Settings);
        await using var rival = new ProvisioningAdminFactory(peer, identity.Settings);
        using var client = CreateClient(restarted, identity, operation);
        using var scope = restarted.Services.CreateScope();
        using var otherScope = rival.Services.CreateScope();
        string key = AdminAuditKeys.Record(auditId);
        var recovered = await peer.GetStateAndETagAsync<AdminAuditRecord>(Store, key, cancellationToken: ct);
        recovered.Item2.ShouldBe(pendingTag);
        recovered.Item1.HasSameImmutableIdentity(pending).ShouldBeTrue();
        recovered.Item1.State.ShouldBe(AdminAuditState.Pending);
        await state.SaveStateAsync(Store, $"system:{messageId}:status",
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, Tenant, 1, null, null, null), cancellationToken: ct);
        var coordinators = new[] { scope, otherScope }.Select(s => s.ServiceProvider.GetRequiredService<IAdminMutationAuditCoordinator>());
        await Task.WhenAll(coordinators.Select(c => c.TryReconcileAsync(auditId, ct)));

        var (terminal, tag) = await peer.GetStateAndETagAsync<AdminAuditRecord>(Store, key, cancellationToken: ct);
        tag.ShouldNotBe(pendingTag);
        terminal.HasSameImmutableIdentity(pending).ShouldBeTrue();
        terminal.State.ShouldBe(AdminAuditState.Succeeded);
        terminal.EvidenceReference.ShouldBe(pending.EvidenceReference);
        terminal.History.Select(x => x.ToState).ShouldBe([AdminAuditState.Accepted, AdminAuditState.Pending, AdminAuditState.Succeeded]);
        terminal.CompletedAtUtc.ShouldNotBeNull();
        using var replay = await client.PostAsJsonAsync("/api/v1/admin/tenants", new { tenantId = Tenant, name = "Example" }, ct);
        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        replay.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(auditId);
        (await state.GetStateAndETagAsync<AdminAuditRecord>(Store, key, cancellationToken: ct)).Item2.ShouldBe(tag);
        var after = await peer.GetStateAndETagAsync<JsonElement>(Store, "provisioning-receipt", cancellationToken: ct);
        after.Item2.ShouldBe(receiptTag);
        using var conflict = await client.PostAsJsonAsync("/api/v1/admin/tenants", new { tenantId = Tenant, name = "Changed" }, ct);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (restarted.Dispatches + rival.Dispatches).ShouldBe(0);
        after.Item1.GetProperty("messageId").GetString().ShouldBe(messageId);
        var detail = await client.GetFromJsonAsync<AdminAuditDetail>($"/api/v1/admin/audit/operations/{operation}?tenantId={Tenant}", ct);
        detail.ShouldNotBeNull().AuditId.ShouldBe(auditId);
        detail.State.ShouldBe(AdminAuditState.Succeeded);
    }

    /// <summary>Checks persisted domain attribution, conflicting retries and terminal replay against the real service.</summary>
    [Fact]
    public async Task BackupAdmissionKeepsAuthenticatedAttributionAndRejectsChangedManifest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var redis = new RouteCatalogDevelopmentRedis();
        await redis.StartAsync();
        await using var sidecar = new DaprStateSidecarFixture { RedisEndpoint = redis.Endpoint };
        await sidecar.InitializeAsync();
        using var state = Connect(sidecar);
        await using var identity = new ActivityOwnerFactory(state);
        await using var host = new ProvisioningAdminFactory(state, identity.Settings);
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        using var client = CreateClient(host, identity, id);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var request = new RestoredBackupAdmissionRequest(id, Tenant, "orders", "order-1", 1, 5, "manifest-one",
            now.AddHours(-1), now, 1, KeyReferencePolicy.NoKeyReference, null, null, null, "submitted-actor");
        const string path = "/api/v1/admin/backups/admissions";
        using var response = await client.PostAsJsonAsync(path, request, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        string auditId = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        var audit = await state.GetStateAsync<AdminAuditRecord>(Store, AdminAuditKeys.Record(auditId), cancellationToken: ct);
        audit.State.ShouldBe(AdminAuditState.Failed);
        audit.ActorSubject.ShouldBe("alice");
        audit.EvidenceReference.ShouldBe($"admission:{id}");
        string key = $"admin:restore-admissions:{Tenant}:{id}";
        var (result, tag) = await state.GetStateAndETagAsync<RestoredBackupAdmissionResult>(Store, key, cancellationToken: ct);
        result.State.ShouldBe(RestoredBackupAdmissionState.DeferredValidation);
        result.DecisionActorId.ShouldBe(audit.ActorSubject);
        result.CorrelationId.ShouldBe(audit.CorrelationId);
        using var conflict = await client.PostAsJsonAsync(path, request with { BackupManifestId = "manifest-two" }, ct);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await conflict.Content.ReadFromJsonAsync<JsonElement>(ct);
        string conflictId = problem.GetProperty(AdminAuditProblem.ExtensionAuditId).GetString().ShouldNotBeNull();
        conflictId.ShouldNotBe(auditId);
        var denied = await state.GetStateAsync<AdminAuditRecord>(Store, AdminAuditKeys.Record(conflictId), cancellationToken: ct);
        denied.State.ShouldBe(AdminAuditState.Denied);
        denied.ReasonCode.ShouldBe(AdminAuditReasonCodes.OperationIdentityConflict);
        using var duplicate = await client.PostAsJsonAsync(path, request, ct);
        duplicate.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        duplicate.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(auditId);
        var (unchanged, currentTag) = await state.GetStateAndETagAsync<RestoredBackupAdmissionResult>(Store, key, cancellationToken: ct);
        currentTag.ShouldBe(tag);
        unchanged.ShouldBe(result);

        // A later operator decision cannot turn the original failed submission into a success.
        await state.SaveStateAsync(Store, key, result with { State = RestoredBackupAdmissionState.Accepted }, cancellationToken: ct);
        using var afterDecision = await client.PostAsJsonAsync(path, request, ct);
        afterDecision.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        afterDecision.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(auditId);
    }

    /// <summary>Loss of the response after dispatch leaves recoverable command evidence.</summary>
    [Fact]
    public async Task LostTenantCommandResponseReconcilesWithoutRedispatch()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var redis = new RouteCatalogDevelopmentRedis();
        await redis.StartAsync();
        await using var sidecar = new DaprStateSidecarFixture { RedisEndpoint = redis.Endpoint };
        await sidecar.InitializeAsync();
        using var state = Connect(sidecar);
        await using var identity = new ActivityOwnerFactory(state);
        await using var host = new ProvisioningAdminFactory(state, identity.Settings) { LoseResponse = true };
        using var client = CreateClient(host, identity, UniqueIdHelper.GenerateSortableUniqueStringId());
        string auditId = await SubmitAsync(client, ct);
        var record = await state.GetStateAsync<AdminAuditRecord>(Store, AdminAuditKeys.Record(auditId), cancellationToken: ct);
        record.State.ShouldBe(AdminAuditState.Indeterminate);
        var receipt = await state.GetStateAsync<JsonElement>(Store, "provisioning-receipt", cancellationToken: ct);
        string commandId = receipt.GetProperty("messageId").GetString().ShouldNotBeNull();
        record.History[0].EvidenceReference.ShouldBe($"command:system:{commandId}");
        await state.SaveStateAsync(Store, $"system:{commandId}:status",
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, Tenant, 1, null, null, null), cancellationToken: ct);
        using var retry = await client.PostAsJsonAsync("/api/v1/admin/tenants", new { tenantId = Tenant, name = "Example" }, ct);
        retry.StatusCode.ShouldBe(HttpStatusCode.OK);
        retry.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(auditId);
        host.Dispatches.ShouldBe(1);
    }

    /// <summary>Workflow evidence carries the admitting principal and binds the requested action.</summary>
    [Fact]
    public async Task WorkflowRejectsChangedActionAndPersistsAuthenticatedActor()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var redis = new RouteCatalogDevelopmentRedis();
        await redis.StartAsync();
        await using var sidecar = new DaprStateSidecarFixture { RedisEndpoint = redis.Endpoint };
        await sidecar.InitializeAsync();
        using var state = Connect(sidecar);
        await using var identity = new ActivityOwnerFactory(state);
        await using var host = new ProvisioningAdminFactory(state, identity.Settings);
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        using var client = CreateClient(host, identity, id);
        var target = new CryptoShreddingWorkflowIdentity(id, Tenant, "orders", CryptoShreddingWorkflowScope.Aggregate,
            "order-1", null, null, KeyReferencePolicy.NoKeyReference, null);
        var request = new CryptoShreddingWorkflowRequest(target, CryptoShreddingWorkflowState.Deleted, "submitted-actor", null, DateTimeOffset.UtcNow);
        const string path = "/api/v1/admin/backups/crypto-shredding/workflows";
        using var response = await client.PostAsJsonAsync(path, request, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string auditId = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        var audit = await state.GetStateAsync<AdminAuditRecord>(Store, AdminAuditKeys.Record(auditId), cancellationToken: ct);
        audit.State.ShouldBe(AdminAuditState.Pending);
        audit.ActorSubject.ShouldBe("alice");
        using var conflict = await client.PostAsJsonAsync(path, request with { RequestedAction = CryptoShreddingWorkflowState.Invalidated }, ct);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var decision = await state.GetStateAsync<CryptoShreddingWorkflowDecision>(Store, $"admin:crypto-shredding-workflows:id:{Tenant}:{id}", cancellationToken: ct);
        decision.ShouldNotBeNull().DecisionActorId.ShouldBe(audit.ActorSubject);
        decision.CorrelationId.ShouldBe(audit.CorrelationId);

        // A second workflow for this scope converges on the first persisted domain decision.
        string otherId = UniqueIdHelper.GenerateSortableUniqueStringId();
        using var otherClient = CreateClient(host, identity, otherId);
        var otherRequest = request with { Identity = target with { WorkflowId = otherId } };
        using var other = await otherClient.PostAsJsonAsync(path, otherRequest, ct);
        other.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string otherAuditId = other.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        otherAuditId.ShouldNotBe(auditId);
        var otherAudit = await state.GetStateAsync<AdminAuditRecord>(Store, AdminAuditKeys.Record(otherAuditId), cancellationToken: ct);
        otherAudit.OperationId.ShouldBe(otherId);
        otherAudit.EvidenceReference.ShouldBe($"workflow:{id}");
        using var replay = await otherClient.PostAsJsonAsync(path, otherRequest, ct);
        replay.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var replayed = await replay.Content.ReadFromJsonAsync<JsonElement>(ct);
        replayed.GetProperty("identity").GetProperty("workflowId").GetString().ShouldBe(id);
        replayed.GetProperty("idempotentReplay").GetBoolean().ShouldBeTrue();
    }

    private static DaprClient Connect(DaprStateSidecarFixture fixture)
        => new DaprClientBuilder().UseGrpcEndpoint(fixture.DaprGrpcEndpoint).UseHttpEndpoint(fixture.DaprHttpEndpoint).Build();

    private static HttpClient CreateClient(ProvisioningAdminFactory factory, ActivityOwnerFactory issuer, string operation)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", issuer.Human(global: true, permission: "tenants:create", domain: "tenants"));
        client.DefaultRequestHeaders.Add(AdminAuditHeaders.IdempotencyKey, operation);
        return client;
    }

    private static async Task<string> SubmitAsync(HttpClient client, CancellationToken ct)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/admin/tenants", new { tenantId = Tenant, name = "Example" }, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync(ct));
        return response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
    }
}
