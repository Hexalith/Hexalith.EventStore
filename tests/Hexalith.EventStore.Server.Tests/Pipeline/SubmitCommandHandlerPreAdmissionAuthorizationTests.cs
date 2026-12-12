using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Pipeline;

public sealed class SubmitCommandHandlerPreAdmissionAuthorizationTests
{
    [Theory]
    [InlineData(401, IdempotencyAdmissionDecision.Execute)]
    [InlineData(403, IdempotencyAdmissionDecision.Replay)]
    [InlineData(403, IdempotencyAdmissionDecision.Conflict)]
    [InlineData(403, IdempotencyAdmissionDecision.Expired)]
    [InlineData(404, IdempotencyAdmissionDecision.Pending)]
    [InlineData(503, IdempotencyAdmissionDecision.UnknownProviderOutcome)]
    public async Task Handle_PreAdmissionDenialPreventsIdempotencyAdmissionAndDisclosure(
        int statusCode,
        IdempotencyAdmissionDecision wouldBeDecision)
    {
        var statusStore = new InMemoryCommandStatusStore();
        var archiveStore = new InMemoryCommandArchiveStore();
        ICommandRouter router = Substitute.For<ICommandRouter>();
        IProjectionActivationOutbox outbox = Substitute.For<IProjectionActivationOutbox>();
        IIdempotencyAdmissionCoordinator coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        _ = coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyAdmissionSession(
                "tenant-a:v1:digest",
                1,
                wouldBeDecision,
                wouldBeDecision == IdempotencyAdmissionDecision.Replay
                    ? new CommandProcessingResult(true, ResultPayload: "{\"secret\":\"must-not-replay\"}")
                    : null,
                ExecutionMessageId: "01J00000000000000000000000",
                ExecutionCorrelationId: "corr-original"));

        ICommandPreAdmissionAuthorizer authorizer = Substitute.For<ICommandPreAdmissionAuthorizer>();
        _ = authorizer.AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new DomainServiceSafeDenialException(statusCode)));

        var handler = new SubmitCommandHandler(
            statusStore,
            archiveStore,
            router,
            activityTracker: null,
            streamActivityTracker: null,
            projectionOrchestrator: new NoOpProjectionUpdateOrchestrator(),
            logger: NullLogger<SubmitCommandHandler>.Instance,
            correlationIndex: null,
            projectionActivationOutbox: outbox,
            idempotencyAdmissionCoordinator: coordinator,
            commandPreAdmissionAuthorizer: authorizer);

        SubmitCommand command = CreateCommand();

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => handler.Handle(command, TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(statusCode);
        await authorizer.Received(1).AuthorizeAsync(command, Arg.Any<CancellationToken>());
        await coordinator.DidNotReceiveWithAnyArgs().AdmitAsync(default!, default);
        await router.DidNotReceiveWithAnyArgs().RouteCommandAsync(default!, default);
        await router.DidNotReceiveWithAnyArgs().RouteFencedCommandAsync(default!, default!, default);
        await outbox.DidNotReceiveWithAnyArgs().EnsureAsync(default!, default);
        (await statusStore.ReadStatusAsync(command.Tenant, command.MessageId)).ShouldBeNull();
        (await archiveStore.ReadCommandAsync(command.Tenant, command.MessageId)).ShouldBeNull();
    }

    [Fact]
    public async Task Handle_PreAdmissionRunsStrictlyBeforeIdempotencyAdmissionForReplayAndExpiry()
    {
        var sequence = new List<string>();
        ICommandPreAdmissionAuthorizer authorizer = Substitute.For<ICommandPreAdmissionAuthorizer>();
        _ = authorizer.AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                sequence.Add("authorize");
                return Task.CompletedTask;
            });

        IIdempotencyAdmissionCoordinator coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        _ = coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                sequence.Add("admit");
                return Task.FromResult<IdempotencyAdmissionSession?>(new IdempotencyAdmissionSession(
                    "tenant-a:v1:digest",
                    2,
                    IdempotencyAdmissionDecision.Replay,
                    new CommandProcessingResult(true, ResultPayload: "{\"folderId\":\"folder-a\"}"),
                    ExecutionMessageId: "01J00000000000000000000001",
                    ExecutionCorrelationId: "corr-original"));
            });

        var handler = new SubmitCommandHandler(
            new InMemoryCommandStatusStore(),
            new InMemoryCommandArchiveStore(),
            Substitute.For<ICommandRouter>(),
            activityTracker: null,
            streamActivityTracker: null,
            projectionOrchestrator: new NoOpProjectionUpdateOrchestrator(),
            logger: NullLogger<SubmitCommandHandler>.Instance,
            idempotencyAdmissionCoordinator: coordinator,
            commandPreAdmissionAuthorizer: authorizer);

        SubmitCommandResult result = await handler.Handle(CreateCommand(), TestContext.Current.CancellationToken);

        sequence.ShouldBe(["authorize", "admit"]);
        result.ResultPayload.ShouldBe("{\"folderId\":\"folder-a\"}");
        result.MessageId.ShouldBe("01J00000000000000000000001");
    }

    [Theory]
    [InlineData(403)]
    [InlineData(503)]
    public async Task Handle_PostAdmissionSafeDenialWithZeroEventsMarksRecoverableInsteadOfCompletingKey(int statusCode)
    {
        SubmitCommand command = CreateCommand();
        var executionContext = new IdempotencyExecutionContext(
            IdempotencyExecutionContext.CurrentSchemaVersion,
            "tenant-a:v1:digest",
            5,
            "v1",
            command.MessageId,
            command.CorrelationId,
            command.Tenant,
            command.Domain,
            command.AggregateId,
            command.CommandType,
            "proof");
        var session = new IdempotencyAdmissionSession(
            "tenant-a:v1:digest",
            5,
            IdempotencyAdmissionDecision.Execute,
            ExecutionContext: executionContext,
            ExecutionMessageId: command.MessageId,
            ExecutionCorrelationId: command.CorrelationId);

        ICommandPreAdmissionAuthorizer authorizer = Substitute.For<ICommandPreAdmissionAuthorizer>();
        _ = authorizer.AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        IIdempotencyAdmissionCoordinator coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        _ = coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(session);

        ICommandRouter router = Substitute.For<ICommandRouter>();
        _ = router.RouteFencedCommandAsync(Arg.Any<SubmitCommand>(), executionContext, Arg.Any<CancellationToken>())
            .Returns(new CommandProcessingResult(
                Accepted: false,
                ErrorMessage: new DomainServiceSafeDenialException(statusCode).SafeResultCode));

        var handler = new SubmitCommandHandler(
            new InMemoryCommandStatusStore(),
            new InMemoryCommandArchiveStore(),
            router,
            activityTracker: null,
            streamActivityTracker: null,
            projectionOrchestrator: new NoOpProjectionUpdateOrchestrator(),
            logger: NullLogger<SubmitCommandHandler>.Instance,
            idempotencyAdmissionCoordinator: coordinator,
            commandPreAdmissionAuthorizer: authorizer);

        DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
            () => handler.Handle(command, TestContext.Current.CancellationToken));

        denial.StatusCode.ShouldBe(statusCode);
        await coordinator.Received(1).MarkRecoveryAsync(session, IdempotencyAdmissionState.Recoverable, Arg.Any<CancellationToken>());
        await coordinator.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, default!, default);
    }

    [Fact]
    public void AddEventStoreServer_RegistersPreAdmissionAuthorizerByDefault()
    {
        var services = new ServiceCollection();
        IConfiguration configuration = new ConfigurationBuilder().Build();
        _ = services.AddSingleton(configuration);
        _ = services.AddEventStoreServer(configuration);

        services.ShouldContain(descriptor =>
            descriptor.ServiceType == typeof(ICommandPreAdmissionAuthorizer));
    }

    private static SubmitCommand CreateCommand()
        => new(
            MessageId: "01J00000000000000000000000",
            Tenant: "tenant-a",
            Domain: "folders",
            AggregateId: "folder-a",
            CommandType: "CreateFolderCommand",
            Payload: [123, 125],
            CorrelationId: "corr-pre-admission",
            UserId: "user-a",
            IdempotencyKey: "opaque-key-must-not-leak");
}
