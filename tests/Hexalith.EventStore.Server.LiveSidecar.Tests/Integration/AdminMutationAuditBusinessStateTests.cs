extern alias operations;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Builders;
using Hexalith.Tenants.Contracts.Identity;
using Hexalith.Tenants.Contracts.Routing;
using Hexalith.Tenants.Server.Aggregates;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using operations::Hexalith.EventStore.Operations.Actors;
using operations::Hexalith.EventStore.Operations.Configuration;
using operations::Hexalith.EventStore.Operations.Models;
using operations::Hexalith.EventStore.Operations.Replay;
using operations::Hexalith.EventStore.Operations.Telemetry;

using Shouldly;

using static Hexalith.EventStore.Admin.Abstractions.Audit.AdminMutationAuditCatalog;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Correlates the audit observed through Admin HTTP with durable evidence from each receiving service.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class AdminMutationAuditBusinessStateTests
{
    private const string Store = "statestore";
    private const string Tenant = "tenant-a";

    /// <summary>Checks reset, pause and resume against the same checkpoint and bounded replay against a separate scope.</summary>
    [Fact]
    public async Task ProjectionLifecyclePersistsCheckpointsAsync()
    {
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        var state = fixture.Services.GetRequiredService<DaprClient>();
        using var tenant = new LiveAdmissionCatalogScope(Tenant);
        var authority = fixture.Services.GetRequiredService<IRouteCatalogAuthority>();
        await using var lease = await authority.AcquireAsync(TestContext.Current.CancellationToken);
        var catalog = TenantProvisioningLiveSidecarTests.CreateAuthority(lease.Snapshot);
        await using var owner = CreateOwner(fixture, state, services => services.Replace(ServiceDescriptor.Singleton(catalog)));
        await using var host = CreateAdminHost(state, owner);
        using var client = CreateOperator(host, owner);
        const string path = $"projections/{Tenant}/orders";
        var reset = await SendAsync(state, client, ProjectionsReset, $"{path}/reset", new { fromPosition = 10 }, pending: true);
        string operation = reset.CachedOutcome.ShouldNotBeNull().OperationId;
        await VerifyCheckpointAsync("orders", operation, ProjectionRebuildStatus.NotStarted, 10);
        var paused = await SendAsync(state, client, ProjectionsPause, $"{path}/pause");
        paused.CachedOutcome.ShouldNotBeNull().OperationId.ShouldBe(operation);
        await VerifyCheckpointAsync("orders", operation, ProjectionRebuildStatus.Paused, 10);
        var resumed = await SendAsync(state, client, ProjectionsResume, $"{path}/resume");
        resumed.CachedOutcome.ShouldNotBeNull().OperationId.ShouldBe(operation);
        await VerifyCheckpointAsync("orders", operation, ProjectionRebuildStatus.Running, 10);
        var replay = await SendAsync(state, client, ProjectionsReplay, $"projections/{Tenant}/counter/replay",
            new { fromPosition = 1, toPosition = 5 }, pending: true);
        // The committed counter projection has no tracked streams. The real orchestrator should finish at zero.
        await VerifyCheckpointAsync("counter", replay.CachedOutcome.ShouldNotBeNull().OperationId, ProjectionRebuildStatus.Succeeded, 0, 5);
        await ReconcileAsync(host, state, replay);

        async Task VerifyCheckpointAsync(string name, string expected, ProjectionRebuildStatus status, long sequence, long? to = null)
        {
            var checkpoint = await ReadAsync<ProjectionRebuildCheckpoint>(state, $"projection-rebuild-checkpoints:{Tenant}:{name}:{name}:*");
            checkpoint.OperationId.ShouldBe(expected);
            checkpoint.Status.ShouldBe(status);
            checkpoint.Tenant.ShouldBe(Tenant);
            checkpoint.ProjectionName.ShouldBe(name);
            checkpoint.LastAppliedSequence.ShouldBe(sequence);
            checkpoint.ToPosition.ShouldBe(to);
        }
    }

    /// <summary>Checks exact policy writes and deletion in tenant and global indexes.</summary>
    [Fact]
    public async Task SnapshotPolicyRoundTripsAsync()
    {
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        var state = fixture.Services.GetRequiredService<DaprClient>();
        await using var owner = CreateOwner(fixture, state);
        await using var host = CreateAdminHost(state, owner);
        using var client = CreateOperator(host, owner);
        const string path = $"storage/{Tenant}/orders/Order/snapshot-policy";
        string[] keys = [StorageIndexKeys.TenantSnapshotPolicies(Tenant), StorageIndexKeys.GlobalSnapshotPolicies];
        await SendAsync(state, client, StorageSnapshotPolicySet, $"{path}?intervalEvents=100", method: HttpMethod.Put);
        foreach (var key in keys)
        {
            var policy = (await ReadAsync<ScopedStorageIndex<SnapshotPolicy>>(state, key)).Items.ShouldHaveSingleItem();
            policy.TenantId.ShouldBe(Tenant);
            policy.Domain.ShouldBe("orders");
            policy.AggregateType.ShouldBe("Order");
            policy.IntervalEvents.ShouldBe(100);
        }

        await SendAsync(state, client, StorageSnapshotPolicyDelete, path, method: HttpMethod.Delete);
        foreach (var key in keys)
        {
            (await ReadAsync<ScopedStorageIndex<SnapshotPolicy>>(state, key)).Items.ShouldBeEmpty();
        }
    }

    /// <summary>Verifies the folded actor snapshot and both job indexes for the operation the Admin host audited.</summary>
    [Fact]
    public async Task ManualSnapshotPersistsActorStateAsync()
    {
        await using var fixture = new DaprTestContainerFixture
        {
            AggregateActorTypeName = "AggregateActor",
            ConfigurePrimaryServices = services => services.AddSingleton<IAggregateStateReconstructor, PathC1CounterReconstructor>(),
        };
        await fixture.InitializeAsync();
        var identity = new AggregateIdentity(Tenant, "foldedcounter", "one");
        fixture.SetupCounterDomain();
        var proxy = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint })
            .CreateActorProxy<IAggregateActor>(new ActorId(identity.ActorId), fixture.AggregateActorTypeName);
        var increment = new CommandEnvelopeBuilder().WithTenantId(Tenant).WithDomain(identity.Domain)
            .WithAggregateId(identity.AggregateId).WithCommandType("IncrementCounter").Build();
        (await proxy.ProcessCommandAsync(increment)).Accepted.ShouldBeTrue();

        var state = fixture.Services.GetRequiredService<DaprClient>();
        await using var owner = CreateOwner(fixture, state);
        await using var host = CreateAdminHost(state, owner);
        using var client = CreateOperator(host, owner, identity.Domain);
        var audit = await SendAsync(state, client, StorageSnapshotCreate, $"storage/{Tenant}/{identity.Domain}/{identity.AggregateId}/snapshot");
        var snapshot = JsonSerializer.Deserialize<SnapshotRecord>(await fixture.GetAggregateActorStateJsonAsync(identity.SnapshotKey),
            JsonSerializerOptions.Web).ShouldNotBeNull();
        snapshot.SequenceNumber.ShouldBe(1);
        JsonSerializer.SerializeToElement(snapshot.State).GetProperty("count").GetInt32().ShouldBe(1);
        foreach (var key in new[] { StorageIndexKeys.TenantSnapshotJobs(Tenant), StorageIndexKeys.GlobalSnapshotJobs })
        {
            var job = (await ReadAsync<ScopedStorageIndex<SnapshotJob>>(state, key)).Items.ShouldHaveSingleItem();
            job.OperationId.ShouldBe(audit.CachedOutcome.ShouldNotBeNull().OperationId);
            job.Status.ShouldBe(SnapshotJobStatus.Done);
            job.TenantId.ShouldBe(identity.TenantId);
            job.Domain.ShouldBe(identity.Domain);
            job.AggregateId.ShouldBe(identity.AggregateId);
            job.SnapshotKey.ShouldBe(identity.SnapshotKey);
            job.SequenceNumber.ShouldBe(snapshot.SequenceNumber);
        }
    }

    /// <summary>Checks a scan through completion and cancels an independently persisted pending scan without timing races.</summary>
    [Fact]
    public async Task ConsistencyScansPersistAndReconcileAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        var state = fixture.Services.GetRequiredService<DaprClient>();
        await using var owner = CreateOwner(fixture, state);
        await using var host = CreateAdminHost(state, owner);
        using var client = CreateOperator(host, owner);
        const string path = "consistency/checks";
        var audit = await SendAsync(state, client, ConsistencyCheckTrigger, path,
            new { tenantId = Tenant, domain = "orders", checkTypes = new[] { ConsistencyCheckType.ProjectionPositions } }, pending: true);
        var id = (await ReadAsync<string[]>(state, "admin:consistency:index")).ShouldHaveSingleItem();
        audit.EvidenceReference.ShouldBe($"consistency-check:{id}");
        var scan = await ReadAsync<ConsistencyCheckResult>(state, $"admin:consistency:{id}");
        for (int attempt = 0; attempt < 100 && scan.CompletedAtUtc is null; attempt++)
        {
            await Task.Delay(50, ct);
            scan = await ReadAsync<ConsistencyCheckResult>(state, $"admin:consistency:{id}");
        }

        scan.Status.ShouldBe(ConsistencyCheckStatus.Completed);
        scan.TenantId.ShouldBe(Tenant);
        scan.Domain.ShouldBe("orders");
        scan.CheckTypes.ShouldBe([ConsistencyCheckType.ProjectionPositions]);
        await ReconcileAsync(host, state, audit);

        string other = UniqueIdHelper.GenerateSortableUniqueStringId();
        await state.SaveStateAsync(Store, $"admin:consistency:{other}", scan with
        {
            CheckId = other, Status = ConsistencyCheckStatus.Pending, CompletedAtUtc = null,
        }, cancellationToken: ct);
        var cancel = await SendAsync(state, client, ConsistencyCheckCancel, $"{path}/{other}/cancel");
        cancel.EvidenceReference.ShouldBe($"consistency-check:{other}");
        var cancelled = await ReadAsync<ConsistencyCheckResult>(state, $"admin:consistency:{other}");
        cancelled.Status.ShouldBe(ConsistencyCheckStatus.Cancelled);
        cancelled.CompletedAtUtc.ShouldNotBeNull();
        (await ReadAsync<ConsistencyCheckResult>(state, $"admin:consistency:{id}")).Status.ShouldBe(ConsistencyCheckStatus.Completed);
    }

    /// <summary>Checks each management command against the real aggregate event stream and status written by its actor.</summary>
    [Fact]
    public async Task TenantLifecycleCommitsAttributedEventsAsync()
    {
        await using var fixture = new DaprTestContainerFixture
        {
            ConfigurePrimaryServices = services => services.AddSingleton<ICommandStatusStore, DaprCommandStatusStore>(),
        };
        await fixture.InitializeAsync();
        var state = fixture.Services.GetRequiredService<DaprClient>();
        var aggregate = new TenantAggregate();
        var identity = TenantIdentity.ForTenant(Tenant);
        fixture.DomainServiceInvoker.SetupAggregateHandler(identity, aggregate.ProcessAsync);
        var catalog = TenantProvisioningLiveSidecarTests.CreateTenantsAuthority(fixture.AppId,
            [.. TenantCatalogDeclarations.Commands.Where(command => command.Route.Domain == "tenants")]);
        await using var owner = CreateOwner(fixture, state, services => services.Replace(ServiceDescriptor.Singleton(catalog)));
        await using var host = CreateAdminHost(state, owner);
        using var client = host.CreateClient();
        int sequence = 0;
        await SubmitAsync(TenantsCreate, "tenants", "create", "TenantCreated", new { tenantId = Tenant, name = "Example" });
        await SubmitAsync(TenantsDisable, $"tenants/{Tenant}/disable", "disable", "TenantDisabled");
        await SubmitAsync(TenantsEnable, $"tenants/{Tenant}/enable", "enable", "TenantEnabled");
        await SubmitAsync(TenantsUserAdd, $"tenants/{Tenant}/users", "add-user", "UserAddedToTenant", new { userId = "user-1", role = "TenantReader" });
        await SubmitAsync(TenantsUserChangeRole, $"tenants/{Tenant}/change-role", "change-user-role", "UserRoleChanged", new { userId = "user-1", newRole = "TenantOwner" });
        await SubmitAsync(TenantsUserRemove, $"tenants/{Tenant}/remove-user", "remove-user", "UserRemovedFromTenant", new { userId = "user-1" });

        async Task SubmitAsync(string action, string path, string permission, string eventType, object? body = null)
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human(global: true, permission: $"tenants:{permission}", domain: "tenants"));
            var audit = await SendAsync(state, client, action, path, body, pending: true);
            string command = audit.CachedOutcome.ShouldNotBeNull().OperationId;
            command.ShouldBe(audit.AuditId);
            audit.EvidenceReference.ShouldBe($"command:system:{command}");
            var status = await ReadAsync<CommandStatusRecord>(state, $"system:{command}:status");
            status.Status.ShouldBe(CommandStatus.Completed, status.RejectionEventType);
            status.MessageId.ShouldBe(command);
            status.CorrelationId.ShouldBe(audit.CorrelationId);
            status.AggregateId.ShouldBe(Tenant);
            status.EventCount.ShouldBe(1);
            string data = await fixture.GetAggregateActorStateJsonAsync($"{identity.EventStreamKeyPrefix}{++sequence}");
            var persisted = JsonSerializer.Deserialize<EventEnvelope>(data, JsonSerializerOptions.Web).ShouldNotBeNull();
            persisted.SequenceNumber.ShouldBe(sequence);
            persisted.TenantId.ShouldBe(identity.TenantId);
            persisted.Domain.ShouldBe(identity.Domain);
            persisted.EventTypeName.ShouldContain(eventType);
            persisted.UserId.ShouldBe(audit.ActorSubject);
            persisted.CausationId.ShouldBe(command);
            persisted.CorrelationId.ShouldBe(audit.CorrelationId);
            persisted.AggregateId.ShouldBe(Tenant);
            await ReconcileAsync(host, state, audit);
        }
    }

    /// <summary>Checks the archive reason, retained bytes, authenticated decision and single replay after a stable retry.</summary>
    [Fact]
    public async Task DeadLetterActionsPersistAttributedDecisionsAsync()
    {
        const string topic = "deadletter.work.events";
        await using var fixture = new DaprTestContainerFixture
        {
            ConfigurePrimaryServices = services =>
            {
                services.AddActors(options =>
                {
                    options.UseJsonSerialization = true;
                    options.Actors.RegisterActor<DeadLetterDrainActor>(DeadLetterDrainActor.ActorTypeName);
                });
                services.AddSingleton<EventStoreOperationsTelemetry>();
                services.AddSingleton<IDeadLetterReplayTransport, AdminReplayReceiver>();
                services.Configure<EventStoreOperationsOptions>(options =>
                {
                    options.TopicName = topic;
                    options.IsolatedSubscriberRecovery = true;
                });
            },
        };
        await fixture.InitializeAsync();
        var state = fixture.Services.GetRequiredService<DaprClient>();
        var proxies = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint, UseJsonSerialization = true });
        var actor = proxies.CreateActorProxy<IDeadLetterDrainActor>(new ActorId(topic), DeadLetterDrainActor.ActorTypeName);
        await using var owner = CreateOwner(fixture, state);
        await using var factory = new WebApplicationFactory<operations::Program>();
        await using var operationsHost = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(owner.Settings)
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["APP_API_TOKEN"] = owner.Channel,
                    ["EventStoreOperations:IsolatedSubscriberRecovery"] = "true",
                }));
            builder.ConfigureTestServices(services => services.AddSingleton<IActorProxyFactory>(proxies));
        });
        await using var host = new ProvisioningAdminFactory(state, owner.Settings)
        {
            Receiver = () => new AdminInvocationRelay(operationsHost.Server, "eventstore-operations", owner.Channel),
        };
        using var client = CreateOperator(host, owner);
        await DecideAsync(DeadLettersSkip, "skip", "operator-skip");
        await DecideAsync(DeadLettersArchive, "archive", "operator-archive");
        await DecideAsync(DeadLettersRetry, "retry", null);

        async Task DecideAsync(string action, string route, string? reason)
        {
            string id = UniqueIdHelper.GenerateSortableUniqueStringId();
            byte[] body = JsonSerializer.SerializeToUtf8Bytes(new { id });
            var identity = new DeadLetterSafeIdentity(id, Tenant, "work", "work-1", id, "WorkCreated");
            var result = await actor.CaptureAsync(new(identity, topic, body, Convert.ToHexStringLower(SHA256.HashData(body)), DateTimeOffset.UtcNow));
            result.Outcome.ShouldBe(DeadLetterCaptureOutcome.Captured);
            var audit = await SendAsync(state, client, action, $"dead-letters/{Tenant}/{route}", new { messageIds = new[] { id } }, pending: reason is null);
            string operation = audit.CachedOutcome.ShouldNotBeNull().OperationId;
            async Task<DeadLetterRecord> ReadItemAsync() => JsonSerializer.Deserialize<DeadLetterRecord>(
                await fixture.GetActorStateJsonAsync(DeadLetterDrainActor.ActorTypeName, topic, $"item:{id}"), JsonSerializerOptions.Web).ShouldNotBeNull();
            var record = await ReadItemAsync();
            for (int attempt = 0; reason is null && record.State != DeadLetterReplayState.Replayed && attempt < 600; attempt++)
            {
                await Task.Delay(50, TestContext.Current.CancellationToken);
                record = await ReadItemAsync();
            }

            record.Identity.ShouldBe(identity);
            record.Body.ShouldBe(body);
            record.ActionOperationId.ShouldBe(operation);
            record.State.ShouldBe(reason is null ? DeadLetterReplayState.Replayed : DeadLetterReplayState.Archived);
            record.LastReasonCode.ShouldBe(reason ?? "target-acknowledged");
            var evidence = JsonSerializer.Deserialize<JsonElement>(
                await fixture.GetActorStateJsonAsync(DeadLetterDrainActor.ActorTypeName, topic, $"action:{operation}"));
            evidence.GetProperty("subject").GetString().ShouldBe(audit.ActorSubject);
            evidence.GetProperty("tenantId").GetString().ShouldBe(Tenant);
            evidence.GetProperty("operation").GetString().ShouldBe(reason ?? "retry");
            evidence.GetProperty("result").GetProperty("state").GetString().ShouldBe("completed");
            evidence.GetProperty("messageIds")[0].GetString().ShouldBe(id);
            if (reason is null)
            {
                (await ReadAsync<byte[]>(state, "replay-receipt")).ShouldBe(body);
                using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/dead-letters/{Tenant}/{route}")
                {
                    Content = JsonContent.Create(new { messageIds = new[] { id } }),
                };
                request.Headers.Add(AdminAuditHeaders.IdempotencyKey, audit.OperationId);
                using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
                response.StatusCode.ShouldBe(HttpStatusCode.OK);
                response.Headers.GetValues(AdminAuditHeaders.AuditId).Single().ShouldBe(audit.AuditId);
                (await ReadAsync<AdminAuditRecord>(state, AdminAuditKeys.Record(audit.AuditId))).State.ShouldBe(AdminAuditState.Succeeded);
                (await ReadItemAsync()).ReplayAttempts.ShouldBe(1);
            }
        }
    }

    private static ActivityOwnerFactory CreateOwner(DaprTestContainerFixture fixture, DaprClient state, Action<IServiceCollection>? configure = null)
    {
        var owner = new ActivityOwnerFactory(state, services =>
        {
            configure?.Invoke(services);
            services.Configure<EventStoreActorOptions>(options => options.AggregateActorTypeName = fixture.AggregateActorTypeName);
            services.Replace(ServiceDescriptor.Singleton<IActorProxyFactory>(
                new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint })));
        });
        owner.Settings["EventStore:Projections:WorkersEnabled"] = "false";
        return owner;
    }

    private static ProvisioningAdminFactory CreateAdminHost(DaprClient state, ActivityOwnerFactory owner)
        => new(state, owner.Settings) { Receiver = () => new AdminInvocationRelay(owner.Server, "eventstore", owner.Channel) };

    private static HttpClient CreateOperator(ProvisioningAdminFactory host, ActivityOwnerFactory owner, string domain = "orders")
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human(global: true, permission: "command:replay", domain: domain));
        return client;
    }

    private static async Task<T> ReadAsync<T>(DaprClient state, string key) where T : class
    {
        var (value, tag) = await state.GetStateAndETagAsync<T>(Store, key, ConsistencyMode.Strong, cancellationToken: TestContext.Current.CancellationToken);
        tag.ShouldNotBeNullOrWhiteSpace(key);
        return value.ShouldNotBeNull(key);
    }

    private static async Task<AdminAuditRecord> SendAsync(DaprClient state, HttpClient client, string action, string path,
        object? body = null, bool pending = false, HttpMethod? method = null)
    {
        var ct = TestContext.Current.CancellationToken;
        string operation = UniqueIdHelper.GenerateSortableUniqueStringId();
        using var request = new HttpRequestMessage(method ?? HttpMethod.Post, $"/api/v1/admin/{path}");
        request.Headers.Add(AdminAuditHeaders.IdempotencyKey, operation);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await client.SendAsync(request, ct);
        response.StatusCode.ShouldBe(pending ? HttpStatusCode.Accepted : HttpStatusCode.OK, $"{action}: {await response.Content.ReadAsStringAsync(ct)}");
        string id = response.Headers.GetValues(AdminAuditHeaders.AuditId).Single();
        response.Headers.GetValues(AdminAuditHeaders.OperationId).Single().ShouldBe(operation);
        var audit = await ReadAsync<AdminAuditRecord>(state, AdminAuditKeys.Record(id));
        audit.TryValidate(out var failure).ShouldBeTrue(failure);
        audit.AuditId.ShouldBe(id);
        audit.OperationId.ShouldBe(operation);
        audit.Action.ShouldBe(action);
        audit.ActorSubject.ShouldBe("alice");
        audit.PermissionContext.ShouldNotBeNullOrWhiteSpace();
        audit.TenantId.ShouldBe(action == ConsistencyCheckCancel ? null : Tenant);
        audit.ScopeKind.ShouldBe(action == ConsistencyCheckCancel ? AdminAuditScopeKind.Global : AdminAuditScopeKind.Tenant);
        audit.State.ShouldBe(pending ? AdminAuditState.Pending : AdminAuditState.Succeeded);
        audit.History.Select(step => step.ToState).ShouldBe([AdminAuditState.Accepted, audit.State]);
        response.Headers.GetValues(AdminAuditHeaders.AuditState).Single().ShouldBe(audit.State.ToString().ToLowerInvariant());
        return audit;
    }

    private static async Task ReconcileAsync(ProvisioningAdminFactory host, DaprClient state, AdminAuditRecord audit)
    {
        using var scope = host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAdminMutationAuditCoordinator>()
            .TryReconcileAsync(audit.AuditId, TestContext.Current.CancellationToken);
        var result = await ReadAsync<AdminAuditRecord>(state, AdminAuditKeys.Record(audit.AuditId));
        result.HasSameImmutableIdentity(audit).ShouldBeTrue();
        result.History.Select(step => step.ToState).ShouldBe([AdminAuditState.Accepted, AdminAuditState.Pending, AdminAuditState.Succeeded]);
    }
}
