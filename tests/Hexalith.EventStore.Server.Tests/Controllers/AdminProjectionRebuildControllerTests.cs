using Hexalith.EventStore.Tests.Shared;
using System.Security.Claims;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Server.Projections;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public class AdminProjectionRebuildControllerTests {
    private const string Tenant = "tenant-a";
    private const string Projection = "party-summary";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceMaintenance_AuthorizedControllerQualifiesOrActivatesOnlyItsAttributedExactScope(bool activate)
    {
        using var fixture = await Projections.GuardedTailProductionHarness.CreateAsync(3, 3, 2);
        await fixture.UseProductionOwnersAsync(activateGuard: false);
        string route = fixture.Catalog.OrdinaryProjectionTypes[0], sibling = fixture.Catalog.OrdinaryProjectionTypes[1];
        var store = new DaprProjectionDeliveryStateStore(fixture.Backend,
            Microsoft.Extensions.Options.Options.Create(new Hexalith.EventStore.Server.Configuration.ProjectionOptions()));
        ProjectionDeliveryState original = (await store.ReadAsync(fixture.Identity, route)).State.ShouldNotBeNull();
        byte[] writer = fixture.Backend.ByteStoreValue(ProjectionDeliveryStateKeys.WriterProtocol).ToArray();
        byte[] siblingRow = fixture.Backend.ByteStoreValue(ProjectionDeliveryStateKeys.GetStateKey(fixture.Identity, sibling)).ToArray();
        var source = fixture.Head;
        var qualification = fixture.CreateQualification(store);
        using ServiceProvider services = new ServiceCollection().AddSingleton(qualification).BuildServiceProvider();
        var controller = CreateController(Substitute.For<IProjectionRebuildCheckpointStore>(), true, serviceProvider: services);
        controller.HttpContext.User = CreatePrincipal(asGlobalAdmin: true, "operator-authorized");
        string commit = new('a', 40);
        var inventory = new[] { "append", "immediate", "poller", "retry", "reconciliation", "rebuild", "erasure" }
            .Select(role => new ProjectionSourceGuardWriterInventory(role, commit, "package-identity", true)).ToArray();
        var body = new ProjectionSourceGuardQualificationRequestBody(3, source.SourceIncarnation, null, commit,
            "verified-backup", ProjectionSourceGuard.ApprovedSpecSha256, true, true, true, inventory);
        IActionResult response = activate
            ? await controller.ActivateSourceGuardAsync(fixture.Identity.TenantId, fixture.Identity.Domain, fixture.Identity.AggregateId,
                route, body, CancellationToken.None)
            : await controller.QualifySourceGuardAsync(fixture.Identity.TenantId, fixture.Identity.Domain, fixture.Identity.AggregateId,
                route, body, CancellationToken.None);
        var result = System.Text.Json.JsonSerializer.SerializeToElement(response.ShouldBeOfType<OkObjectResult>().Value);
        result.GetProperty("Qualified").GetBoolean().ShouldBeTrue();
        result.GetProperty("Activated").GetBoolean().ShouldBe(activate);
        result.GetProperty("ReasonCode").GetString().ShouldBe("delivery_reconciled");
        result.GetProperty("PreservedSequence").GetInt64().ShouldBe(3);
        ProjectionDeliveryStateReadResult persisted = await store.ReadAsync(fixture.Identity, route);
        persisted.State.ShouldNotBeNull().LastDeliveredSequence.ShouldBe(original.LastDeliveredSequence);
        persisted.State.CompletedMessageIdDigests.ShouldBe(original.CompletedMessageIdDigests);
        persisted.State.CompletedReceipts.ShouldBe(original.CompletedReceipts);
        persisted.State.GuardEvidence.ShouldNotBeNull().Source.SourceIncarnation.ShouldBe(source.SourceIncarnation);
        (persisted.SourceGuard is not null).ShouldBe(activate);
        ProjectionDeliveryReconciliationWork audit = (await store.ReadReconciliationAsync(fixture.Identity, route)).ShouldNotBeNull();
        audit.OperatorId.ShouldBe("operator-authorized");
        audit.TenantId.ShouldBe(fixture.Identity.TenantId);
        audit.Domain.ShouldBe(fixture.Identity.Domain);
        audit.AggregateId.ShouldBe(fixture.Identity.AggregateId);
        audit.ProjectionName.ShouldBe(route);
        audit.SourceGuardMaintenance.ShouldNotBeNull().OperatorId.ShouldBe("operator-authorized");
        audit.SourceGuardMaintenance.WriterInventory.ShouldBe(inventory);
        audit.QualifiedSourceGuard.ShouldNotBeNull().IsValid(fixture.Identity, route).ShouldBeTrue();
        if (activate) persisted.SourceGuard.ShouldBe(audit.QualifiedSourceGuard);
        else fixture.Backend.ByteStoreContains(ProjectionDeliveryStateKeys.GetSourceGuardKey(fixture.Identity, route)).ShouldBeFalse();
        (await store.ReadAsync(fixture.Identity, sibling)).SourceGuard.ShouldBeNull();
        fixture.Backend.ByteStoreValue(ProjectionDeliveryStateKeys.GetStateKey(fixture.Identity, sibling)).ShouldBe(siblingRow);
        fixture.Backend.ByteStoreValue(ProjectionDeliveryStateKeys.WriterProtocol).ShouldBe(writer);
        fixture.Head.ShouldBe(source);
        fixture.Handlers.ShouldAllBe(handler => handler.Calls == 0 && handler.RebuildCalls == 0);
    }

    [Fact]
    public async Task SourceBootstrapResponse_ReturnsTheActorsExistingProvenIncarnationForQualification()
    {
        var identity = new AggregateIdentity(Tenant, "counter", "counter-1");
        var proof = Hexalith.EventStore.Server.Events.SourceProofCodec.CreateSeed(identity, "01ARZ3NDEKTSV4RRFFQ69G5FAV");
        var actor = Substitute.For<Hexalith.EventStore.Server.Actors.IAggregateActor>();
        actor.BootstrapSourceProofAsync(Arg.Any<Hexalith.EventStore.Server.Actors.SourceProofBootstrapRequest>()).Returns(
            new Hexalith.EventStore.Server.Actors.SourceProofInspection(Hexalith.EventStore.Server.Actors.SourceProofInspectionStatus.Available,
                true, 0, false, proof));
        var factory = Substitute.For<Dapr.Actors.Client.IActorProxyFactory>();
        factory.CreateActorProxy<Hexalith.EventStore.Server.Actors.IAggregateActor>(Arg.Any<Dapr.Actors.ActorId>(), Arg.Any<string>(),
            Arg.Any<Dapr.Actors.Client.ActorProxyOptions>()).Returns(actor);
        var keys = Substitute.For<Hexalith.EventStore.Server.Commands.IIdempotencyDigestKeyProvider>();
        keys.GetKeyRingAsync(Arg.Any<CancellationToken>()).Returns(_ => new ValueTask<Hexalith.EventStore.Server.Commands.IdempotencyDigestKeyRing>(
            new Hexalith.EventStore.Server.Commands.IdempotencyDigestKeyRing("v1", new Dictionary<string, byte[]> { ["v1"] = new byte[32] }, [])));
        var authority = new Hexalith.EventStore.Server.Actors.SourceProofBootstrapAuthority(keys, TimeProvider.System);
        using ServiceProvider services = new ServiceCollection().AddSingleton(authority).AddSingleton(factory)
            .AddSingleton(Microsoft.Extensions.Options.Options.Create(new Hexalith.EventStore.Server.Configuration.EventStoreActorOptions()))
            .BuildServiceProvider();
        var controller = CreateController(Substitute.For<IProjectionRebuildCheckpointStore>(), true, serviceProvider: services);
        var result = (await controller.BootstrapSourceProofAsync(Tenant, "counter", "counter-1",
            new(0, new string('a', 40), "verified-backup", ProjectionSourceGuard.ApprovedSpecSha256, true, true), CancellationToken.None))
            .ShouldBeOfType<OkObjectResult>();
        System.Text.Json.JsonSerializer.SerializeToElement(result.Value).GetProperty("SourceIncarnation").GetString()
            .ShouldBe(proof.SourceIncarnation);
    }

    [Theory]
    [InlineData("bootstrap")]
    [InlineData("publish-first-owner")]
    [InlineData("qualify")]
    [InlineData("activate")]
    public async Task SourceMaintenance_AttributableAuthenticatedNonAdministratorCannotChangeAnyEvidence(string action)
    {
        using var fixture = await Projections.GuardedTailProductionHarness.CreateAsync(1, 1);
        await fixture.UseProductionOwnersAsync();
        string route = fixture.Catalog.OrdinaryProjectionTypes.Single();
        ProjectionDeliveryState row = fixture.Rows[route];
        string admissionKey = ProjectionDeliveryStateKeys.GetSourceGuardKey(fixture.Identity, route);
        byte[] admission = fixture.Backend.ByteStoreValue(admissionKey).ToArray();
        var source = fixture.Head;
        int mutations = fixture.Backend.TrySaveByteOperations.Count;
        IServiceProvider services = Substitute.For<IServiceProvider>();
        var controller = CreateController(Substitute.For<IProjectionRebuildCheckpointStore>(), false, serviceProvider: services);
        controller.User.Identity!.IsAuthenticated.ShouldBeTrue();
        controller.User.FindFirst("sub")!.Value.ShouldBe("operator-1");
        string commit = new('a', 40);
        var body = new ProjectionSourceGuardQualificationRequestBody(1, source.SourceIncarnation, null, commit,
            "verified-backup", ProjectionSourceGuard.ApprovedSpecSha256, true, true, true,
            [.. new[] { "append", "immediate", "poller", "retry", "reconciliation", "rebuild", "erasure" }
                .Select(role => new ProjectionSourceGuardWriterInventory(role, commit, "package-identity", true))]);
        IActionResult result = action switch
        {
            "bootstrap" => await controller.BootstrapSourceProofAsync(Tenant, fixture.Identity.Domain, fixture.Identity.AggregateId,
                new(1, commit, "verified-backup", ProjectionSourceGuard.ApprovedSpecSha256, true, true), CancellationToken.None),
            "publish-first-owner" => await controller.PublishFirstOwnerAsync(Tenant, fixture.Identity.Domain, fixture.Identity.AggregateId,
                route, body, CancellationToken.None),
            "qualify" => await controller.QualifySourceGuardAsync(Tenant, fixture.Identity.Domain, fixture.Identity.AggregateId,
                route, body, CancellationToken.None),
            _ => await controller.ActivateSourceGuardAsync(Tenant, fixture.Identity.Domain, fixture.Identity.AggregateId,
                route, body, CancellationToken.None),
        };
        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(403);
        services.ReceivedCalls().ShouldBeEmpty();
        fixture.Rows[route].ShouldBe(row);
        fixture.Head.ShouldBe(source);
        fixture.Backend.ByteStoreValue(admissionKey).ShouldBe(admission);
        fixture.Backend.TrySaveByteOperations.Count.ShouldBe(mutations);
    }

    [Fact]
    public async Task SharedSourceOperatorRouteRequiresGlobalAdministratorAndExactScope()
    {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        ISharedProjectionSourceRebuildOperator rebuild = Substitute.For<ISharedProjectionSourceRebuildOperator>();
        var response = new DomainSharedProjectionRebuildResponse(DomainSharedProjectionRebuildProtocol.Version,
            DomainSharedProjectionRebuildPhase.Committed, ProjectionDispatchStatus.Completed, 1,
            "inventory", "batch", null);
        rebuild.RebuildAsync(Arg.Any<DomainSharedProjectionRebuildIdentity>(), Arg.Any<CancellationToken>())
            .Returns(response);
        using ServiceProvider services = new ServiceCollection().AddSingleton(rebuild).BuildServiceProvider();
        string catalog = new('a', 64);
        var request = new SharedSourceRebuildRequest(catalog);
        AdminProjectionRebuildController denied = CreateController(store, asGlobalAdmin: false,
            serviceProvider: services);
        (await denied.RebuildSharedSource("tenant-a", "timesheets", "capability", "operation-a", request))
            .ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _ = await rebuild.DidNotReceiveWithAnyArgs().RebuildAsync(default!, default);

        AdminProjectionRebuildController admin = CreateController(store, asGlobalAdmin: true,
            serviceProvider: services);
        (await admin.RebuildSharedSource("tenant-a", "Timesheets", "capability", "operation-a", request))
            .ShouldBeOfType<BadRequestObjectResult>();
        (await admin.RebuildSharedSource("tenant-a", "timesheets", "capability", "operation-a", request))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBe(response);
        _ = await rebuild.Received(1).RebuildAsync(Arg.Is<DomainSharedProjectionRebuildIdentity>(value =>
            value.TenantId == "tenant-a" && value.Domain == "timesheets"
            && value.ProjectionType == "capability" && value.OperationId == "operation-a"
            && value.CatalogFingerprint == catalog), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplayProjectionStartsRunningOperationAndReturnsAcceptedResult() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                9,
                ProjectionRebuildStatus.Running,
                null,
                Arg.Any<CancellationToken>(),
                20)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(CreateCheckpoint(9, ProjectionRebuildStatus.Running, "01HX0000000000000000000000", toPosition: 20)));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.ReplayProjection(
            Tenant,
            Projection,
            new ProjectionReplayRequest(10, 20));

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        accepted.StatusCode.ShouldBe(StatusCodes.Status202Accepted);
        AdminOperationResult operation = accepted.Value.ShouldBeOfType<AdminOperationResult>();
        operation.Success.ShouldBeTrue();
        operation.OperationId.Length.ShouldBe(26);
        _ = await store.Received(1).ResetAsync(
            Arg.Is<ProjectionRebuildCheckpointScope>(scope =>
                scope.Tenant == Tenant
                && scope.Domain == Projection
                && scope.ProjectionName == Projection
                && !string.IsNullOrWhiteSpace(scope.OperationId)),
            9,
            ProjectionRebuildStatus.Running,
            null,
            Arg.Any<CancellationToken>(),
            20);
    }

    [Fact]
    public async Task ReplayProjectionInvokesRebuildOrchestratorAfterCheckpointStart() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                9,
                ProjectionRebuildStatus.Running,
                null,
                Arg.Any<CancellationToken>(),
                20)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(CreateCheckpoint(9, ProjectionRebuildStatus.Running, "01HX0000000000000000000000", toPosition: 20)));
        IProjectionRebuildOrchestrator rebuildOrchestrator = Substitute.For<IProjectionRebuildOrchestrator>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, rebuildOrchestrator);

        _ = await controller.ReplayProjection(
            Tenant,
            Projection,
            new ProjectionReplayRequest(10, 20));

        await rebuildOrchestrator.Received(1).RebuildProjectionAsync(
            Arg.Is<ProjectionRebuildCheckpointScope>(scope =>
                scope.Tenant == Tenant
                && scope.Domain == Projection
                && scope.ProjectionName == Projection
                && !string.IsNullOrWhiteSpace(scope.OperationId)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PauseProjectionTransitionsExistingRebuildAndReturnsOkResult() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        ProjectionRebuildCheckpoint existing = CreateCheckpoint(50, ProjectionRebuildStatus.Running, toPosition: 90);
        _ = store.ReadAsync(Arg.Any<ProjectionRebuildCheckpointScope>(), Arg.Any<CancellationToken>())
            .Returns(existing);
        _ = store.SaveAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                50,
                ProjectionRebuildStatus.Paused,
                null,
                Arg.Any<CancellationToken>(),
                90)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(CreateCheckpoint(50, ProjectionRebuildStatus.Paused, toPosition: 90)));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.PauseProjection(Tenant, Projection);

        OkObjectResult ok = result.ShouldBeOfType<OkObjectResult>();
        AdminOperationResult operation = ok.Value.ShouldBeOfType<AdminOperationResult>();
        operation.Success.ShouldBeTrue();
        operation.ErrorCode.ShouldBeNull();
        _ = await store.Received(1).SaveAsync(
            Arg.Any<ProjectionRebuildCheckpointScope>(),
            50,
            ProjectionRebuildStatus.Paused,
            null,
            Arg.Any<CancellationToken>(),
            90);
    }

    [Fact]
    public async Task PauseProjectionWithoutExistingRebuildReturnsRebuildNotFound() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ReadAsync(Arg.Any<ProjectionRebuildCheckpointScope>(), Arg.Any<CancellationToken>())
            .Returns((ProjectionRebuildCheckpoint?)null);
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.PauseProjection(Tenant, Projection);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe(StreamReplayReasonCodes.RebuildOperationNotFound);
        _ = await store.DidNotReceive().SaveAsync(
            Arg.Any<ProjectionRebuildCheckpointScope>(),
            Arg.Any<long>(),
            Arg.Any<ProjectionRebuildStatus>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplayProjectionCheckpointConflictReturnsProblemWithReasonCode() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                Arg.Any<long>(),
                Arg.Any<ProjectionRebuildStatus>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<long?>())
            .Returns(ProjectionRebuildCheckpointSaveResult.Failure(StreamReplayReasonCodes.CheckpointConflict));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.ReplayProjection(
            Tenant,
            Projection,
            new ProjectionReplayRequest(10, 20));

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe(StreamReplayReasonCodes.CheckpointConflict);
    }

    [Fact]
    public async Task GetRebuildStatusWithoutCheckpointReturnsNotStartedOperation() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.GetRebuildStatus(Tenant, Projection);

        OkObjectResult ok = result.ShouldBeOfType<OkObjectResult>();
        ProjectionRebuildOperation operation = ok.Value.ShouldBeOfType<ProjectionRebuildOperation>();
        operation.Status.ShouldBe(ProjectionRebuildStatus.NotStarted);
        operation.OperationId.ShouldBeEmpty();
        operation.StartedAt.ShouldBeNull();
    }

    [Fact]
    public async Task ReplayProjectionWithoutGlobalAdministratorRoleReturnsForbidden() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: false);

        IActionResult result = await controller.ReplayProjection(
            Tenant,
            Projection,
            new ProjectionReplayRequest(10, 20));

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe(ProblemTypeUris.Forbidden);
        problem.Extensions["reasonCode"].ShouldBe(StreamReplayReasonCodes.ForbiddenRole);
        AssertNoForbiddenLeakage(problem);
        _ = await store.DidNotReceiveWithAnyArgs().SaveAsync(default!, default, default, default, default);
        _ = await store.DidNotReceiveWithAnyArgs().ReadAsync(default!, default);
    }

    [Fact]
    public async Task ResetProjectionUsesExplicitRewindAndFreshOperationId() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                0,
                ProjectionRebuildStatus.NotStarted,
                null,
                Arg.Any<CancellationToken>(),
                null)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(CreateCheckpoint(0, ProjectionRebuildStatus.NotStarted, "01HX0000000000000000000001")));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.ResetProjection(Tenant, Projection, new ProjectionResetRequest(0));

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        AdminOperationResult operation = accepted.Value.ShouldBeOfType<AdminOperationResult>();
        operation.OperationId.Length.ShouldBe(26);
        _ = await store.Received(1).ResetAsync(
            Arg.Is<ProjectionRebuildCheckpointScope>(scope => !string.IsNullOrWhiteSpace(scope.OperationId)),
            0,
            ProjectionRebuildStatus.NotStarted,
            null,
            Arg.Any<CancellationToken>(),
            null);
    }

    [Fact]
    public async Task PauseProjectionWithoutGlobalAdministratorRoleReturnsForbiddenBeforeStoreAccess() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: false);

        IActionResult result = await controller.PauseProjection(Tenant, Projection);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe(StreamReplayReasonCodes.ForbiddenRole);
        AssertNoForbiddenLeakage(problem);
        _ = await store.DidNotReceiveWithAnyArgs().ReadAsync(default!, default);
        _ = await store.DidNotReceiveWithAnyArgs().SaveAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task RetryProjectionUsesResetAsyncToPreserveFailedLifecycleBoundary() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        ProjectionRebuildCheckpoint existing = CreateCheckpoint(
            25,
            ProjectionRebuildStatus.Failed,
            failureReasonCode: "domain-failure",
            toPosition: 50);
        _ = store.ReadAsync(Arg.Any<ProjectionRebuildCheckpointScope>(), Arg.Any<CancellationToken>())
            .Returns(existing);
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                25,
                ProjectionRebuildStatus.Retrying,
                "domain-failure",
                Arg.Any<CancellationToken>(),
                50)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(CreateCheckpoint(25, ProjectionRebuildStatus.Retrying, toPosition: 50)));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.RetryProjection(Tenant, Projection);

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        accepted.StatusCode.ShouldBe(StatusCodes.Status202Accepted);
        _ = await store.Received(1).ResetAsync(
            Arg.Any<ProjectionRebuildCheckpointScope>(),
            25,
            ProjectionRebuildStatus.Retrying,
            "domain-failure",
            Arg.Any<CancellationToken>(),
            50);
        _ = await store.DidNotReceiveWithAnyArgs().SaveAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task RetryProjectionInvokesRebuildOrchestratorAfterCheckpointStart() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        ProjectionRebuildCheckpoint existing = CreateCheckpoint(25, ProjectionRebuildStatus.Failed, failureReasonCode: "domain-failure", toPosition: 50);
        _ = store.ReadAsync(Arg.Any<ProjectionRebuildCheckpointScope>(), Arg.Any<CancellationToken>())
            .Returns(existing);
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                25,
                ProjectionRebuildStatus.Retrying,
                "domain-failure",
                Arg.Any<CancellationToken>(),
                50)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(CreateCheckpoint(25, ProjectionRebuildStatus.Retrying, toPosition: 50)));
        IProjectionRebuildOrchestrator rebuildOrchestrator = Substitute.For<IProjectionRebuildOrchestrator>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, rebuildOrchestrator);

        _ = await controller.RetryProjection(Tenant, Projection);

        await rebuildOrchestrator.Received(1).RebuildProjectionAsync(
            Arg.Is<ProjectionRebuildCheckpointScope>(scope =>
                scope.Tenant == Tenant
                && scope.Domain == Projection
                && scope.ProjectionName == Projection
                && !string.IsNullOrWhiteSpace(scope.OperationId)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplayProjectionWithRunningTerminalSnapshotReturnsIncompleteAcceptedResult() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        ProjectionRebuildCheckpoint running = CreateCheckpoint(9, ProjectionRebuildStatus.Running, "01HX0000000000000000000000", toPosition: 20);
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                9,
                ProjectionRebuildStatus.Running,
                null,
                Arg.Any<CancellationToken>(),
                20)
            .Returns(ProjectionRebuildCheckpointSaveResult.Success(running));
        _ = store.ReadAsync(Arg.Any<ProjectionRebuildCheckpointScope>(), Arg.Any<CancellationToken>())
            .Returns(running);
        IProjectionRebuildOrchestrator rebuildOrchestrator = Substitute.For<IProjectionRebuildOrchestrator>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, rebuildOrchestrator);

        IActionResult result = await controller.ReplayProjection(Tenant, Projection, new ProjectionReplayRequest(10, 20));

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        AdminOperationResult operation = accepted.Value.ShouldBeOfType<AdminOperationResult>();
        operation.Success.ShouldBeFalse();
        operation.ErrorCode.ShouldBe(StreamReplayReasonCodes.OperationInFlight);
    }

    [Fact]
    public async Task ReplayProjectionCheckpointUnavailableAddsRetryAfterHeader() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                Arg.Any<long>(),
                Arg.Any<ProjectionRebuildStatus>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<long?>())
            .Returns(ProjectionRebuildCheckpointSaveResult.Failure(StreamReplayReasonCodes.CheckpointUnavailable));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.ReplayProjection(Tenant, Projection, new ProjectionReplayRequest(10, 20));

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        controller.Response.Headers.RetryAfter.ToString().ShouldBe("5");
    }

    [Theory]
    [InlineData(StreamReplayReasonCodes.CheckpointConflict)]
    [InlineData(StreamReplayReasonCodes.StaleCheckpoint)]
    public async Task ReplayProjectionConflictFailuresAddRetryAfterHeader(string reasonCode) {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                Arg.Any<long>(),
                Arg.Any<ProjectionRebuildStatus>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<long?>())
            .Returns(ProjectionRebuildCheckpointSaveResult.Failure(reasonCode));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.ReplayProjection(Tenant, Projection, new ProjectionReplayRequest(10, 20));

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        controller.Response.Headers.RetryAfter.ToString().ShouldBe("5");
    }

    [Fact]
    public async Task ReplayProjectionNoDomainServiceAddsLongRetryAfterHeader() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        _ = store.ResetAsync(
                Arg.Any<ProjectionRebuildCheckpointScope>(),
                Arg.Any<long>(),
                Arg.Any<ProjectionRebuildStatus>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<long?>())
            .Returns(ProjectionRebuildCheckpointSaveResult.Failure(StreamReplayReasonCodes.NoDomainService));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.ReplayProjection(Tenant, Projection, new ProjectionReplayRequest(10, 20));

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        controller.Response.Headers.RetryAfter.ToString().ShouldBe("30");
    }

    [Fact]
    public async Task EraseProjectionWithGlobalAdministratorSuccessReturnsOkAndMapsOutcomes() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        _ = coordinator.EraseAsync(Arg.Any<ProjectionEraseRequest>(), Arg.Any<CancellationToken>())
            .Returns(ProjectionEraseResult.Of(
                ProjectionEraseOutcomeKind.Success,
                reasonCode: null,
                outcomes: [
                    new ProjectionEraseTargetOutcome("target-1", "Complete"),
                    new ProjectionEraseTargetOutcome("target-2", "Complete"),
                ]));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1", "slot-2"], "01HX0000000000000000000009"),
            CancellationToken.None);

        OkObjectResult ok = result.ShouldBeOfType<OkObjectResult>();
        ok.StatusCode.ShouldBe(StatusCodes.Status200OK);
        ProjectionEraseResponse response = ok.Value.ShouldBeOfType<ProjectionEraseResponse>();
        response.Outcome.ShouldBe(nameof(ProjectionEraseOutcomeKind.Success));
        response.Targets.Count.ShouldBe(2);
        response.Targets[0].TargetKey.ShouldBe("target-1");
        response.Targets[0].Outcome.ShouldBe("Complete");
        response.Targets[1].TargetKey.ShouldBe("target-2");
        _ = await coordinator.Received(1).EraseAsync(Arg.Any<ProjectionEraseRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EraseProjectionWithoutGlobalAdministratorRoleReturnsForbiddenBeforeCoordinator() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: false, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe(ProblemTypeUris.Forbidden);
        problem.Extensions["reasonCode"].ShouldBe(StreamReplayReasonCodes.ForbiddenRole);
        AssertNoForbiddenLeakage(problem);
        // Denial-before-resolution: no logical ID is ever resolved for an unauthorized caller.
        _ = await coordinator.DidNotReceiveWithAnyArgs().EraseAsync(default!, default);
    }

    [Fact]
    public async Task EraseProjectionUnsupportedReturnsBadRequest() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        _ = coordinator.EraseAsync(Arg.Any<ProjectionEraseRequest>(), Arg.Any<CancellationToken>())
            .Returns(ProjectionEraseResult.Of(ProjectionEraseOutcomeKind.Unsupported, "shared-slot"));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe("shared-slot");
    }

    [Theory]
    [InlineData(ProjectionEraseOutcomeKind.ActiveRebuild)]
    [InlineData(ProjectionEraseOutcomeKind.Conflict)]
    [InlineData(ProjectionEraseOutcomeKind.Incomplete)]
    public async Task EraseProjectionRetryableOutcomesReturnConflictWithRetryAfterHeader(ProjectionEraseOutcomeKind kind) {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        _ = coordinator.EraseAsync(Arg.Any<ProjectionEraseRequest>(), Arg.Any<CancellationToken>())
            .Returns(ProjectionEraseResult.Of(kind, "erase-conflict"));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        controller.Response.Headers.RetryAfter.ToString().ShouldBe("5");
    }

    [Theory]
    [InlineData(ProjectionEraseOutcomeKind.Unknown)]
    [InlineData(ProjectionEraseOutcomeKind.Canceled)]
    public async Task EraseProjectionUnavailableOutcomesReturnServiceUnavailable(ProjectionEraseOutcomeKind kind) {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        _ = coordinator.EraseAsync(Arg.Any<ProjectionEraseRequest>(), Arg.Any<CancellationToken>())
            .Returns(ProjectionEraseResult.Of(kind, "erase-unavailable"));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe("erase-unavailable");
    }

    [Fact]
    public async Task EraseProjectionDeniedOutcomeReturnsForbidden() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        _ = coordinator.EraseAsync(Arg.Any<ProjectionEraseRequest>(), Arg.Any<CancellationToken>())
            .Returns(ProjectionEraseResult.Of(ProjectionEraseOutcomeKind.Denied, "erase-denied"));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe("erase-denied");
    }

    [Fact]
    public async Task EraseProjectionWithMissingBodyReturnsBadRequest() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(Tenant, Projection, body: null, CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        ProblemDetails problem = problemResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["reasonCode"].ShouldBe(StreamReplayReasonCodes.MissingRequiredField);
        _ = await coordinator.DidNotReceiveWithAnyArgs().EraseAsync(default!, default);
    }

    [Fact]
    public async Task EraseProjectionWithBlankSlotReturnsBadRequestBeforeCoordinator() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["   "], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        _ = await coordinator.DidNotReceiveWithAnyArgs().EraseAsync(default!, default);
    }

    [Fact]
    public async Task EraseProjectionWithoutRegisteredCoordinatorReturnsServiceUnavailable() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true);

        IActionResult result = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-1", ["slot-1"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ObjectResult problemResult = result.ShouldBeOfType<ObjectResult>();
        problemResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
    }

    [Fact]
    public async Task EraseProjectionPassesOnlyRouteAndBodyLogicalIdsIntoCoordinatorRequest() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionEraseCoordinator coordinator = Substitute.For<IProjectionEraseCoordinator>();
        ProjectionEraseRequest? captured = null;
        _ = coordinator.EraseAsync(
                Arg.Do<ProjectionEraseRequest>(request => captured = request),
                Arg.Any<CancellationToken>())
            .Returns(ProjectionEraseResult.Of(ProjectionEraseOutcomeKind.Success));
        AdminProjectionRebuildController controller = CreateController(store, asGlobalAdmin: true, eraseCoordinator: coordinator);

        _ = await controller.EraseProjectionAsync(
            Tenant,
            Projection,
            new ProjectionEraseRequestBody("party", "aggregate-7", ["slot-a", "slot-b"], "01HX0000000000000000000009"),
            CancellationToken.None);

        ProjectionEraseRequest capturedRequest = captured.ShouldNotBeNull();
        capturedRequest.TenantId.ShouldBe(Tenant);
        capturedRequest.Domain.ShouldBe("party");
        capturedRequest.AggregateId.ShouldBe("aggregate-7");
        capturedRequest.ProjectionName.ShouldBe(Projection);
        capturedRequest.Slots.ShouldBe(["slot-a", "slot-b"]);
        capturedRequest.OperationId.ShouldBe("01HX0000000000000000000009");
    }

    [Fact]
    public void ProjectionEraseRequestBodyExposesOnlyLogicalIdMembers() {
        IEnumerable<string> memberNames = typeof(ProjectionEraseRequestBody)
            .GetProperties()
            .Select(property => property.Name);

        foreach (string name in memberNames) {
            foreach (string forbidden in new[] { "store", "key", "etag", "physical" }) {
                name.ShouldNotContain(forbidden, Case.Insensitive);
            }
        }
    }

    [Fact]
    public async Task ActivateDeliveryWriterProtocol_DeniesBeforeCutoverServiceMutation() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionDeliveryCutover cutover = Substitute.For<IProjectionDeliveryCutover>();
        using ServiceProvider services = new ServiceCollection().AddSingleton(cutover).BuildServiceProvider();
        AdminProjectionRebuildController controller = CreateController(
            store,
            asGlobalAdmin: false,
            serviceProvider: services);

        IActionResult result = await controller.ActivateDeliveryWriterProtocolAsync(
            new ProjectionDeliveryCutoverRequestBody("commit", "backup", true, true, true),
            CancellationToken.None);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _ = await cutover.DidNotReceiveWithAnyArgs().ActivateAsync(default!, default);
    }

    [Fact]
    public async Task ActivateDeliveryWriterProtocol_MapsSuccessfulAttestedCutover() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionDeliveryCutover cutover = Substitute.For<IProjectionDeliveryCutover>();
        _ = cutover.ActivateAsync(Arg.Any<ProjectionDeliveryCutoverRequest>(), Arg.Any<CancellationToken>())
            .Returns(ProjectionDeliveryCutoverStatus.Activated);
        using ServiceProvider services = new ServiceCollection().AddSingleton(cutover).BuildServiceProvider();
        AdminProjectionRebuildController controller = CreateController(
            store,
            asGlobalAdmin: true,
            serviceProvider: services);

        IActionResult result = await controller.ActivateDeliveryWriterProtocolAsync(
            new ProjectionDeliveryCutoverRequestBody("commit-abc", "backup-7", true, true, true),
            CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _ = await cutover.Received(1).ActivateAsync(
            Arg.Is<ProjectionDeliveryCutoverRequest>(request =>
                request.CutoverCommit == "commit-abc"
                && request.BackupReference == "backup-7"
                && request.WritersQuiesced
                && request.RetryWorkersQuiesced
                && request.DowngradeProhibitedAcknowledged),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReconcileDelivery_AttributesJwtSubjectAndPassesExactScope() {
        IProjectionRebuildCheckpointStore store = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionDeliveryReconciler reconciler = Substitute.For<IProjectionDeliveryReconciler>();
        _ = reconciler.ReconcileFromEventStoreAsync(
                Arg.Any<AggregateIdentity>(),
                "order-detail",
                "operator-1",
                Arg.Any<CancellationToken>())
            .Returns(new ProjectionDeliveryReconciliationResult(
                ProjectionDeliveryReconciliationStatus.Completed,
                ProjectionDispatchReasonCodes.DeliveryReconciled,
                7));
        using ServiceProvider services = new ServiceCollection().AddSingleton(reconciler).BuildServiceProvider();
        AdminProjectionRebuildController controller = CreateController(
            store,
            asGlobalAdmin: true,
            serviceProvider: services);

        IActionResult result = await controller.ReconcileDeliveryFromEventStoreAsync(
            Tenant,
            "order-detail",
            "sales",
            "order-42",
            CancellationToken.None);

        result.ShouldBeOfType<OkObjectResult>();
        _ = await reconciler.Received(1).ReconcileFromEventStoreAsync(
            Arg.Is<AggregateIdentity>(identity =>
                identity.TenantId == Tenant
                && identity.Domain == "sales"
                && identity.AggregateId == "order-42"),
            "order-detail",
            "operator-1",
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData((int)ProjectionDeliveryReconciliationStatus.Completed, 200)]
    [InlineData((int)ProjectionDeliveryReconciliationStatus.ScopeDenied, 403)]
    [InlineData((int)ProjectionDeliveryReconciliationStatus.RebuildRequired, 409)]
    [InlineData((int)ProjectionDeliveryReconciliationStatus.StateUnavailable, 503)]
    public async Task PlatformDeliveryMaintenance_UsesOnlyFixedInternalScopeAndExistingOutcomes(
        int status, int expectedStatus) {
        IProjectionRebuildCheckpointStore checkpoint = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionDeliveryReconciler reconciler = Substitute.For<IProjectionDeliveryReconciler>();
        reconciler.ReconcileFromEventStoreAsync(Arg.Any<AggregateIdentity>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ProjectionDeliveryReconciliationResult((ProjectionDeliveryReconciliationStatus)status, ProjectionDispatchReasonCodes.DeliveryReconciled, 7));
        using ServiceProvider services = new ServiceCollection().AddSingleton(reconciler).BuildServiceProvider();
        AdminProjectionRebuildController controller = CreateController(checkpoint, true, serviceProvider: services);
        controller.HttpContext.Items[ProjectionDeliveryMaintenanceScopeCatalog.ValidatedContextKey] = ProjectionDeliveryMaintenanceScopeCatalog.Namespace;
        IActionResult result = await controller.ReconcileGlobalAdministratorsDeliveryFromEventStoreAsync(CancellationToken.None);
        result.ShouldBeAssignableTo<ObjectResult>().StatusCode.ShouldBe(expectedStatus);
        await reconciler.Received(1).ReconcileFromEventStoreAsync(Arg.Is<AggregateIdentity>(identity =>
            identity.TenantId == "system" && identity.Domain == "global-administrators" && identity.AggregateId == "global-administrators"),
            "global-administrators", "operator-1", Arg.Any<CancellationToken>());
        checkpoint.ReceivedCalls().ShouldBeEmpty();
        if (result is OkObjectResult ok) {
            ok.Value.ShouldBeOfType<ProjectionDeliveryReconciliationResponse>().PreservedSequence.ShouldBe(7);
        }
    }

    [Theory]
    [InlineData("non-admin")]
    [InlineData("missing-operator")]
    [InlineData("missing-admission")]
    [InlineData("read-admission")]
    [InlineData("wrong-admission")]
    [InlineData("unauthenticated")]
    public async Task PlatformDeliveryMaintenance_DeniesBeforeAnyStateAccess(string invalid) {
        IProjectionRebuildCheckpointStore checkpoint = Substitute.For<IProjectionRebuildCheckpointStore>();
        IProjectionDeliveryReconciler reconciler = Substitute.For<IProjectionDeliveryReconciler>();
        using ServiceProvider services = new ServiceCollection().AddSingleton(reconciler).BuildServiceProvider();
        AdminProjectionRebuildController controller = CreateController(checkpoint, invalid != "non-admin", serviceProvider: services);
        if (invalid != "missing-admission")
            controller.HttpContext.Items[ProjectionDeliveryMaintenanceScopeCatalog.ValidatedContextKey] = invalid == "wrong-admission"
                ? "platform:other" : ProjectionDeliveryMaintenanceScopeCatalog.Namespace;
        if (invalid == "read-admission") {
            controller.HttpContext.Items.Remove(ProjectionDeliveryMaintenanceScopeCatalog.ValidatedContextKey);
            controller.HttpContext.Items[AdminPlatformScopeCatalog.ValidatedContextKey] = AdminPlatformScopeCatalog.Namespace;
        }
        if (invalid is "missing-operator" or "unauthenticated")
            controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, "GlobalAdministrator")], invalid == "unauthenticated" ? null : "test"));
        IActionResult result = await controller.ReconcileGlobalAdministratorsDeliveryFromEventStoreAsync(CancellationToken.None);
        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(403);
        checkpoint.ReceivedCalls().ShouldBeEmpty();
        reconciler.ReceivedCalls().ShouldBeEmpty();
    }

    private static AdminProjectionRebuildController CreateController(
        IProjectionRebuildCheckpointStore store,
        bool asGlobalAdmin,
        IProjectionRebuildOrchestrator? rebuildOrchestrator = null,
        IProjectionEraseCoordinator? eraseCoordinator = null,
        IServiceProvider? serviceProvider = null)
        => new(
            store,
            NullLogger<AdminProjectionRebuildController>.Instance,
            rebuildOrchestrator,
            eraseCoordinator,
            serviceProvider) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext {
                    User = CreatePrincipal(asGlobalAdmin),
                },
            },
        };

    private static ClaimsPrincipal CreatePrincipal(bool asGlobalAdmin, string subject = "operator-1") {
        if (!asGlobalAdmin) {
            return new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", subject)], "test"));
        }

        string payload = System.Text.Json.JsonSerializer.Serialize(new { sub = subject, global_admin = true });
        var context = HumanClaimsFixtures.ValidateShapeAsync(payload).GetAwaiter().GetResult();
        ClaimsPrincipal principal = context.Principal.ShouldNotBeNull();
        principal.Identities.Single().AddClaim(new Claim("sub", subject));
        return principal;
    }

    private static void AssertNoForbiddenLeakage(ProblemDetails problem) {
        string serialized = System.Text.Json.JsonSerializer.Serialize(problem);
        foreach (string forbidden in new[] {
            "state store",
            "statestore",
            "dapr://",
            "projection-rebuild-checkpoints:",
            "redis://",
            "localhost:",
            "127.0.0.1",
            "Bearer ",
            "stack trace",
            "at Hexalith.",
            "payload",
            "protected",
            "display name",
        }) {
            serialized.ShouldNotContain(forbidden, Case.Insensitive);
        }

        foreach (string forbiddenPattern in new[] { "\\bAggregateActor\\b", "\\bETag\\b" }) {
            System.Text.RegularExpressions.Regex.IsMatch(
                serialized,
                forbiddenPattern,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase).ShouldBeFalse();
        }
    }

    private static ProjectionRebuildCheckpoint CreateCheckpoint(
        long sequence,
        ProjectionRebuildStatus status,
        string operationId = "party-summary-rebuild",
        string? failureReasonCode = null,
        long? toPosition = null)
        => new(
            Tenant,
            Projection,
            Projection,
            null,
            operationId,
            sequence,
            status,
            DateTimeOffset.UtcNow,
            failureReasonCode,
            toPosition);
}
