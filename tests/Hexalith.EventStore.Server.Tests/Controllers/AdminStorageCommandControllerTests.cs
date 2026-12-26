using Hexalith.EventStore.Tests.Shared;
using System.Security.Claims;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Services;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using EventStoreTenantValidator = Hexalith.EventStore.Authorization.ITenantValidator;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public class AdminStorageCommandControllerTests {
    /// <summary>Provides invalid tenant-scope scenarios for each storage mutation.</summary>
    /// <returns>Each storage operation paired with one invalid scope scenario.</returns>
    public static IEnumerable<object[]> InvalidScopes()
    {
        foreach (string operation in new[] { "snapshot", "set", "delete" })
        {
            foreach (string violation in new[] { "reserved", "malformed", "tenant-header", "platform-header", "tenant-id-query", "tenant-alias-query", "invalid-grant", "duplicate-grant" })
            {
                yield return [operation, violation];
            }
        }
    }

    /// <summary>Verifies that invalid storage scopes are rejected before authorization or state access.</summary>
    /// <param name="operation">The storage mutation to invoke.</param>
    /// <param name="violation">The invalid scope or grant scenario.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [MemberData(nameof(InvalidScopes))]
    public async Task StorageMutation_InvalidOrMixedScope_RejectsBeforeAuthorizationOrState(string operation, string violation)
    {
        List<Claim> claims = [new("eventstore:tenant", "tenant-a"), new("eventstore:permission", "command:replay")];
        if (violation == "invalid-grant")
        {
            claims.Add(new Claim("eventstore:tenant", "system"));
        }
        if (violation == "duplicate-grant")
        {
            claims.Add(new Claim("eventstore:tenant", "TENANT-A"));
        }
        (AdminStorageCommandController controller, IActorProxyFactory factory, EventStoreTenantValidator tenantValidator,
            IRbacValidator rbacValidator, DaprClient dapr) = CreateController(CreatePrincipal([.. claims]));
        string tenant = violation switch
        {
            "reserved" => "SYSTEM",
            "malformed" => " tenant-a",
            _ => "tenant-a",
        };
        if (violation == "tenant-header")
        {
            controller.Request.Headers["X-Hexalith-Tenant"] = tenant;
        }
        if (violation == "platform-header")
        {
            controller.Request.Headers["X-Hexalith-Scope"] = "platform:tenants";
        }
        if (violation == "tenant-id-query")
        {
            controller.Request.QueryString = QueryString.Create("tenantId", "tenant-b");
        }
        if (violation == "tenant-alias-query")
        {
            controller.Request.QueryString = QueryString.Create("tenant", "tenant-b");
        }

        AdminOperationResult result = ExtractOperation(await InvokeStorageMutation(controller, operation, tenant));

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(violation is "reserved" or "malformed" ? "RejectedValidation" : "RejectedUnauthorized");
        tenantValidator.ReceivedCalls().ShouldBeEmpty();
        rbacValidator.ReceivedCalls().ShouldBeEmpty();
        factory.ReceivedCalls().ShouldBeEmpty();
        dapr.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies that storage authorization and persisted identities use the canonical tenant.</summary>
    /// <param name="operation">The storage mutation to invoke.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("snapshot")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task StorageMutation_MixedCaseTenant_CanonicalizesBeforeAuthorizationAndState(string operation)
    {
        (AdminStorageCommandController controller, IActorProxyFactory factory, EventStoreTenantValidator tenantValidator,
            IRbacValidator rbacValidator, DaprClient dapr) = CreateController(CreatePrincipal(
                new Claim("eventstore:tenant", "TENANT-A"), new Claim("eventstore:permission", "command:replay")));
        SetupPolicyIndex(dapr, operation == "delete"
            ? ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", [new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 100, DateTimeOffset.UtcNow)])
            : ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", []),
            operation == "delete"
            ? ScopedStorageIndex<SnapshotPolicy>.Global([new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 100, DateTimeOffset.UtcNow)])
            : ScopedStorageIndex<SnapshotPolicy>.Global([]));
        _ = dapr.GetStateAndETagAsync<ScopedStorageIndex<SnapshotPolicy>>("statestore", Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(), metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>()).Returns(call => (
                    call.ArgAt<string>(1) == StorageIndexKeys.GlobalSnapshotPolicies
                        ? ScopedStorageIndex<SnapshotPolicy>.Global([])
                        : ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", []),
                    "etag"));
        _ = dapr.TrySaveStateAsync("statestore", Arg.Any<string>(), Arg.Any<ScopedStorageIndex<SnapshotPolicy>>(), Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(), metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>()).Returns(true);

        _ = await InvokeStorageMutation(controller, operation, "Tenant-A");

        _ = await tenantValidator.Received(1).ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", Arg.Any<CancellationToken>(),
            operation == "snapshot" ? "order-1" : "OrderAggregate");
        _ = await rbacValidator.Received(1).ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", "orders",
            operation == "snapshot" ? "command:replay" : "snapshot:policy", operation == "snapshot" ? "command" : "admin",
            Arg.Any<CancellationToken>(), operation == "snapshot" ? "order-1" : "OrderAggregate");
        if (operation == "snapshot")
        {
            _ = factory.Received(1).CreateActorProxy<IAggregateActor>(new ActorId("tenant-a:orders:order-1"), "AggregateActor");
            _ = await dapr.Received(1).TrySaveStateAsync("statestore", StorageIndexKeys.TenantSnapshotJobs("tenant-a"),
                Arg.Is<ScopedStorageIndex<SnapshotJob>>(env => env.ScopeKind == StorageIndexKeys.TenantScopeKind && env.ScopeTenantId == "tenant-a" && env.Items.Count == 1 && env.Items[0].TenantId == "tenant-a"), Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(), metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>());
        }
        else
        {
            _ = await dapr.Received(1).TrySaveStateAsync("statestore", StorageIndexKeys.TenantSnapshotPolicies("tenant-a"),
                Arg.Is<ScopedStorageIndex<SnapshotPolicy>>(env => env.ScopeKind == StorageIndexKeys.TenantScopeKind && env.ScopeTenantId == "tenant-a" && (operation == "delete" ? env.Items.Count == 0
                    : env.Items.Count == 1 && env.Items[0].TenantId == "tenant-a")), Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(), metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>());
        }
    }

    private static Task<ActionResult<AdminOperationResult>> InvokeStorageMutation(AdminStorageCommandController controller, string operation, string tenant)
        => operation switch
        {
            "snapshot" => controller.CreateSnapshot(new ManualSnapshotRequest(tenant, "orders", "order-1")),
            "set" => controller.SetSnapshotPolicy(new SnapshotPolicySetRequest(tenant, "orders", "OrderAggregate", 100)),
            _ => controller.DeleteSnapshotPolicy(new SnapshotPolicyDeleteRequest(tenant, "orders", "OrderAggregate")),
        };

    [Fact]
    public async Task CreateSnapshot_CommandSubmitOnly_DoesNotCreateActorProxy() {
        (AdminStorageCommandController controller, IActorProxyFactory factory, _, _, _) = CreateController(
            CreatePrincipal(
                new Claim("eventstore:tenant", "tenant-a"),
                new Claim("eventstore:permission", "command:submit")));

        ActionResult<AdminOperationResult> result = await controller.CreateSnapshot(new ManualSnapshotRequest("tenant-a", "orders", "order-1"));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("RejectedUnauthorized");
        _ = factory.DidNotReceive().CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), Arg.Any<string>());
    }

    [Fact]
    public async Task CreateSnapshot_NullRequest_ReturnsRejectedValidationWithoutActorAccess() {
        (AdminStorageCommandController controller, IActorProxyFactory factory, EventStoreTenantValidator tenantValidator, _, _) = CreateController(
            CreatePrincipal(new Claim("eventstore:permission", "command:replay"), new Claim("eventstore:tenant", "tenant-a")));

        ActionResult<AdminOperationResult> result = await controller.CreateSnapshot(null);

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("RejectedValidation");
        _ = factory.DidNotReceive().CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), Arg.Any<string>());
        _ = await tenantValidator.DidNotReceive().ValidateAsync(
            Arg.Any<ClaimsPrincipal>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<string?>());
    }

    [Fact]
    public async Task CreateSnapshot_NotFound_WritesFailedJobEvidence() {
        (AdminStorageCommandController controller, _, _, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(
                new Claim("eventstore:tenant", "tenant-a"),
                new Claim("eventstore:permission", "command:replay")));

        ActionResult<AdminOperationResult> result = await controller.CreateSnapshot(new ManualSnapshotRequest("tenant-a", "orders", "order-1"));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("NotFound");
        _ = await daprClient.Received(2).TrySaveStateAsync(
            "statestore",
            Arg.Is<string>(key => key == StorageIndexKeys.TenantSnapshotJobs("tenant-a") || key == StorageIndexKeys.GlobalSnapshotJobs),
            Arg.Is<ScopedStorageIndex<SnapshotJob>>(env =>
                env.Items.Count == 1
                && env.Items[0].Status == SnapshotJobStatus.Failed
                && env.Items[0].SequenceNumber == 0
                && env.Items[0].ErrorCode == "NotFound"),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateSnapshot_EvidenceWriteFailure_ReturnsTypedFailure() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.CreateManualSnapshotAsync(Arg.Any<string?>())
            .Returns(new ManualSnapshotResult(ManualSnapshotOutcome.Created, 5, "tenant-a:orders:order-1:snapshot", null, null));

        (AdminStorageCommandController controller, _, _, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(
                new Claim("eventstore:tenant", "tenant-a"),
                new Claim("eventstore:permission", "command:replay")),
            actor);
        SetupJobIndex(daprClient, saveResult: false);

        ActionResult<AdminOperationResult> result = await controller.CreateSnapshot(new ManualSnapshotRequest("tenant-a", "orders", "order-1"));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("JobEvidenceWriteFailed");
        operation.OperationId.ShouldStartWith("manual-snapshot-");
    }

    [Fact]
    public async Task SetSnapshotPolicy_TenantDenied_DoesNotReadPolicyState() {
        (AdminStorageCommandController controller, _, EventStoreTenantValidator tenantValidator, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(new Claim("eventstore:permission", "command:replay"), new Claim("eventstore:tenant", "tenant-a")));
        _ = tenantValidator.ValidateAsync(
                Arg.Any<ClaimsPrincipal>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>())
            .Returns(TenantValidationResult.Denied("Tenant access denied."));

        ActionResult<AdminOperationResult> result = await controller.SetSnapshotPolicy(
            new SnapshotPolicySetRequest("tenant-a", "orders", "OrderAggregate", 100));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("RejectedUnauthorized");
        _ = await daprClient.DidNotReceiveWithAnyArgs().GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            default!,
            default!,
            consistencyMode: default,
            metadata: default!,
            cancellationToken: default);
        _ = await daprClient.DidNotReceiveWithAnyArgs().GetStateAndETagAsync<ScopedStorageIndex<SnapshotPolicy>>(
            default!,
            default!,
            consistencyMode: default,
            metadata: default!,
            cancellationToken: default);
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task SetSnapshotPolicy_InvalidRequest_ReturnsRejectedValidationBeforeTenantAuth() {
        (AdminStorageCommandController controller, _, EventStoreTenantValidator tenantValidator, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(new Claim("eventstore:permission", "command:replay"), new Claim("eventstore:tenant", "tenant-a")));

        ActionResult<AdminOperationResult> result = await controller.SetSnapshotPolicy(
            new SnapshotPolicySetRequest("", "orders", "OrderAggregate", 100));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("RejectedValidation");
        _ = await tenantValidator.DidNotReceive().ValidateAsync(
            Arg.Any<ClaimsPrincipal>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<string?>());
        _ = await daprClient.DidNotReceiveWithAnyArgs().GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            default!,
            default!,
            consistencyMode: default,
            metadata: default!,
            cancellationToken: default);
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteSnapshotPolicy_InvalidRequest_ReturnsRejectedValidationBeforeTenantAuth() {
        (AdminStorageCommandController controller, _, EventStoreTenantValidator tenantValidator, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(new Claim("eventstore:permission", "command:replay"), new Claim("eventstore:tenant", "tenant-a")));

        ActionResult<AdminOperationResult> result = await controller.DeleteSnapshotPolicy(
            new SnapshotPolicyDeleteRequest("tenant-a", "", "OrderAggregate"));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("RejectedValidation");
        _ = await tenantValidator.DidNotReceive().ValidateAsync(
            Arg.Any<ClaimsPrincipal>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<string?>());
        _ = await daprClient.DidNotReceiveWithAnyArgs().GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            default!,
            default!,
            consistencyMode: default,
            metadata: default!,
            cancellationToken: default);
    }

    [Fact]
    public async Task DeleteSnapshotPolicy_MissingPolicy_ReturnsTypedNotFound() {
        (AdminStorageCommandController controller, _, _, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(new Claim("eventstore:permission", "command:replay"), new Claim("eventstore:tenant", "tenant-a")));
        SetupPolicyIndex(
            daprClient,
            ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", []),
            ScopedStorageIndex<SnapshotPolicy>.Global([]));

        ActionResult<AdminOperationResult> result = await controller.DeleteSnapshotPolicy(
            new SnapshotPolicyDeleteRequest("tenant-a", "orders", "OrderAggregate"));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe("NotFound");
        _ = await daprClient.DidNotReceiveWithAnyArgs().TrySaveStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            default!,
            default!,
            default!,
            default!,
            stateOptions: default,
            metadata: default!,
            cancellationToken: default);
    }

    [Fact]
    public async Task CreateSnapshot_LiteralTenantAll_WritesDisjointTenantAllAndGlobalSnapshotJobKeys() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        (AdminStorageCommandController controller, _, _, _, DaprClient daprClient) = CreateController(
            CreatePrincipal(
                new Claim("eventstore:tenant", "all"),
                new Claim("eventstore:permission", "command:replay")),
            actor);
        _ = actor.CreateManualSnapshotAsync(Arg.Any<string?>())
            .Returns(new ManualSnapshotResult(ManualSnapshotOutcome.Created, 5, "all:orders:order-1:snapshot", null, null));

        ActionResult<AdminOperationResult> result = await controller.CreateSnapshot(new ManualSnapshotRequest("ALL", "orders", "order-1"));

        AdminOperationResult operation = ExtractOperation(result);
        operation.Success.ShouldBeTrue();
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            StorageIndexKeys.TenantSnapshotJobs("all"),
            Arg.Is<ScopedStorageIndex<SnapshotJob>>(env => env.ScopeKind == StorageIndexKeys.TenantScopeKind && env.ScopeTenantId == "all" && env.Items.Count == 1),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            StorageIndexKeys.GlobalSnapshotJobs,
            Arg.Is<ScopedStorageIndex<SnapshotJob>>(env => env.ScopeKind == StorageIndexKeys.GlobalScopeKind && env.ScopeTenantId == null && env.Items.Count == 1),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    private static (AdminStorageCommandController Controller, IActorProxyFactory Factory, EventStoreTenantValidator TenantValidator, IRbacValidator RbacValidator, DaprClient DaprClient) CreateController(
        ClaimsPrincipal user,
        IAggregateActor? actor = null) {
        actor ??= Substitute.For<IAggregateActor>();
        _ = actor.CreateManualSnapshotAsync(Arg.Any<string?>())
            .Returns(new ManualSnapshotResult(ManualSnapshotOutcome.NotFound, 0, null, "NotFound", "Aggregate stream was not found."));

        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        _ = factory.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor")
            .Returns(actor);

        DaprClient daprClient = Substitute.For<DaprClient>();
        SetupJobIndex(daprClient, saveResult: true);

        EventStoreTenantValidator tenantValidator = Substitute.For<EventStoreTenantValidator>();
        _ = tenantValidator.ValidateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<string?>())
            .Returns(TenantValidationResult.Allowed);

        IRbacValidator rbacValidator = Substitute.For<IRbacValidator>();
        _ = rbacValidator.ValidateAsync(
                Arg.Any<ClaimsPrincipal>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<string?>())
            .Returns(RbacValidationResult.Allowed);

        var controller = new AdminStorageCommandController(
            factory,
            daprClient,
            new DaprSnapshotPolicyRepository(
                daprClient,
                Options.Create(new CommandStatusOptions { StateStoreName = "statestore" }),
                NullLogger<DaprSnapshotPolicyRepository>.Instance),
            tenantValidator,
            rbacValidator,
            Options.Create(new CommandStatusOptions { StateStoreName = "statestore" }),
            NullLogger<AdminStorageCommandController>.Instance) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext { User = user },
            },
        };

        return (controller, factory, tenantValidator, rbacValidator, daprClient);
    }

    private static void SetupJobIndex(DaprClient daprClient, bool saveResult) {
        _ = daprClient.GetStateAndETagAsync<ScopedStorageIndex<SnapshotJob>>(
                "statestore",
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ((ScopedStorageIndex<SnapshotJob>?)null!, "etag"));

        _ = daprClient.TrySaveStateAsync(
                "statestore",
                Arg.Any<string>(),
                Arg.Any<ScopedStorageIndex<SnapshotJob>>(),
                Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(saveResult);
    }

    private static void SetupPolicyIndex(
        DaprClient daprClient,
        ScopedStorageIndex<SnapshotPolicy> tenantPolicies,
        ScopedStorageIndex<SnapshotPolicy> globalPolicies) {
        _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
                "statestore",
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<string>(1) == StorageIndexKeys.GlobalSnapshotPolicies ? globalPolicies : tenantPolicies);
    }

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims)
    {
        var payload = claims.GroupBy(claim => claim.Type, StringComparer.Ordinal).ToDictionary(
            group => group.Key, group => (object)group.Select(claim => claim.Value).ToArray(), StringComparer.Ordinal);
        payload["sub"] = "operator";
        var context = HumanClaimsFixtures.ValidateShapeAsync(System.Text.Json.JsonSerializer.Serialize(payload)).GetAwaiter().GetResult();
        return context.Result?.Failure is not null
            ? new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
            : context.Principal.ShouldNotBeNull();
    }

    [Theory]
    [InlineData("snapshot")]
    [InlineData("set")]
    [InlineData("delete")]
    public async Task StorageMutation_IncomingAdminRoleDoesNotReachAuthorizationOrState(string operation)
    {
        (AdminStorageCommandController controller, IActorProxyFactory factory, EventStoreTenantValidator tenantValidator,
            IRbacValidator rbacValidator, DaprClient dapr) = CreateController(CreatePrincipal(
                new Claim("eventstore:tenant", "tenant-a"), new Claim("eventstore:admin-role", "Operator")));

        AdminOperationResult result = ExtractOperation(await InvokeStorageMutation(controller, operation, "tenant-a"));

        result.ErrorCode.ShouldBe("RejectedUnauthorized");
        tenantValidator.ReceivedCalls().ShouldBeEmpty();
        rbacValidator.ReceivedCalls().ShouldBeEmpty();
        factory.ReceivedCalls().ShouldBeEmpty();
        dapr.ReceivedCalls().ShouldBeEmpty();
    }

    private static AdminOperationResult ExtractOperation(ActionResult<AdminOperationResult> result)
        => result.Result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<AdminOperationResult>();
}
