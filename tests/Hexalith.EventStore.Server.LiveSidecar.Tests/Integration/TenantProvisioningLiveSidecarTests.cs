using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Routing;
using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NSubstitute;

using Shouldly;

using StackExchange.Redis;

using CommandStatus = Hexalith.EventStore.Contracts.Commands.CommandStatus;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Verifies that refused provisioning leaves all fixture state, including the dispatch receipt, unchanged.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class TenantProvisioningLiveSidecarTests
{
    /// <summary>Exercises the Admin and direct gateway boundaries with a real bearer and live Redis readback.</summary>
    [Fact]
    public async Task ReservedTargetsDoNotChangeDurableState()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.DomainServiceInvoker.SetupResponse("create-tenant", DomainResult.NoOp());
        var state = fixture.Services.GetRequiredService<DaprClient>();
        IRouteCatalogAuthority authority = CreateTenantsAuthority(fixture.AppId);
        ITenantValidator tenantValidator = Substitute.For<ITenantValidator>();
        _ = tenantValidator.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "system", Arg.Any<CancellationToken>(), Arg.Any<string?>())
            .Returns(TenantValidationResult.Allowed);
        IRbacValidator rbacValidator = Substitute.For<IRbacValidator>();
        _ = rbacValidator.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "system", "tenants", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<string?>())
            .Returns(RbacValidationResult.Allowed);
        var proxyFactory = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint });
        await using var owner = new ActivityOwnerFactory(state, services =>
        {
            services.Configure<EventStoreActorOptions>(options => options.AggregateActorTypeName = fixture.AggregateActorTypeName);
            services.Replace(ServiceDescriptor.Singleton<IActorProxyFactory>(proxyFactory));
            services.Replace(ServiceDescriptor.Singleton(authority));
            services.Replace(ServiceDescriptor.Scoped(_ => tenantValidator));
            services.Replace(ServiceDescriptor.Scoped(_ => rbacValidator));
        });
        owner.Settings["EventStore:Projections:WorkersEnabled"] = "false";
        await using var adminHost = new ProvisioningAdminFactory(state, owner.Settings);
        using var admin = adminHost.CreateClient();
        using var gateway = owner.CreateClient();
        admin.DefaultRequestHeaders.Authorization = gateway.DefaultRequestHeaders.Authorization =
            new("Bearer", owner.Human(global: true, permission: "tenants:create", domain: "tenants"));
        using var redis = await ConnectionMultiplexer.ConnectAsync(DaprTestContainerFixture.RedisEndpoint);
        var server = redis.GetServer(redis.GetEndPoints().Single());

        async Task<string[]> SnapshotAsync()
        {
            var entries = new List<string>();
            await foreach (RedisKey key in server.KeysAsync(pattern: fixture.AppId + "||*").WithCancellation(ct))
            {
                byte[] bytes = (await redis.GetDatabase().KeyDumpAsync(key)).ShouldNotBeNull();
                entries.Add(key.ToString() + ":" + Convert.ToBase64String(bytes));
            }

            // The fixture activates a warm-up actor. A refused request must leave each type's count unchanged.
            var metadata = await state.GetMetadataAsync(ct);
            entries.AddRange(metadata.Actors.Select(actor => $"actor:{actor.Type}:{actor.Count}"));
            return entries.Order(StringComparer.Ordinal).ToArray();
        }

        const string path = "/api/v1/admin/tenants";
        // Positive Admin control proves the compatibility service and observation store are connected.
        using var accepted = await admin.PostAsJsonAsync(path, new { tenantId = "System-1", name = "Example" }, ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var receipt = await state.GetStateAsync<JsonElement>("statestore", "provisioning-receipt", cancellationToken: ct);
        receipt.GetProperty("aggregateId").GetString().ShouldBe("system-1");
        receipt.GetProperty("tenant").GetString().ShouldBe("platform:tenants");
        string[] before = await SnapshotAsync();
        before.ShouldContain(entry => entry.Contains("provisioning-receipt", StringComparison.Ordinal));

        foreach (string id in new[] { "system", "SYSTEM", "SyStEm" })
        {
            var payload = new { tenantId = id, name = "Example" };
            using var refused = await admin.PostAsJsonAsync(path, payload, ct);
            await AssertRefusalAsync(refused, ct);
            // The Admin denial adds exactly one redacted record and updates only the global index.
            string[] afterDenial = await SnapshotAsync();
            string global = fixture.AppId + "||" + AdminAuditKeys.GlobalIndex + ":";
            string records = fixture.AppId + "||admin:audit:v1:record:";
            string added = afterDenial.Except(before).Where(item => item.StartsWith(records, StringComparison.Ordinal)).ShouldHaveSingleItem();
            string auditId = added[records.Length..].Split(':')[0];
            AdminAuditRecord denial = await state.GetStateAsync<AdminAuditRecord>("statestore", AdminAuditKeys.Record(auditId), cancellationToken: ct);
            denial.AuditId.ShouldBe(auditId);
            denial.Action.ShouldBe(AdminMutationAuditCatalog.TenantsCreate);
            denial.State.ShouldBe(AdminAuditState.Denied);
            denial.ScopeKind.ShouldBe(AdminAuditScopeKind.Unscoped);
            denial.TargetIdentity.ShouldBe("[redacted-scope]");
            var index = await state.GetStateAsync<JsonElement>("statestore", AdminAuditKeys.GlobalIndex, cancellationToken: ct);
            index.GetRawText().ShouldContain(auditId);
            afterDenial.Where(item => item != added && !item.StartsWith(global, StringComparison.Ordinal))
                .ShouldBe(before.Where(item => !item.StartsWith(global, StringComparison.Ordinal)));
            before = afterDenial;

            foreach (string commandType in new[] { "create-tenant", "create-synthetic-tenant" })
            {
                using var direct = await gateway.PostAsJsonAsync("/api/v1/commands", new
                {
                    messageId = "01JAAAAAAAAAAAAAAAAAAAAAAA",
                    tenant = "platform:tenants",
                    domain = "tenants",
                    aggregateId = id,
                    commandType,
                    payload,
                }, ct);
                await AssertRefusalAsync(direct, ct);
                fixture.DomainServiceInvoker.Invocations.ShouldBeEmpty();
                fixture.CommandStatusStore.GetStatusCount().ShouldBe(0);
                fixture.EventPublisher.PublishCalls.ShouldBeEmpty();
                fixture.EventPublisher.GetPublishedTopics().ShouldBeEmpty();
                fixture.DeadLetterPublisher.AssertNoDeadLetters();
                (await SnapshotAsync()).ShouldBe(before);
            }
        }

        // Positive direct-gateway control on the same wired host proves a valid neighbor reaches
        // the live mediator, actor, fixture fakes, and durable Redis store.
        using var acceptedDirect = await gateway.PostAsJsonAsync("/api/v1/commands", new
        {
            messageId = "01JAAAAAAAAAAAAAAAAAAAAA01",
            tenant = "platform:tenants",
            domain = "tenants",
            aggregateId = "system-1",
            commandType = "create-tenant",
            payload = new { tenantId = "system-1", name = "Example" },
        }, ct);
        acceptedDirect.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        fixture.DomainServiceInvoker.Invocations.Count.ShouldBe(1);
        var completed = await fixture.CommandStatusStore.ReadStatusAsync("system", "01JAAAAAAAAAAAAAAAAAAAAA01", ct);
        completed.ShouldNotBeNull().Status.ShouldBe(CommandStatus.Completed);
        string[] after = await SnapshotAsync();
        after.ShouldNotBe(before);
        after.ShouldContain(entry => entry.Contains("system:tenants:system-1", StringComparison.Ordinal));
        after.ShouldContain(entry => entry.Contains("system:01JAAAAAAAAAAAAAAAAAAAAA01:command", StringComparison.Ordinal));
        after.ShouldContain(entry => entry.Contains("system:01JAAAAAAAAAAAAAAAAAAAAA01:status", StringComparison.Ordinal));
    }

    private static IRouteCatalogAuthority CreateTenantsAuthority(string appId)
    {
        CommandIntentDeclaration[] commands =
        [
            new(new("tenants-create-tenant", "command", "tenants", "create-tenant", null, "v1", 1,
                    "workload", EventStoreOperationIdentifiers.DomainServiceProcess,
                    new("platform:tenants", "tenants:create"), [],
                    new("Hexalith.Tenants.Contracts.Commands.CreateTenant", "clr-short-name-v1",
                        ["create-tenant", "CreateTenant"], "domain-service", null, [])),
                "hexalith:tenants:create-tenant:intent-v1", "tenants:create-tenant", "tenants:create-tenant:policy-v1",
                new("hexalith:tenants:create-tenant:descriptor-v1", 1, [new("target", "string")]),
                IdempotencyReplayRetentionTier.Mutation, false),
            new(new("tenants-create-synthetic-tenant", "command", "tenants", "create-synthetic-tenant", null, "v1", 1,
                    "workload", EventStoreOperationIdentifiers.DomainServiceProcess,
                    new("platform:tenants", "tenants:create"), [],
                    new("Hexalith.Tenants.Contracts.Commands.CreateSyntheticTenant", "clr-short-name-v1",
                        ["create-synthetic-tenant", "CreateSyntheticTenant"], "domain-service", null, [])),
                "hexalith:tenants:create-synthetic-tenant:intent-v1", "tenants:create-synthetic-tenant",
                "tenants:create-synthetic-tenant:policy-v1",
                new("hexalith:tenants:create-synthetic-tenant:descriptor-v1", 1, [new("target", "string")]),
                IdempotencyReplayRetentionTier.Mutation, false),
        ];
        return CreateTenantsAuthority(appId, commands);
    }

    /// <summary>Builds a committed test route snapshot with the selected Tenants declarations.</summary>
    internal static IRouteCatalogAuthority CreateTenantsAuthority(string appId, CommandIntentDeclaration[] commands)
    {
        RouteContractDeclaration[] declarations = [.. commands.Select(command => command.Route)];
        RouteCatalogEntry[] routes =
        [
            .. declarations.Select(declaration => new RouteCatalogEntry(
                declaration.RouteId, 1, RouteCatalogCodec.ComputeDeclarationDigest(declaration), appId, "process",
                "v1", "workload", declaration.Operation, false, "system")),
        ];
        IdempotencyCatalogEntry[] idempotency =
        [
            .. commands.Select(command => DevelopmentIdempotencyBindings.Bind(command, 1, appId)),
        ];
        RouteCatalogEnvelope envelope = RouteCatalogCodec.Seal(new(
            2, 1, "Development", false, declarations, routes, idempotency, string.Empty, string.Empty));
        var snapshot = new CommittedRouteCatalogSnapshot(
            RouteCatalogCodec.Encode(envelope), RouteCatalogCodec.ComputeRootDigest(envelope), 1, localAppId: appId);
        return CreateAuthority(snapshot);
    }

    /// <summary>Exposes a fixed, committed catalog to the HTTP receiver in each test.</summary>
    internal static IRouteCatalogAuthority CreateAuthority(CommittedRouteCatalogSnapshot snapshot)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        _ = authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new RouteCatalogDispatchLease(snapshot, static () => Task.CompletedTask)));
        return authority;
    }

    private static async Task AssertRefusalAsync(HttpResponseMessage response, CancellationToken ct)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        problem.GetProperty("code").GetString().ShouldBe("tenant-id-reserved");
        problem.GetProperty("errors").GetProperty("tenantId")[0].GetString().ShouldBe("This tenant ID cannot be used.");
    }
}
