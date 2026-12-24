using System.Reflection;
using System.Text;
using System.Text.Json;

using Dapr;
using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

public class CommandRecoveryIntegrityTests
{
    private const string ActorIdentity = "test-tenant:test-domain:agg-001";

    private static CommandEnvelope Command(string messageId = "command-1", string? causationId = null)
        => new(messageId, "test-tenant", "test-domain", "agg-001", "CreateOrder", [1],
            "correlation-" + messageId, causationId, "system", null);

    private static (AggregateActor Actor, IDomainServiceInvoker Invoker, FakeEventPublisher Publisher, ActorTimerManager Timers)
        CreateActor(IActorStateManager state, ICommandStatusStore statuses, ActorTimerManager? timerManager = null,
            ILogger<AggregateActor>? logger = null, IdempotencyExecutionContextProtector? executionContextProtector = null)
    {
        var timers = timerManager ?? Substitute.For<ActorTimerManager>();
        var host = ActorHost.CreateForTest<AggregateActor>(new ActorTestOptions
        {
            ActorId = new ActorId(ActorIdentity), TimerManager = timers,
        });
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>())
            .Returns(DomainResult.Success([new CommandRecoveryEvent(), new CommandRecoveryEvent()]));
        var publisher = new FakeEventPublisher();
        var actor = new AggregateActor(host, logger ?? Substitute.For<ILogger<AggregateActor>>(), invoker,
            new FakeSnapshotManager(), new NoOpEventPayloadProtectionService(), statuses, publisher,
            Options.Create(new EventDrainOptions()), Options.Create(new BackpressureOptions()),
            Substitute.For<IDeadLetterPublisher>(), executionContextProtector: executionContextProtector);
        ActorStateManagerTestHelper.SetStateManager(actor, state);
        return (actor, invoker, publisher, timers);
    }

    private static (IdempotencyExecutionContextProtector Protector, IIdempotencyAdmissionActor Authority)
        CreateReconciliationProtector()
    {
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IIdempotencyAdmissionActor authority = Substitute.For<IIdempotencyAdmissionActor>();
        _ = factory.CreateActorProxy<IIdempotencyAdmissionActor>(
                Arg.Any<ActorId>(),
                IdempotencyAdmissionActor.ActorTypeName)
            .Returns(authority);
        _ = authority.ValidateAuthorityAsync(Arg.Is<IdempotencyAdmissionAuthorityRequest>(request =>
                request.Purpose == IdempotencyExecutionPurpose.Reconcile))
            .Returns(Task.CompletedTask);
        var protector = new IdempotencyExecutionContextProtector(
            new StaticIdempotencyDigestKeyProvider(
                "v1",
                new Dictionary<string, byte[]>(StringComparer.Ordinal)
                {
                    ["v1"] = Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef"),
                },
                []),
            factory);
        return (protector, authority);
    }

    private static ValueTask<IdempotencyExecutionContext> ProtectForReconciliationAsync(
        IdempotencyExecutionContextProtector protector,
        CommandEnvelope command,
        long fencingToken = 7)
        => protector.ProtectAsync(
            $"{command.TenantId}:v1:key-digest",
            fencingToken,
            "v1",
            new SubmitCommand(
                command.MessageId,
                command.TenantId,
                command.Domain,
                command.AggregateId,
                command.CommandType,
                command.Payload,
                command.CorrelationId,
                command.UserId,
                command.Extensions));

    private static Task ActivateAsync(AggregateActor actor)
        => (Task)typeof(AggregateActor).GetMethod("OnActivateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(actor, null)!;

    private static CommandEnvelope WorkloadCommand(bool retry = false)
    {
        const string logical = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        var extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EventStoreGatewayVerifiedOrigin.ExtensionKey] = "orders",
            [EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "operator",
        };
        if (retry) extensions.Add(WorkloadRetry.ExtensionKey, WorkloadRetry.Retry);

        return Command(logical, logical) with
        {
            CorrelationId = logical,
            UserId = "operator",
            Extensions = extensions,
            Payload = JsonSerializer.SerializeToUtf8Bytes(new { order = "a", at = "2026-01-02T00:00:00Z" }),
        };
    }

    [Fact]
    public async Task RetainedNoEffectReservesOneSuccessorAndKeepsTheOriginalReceiptAcrossRestart()
    {
        var state = new InMemoryStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = WorkloadCommand();
        original.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>())
            .Returns(WorkloadRetry.AuthorityUnavailable("at"));
        (await original.Actor.ProcessCommandAsync(command)).EventCount.ShouldBe(0);
        string key = IdempotencyChecker.GetRecordKey(command.MessageId);
        IdempotencyRecord receipt = state.CommittedState[key].ShouldBeOfType<IdempotencyRecord>();
        IdempotencyRecord persisted = JsonSerializer.Deserialize<IdempotencyRecord>(
            JsonSerializer.Serialize(receipt)).ShouldNotBeNull();
        persisted.ShouldBe(receipt);
        await state.SetStateAsync(key, persisted, TestContext.Current.CancellationToken);
        await state.SaveStateAsync(TestContext.Current.CancellationToken);

        var statuses = new InMemoryCommandStatusStore();
        var restarted = CreateActor(state, statuses);
        (await restarted.Actor.ProcessCommandAsync(command)).ResultPayload.ShouldBe(WorkloadRetry.Retained);
        (await statuses.ReadStatusAsync(command.TenantId, command.MessageId, TestContext.Current.CancellationToken))
            .ShouldNotBeNull().EventCount.ShouldBe(0);
        CommandEnvelope retry = WorkloadCommand(true) with
        {
            Payload = JsonSerializer.SerializeToUtf8Bytes(new { order = "a", at = "2026-01-03T00:00:00Z" }),
        };
        CommandProcessingResult committed = await restarted.Actor.ProcessCommandAsync(retry);
        committed.EventCount.ShouldBe(2);
        string successor = committed.WorkloadSuccessorId.ShouldNotBeNull();
        successor.ShouldNotBe(command.MessageId);
        JsonSerializer.Deserialize<CommandProcessingResult>(JsonSerializer.Serialize(committed))
            .ShouldNotBeNull().WorkloadSuccessorId.ShouldBe(successor);
        await restarted.Invoker.Received(1).InvokeAsync(Arg.Is<CommandEnvelope>(c =>
            c.MessageId == successor && c.CausationId == command.MessageId && c.CorrelationId == command.MessageId
            && !c.Extensions!.ContainsKey(WorkloadRetry.ExtensionKey)), Arg.Any<object?>());

        var again = CreateActor(state, new InMemoryCommandStatusStore());
        (await again.Actor.ProcessCommandAsync(retry)).WorkloadSuccessorId.ShouldBe(successor);
        (await again.Actor.ProcessCommandAsync(command)).EventCount.ShouldBe(0);
        state.CommittedState[key].ShouldBe(receipt);
        await again.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Fact]
    public async Task SecondNoEffectClosesTheReservationEvenIfTheSuccessorReceiptIsLost()
    {
        var state = new InMemoryStateManager();
        var owner = CreateActor(state, new InMemoryCommandStatusStore());
        owner.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>())
            .Returns(WorkloadRetry.AuthorityUnavailable("at"));
        (await owner.Actor.ProcessCommandAsync(WorkloadCommand())).EventCount.ShouldBe(0);
        CommandEnvelope retry = WorkloadCommand(true);
        var successor = await owner.Actor.RetryWorkloadCommandAsync(retry);
        string execution = successor.WorkloadSuccessorId.ShouldNotBeNull();
        successor.EventCount.ShouldBe(0);
        (await owner.Actor.RetryWorkloadCommandAsync(retry)).WorkloadSuccessorId.ShouldBe(execution);
        await owner.Invoker.Received(2).InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());

        await state.RemoveStateAsync(IdempotencyChecker.GetRecordKey(execution), TestContext.Current.CancellationToken);
        await state.SaveStateAsync(TestContext.Current.CancellationToken);
        var restarted = CreateActor(state, new InMemoryCommandStatusStore());
        (await restarted.Actor.RetryWorkloadCommandAsync(retry)).Accepted.ShouldBeFalse();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("unclassified")]
    [InlineData("effect")]
    [InlineData("expired")]
    [InlineData("corrupt")]
    [InlineData("actor")]
    [InlineData("origin")]
    [InlineData("intent")]
    [InlineData("type")]
    [InlineData("aggregate")]
    [InlineData("publication")]
    [InlineData("timeout")]
    [InlineData("unknown-version")]
    public async Task RetryRequiresExactLiveAuthorityNoEffectEvidence(string scenario)
    {
        var state = new InMemoryStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var original = CreateActor(state, statuses);
        CommandEnvelope command = WorkloadCommand();
        if (scenario != "effect")
        {
            original.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>())
                .Returns(scenario == "unclassified" ? DomainResult.NoOp() : WorkloadRetry.AuthorityUnavailable("at"));
        }

        if (scenario != "missing") (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        if (scenario is "expired" or "corrupt")
        {
            string key = IdempotencyChecker.GetRecordKey(command.MessageId);
            var prior = (IdempotencyRecord)state.CommittedState[key];
            await state.SetStateAsync(key, scenario == "expired"
                ? prior with { ExpiresAt = DateTimeOffset.UtcNow.AddDays(-1) }
                : prior with { RetryEvidence = prior.RetryEvidence! with { Digest = new string('0', 64) } },
                TestContext.Current.CancellationToken);
            await state.SaveStateAsync(TestContext.Current.CancellationToken);
        }

        if (scenario is "publication" or "timeout")
        {
            statuses = new InMemoryCommandStatusStore();
            await statuses.WriteStatusAsync(command.TenantId, command.MessageId,
                new CommandStatusRecord(scenario == "timeout" ? CommandStatus.TimedOut : CommandStatus.PublishFailed,
                    DateTimeOffset.UtcNow, command.AggregateId, null, null, null, null, command.MessageId, command.MessageId)
                { Domain = command.Domain }, TestContext.Current.CancellationToken);
        }

        var restarted = CreateActor(state, statuses);
        CommandEnvelope retry = WorkloadCommand(true);
        switch (scenario)
        {
            case "actor":
                retry = retry with { UserId = "other" };
                retry.Extensions![EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "other";
                break;
            case "origin": retry.Extensions![EventStoreGatewayVerifiedOrigin.ExtensionKey] = "other"; break;
            case "type": retry = retry with { CommandType = "Other" }; break;
            case "aggregate": retry = retry with { AggregateId = "other" }; break;
            case "intent":
                retry = retry with { Payload = JsonSerializer.SerializeToUtf8Bytes(new { order = "b", at = "2026-01-03T00:00:00Z" }) };
                break;
            case "unknown-version": retry.Extensions![WorkloadRetry.ExtensionKey] = "retry-v2"; break;
        }

        CommandProcessingResult refused = await restarted.Actor.ProcessCommandAsync(retry);
        refused.Accepted.ShouldBeFalse();
        refused.WorkloadSuccessorId.ShouldBeNull();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(CommandStatus.Received)]
    [InlineData(CommandStatus.PublishFailed)]
    public async Task CompletedReplayRestoresOnlyAnAbsentOrLegacyPlaceholderStatus(CommandStatus? existingStatus)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var statuses = new InMemoryCommandStatusStore();
        if (existingStatus is CommandStatus existing)
        {
            var observed = new CommandStatusRecord(existing, DateTimeOffset.UtcNow, command.AggregateId, null, null,
                null, null, command.MessageId, command.CorrelationId)
            {
                Domain = existing == CommandStatus.Received ? null : command.Domain,
            };
            await statuses.WriteStatusAsync(command.TenantId, command.MessageId, observed);
        }

        var restarted = CreateActor(state, statuses);
        (await restarted.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        CommandStatusRecord restored = (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        restored.Status.ShouldBe(existingStatus == CommandStatus.PublishFailed ? CommandStatus.PublishFailed : CommandStatus.Completed);
        restored.Domain.ShouldBe(command.Domain);
        restored.MessageId.ShouldBe(command.MessageId);
        restored.CorrelationId.ShouldBe(command.CorrelationId);
        restored.AggregateId.ShouldBe(command.AggregateId);
        restored.EventCount.ShouldBe(existingStatus == CommandStatus.PublishFailed ? (int?)null : 2);
        restored.CommittedEventSequence.ShouldBeNull();
        restarted.Publisher.PublishCalls.ShouldBeEmpty();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        (await restarted.Actor.GetEventsAsync(0)).Length.ShouldBe(2);
    }

    [Theory]
    [InlineData("dapr")]
    [InlineData("http")]
    [InlineData("io")]
    public async Task CompletedReplayWithDaprTransientReadFailure_DoesNotOverwriteTerminalStatus(string failureKind)
    {
        var state = new FaultInjectingActorStateManager();
        var initialStatuses = new InMemoryCommandStatusStore();
        var original = CreateActor(state, initialStatuses);
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        CommandStatusRecord committedStatus = (await initialStatuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        committedStatus.Status.ShouldBe(CommandStatus.Completed);
        committedStatus.CommittedEventSequence.ShouldBe(2);

        DaprClient daprClient = Substitute.For<DaprClient>();
        Exception transientFailure = failureKind switch
        {
            "dapr" => new DaprException("Dapr state store unavailable"),
            "http" => new HttpRequestException("Sidecar connection reset"),
            _ => new IOException("Transient state store read error"),
        };
        _ = daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                Arg.Any<string>(),
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(transientFailure);
        var daprStore = new DaprCommandStatusStore(
            daprClient,
            Options.Create(new CommandStatusOptions()),
            NullLogger<DaprCommandStatusStore>.Instance);
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, daprStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        replay.EventCount.ShouldBe(2);
        await daprClient.DidNotReceive().SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = await daprClient.DidNotReceive().TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.ShouldNotBeEmpty();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_read_failed", StringComparison.Ordinal))
            .ShouldBeTrue();
        restarted.Publisher.PublishCalls.ShouldBeEmpty();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData("missing", true, "")]
    [InlineData("received-placeholder", true, "etag-received-1")]
    [InlineData("completed-with-sequence", false, "etag-completed-1")]
    public async Task CompletedReplayWithDaprDefinitiveObservation_RepairsOnlyAbsentOrPlaceholderAndPreservesTerminalSequence(
        string observedState,
        bool expectRepairWrite,
        string observedETag)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        CommandStatusRecord? storedRecord = observedState switch
        {
            "missing" => null,
            "received-placeholder" => new CommandStatusRecord(
                CommandStatus.Received,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                null,
                null,
                null,
                null,
                command.MessageId,
                command.CorrelationId),
            _ => new CommandStatusRecord(
                CommandStatus.Completed,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                2,
                null,
                null,
                null,
                command.MessageId,
                command.CorrelationId)
            {
                Domain = command.Domain,
                CommittedEventSequence = 2,
            },
        };

        string statusKey = CommandStatusConstants.BuildKey(command.TenantId, command.MessageId);
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                "statestore",
                statusKey,
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns((storedRecord!, observedETag));
        _ = daprClient.TrySaveStateAsync(
                "statestore",
                statusKey,
                Arg.Any<CommandStatusRecord>(),
                observedETag,
                Arg.Is<StateOptions>(opts => opts.Concurrency == ConcurrencyMode.FirstWrite),
                Arg.Is<IReadOnlyDictionary<string, string>>(m => m["ttlInSeconds"] == "86400"),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var daprStore = new DaprCommandStatusStore(
            daprClient,
            Options.Create(new CommandStatusOptions()),
            NullLogger<DaprCommandStatusStore>.Instance);

        var restarted = CreateActor(state, daprStore);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        await daprClient.DidNotReceive().SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        if (expectRepairWrite)
        {
            _ = await daprClient.Received(1).TrySaveStateAsync(
                "statestore",
                statusKey,
                Arg.Is<CommandStatusRecord>(record =>
                    record.Status == CommandStatus.Completed
                    && record.EventCount == 2
                    && record.Domain == command.Domain
                    && record.MessageId == command.MessageId
                    && record.CorrelationId == command.CorrelationId
                    && record.AggregateId == command.AggregateId
                    && record.CommittedEventSequence == null),
                observedETag,
                Arg.Is<StateOptions>(opts => opts.Concurrency == ConcurrencyMode.FirstWrite),
                Arg.Is<IReadOnlyDictionary<string, string>>(m => m["ttlInSeconds"] == "86400"),
                Arg.Any<CancellationToken>());
        }
        else
        {
            _ = await daprClient.DidNotReceive().TrySaveStateAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CommandStatusRecord>(),
                Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task CompletedReplayWithDaprReadCanceled_PropagatesOperationCanceledWithoutWritingStatus()
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                Arg.Any<string>(),
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException("Replay canceled during status observation"));
        var daprStore = new DaprCommandStatusStore(
            daprClient,
            Options.Create(new CommandStatusOptions()),
            NullLogger<DaprCommandStatusStore>.Instance);

        var restarted = CreateActor(state, daprStore);
        _ = await Should.ThrowAsync<OperationCanceledException>(() => restarted.Actor.ProcessCommandAsync(command));

        await daprClient.DidNotReceive().SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = await daprClient.DidNotReceive().TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompletedReplayWithConcurrentUpdateAfterNotFound_InMemory_DoesNotOverwriteRicherStatus()
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var backingStore = new InMemoryCommandStatusStore();
        var concurrentCompleted = new CommandStatusRecord(
            CommandStatus.Completed,
            DateTimeOffset.UtcNow,
            command.AggregateId,
            2,
            null,
            null,
            null,
            command.MessageId,
            command.CorrelationId)
        {
            Domain = command.Domain,
            CommittedEventSequence = 2,
        };
        var racingStore = new ConcurrentUpdateStatusStore(
            backingStore,
            async observation =>
            {
                observation.Outcome.ShouldBe(CommandStatusObservationOutcome.NotFound);
                await backingStore.WriteStatusAsync(command.TenantId, command.MessageId, concurrentCompleted)
                    .ConfigureAwait(false);
            });
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, racingStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        replay.EventCount.ShouldBe(2);
        racingStore.ConditionalWriteCount.ShouldBe(1);
        racingStore.LastConditionalWriteResult.ShouldBe(false);
        racingStore.UnconditionalWriteCount.ShouldBe(0);
        CommandStatusRecord persisted = (await backingStore.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        persisted.ShouldBe(concurrentCompleted);
        persisted.CommittedEventSequence.ShouldBe(2);
        backingStore.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(1);
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_concurrent_update", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("completed-with-sequence")]
    [InlineData("rejected")]
    public async Task CompletedReplayWithConcurrentUpdateAfterReceivedPlaceholder_InMemory_DoesNotOverwriteRicherStatus(string concurrentTransition)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var backingStore = new InMemoryCommandStatusStore();
        var placeholder = new CommandStatusRecord(
            CommandStatus.Received,
            DateTimeOffset.UtcNow,
            command.AggregateId,
            null,
            null,
            null,
            null,
            command.MessageId,
            command.CorrelationId);
        await backingStore.WriteStatusAsync(command.TenantId, command.MessageId, placeholder);

        CommandStatusRecord concurrentUpdate = concurrentTransition switch
        {
            "completed-with-sequence" => new CommandStatusRecord(
                CommandStatus.Completed,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                2,
                null,
                null,
                null,
                command.MessageId,
                command.CorrelationId)
            {
                Domain = command.Domain,
                CommittedEventSequence = 2,
            },
            _ => new CommandStatusRecord(
                CommandStatus.Rejected,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                0,
                "OrderRejected",
                "DomainRejected",
                null,
                command.MessageId,
                command.CorrelationId)
            {
                Domain = command.Domain,
            },
        };

        var racingStore = new ConcurrentUpdateStatusStore(
            backingStore,
            async observation =>
            {
                observation.Outcome.ShouldBe(CommandStatusObservationOutcome.Found);
                observation.ETag.ShouldNotBeNullOrWhiteSpace();
                await backingStore.WriteStatusAsync(command.TenantId, command.MessageId, concurrentUpdate)
                    .ConfigureAwait(false);
            });
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, racingStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        replay.EventCount.ShouldBe(2);
        racingStore.ConditionalWriteCount.ShouldBe(1);
        racingStore.LastConditionalWriteResult.ShouldBe(false);
        racingStore.UnconditionalWriteCount.ShouldBe(0);
        CommandStatusRecord persisted = (await backingStore.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        persisted.ShouldBe(concurrentUpdate);
        backingStore.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(2);
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_concurrent_update", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("missing", "")]
    [InlineData("received-placeholder", "etag-received-1")]
    public async Task CompletedReplayWithDaprConcurrentUpdate_DoesNotOverwriteAndEmitsRetentionTelemetry(
        string observedState,
        string observedETag)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        CommandStatusRecord? storedRecord = observedState == "missing"
            ? null
            : new CommandStatusRecord(
                CommandStatus.Received,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                null,
                null,
                null,
                null,
                command.MessageId,
                command.CorrelationId);
        string statusKey = CommandStatusConstants.BuildKey(command.TenantId, command.MessageId);
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                "statestore",
                statusKey,
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns((storedRecord!, observedETag));
        _ = daprClient.TrySaveStateAsync(
                "statestore",
                statusKey,
                Arg.Any<CommandStatusRecord>(),
                observedETag,
                Arg.Is<StateOptions>(opts => opts.Concurrency == ConcurrencyMode.FirstWrite),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(false);
        var daprStore = new DaprCommandStatusStore(
            daprClient,
            Options.Create(new CommandStatusOptions()),
            NullLogger<DaprCommandStatusStore>.Instance);
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, daprStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            statusKey,
            Arg.Any<CommandStatusRecord>(),
            observedETag,
            Arg.Is<StateOptions>(opts => opts.Concurrency == ConcurrencyMode.FirstWrite),
            Arg.Any<IReadOnlyDictionary<string, string>>(),
            Arg.Any<CancellationToken>());
        await daprClient.DidNotReceive().SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_concurrent_update", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CompletedReplayWithMissingETagOnReceivedPlaceholder_FailsClosedWithoutWritingStatus(string missingETag)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        var placeholder = new CommandStatusRecord(
            CommandStatus.Received,
            DateTimeOffset.UtcNow,
            command.AggregateId,
            null,
            null,
            null,
            null,
            command.MessageId,
            command.CorrelationId);
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                "statestore",
                CommandStatusConstants.BuildKey(command.TenantId, command.MessageId),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns((placeholder, missingETag));
        var daprStore = new DaprCommandStatusStore(
            daprClient,
            Options.Create(new CommandStatusOptions()),
            NullLogger<DaprCommandStatusStore>.Instance);
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, daprStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        _ = await daprClient.DidNotReceive().TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        await daprClient.DidNotReceive().SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_etag_missing", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompletedReplayWithDefinitiveOnlyStatusStore_FailsClosedWithoutUnconditionalOverwrite(bool seedReceivedPlaceholder)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        IDefinitiveCommandStatusStore definitiveOnlyStore = Substitute.For<IDefinitiveCommandStatusStore>();
        CommandStatusObservation observation = seedReceivedPlaceholder
            ? CommandStatusObservation.Found(
                new CommandStatusRecord(
                    CommandStatus.Received,
                    DateTimeOffset.UtcNow,
                    command.AggregateId,
                    null,
                    null,
                    null,
                    null,
                    command.MessageId,
                    command.CorrelationId),
                "etag-1")
            : CommandStatusObservation.NotFound();
        _ = definitiveOnlyStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(observation);
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, definitiveOnlyStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        await definitiveOnlyStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_conditional_write_unsupported", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task CompletedReplayWithConditionalWriteTransientFailure_FailsClosedWithoutUnconditionalOverwrite()
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        IConditionalCommandStatusStore failingStore = Substitute.For<IConditionalCommandStatusStore>();
        _ = failingStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CommandStatusObservation.NotFound());
        _ = failingStore.TryWriteStatusAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CommandStatusRecord>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new IOException("Transient state store write failure"));
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, failingStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        await failingStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_write_failed", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task CompletedReplayWithConditionalWriteCanceled_PropagatesOperationCanceledWithoutUnconditionalOverwrite()
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        IConditionalCommandStatusStore cancelingStore = Substitute.For<IConditionalCommandStatusStore>();
        _ = cancelingStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CommandStatusObservation.NotFound());
        _ = cancelingStore.TryWriteStatusAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CommandStatusRecord>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException("Replay canceled during conditional status write"));

        var restarted = CreateActor(state, cancelingStore);
        _ = await Should.ThrowAsync<OperationCanceledException>(() => restarted.Actor.ProcessCommandAsync(command));

        await cancelingStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task InMemoryCommandStatusStore_ConditionalWriteSemantics_EnforcesCreateIfAbsentAndETagMatching()
    {
        var store = new InMemoryCommandStatusStore();
        var received = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-001", null, null, null, null, "msg-1", "corr-1");
        var completed = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-001", 2, null, null, null, "msg-1", "corr-1")
        {
            Domain = "test-domain",
            CommittedEventSequence = 2,
        };
        var staleRepair = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-001", 2, null, null, null, "msg-1", "corr-1")
        {
            Domain = "test-domain",
        };

        (await store.ObserveStatusAsync("test-tenant", "msg-1")).ShouldBe(CommandStatusObservation.NotFound());
        (await store.TryWriteStatusAsync("test-tenant", "msg-1", received, expectedETag: "nonexistent")).ShouldBeFalse();
        (await store.TryWriteStatusAsync("test-tenant", "msg-1", received, expectedETag: null)).ShouldBeTrue();
        (await store.TryWriteStatusAsync("test-tenant", "msg-1", staleRepair, expectedETag: null)).ShouldBeFalse();

        CommandStatusObservation observedReceived = await store.ObserveStatusAsync("test-tenant", "msg-1");
        observedReceived.Outcome.ShouldBe(CommandStatusObservationOutcome.Found);
        observedReceived.ETag.ShouldNotBeNullOrWhiteSpace();
        string receivedETag = observedReceived.ETag!;

        (await store.TryWriteStatusAsync("test-tenant", "msg-1", completed, expectedETag: receivedETag)).ShouldBeTrue();
        (await store.TryWriteStatusAsync("test-tenant", "msg-1", staleRepair, expectedETag: receivedETag)).ShouldBeFalse();

        CommandStatusObservation observedCompleted = await store.ObserveStatusAsync("test-tenant", "msg-1");
        observedCompleted.Record.ShouldBe(completed);
        observedCompleted.ETag.ShouldNotBe(receivedETag);
        store.GetStatusHistory("test-tenant", "msg-1").Count.ShouldBe(2);

        _ = await Should.ThrowAsync<ArgumentException>(() => store.TryWriteStatusAsync("test-tenant", "msg-1", staleRepair, expectedETag: string.Empty));
        _ = await Should.ThrowAsync<ArgumentException>(() => store.TryWriteStatusAsync("test-tenant", "msg-1", staleRepair, expectedETag: "   "));

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        _ = await Should.ThrowAsync<OperationCanceledException>(() => store.TryWriteStatusAsync("test-tenant", "msg-1", staleRepair, expectedETag: null, cts.Token));
    }

    [Fact]
    public async Task CompletedReplayWithNonDefinitiveStatusStore_SkipsRepairAndRetainsExistingStatus()
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        ICommandStatusStore plainStore = Substitute.For<ICommandStatusStore>();
        _ = plainStore.ReadStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((CommandStatusRecord?)null);
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, plainStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        await plainStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        _ = await plainStore.DidNotReceive().ReadStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_observation_unsupported", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Fact]
    public async Task CompletedReplayWithMalformedFoundObservation_SkipsRepairWithoutWritingStatus()
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();

        IDefinitiveCommandStatusStore malformedStore = Substitute.For<IDefinitiveCommandStatusStore>();
        _ = malformedStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new CommandStatusObservation(CommandStatusObservationOutcome.Found, null));
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, malformedStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        await malformedStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_read_failed", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("domain")]
    [InlineData("aggregate")]
    [InlineData("domain-and-aggregate")]
    [InlineData("domain-case")]
    [InlineData("aggregate-case")]
    public async Task CompletedReplayFallbackWithMismatchedAggregateIdentity_DoesNotObserveOrWriteAdvisoryStatus(string mismatch)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        CommandEnvelope mismatched = mismatch switch
        {
            "domain" => command with { Domain = "other-domain" },
            "aggregate" => command with { AggregateId = "agg-999" },
            "domain-and-aggregate" => command with { Domain = "other-domain", AggregateId = "agg-999" },
            "domain-case" => command with { Domain = "TEST-DOMAIN" },
            _ => command with { AggregateId = "AGG-001" },
        };

        IDefinitiveCommandStatusStore statusStore = Substitute.For<IDefinitiveCommandStatusStore>();
        _ = statusStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CommandStatusObservation.NotFound());
        var captureLogger = new SnapshotCaptureLogger();

        var restarted = CreateActor(state, statusStore, logger: captureLogger);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(mismatched);

        replay.Accepted.ShouldBeTrue();
        replay.EventCount.ShouldBe(2);
        _ = await statusStore.DidNotReceive().ObserveStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        _ = await statusStore.DidNotReceive().ReadStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        await statusStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.ShouldNotBeEmpty();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_actor_identity_mismatch", StringComparison.Ordinal))
            .ShouldBeTrue();
        restarted.Publisher.PublishCalls.ShouldBeEmpty();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompletedReplayFallbackLocalCaller_RefusesMismatchedIdentityThenRepairsMatchingReplay(bool seedReceivedPlaceholder)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var statuses = new InMemoryCommandStatusStore();
        CommandStatusRecord? placeholder = null;
        if (seedReceivedPlaceholder)
        {
            placeholder = new CommandStatusRecord(
                CommandStatus.Received,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                null,
                null,
                null,
                null,
                command.MessageId,
                command.CorrelationId);
            await statuses.WriteStatusAsync(command.TenantId, command.MessageId, placeholder);
        }

        CommandEnvelope mismatched = command with { Domain = "other-domain", AggregateId = "agg-999" };
        var captureLogger = new SnapshotCaptureLogger();
        var restarted = CreateActor(state, statuses, logger: captureLogger);
        CommandProcessingResult mismatchedReplay = await restarted.Actor.ProcessCommandAsync(mismatched, CancellationToken.None);

        mismatchedReplay.Accepted.ShouldBeTrue();
        (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldBe(placeholder);
        statuses.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(seedReceivedPlaceholder ? 1 : 0);
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_actor_identity_mismatch", StringComparison.Ordinal))
            .ShouldBeTrue();

        CommandProcessingResult validReplay = await restarted.Actor.ProcessCommandAsync(command, CancellationToken.None);

        validReplay.Accepted.ShouldBeTrue();
        CommandStatusRecord repaired = (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        repaired.Status.ShouldBe(CommandStatus.Completed);
        repaired.Domain.ShouldBe(command.Domain);
        repaired.AggregateId.ShouldBe(command.AggregateId);
        repaired.MessageId.ShouldBe(command.MessageId);
        repaired.CorrelationId.ShouldBe(command.CorrelationId);
        repaired.EventCount.ShouldBe(2);
        repaired.CommittedEventSequence.ShouldBeNull();
        statuses.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(seedReceivedPlaceholder ? 2 : 1);
    }

    [Theory]
    [InlineData("aggregate")]
    [InlineData("domain")]
    [InlineData("message-id")]
    [InlineData("correlation-id")]
    [InlineData("timeout")]
    [InlineData("retryable")]
    [InlineData("recovery-reason")]
    [InlineData("drain-attempts")]
    public async Task CompletedReplayFallbackWithMismatchedObservedReceivedRecord_DoesNotOverwriteStatus(string mismatch)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var observed = new CommandStatusRecord(
            CommandStatus.Received,
            DateTimeOffset.UtcNow,
            mismatch == "aggregate" ? "agg-999" : command.AggregateId,
            null,
            null,
            null,
            mismatch == "timeout" ? TimeSpan.FromSeconds(30) : null,
            mismatch == "message-id" ? "other-command" : command.MessageId,
            mismatch == "correlation-id" ? "other-correlation" : command.CorrelationId,
            Retryable: mismatch == "retryable" ? true : null,
            RecoveryReasonCode: mismatch == "recovery-reason" ? "drain_pending" : null,
            DrainAttemptCount: mismatch == "drain-attempts" ? 1 : null)
        {
            Domain = mismatch == "domain" ? "other-domain" : null,
        };

        var statuses = new InMemoryCommandStatusStore();
        await statuses.WriteStatusAsync(command.TenantId, command.MessageId, observed);

        var restarted = CreateActor(state, statuses);
        CommandProcessingResult replay = await restarted.Actor.ProcessCommandAsync(command);

        replay.Accepted.ShouldBeTrue();
        (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldBe(observed);
        statuses.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(1);
        restarted.Publisher.PublishCalls.ShouldBeEmpty();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpiredCommand_PreservesCommittedIdentityAndCannotExecuteAfterRecreation(bool legacyKey)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command(causationId: "cause-1");
        string key = "idempotency:" + (legacyKey ? command.CausationId : command.MessageId);
        DateTimeOffset expiry = DateTimeOffset.UtcNow.AddDays(-1);
        var expired = new IdempotencyRecord(
            command.CausationId!, command.CorrelationId, true, null, expiry.AddDays(-1),
            MessageId: command.MessageId, CommandType: command.CommandType, ExpiresAt: expiry,
            Disposition: IdempotencyRecordDisposition.Terminal);
        await state.SeedCommittedStateAsync(new Dictionary<string, object> { [key] = expired });

        for (int attempt = 0; attempt < 2; attempt++)
        {
            var context = CreateActor(state, statuses);
            CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);

            result.Accepted.ShouldBeFalse();
            result.ErrorMessage.ShouldBe("idempotency_key_expired");
            result.CorrelationId.ShouldBe(command.CorrelationId);
            await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
            state.CommittedState.Keys.ShouldBe([key]);
            state.CommittedState[key].ShouldBe(expired);
            statuses.GetStatusHistory(command.TenantId, command.MessageId).ShouldBeEmpty();
        }
    }

    [Theory]
    [InlineData("status-write")]
    [InlineData("cleanup-before-commit")]
    [InlineData("cleanup-after-commit")]
    [InlineData("crash-after-terminal")]
    public async Task Committed_terminal_repairs_exact_status_after_recreation_without_reexecution(string fault)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        ICommandStatusStore writer = Substitute.For<ICommandStatusStore>();
        var written = new List<CommandStatusRecord>();
        writer.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                CommandStatusRecord status = call.ArgAt<CommandStatusRecord>(2);
                if (status.Status == CommandStatus.Completed)
                {
                    written.Add(status);
                    if (fault == "status-write") { throw new IOException("status unavailable"); }
                }
                await statuses.WriteStatusAsync(call.ArgAt<string>(0), call.ArgAt<string>(1), status);
            });
        if (fault == "cleanup-before-commit") { state.FaultOnCall("SaveState", 4, new IOException("cleanup unavailable")); }
        if (fault == "cleanup-after-commit") { state.FaultAfterCall("SaveState", 4, new IOException("cleanup acknowledgement lost")); }
        if (fault == "crash-after-terminal") { state.FaultAfterCall("SaveState", 3, new OperationCanceledException("crash")); }
        var context = CreateActor(state, writer);
        CommandEnvelope command = Command();
        if (fault == "crash-after-terminal")
        {
            await Should.ThrowAsync<OperationCanceledException>(() => context.Actor.ProcessCommandAsync(command));
        }
        else
        {
            (await context.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        }

        var cached = (IdempotencyRecord)state.CommittedState["idempotency:command-1"];
        cached.Disposition.ShouldBe(IdempotencyRecordDisposition.Terminal);
        state.CommittedState.ContainsKey(ActorIdentity + ":pipeline:" + command.CorrelationId).ShouldBeFalse();
        ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldBeEmpty();
        ((int)state.CommittedState["pending_command_count"]).ShouldBe(0);
        bool pending = fault != "cleanup-after-commit";
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBe(pending);
        TerminalAdvisoryIntent? intent = pending
            ? (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)] : null;
        if (intent is not null)
        {
            intent.StartSequence.ShouldBe(1);
            intent.EndSequence.ShouldBe(2);
            intent.Status.CommittedEventSequence.ShouldBe(2);
            if (written.Count > 0) { intent.Status.ShouldBe(written[0]); }
        }

        // Recreate the new persisted DTOs from the owning actor's default JSON options.
        var serialized = new Dictionary<string, object>(state.CommittedState);
        foreach ((string key, object value) in state.CommittedState)
        {
            if (value is TerminalAdvisoryIntent pendingIntent)
            {
                serialized[key] = JsonSerializer.Deserialize<TerminalAdvisoryIntent>(
                    JsonSerializer.Serialize(pendingIntent, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;
            }
            else if (value is TerminalAdvisoryRepairIndex pendingIndex)
            {
                serialized[key] = JsonSerializer.Deserialize<TerminalAdvisoryRepairIndex>(
                    JsonSerializer.Serialize(pendingIndex, JsonSerializerOptions.Web), JsonSerializerOptions.Web)!;
            }
        }
        state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(serialized);

        if (pending)
        {
            var conflicting = CreateActor(state, statuses);
            int writesBeforeConflict = statuses.GetStatusHistory(command.TenantId, command.MessageId).Count;
            CommandProcessingResult conflict = await conflicting.Actor.ProcessCommandAsync(command with { CausationId = "conflicting-causation" });
            conflict.Accepted.ShouldBeFalse();
            conflict.ErrorMessage.ShouldBe("command_identity_conflict");
            statuses.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(writesBeforeConflict);
            state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)].ShouldBe(intent);
            conflicting.Publisher.PublishCalls.ShouldBeEmpty();
            await conflicting.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        }

        // A separate command advances the head while the original advisory remains pending.
        var healthy = CreateActor(state, statuses);
        (await healthy.Actor.ProcessCommandAsync(Command("command-2"))).Accepted.ShouldBeTrue();
        ((AggregateMetadata)state.CommittedState[ActorIdentity + ":metadata"]).CurrentSequence.ShouldBe(4);
        var recreated = CreateActor(state, statuses);
        CommandProcessingResult duplicate = await recreated.Actor.ProcessCommandAsync(command with { CorrelationId = "redelivery-correlation" });
        duplicate.ShouldBe(cached.ToResult());
        CommandStatusRecord completed = (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        completed.CommittedEventSequence.ShouldBe(2);
        if (intent is not null) { completed.ShouldBe(intent.Status); }
        recreated.Publisher.PublishCalls.ShouldBeEmpty();
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldBeEmpty();
        int writes = statuses.GetStatusHistory(command.TenantId, command.MessageId).Count;
        (await recreated.Actor.ProcessCommandAsync(command)).ShouldBe(duplicate);
        statuses.GetStatusHistory(command.TenantId, command.MessageId).Count.ShouldBe(writes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public async Task Fresh_omitted_causation_survives_crash_before_terminal_commit_and_resumes_exact_range(string? causationId)
    {
        var state = new FaultInjectingActorStateManager();
        state.FaultOnCall("SaveState", 3, new OperationCanceledException("crash before terminal"));
        var statuses = new InMemoryCommandStatusStore();
        var original = CreateActor(state, statuses);
        CommandEnvelope command = Command(causationId: causationId);
        await Should.ThrowAsync<OperationCanceledException>(() => original.Actor.ProcessCommandAsync(command));
        var checkpoint = (PipelineState)state.CommittedState[ActorIdentity + ":pipeline:" + command.CorrelationId];
        checkpoint.CausationId.ShouldBe(command.MessageId);
        state.CommittedState.Values.OfType<EventEnvelope>().ShouldAllBe(e => e.CausationId == checkpoint.CausationId);
        state.CommittedState.ContainsKey("idempotency:command-1").ShouldBeFalse();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();
        var recreated = CreateActor(state, statuses);
        (await recreated.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        recreated.Publisher.PublishCalls.ShouldHaveSingleItem().Events.Select(e => e.SequenceNumber).ShouldBe(new long[] { 1, 2 });
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        ((IdempotencyRecord)state.CommittedState["idempotency:command-1"]).Disposition.ShouldBe(IdempotencyRecordDisposition.Terminal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public async Task Blank_causation_publication_recovery_preserves_durable_owner_and_completes_exact_range(string? causationId)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timers = new RegisteredReminderHarness();
        var original = CreateActor(state, statuses, timers.Manager);
        original.Publisher.SetupFailure("publication unavailable");
        CommandEnvelope command = Command(causationId: causationId);
        CommandProcessingResult processing = await original.Actor.ProcessCommandAsync(command);
        state.CommittedState.ContainsKey(UnpublishedEventsRecord.GetStateKey(command.MessageId))
            .ShouldBeTrue(processing.ToString());

        var drain = (UnpublishedEventsRecord)state.CommittedState[UnpublishedEventsRecord.GetStateKey(command.MessageId)];
        drain.CausationId.ShouldBe(command.MessageId);
        drain.MessageId.ShouldBe(command.MessageId);
        drain.StartSequence.ShouldBe(1);
        drain.EndSequence.ShouldBe(2);
        drain.ReminderArmedAt.ShouldNotBeNull();
        ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries
            .ShouldHaveSingleItem().MessageId.ShouldBe(command.MessageId);
        ((IdempotencyRecord)state.CommittedState[IdempotencyChecker.GetRecordKey(command.MessageId)])
            .CausationId.ShouldBe(command.MessageId);
        timers.RegisteredNames.ShouldContain(UnpublishedEventsRecord.GetReminderName(command.MessageId));
        ((int)state.CommittedState["pending_command_count"]).ShouldBe(1);

        var recreated = CreateActor(state, statuses, timers.Manager);
        await recreated.Actor.ReceiveReminderAsync(UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        recreated.Publisher.PublishCalls.ShouldHaveSingleItem().Events.Select(item => item.SequenceNumber).ShouldBe(new long[] { 1, 2 });
        recreated.Publisher.PublishCalls.Single().Events.ShouldAllBe(item => item.CausationId == command.MessageId);
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        state.CommittedState.ContainsKey(UnpublishedEventsRecord.GetStateKey(command.MessageId)).ShouldBeFalse();
        ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldBeEmpty();
        ((int)state.CommittedState["pending_command_count"]).ShouldBe(0);
        CommandStatusRecord completed = (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        completed.Status.ShouldBe(CommandStatus.Completed);
        completed.CommittedEventSequence.ShouldBe(2);
    }

    [Theory]
    [InlineData("missing-event")]
    [InlineData("tenant")]
    [InlineData("domain")]
    [InlineData("aggregate")]
    [InlineData("sequence")]
    [InlineData("correlation")]
    [InlineData("causation")]
    [InlineData("missing-message")]
    [InlineData("missing-causation")]
    [InlineData("missing-count")]
    [InlineData("negative-count")]
    [InlineData("zero-with-range")]
    [InlineData("missing-type")]
    [InlineData("checkpoint-correlation")]
    [InlineData("missing-range")]
    [InlineData("wrong-count")]
    [InlineData("reader-boundary")]
    public async Task Unverifiable_checkpoint_retains_durable_evidence_on_repeated_resume_and_activation_then_restores(string defect)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var trustedCheckpoint = new PipelineState(command.CorrelationId, CommandStatus.EventsStored, command.CommandType,
            DateTimeOffset.UtcNow, 2, null, MessageId: command.MessageId, CausationId: command.MessageId,
            StartSequence: 7, EndSequence: 8);
        PipelineState checkpoint = defect switch
        {
            "missing-message" => trustedCheckpoint with { MessageId = null },
            "missing-causation" => trustedCheckpoint with { CausationId = null },
            "missing-count" => trustedCheckpoint with { EventCount = null },
            "negative-count" => trustedCheckpoint with { EventCount = -1 },
            "zero-with-range" => trustedCheckpoint with { EventCount = 0 },
            "missing-type" => trustedCheckpoint with { CommandType = "" },
            "checkpoint-correlation" => trustedCheckpoint with { CorrelationId = "other" },
            "missing-range" => trustedCheckpoint with { StartSequence = null },
            "wrong-count" => trustedCheckpoint with { EventCount = 3 },
            "reader-boundary" => trustedCheckpoint with { StartSequence = int.MaxValue, EndSequence = (long)int.MaxValue + 1 },
            _ => trustedCheckpoint,
        };
        var trusted = new Dictionary<string, object>
        {
            [ActorIdentity + ":pipeline:" + command.CorrelationId] = trustedCheckpoint,
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([
                new(command.MessageId, command.CorrelationId, DateTimeOffset.UtcNow),
                new("other-owner", "other-correlation", DateTimeOffset.UtcNow)]),
            ["pending_command_count"] = 2,
            ["drain:other-owner"] = new UnpublishedEventsRecord("other-correlation", 1, 1, 1,
                "OtherCommand", false, DateTimeOffset.UtcNow, 0, null, "other-owner", ReminderArmedAt: DateTimeOffset.UtcNow),
            [ActorIdentity + ":metadata"] = new AggregateMetadata(30, DateTimeOffset.UtcNow, null),
            ["test-tenant:test-domain:other-aggregate:metadata"] = new AggregateMetadata(11, DateTimeOffset.UtcNow, null),
        };
        for (int sequence = 7; sequence <= 8; sequence++)
        {
            trusted[ActorIdentity + ":events:" + sequence] = new EventEnvelope(Guid.NewGuid().ToString(), command.AggregateId,
                command.Domain, command.TenantId, command.Domain, sequence, 0, DateTimeOffset.UtcNow,
                command.CorrelationId, command.MessageId, "system", "1.0.0", "Created", 1, "json", [1], null);
        }
        var corrupt = new Dictionary<string, object>(trusted)
        {
            [ActorIdentity + ":pipeline:" + command.CorrelationId] = checkpoint,
        };
        EventEnvelope correct = (EventEnvelope)trusted[ActorIdentity + ":events:7"];
        // Event envelopes are immutable; reconstruct one differing metadata field as stored corruption.
        corrupt[ActorIdentity + ":events:7"] = new EventEnvelope(correct.MessageId,
            defect == "aggregate" ? "other" : correct.AggregateId, correct.AggregateType,
            defect == "tenant" ? "other" : correct.TenantId, defect == "domain" ? "other" : correct.Domain,
            defect == "sequence" ? 6 : correct.SequenceNumber, correct.GlobalPosition, correct.Timestamp,
            defect == "correlation" ? "other" : correct.CorrelationId,
            defect == "causation" ? "other" : correct.CausationId, correct.UserId, correct.DomainServiceVersion,
            correct.EventTypeName, correct.MetadataVersion, correct.SerializationFormat, correct.Payload, correct.Extensions);
        if (defect == "missing-event") { corrupt.Remove(ActorIdentity + ":events:7"); }
        await state.SeedCommittedStateAsync(corrupt);
        var context = CreateActor(state, statuses);
        for (int retry = 0; retry < 3; retry++)
        {
            CommandProcessingResult refused = await context.Actor.ProcessCommandAsync(command);
            refused.Accepted.ShouldBeFalse();
            refused.ErrorMessage.ShouldBe("command_identity_conflict");
            refused.CorrelationId.ShouldBe(command.CorrelationId);
            await ActivateAsync(context.Actor);
            state.CommittedState.Keys.Order().ShouldBe(corrupt.Keys.Order());
            foreach ((string key, object value) in corrupt) { state.CommittedState[key].ShouldBe(value); }
        }
        context.Publisher.PublishCalls.ShouldBeEmpty();
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        state.Trace.ShouldNotContain("SaveState");

        // Model an independently authorized exact restore through the owning actor-state seam.
        await state.SeedCommittedStateAsync(trusted);
        var restored = CreateActor(state, statuses);
        (await restored.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        restored.Publisher.PublishCalls.ShouldHaveSingleItem().Events.Select(e => e.SequenceNumber).ShouldBe(new long[] { 7, 8 });
        ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldHaveSingleItem().MessageId.ShouldBe("other-owner");
        state.CommittedState["drain:other-owner"].ShouldBe(trusted["drain:other-owner"]);
        state.CommittedState["test-tenant:test-domain:other-aggregate:metadata"].ShouldBe(trusted["test-tenant:test-domain:other-aggregate:metadata"]);
        ((int)state.CommittedState["pending_command_count"]).ShouldBe(1);
        (await statuses.ReadStatusAsync(command.TenantId, command.MessageId))!.CommittedEventSequence.ShouldBe(8);
    }

    [Fact]
    public async Task Activation_bounds_independent_advisory_reminders_and_skips_armed_head_without_writes()
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var seed = new Dictionary<string, object>();
        var entries = new List<TerminalAdvisoryRepairEntry>();
        for (int index = 0; index < 12; index++)
        {
            string messageId = "pending-" + index;
            entries.Add(new(messageId));
            seed[TerminalAdvisoryIntent.GetStateKey(messageId)] = new TerminalAdvisoryIntent("test-tenant", "test-domain", "agg-001",
                messageId, "corr-" + index, messageId, "CreateOrder", 0, null, null,
                new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-001", 0, null, null, null,
                    messageId, "corr-" + index) { Domain = "test-domain" });
        }
        seed[TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex(entries);
        await state.SeedCommittedStateAsync(seed);
        var context = CreateActor(state, statuses);
        await ActivateAsync(context.Actor);
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.Count(e => e.ReminderArmedAt is not null).ShouldBe(8);
        await ActivateAsync(context.Actor);
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldAllBe(e => e.ReminderArmedAt != null);
        statuses.GetStatusHistory("test-tenant", "pending-0").ShouldBeEmpty();
        context.Publisher.PublishCalls.ShouldBeEmpty();
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        await context.Actor.ReceiveReminderAsync(TerminalAdvisoryIntent.GetReminderName("pending-11"), [], TimeSpan.Zero, TimeSpan.Zero);
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey("pending-11")).ShouldBeFalse();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey("pending-0")).ShouldBeTrue();
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.Count.ShouldBe(11);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Noop_and_rejection_pending_advisories_repair_without_sequence_proof(bool rejection)
    {
        var state = new FaultInjectingActorStateManager();
        ICommandStatusStore broken = Substitute.For<ICommandStatusStore>();
        broken.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<CommandStatusRecord>(2).Status is CommandStatus.Completed or CommandStatus.Rejected
                ? Task.FromException(new IOException("status unavailable")) : Task.CompletedTask);
        var original = CreateActor(state, broken);
        original.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>())
            .Returns(rejection ? DomainResult.Rejection([new CommandRecoveryRejectionEvent()]) : DomainResult.NoOp());
        CommandEnvelope command = Command();
        CommandProcessingResult result = await original.Actor.ProcessCommandAsync(command);
        var intent = (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)];
        intent.Status.Status.ShouldBe(rejection ? CommandStatus.Rejected : CommandStatus.Completed);
        intent.Status.CommittedEventSequence.ShouldBeNull();
        intent.EventCount.ShouldBe(rejection ? 1 : 0);
        var statuses = new InMemoryCommandStatusStore();
        var recreated = CreateActor(state, statuses);
        (await recreated.Actor.ProcessCommandAsync(command)).ShouldBe(result);
        (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldBe(intent.Status);
        recreated.Publisher.PublishCalls.ShouldBeEmpty();
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Successful_drain_retains_exact_terminal_advisory_after_status_failure_or_crash(bool rejection, bool crash)
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = Command(causationId: "cause-command");
        var record = new UnpublishedEventsRecord(command.CorrelationId, 7, 8, 2, command.CommandType,
            rejection, DateTimeOffset.UtcNow, 2, "publish failed", command.MessageId, CausationId: command.CausationId);
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [UnpublishedEventsRecord.GetStateKey(command.MessageId)] = record,
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([new(command.MessageId, command.CorrelationId, DateTimeOffset.UtcNow)]),
            ["pending_command_count"] = 1,
            [ActorIdentity + ":events:7"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                7, 0, DateTimeOffset.UtcNow, command.CorrelationId, command.CausationId!, "system", "1.0.0", "Created", 1, "json", [1], null),
            [ActorIdentity + ":events:8"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                8, 0, DateTimeOffset.UtcNow, command.CorrelationId, command.CausationId!, "system", "1.0.0", "Created", 1, "json", [1], null),
        });
        ICommandStatusStore broken = Substitute.For<ICommandStatusStore>();
        broken.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("status unavailable")));
        var original = CreateActor(state, broken);
        if (crash)
        {
            state.FaultAfterCall("SaveState", 1, new OperationCanceledException("crash after drain commit"));
            await Should.ThrowAsync<OperationCanceledException>(() => original.Actor.ReceiveReminderAsync(
                UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero));
        }
        else
        {
            await original.Actor.ReceiveReminderAsync(UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        }
        state.CommittedState.ContainsKey(UnpublishedEventsRecord.GetStateKey(command.MessageId)).ShouldBeFalse();
        ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldBeEmpty();
        state.CommittedState["pending_command_count"].ShouldBe(0);
        var intent = (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)];
        intent.Status.CommittedEventSequence.ShouldBe(rejection ? null : 8);
        intent.Status.DrainAttemptCount.ShouldBe(3);
        var statuses = new InMemoryCommandStatusStore();
        var recreated = CreateActor(state, statuses);
        await ActivateAsync(recreated.Actor);
        recreated.Publisher.PublishCalls.ShouldBeEmpty();
        await recreated.Actor.ReceiveReminderAsync(TerminalAdvisoryIntent.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldBe(intent.Status);
        recreated.Publisher.PublishCalls.ShouldBeEmpty();
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("domain")]
    [InlineData("aggregate")]
    public async Task Incoming_command_scope_must_equal_actor_partition_before_recovery(string scope)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope incoming = scope == "domain" ? Command() with { Domain = "other" } : Command() with { AggregateId = "other" };
        string key = incoming.AggregateIdentity.PipelineKeyPrefix + incoming.CorrelationId;
        var checkpoint = new PipelineState(incoming.CorrelationId, CommandStatus.EventsStored, incoming.CommandType,
            DateTimeOffset.UtcNow, 0, null, MessageId: incoming.MessageId, CausationId: incoming.MessageId);
        await state.SeedCommittedStateAsync(new Dictionary<string, object> { [key] = checkpoint });
        var context = CreateActor(state, statuses);
        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(incoming);
        result.Accepted.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("command_identity_conflict");
        context.Publisher.PublishCalls.ShouldBeEmpty();
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        state.CommittedState[key].ShouldBe(checkpoint);
        state.Trace.ShouldNotContain("SaveState");
    }

    [Theory]
    [InlineData("proof")]
    [InlineData("count")]
    [InlineData("scope")]
    [InlineData("noop-range")]
    public async Task Malformed_pending_advisory_is_retained_without_asserting_unverifiable_completion(string defect)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var status = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, command.AggregateId,
            defect == "count" ? 3 : 2, null, null, null, command.MessageId, command.CorrelationId)
        {
            Domain = command.Domain,
            CommittedEventSequence = defect == "proof" ? 8 : 2,
        };
        var intent = new TerminalAdvisoryIntent(command.TenantId, defect == "scope" ? "other" : command.Domain,
            command.AggregateId, command.MessageId, command.CorrelationId, command.MessageId, command.CommandType,
            defect == "noop-range" ? 0 : 2, 1, 2, status);
        var index = new TerminalAdvisoryRepairIndex([new(command.MessageId)]);
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [TerminalAdvisoryIntent.GetStateKey(command.MessageId)] = intent,
            [TerminalAdvisoryRepairIndex.StateKey] = index,
            ["idempotency:" + command.MessageId] = new IdempotencyRecord(command.MessageId, command.CorrelationId, true, null,
                DateTimeOffset.UtcNow, 2, MessageId: command.MessageId, CommandType: command.CommandType,
                ExpiresAt: DateTimeOffset.UtcNow.AddHours(1), Disposition: IdempotencyRecordDisposition.Terminal),
        });
        var context = CreateActor(state, statuses);
        await ActivateAsync(context.Actor);
        await context.Actor.ReceiveReminderAsync(TerminalAdvisoryIntent.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        (await context.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        statuses.GetStatusHistory(command.TenantId, command.MessageId).ShouldBeEmpty();
        state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)].ShouldBe(intent);
        state.CommittedState[TerminalAdvisoryRepairIndex.StateKey].ShouldBe(index);
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Persisted_recovery_read_failure_retains_checkpoint_and_retries_without_terminal_classification(bool cancellation)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var checkpoint = new PipelineState(command.CorrelationId, CommandStatus.EventsStored, command.CommandType,
            DateTimeOffset.UtcNow, 1, null, MessageId: command.MessageId, CausationId: command.MessageId,
            StartSequence: 7, EndSequence: 7);
        var seed = new Dictionary<string, object>
        {
            [ActorIdentity + ":pipeline:" + command.CorrelationId] = checkpoint,
            [ActorIdentity + ":events:7"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                7, 0, DateTimeOffset.UtcNow, command.CorrelationId, command.MessageId, "system", "1.0.0", "Created", 1, "json", [1], null),
        };
        await state.SeedCommittedStateAsync(seed);
        state.FaultOnCall("TryGetState:" + ActorIdentity + ":events:7", 1,
            cancellation ? new OperationCanceledException("read cancelled") : new IOException("provider unavailable"));
        var context = CreateActor(state, statuses);
        if (cancellation)
        {
            await Should.ThrowAsync<OperationCanceledException>(() => context.Actor.ProcessCommandAsync(command));
        }
        else
        {
            await Should.ThrowAsync<DrainStateStoreException>(() => context.Actor.ProcessCommandAsync(command));
        }
        context.Publisher.PublishCalls.ShouldBeEmpty();
        state.Trace.ShouldNotContain("SaveState");
        state.CommittedState.Keys.Order().ShouldBe(seed.Keys.Order());
        foreach ((string key, object value) in seed) { state.CommittedState[key].ShouldBe(value); }
        statuses.GetStatusHistory(command.TenantId, command.MessageId).ShouldBeEmpty();
        (await context.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        context.Publisher.PublishCalls.ShouldHaveSingleItem().Events.ShouldHaveSingleItem().SequenceNumber.ShouldBe(7);
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData("count")]
    [InlineData("missing-event")]
    [InlineData("causation")]
    [InlineData("scope")]
    [InlineData("legacy")]
    public async Task Unverifiable_drain_retains_evidence_and_retry_budget_even_at_exhaustion(string defect)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var trustedRecord = new UnpublishedEventsRecord(command.CorrelationId, 7, 7, 1, command.CommandType,
            false, DateTimeOffset.UtcNow, 0, null, command.MessageId, CausationId: command.MessageId);
        var trustedEvent = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
            7, 0, DateTimeOffset.UtcNow, command.CorrelationId, command.MessageId, "system", "1.0.0", "Created", 1, "json", [1], null);
        var record = trustedRecord with
        {
            RetryCount = EventDrainOptions.DefaultMaxDrainAttempts,
            EventCount = defect == "count" ? 2 : 1,
            CausationId = defect == "legacy" ? null : defect == "causation" ? "other" : command.MessageId,
        };
        var seed = new Dictionary<string, object>
        {
            [UnpublishedEventsRecord.GetStateKey(command.MessageId)] = record,
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([new(command.MessageId, command.CorrelationId, DateTimeOffset.UtcNow)]),
            ["pending_command_count"] = 1,
            [ActorIdentity + ":events:7"] = defect == "scope" ? trustedEvent with { AggregateId = "other" } : trustedEvent,
            ["test-tenant:test-domain:other-aggregate:metadata"] = new AggregateMetadata(2, DateTimeOffset.UtcNow, null),
        };
        if (defect == "missing-event") { seed.Remove(ActorIdentity + ":events:7"); }
        await state.SeedCommittedStateAsync(seed);
        var context = CreateActor(state, statuses);
        for (int retry = 0; retry < 3; retry++)
        {
            await context.Actor.ReceiveReminderAsync(UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
            await ActivateAsync(context.Actor);
            state.CommittedState.Keys.Order().ShouldBe(seed.Keys.Order());
            foreach ((string key, object value) in seed) { state.CommittedState[key].ShouldBe(value); }
        }
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
        statuses.GetStatusHistory(command.TenantId, command.MessageId).ShouldBeEmpty();
        // Trusted backup restoration makes the exact original range verifiable again.
        seed[UnpublishedEventsRecord.GetStateKey(command.MessageId)] = trustedRecord;
        seed[ActorIdentity + ":events:7"] = trustedEvent;
        await state.SeedCommittedStateAsync(seed);
        var restored = CreateActor(state, statuses);
        await restored.Actor.ReceiveReminderAsync(UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        restored.Publisher.PublishCalls.ShouldHaveSingleItem().Events.ShouldHaveSingleItem().SequenceNumber.ShouldBe(7);
        state.CommittedState.ContainsKey(UnpublishedEventsRecord.GetStateKey(command.MessageId)).ShouldBeFalse();
        state.CommittedState["test-tenant:test-domain:other-aggregate:metadata"].ShouldBe(seed["test-tenant:test-domain:other-aggregate:metadata"]);
    }

    private static TerminalAdvisoryIntent ReviewIntent(string messageId, long start = 1, int count = 1)
        => new("test-tenant", "test-domain", "agg-001", messageId, "correlation-" + messageId, messageId,
            "CreateOrder", count, start, start + count - 1,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UnixEpoch, "agg-001", count,
                null, null, null, messageId, "correlation-" + messageId)
            {
                Domain = "test-domain", CommittedEventSequence = start + count - 1,
            });

    private static IdempotencyRecord ReviewTerminal(TerminalAdvisoryIntent intent)
        => new(intent.CausationId, intent.CorrelationId, true, null, DateTimeOffset.UtcNow, intent.EventCount,
            MessageId: intent.MessageId, CommandType: intent.CommandType, ExpiresAt: DateTimeOffset.UtcNow.AddHours(1),
            Disposition: IdempotencyRecordDisposition.Terminal);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Bounded_discovery_passes_invalid_or_failed_prefix_after_actor_recreation(bool advisory, bool readFailure)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        var entries = new List<UnpublishedPublicationEntry>();
        var advisoryEntries = new List<TerminalAdvisoryRepairEntry>();
        var seed = new Dictionary<string, object>();
        for (int owner = 0; owner <= 32; owner++)
        {
            string messageId = "owner-" + owner;
            entries.Add(new(messageId, "correlation-" + messageId, DateTimeOffset.UnixEpoch));
            advisoryEntries.Add(new(messageId));
            if (advisory)
            {
                seed[TerminalAdvisoryIntent.GetStateKey(messageId)] = owner == 32
                    ? ReviewIntent(messageId) : ReviewIntent(messageId) with { EventCount = -1 };
            }
            else
            {
                seed[UnpublishedEventsRecord.GetStateKey(messageId)] = new UnpublishedEventsRecord("correlation-" + messageId,
                    1, 1, owner == 32 ? 1 : 2, "CreateOrder", false, DateTimeOffset.UnixEpoch, 0, null,
                    messageId, CausationId: messageId);
            }
        }
        seed["unrelated-aggregate-evidence"] = "unchanged";
        if (advisory) { seed[TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex(advisoryEntries); }
        else
        {
            seed[UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex(entries);
            seed["pending_command_count"] = 33;
            seed[ActorIdentity + ":events:1"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                1, 0, DateTimeOffset.UnixEpoch, "correlation-owner-32", "owner-32", "system", "1.0.0", "Created", 1, "json", [1], null);
        }
        await state.SeedCommittedStateAsync(seed);
        if (readFailure)
        {
            for (int owner = 0; owner < 32; owner++)
            {
                string key = advisory ? TerminalAdvisoryIntent.GetStateKey("owner-" + owner) : UnpublishedEventsRecord.GetStateKey("owner-" + owner);
                for (int attempt = 1; attempt <= 3; attempt++)
                {
                    state.FaultOnCall("TryGetState:" + key, attempt, new IOException("private-provider-secret"));
                }
            }
        }
        var original = CreateActor(state, statuses, timer.Manager);
        await ActivateAsync(original.Actor);
        timer.RegisteredNames.ShouldBeEmpty();
        string cursorKey = advisory ? RecoveryScanProgress.AdvisoryKey : RecoveryScanProgress.PublicationKey;
        var cursor = (RecoveryScanProgress)state.CommittedState[cursorKey];
        cursor.NextOffset.ShouldBe(32);
        JsonSerializer.Deserialize<RecoveryScanProgress>(JsonSerializer.Serialize(cursor, JsonSerializerOptions.Web), JsonSerializerOptions.Web).ShouldBe(cursor);
        var recreated = CreateActor(state, statuses, timer.Manager);
        await ActivateAsync(recreated.Actor);
        timer.RegisteredNames.ShouldHaveSingleItem().ShouldBe(advisory
            ? TerminalAdvisoryIntent.GetReminderName("owner-32") : UnpublishedEventsRecord.GetReminderName("owner-32"));
        for (int owner = 0; owner < 32; owner++)
        {
            string key = advisory ? TerminalAdvisoryIntent.GetStateKey("owner-" + owner) : UnpublishedEventsRecord.GetStateKey("owner-" + owner);
            state.CommittedState[key].ShouldBe(seed[key]);
        }
        if (advisory) { ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.Count.ShouldBe(33); }
        else
        {
            ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldBe(entries);
            state.CommittedState["pending_command_count"].ShouldBe(33);
        }
        state.CommittedState["unrelated-aggregate-evidence"].ShouldBe("unchanged");
        recreated.Publisher.PublishCalls.ShouldBeEmpty();
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData("key")]
    [InlineData("accepted")]
    [InlineData("rejection-type")]
    [InlineData("recoverable")]
    [InlineData("intent-rejected")]
    [InlineData("rejection-evidence")]
    public async Task Registered_advisory_refuses_key_or_terminal_result_contradictions(string contradiction)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        TerminalAdvisoryIntent intent = ReviewIntent("command-1");
        var seed = new Dictionary<string, object>
        {
            [TerminalAdvisoryIntent.GetStateKey(intent.MessageId)] = intent,
            [TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex([new(intent.MessageId)]),
            [IdempotencyChecker.GetRecordKey(intent.MessageId)] = ReviewTerminal(intent),
        };
        await state.SeedCommittedStateAsync(seed);
        var context = CreateActor(state, statuses, timer.Manager);
        await ActivateAsync(context.Actor);
        timer.RegisteredNames.ShouldHaveSingleItem();
        var corrupted = new Dictionary<string, object>(state.CommittedState);
        IdempotencyRecord cached = ReviewTerminal(intent);
        if (contradiction == "key") { corrupted[TerminalAdvisoryIntent.GetStateKey(intent.MessageId)] = ReviewIntent("other-command"); }
        if (contradiction == "accepted") { cached = cached with { Accepted = false, RejectionEventType = "Rejected" }; }
        if (contradiction == "rejection-type") { cached = cached with { RejectionEventType = "Rejected" }; }
        if (contradiction == "recoverable") { cached = cached with { Disposition = IdempotencyRecordDisposition.Recoverable }; }
        if (contradiction is "intent-rejected" or "rejection-evidence")
        {
            corrupted[TerminalAdvisoryIntent.GetStateKey(intent.MessageId)] = intent with
            {
                Status = intent.Status with { Status = CommandStatus.Rejected, RejectionEventType = "OtherRejection", CommittedEventSequence = null },
            };
            if (contradiction == "rejection-evidence") { cached = cached with { Accepted = false, RejectionEventType = "OriginalRejection" }; }
        }
        corrupted[IdempotencyChecker.GetRecordKey(intent.MessageId)] = cached;
        await state.SeedCommittedStateAsync(corrupted);
        (await context.Actor.ProcessCommandAsync(Command())).ShouldBe(cached.ToResult());
        await timer.AdvanceAsync(context.Actor, TimeSpan.FromMinutes(1));
        await ActivateAsync(CreateActor(state, statuses, timer.Manager).Actor);
        statuses.GetStatusHistory(intent.TenantId, intent.MessageId).ShouldBeEmpty();
        foreach ((string key, object value) in corrupted) { state.CommittedState[key].ShouldBe(value); }
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registered_scheduler_repairs_exact_status_after_registration_and_acknowledgement_faults(bool acknowledgementAfterCommit)
    {
        var state = new FaultInjectingActorStateManager();
        var timer = new RegisteredReminderHarness { FailRegistration = true };
        var statuses = new InMemoryCommandStatusStore();
        ICommandStatusStore broken = Substitute.For<ICommandStatusStore>();
        broken.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<CommandStatusRecord>(2).Status == CommandStatus.Completed
                ? Task.FromException(new IOException("status unavailable")) : Task.CompletedTask);
        var original = CreateActor(state, broken, timer.Manager);
        (await original.Actor.ProcessCommandAsync(Command())).Accepted.ShouldBeTrue();
        TerminalAdvisoryIntent intent = (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey("command-1")];
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldHaveSingleItem().ReminderArmedAt.ShouldBeNull();
        await timer.AdvanceAsync(original.Actor, TimeSpan.FromMinutes(1));
        timer.DeliveryCount.ShouldBe(0);
        timer.FailRegistration = false;
        var recreated = CreateActor(state, statuses, timer.Manager);
        await ActivateAsync(recreated.Actor);
        timer.RegisteredNames.ShouldHaveSingleItem();
        int saves = state.Trace.Count(operation => operation == "SaveState");
        if (acknowledgementAfterCommit) { state.FaultAfterCall("SaveState", saves + 1, new IOException("acknowledgement lost")); }
        else { state.FaultOnCall("SaveState", saves + 1, new IOException("acknowledgement unavailable")); }
        await timer.AdvanceAsync(recreated.Actor, TimeSpan.FromMinutes(1));
        if (!acknowledgementAfterCommit)
        {
            state.CommittedState[TerminalAdvisoryIntent.GetStateKey("command-1")].ShouldBe(intent);
            await timer.AdvanceAsync(CreateActor(state, statuses, timer.Manager).Actor, TimeSpan.FromMinutes(1));
        }
        (await statuses.ReadStatusAsync(intent.TenantId, intent.MessageId)).ShouldBe(intent.Status);
        statuses.GetStatusHistory(intent.TenantId, intent.MessageId).ShouldAllBe(status => status == intent.Status);
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(intent.MessageId)).ShouldBeFalse();
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldBeEmpty();
        recreated.Publisher.PublishCalls.ShouldBeEmpty();
        await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Fact]
    public async Task Advisory_only_repair_keeps_an_already_verified_long_range_without_reader_access()
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        TerminalAdvisoryIntent intent = ReviewIntent("command-1", (long)int.MaxValue + 1, 2);
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [TerminalAdvisoryIntent.GetStateKey(intent.MessageId)] = intent,
            [TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex([new(intent.MessageId)]),
            [IdempotencyChecker.GetRecordKey(intent.MessageId)] = ReviewTerminal(intent),
        });
        var context = CreateActor(state, statuses, timer.Manager);
        await ActivateAsync(context.Actor);
        await timer.AdvanceAsync(context.Actor, TimeSpan.FromMinutes(1));
        (await statuses.ReadStatusAsync(intent.TenantId, intent.MessageId)).ShouldBe(intent.Status);
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(intent.MessageId)).ShouldBeFalse();
        state.Trace.ShouldNotContain(operation => operation.Contains(":events:", StringComparison.Ordinal));
        context.Publisher.PublishCalls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Huge_coherent_missing_range_refuses_without_count_sized_allocation_or_evidence_loss()
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var checkpoint = new PipelineState(command.CorrelationId, CommandStatus.EventsStored, command.CommandType,
            DateTimeOffset.UnixEpoch, int.MaxValue, null, MessageId: command.MessageId, CausationId: command.MessageId,
            StartSequence: 1, EndSequence: int.MaxValue);
        await state.SeedCommittedStateAsync(new Dictionary<string, object> { [ActorIdentity + ":pipeline:" + command.CorrelationId] = checkpoint });
        var context = CreateActor(state, statuses);
        (await context.Actor.ProcessCommandAsync(command)).ErrorMessage.ShouldBe("command_identity_conflict");
        state.CommittedState[ActorIdentity + ":pipeline:" + command.CorrelationId].ShouldBe(checkpoint);
        state.Trace.Count(operation => operation == "TryGetState:" + ActorIdentity + ":events:1").ShouldBe(1);
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Legacy_drain_distinguishes_deterministic_identity_corruption_from_transient_reads(bool transient)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var record = new UnpublishedEventsRecord(command.CorrelationId, 1, 1, 1, command.CommandType, false,
            DateTimeOffset.UnixEpoch, 0, null, command.MessageId);
        var idempotency = ReviewTerminal(ReviewIntent(command.MessageId)) with { Disposition = IdempotencyRecordDisposition.Recoverable };
        var seed = new Dictionary<string, object>
        {
            [UnpublishedEventsRecord.GetStateKey(command.MessageId)] = record,
            [IdempotencyChecker.GetRecordKey(command.MessageId)] = idempotency,
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([new(command.MessageId, command.CorrelationId, DateTimeOffset.UnixEpoch)]),
            ["pending_command_count"] = 1,
            [ActorIdentity + ":events:1"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                1, 0, DateTimeOffset.UnixEpoch, command.CorrelationId, command.MessageId, "system", "1.0.0", "Created", 1, "json", [1], null),
        };
        await state.SeedCommittedStateAsync(seed);
        state.FaultOnCall("TryGetState:" + IdempotencyChecker.GetRecordKey(command.MessageId), 1,
            transient ? new IOException("private-provider-secret") : new JsonException("private-payload-secret"));
        var context = CreateActor(state, statuses);
        if (transient)
        {
            await Should.ThrowAsync<DrainStateStoreException>(() => context.Actor.ReceiveReminderAsync(
                UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero));
        }
        else
        {
            await context.Actor.ReceiveReminderAsync(UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        }
        foreach ((string key, object value) in seed) { state.CommittedState[key].ShouldBe(value); }
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
        await context.Actor.ReceiveReminderAsync(UnpublishedEventsRecord.GetReminderName(command.MessageId), [], TimeSpan.Zero, TimeSpan.Zero);
        context.Publisher.PublishCalls.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Duplicate_persisted_event_message_identity_refuses_then_exact_restore_resumes()
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        CommandEnvelope command = Command();
        var checkpoint = new PipelineState(command.CorrelationId, CommandStatus.EventsStored, command.CommandType,
            DateTimeOffset.UnixEpoch, 2, null, MessageId: command.MessageId, CausationId: command.MessageId, StartSequence: 1, EndSequence: 2);
        var first = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain", 1, 0,
            DateTimeOffset.UnixEpoch, command.CorrelationId, command.MessageId, "system", "1.0.0", "Created", 1, "json", [1], null);
        var second = first with { SequenceNumber = 2 };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [ActorIdentity + ":pipeline:" + command.CorrelationId] = checkpoint,
            [ActorIdentity + ":events:1"] = first, [ActorIdentity + ":events:2"] = second,
        });
        var context = CreateActor(state, statuses);
        (await context.Actor.ProcessCommandAsync(command)).ErrorMessage.ShouldBe("command_identity_conflict");
        state.CommittedState[ActorIdentity + ":events:2"].ShouldBe(second);
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
        var restored = new Dictionary<string, object>(state.CommittedState) { [ActorIdentity + ":events:2"] = second with { MessageId = Guid.NewGuid().ToString() } };
        await state.SeedCommittedStateAsync(restored);
        (await CreateActor(state, statuses).Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
    }

    [Fact]
    public async Task Publication_owner_without_checkpoint_or_idempotency_refuses_fresh_execution_and_preserves_registered_drain()
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        CommandEnvelope command = Command();
        var record = new UnpublishedEventsRecord(command.CorrelationId, 1, 1, 1, command.CommandType, false,
            DateTimeOffset.UnixEpoch, 0, null, command.MessageId, CausationId: command.MessageId);
        var seed = new Dictionary<string, object>
        {
            [UnpublishedEventsRecord.GetStateKey(command.MessageId)] = record,
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([new(command.MessageId, command.CorrelationId, DateTimeOffset.UnixEpoch)]),
            ["pending_command_count"] = 1,
            [ActorIdentity + ":events:1"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                1, 0, DateTimeOffset.UnixEpoch, command.CorrelationId, command.MessageId, "system", "1.0.0", "Created", 1, "json", [1], null),
        };
        await state.SeedCommittedStateAsync(seed);
        var context = CreateActor(state, statuses, timer.Manager);
        (await context.Actor.ProcessCommandAsync(command)).ErrorMessage.ShouldBe("command_identity_conflict");
        foreach ((string key, object value) in seed) { state.CommittedState[key].ShouldBe(value); }
        state.Trace.ShouldNotContain("SaveState");
        context.Publisher.PublishCalls.ShouldBeEmpty();
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        await ActivateAsync(context.Actor);
        await timer.AdvanceAsync(context.Actor, TimeSpan.FromMinutes(1));
        context.Publisher.PublishCalls.ShouldHaveSingleItem().Events.ShouldHaveSingleItem().SequenceNumber.ShouldBe(1);
        state.CommittedState.ContainsKey(UnpublishedEventsRecord.GetStateKey(command.MessageId)).ShouldBeFalse();
        ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldBeEmpty();
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Scan_save_ambiguity_recognizes_the_actual_raw_cursor_after_index_size_changes(bool committed)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        var seed = new Dictionary<string, object>();
        var entries = new List<TerminalAdvisoryRepairEntry>();
        for (int index = 0; index <= 32; index++)
        {
            string messageId = "pending-" + index;
            entries.Add(new(messageId));
            seed[TerminalAdvisoryIntent.GetStateKey(messageId)] = index == 32 ? ReviewIntent(messageId)
                : ReviewIntent(messageId) with { EventCount = -1 };
        }
        seed[TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex(entries);
        // The original larger owner set allowed offset66; the current33-entry set normalizes it to0.
        seed[RecoveryScanProgress.AdvisoryKey] = new RecoveryScanProgress(66);
        await state.SeedCommittedStateAsync(seed);
        if (committed) { state.FaultAfterCall("SaveState", 1, new IOException("cursor acknowledgement lost")); }
        else { state.FaultOnCall("SaveState", 1, new IOException("cursor save unavailable")); }
        await ActivateAsync(CreateActor(state, statuses, timer.Manager).Actor);
        ((RecoveryScanProgress)state.CommittedState[RecoveryScanProgress.AdvisoryKey]).NextOffset.ShouldBe(committed ? 32 : 66);
        timer.RegisteredNames.ShouldBeEmpty();
        await ActivateAsync(CreateActor(state, statuses, timer.Manager).Actor);
        if (!committed)
        {
            ((RecoveryScanProgress)state.CommittedState[RecoveryScanProgress.AdvisoryKey]).NextOffset.ShouldBe(32);
            await ActivateAsync(CreateActor(state, statuses, timer.Manager).Actor);
        }
        timer.RegisteredNames.ShouldHaveSingleItem().ShouldBe(TerminalAdvisoryIntent.GetReminderName("pending-32"));
        for (int index = 0; index < 32; index++)
        {
            string key = TerminalAdvisoryIntent.GetStateKey("pending-" + index);
            state.CommittedState[key].ShouldBe(seed[key]);
        }
    }

    [Fact]
    public async Task Per_owner_failure_diagnostics_are_bounded_and_exclude_provider_details()
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        // Capture the generated logger's pooled state during Log, before it is cleared.
        var logger = new SnapshotCaptureLogger();
        string failedOwner = "owner-" + new string('x', 250);
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex([new(failedOwner), new("healthy")]),
            [TerminalAdvisoryIntent.GetStateKey("healthy")] = ReviewIntent("healthy"),
        });
        state.FaultOnCall("TryGetState:" + TerminalAdvisoryIntent.GetStateKey(failedOwner), 1, new IOException("raw-private-provider-secret"));
        await ActivateAsync(CreateActor(state, statuses, timer.Manager, logger).Actor);
        timer.RegisteredNames.ShouldHaveSingleItem().ShouldBe(TerminalAdvisoryIntent.GetReminderName("healthy"));
        int[] diagnostics = Enumerable.Range(0, logger.EventIds.Count)
            .Where(index => logger.EventIds[index].Id == 8030).ToArray();
        diagnostics.ShouldNotBeEmpty();
        foreach (int diagnostic in diagnostics)
        {
            logger.Exceptions[diagnostic].ShouldBeNull();
            string rendered = logger.Messages[diagnostic];
            rendered.ShouldNotContain("raw-private-provider-secret");
            rendered.ShouldNotContain(failedOwner);
            rendered.ShouldContain("Reason=advisory_owner_read_or_rearm_failed");
        }

    }

    [Theory]
    [InlineData("infrastructure", false)]
    [InlineData("infrastructure", true)]
    [InlineData("backpressure", false)]
    [InlineData("backpressure", true)]
    [InlineData("publication-rejection", false)]
    [InlineData("publication-rejection", true)]
    [InlineData("domain-rejection", false)]
    [InlineData("domain-rejection", true)]
    public async Task Rejected_advisory_requires_domain_evidence_on_duplicate_and_registered_reminder(string classification, bool reminder)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        TerminalAdvisoryIntent intent = ReviewIntent("command-1") with
        {
            EventCount = 0, StartSequence = null, EndSequence = null,
            Status = ReviewIntent("command-1").Status with { Status = CommandStatus.Rejected, EventCount = 0, CommittedEventSequence = null },
        };
        IdempotencyRecord cached = ReviewTerminal(intent) with { Accepted = false, FailureReason = "DomainRejected" };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [TerminalAdvisoryIntent.GetStateKey(intent.MessageId)] = intent,
            [TerminalAdvisoryRepairIndex.StateKey] = new TerminalAdvisoryRepairIndex([new(intent.MessageId)]),
            [IdempotencyChecker.GetRecordKey(intent.MessageId)] = cached,
        });
        var context = CreateActor(state, statuses, timer.Manager);
        await ActivateAsync(context.Actor);
        timer.RegisteredNames.ShouldHaveSingleItem();
        cached = classification switch
        {
            "infrastructure" => cached with { FailureReason = "DomainServiceUnavailable" },
            "backpressure" => cached with { BackpressureExceeded = true, BackpressurePendingCount = 5,
                BackpressureThreshold = 4, FailureReason = "BackpressureExceeded" },
            "publication-rejection" => cached with { RejectionEventType = "DomainRejectedEvent", FailureReason = "drain_publish_failed" },
            _ => cached,
        };
        var observed = new Dictionary<string, object>(state.CommittedState)
        {
            [IdempotencyChecker.GetRecordKey(intent.MessageId)] = cached,
        };
        await state.SeedCommittedStateAsync(observed);
        bool domainRejection = classification is "domain-rejection" or "publication-rejection";
        for (int retry = 0; retry < (domainRejection ? 1 : 3); retry++)
        {
            if (reminder) { await timer.AdvanceAsync(context.Actor, TimeSpan.FromMinutes(1)); }
            else { (await context.Actor.ProcessCommandAsync(Command())).ShouldBe(cached.ToResult()); }
        }
        if (domainRejection)
        {
            (await statuses.ReadStatusAsync(intent.TenantId, intent.MessageId)).ShouldBe(intent.Status);
            state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(intent.MessageId)).ShouldBeFalse();
            ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldBeEmpty();
        }
        else
        {
            statuses.GetStatusHistory(intent.TenantId, intent.MessageId).ShouldBeEmpty();
            foreach ((string key, object value) in observed) { state.CommittedState[key].ShouldBe(value); }
            state.Trace.ShouldNotContain("SaveState");
        }
        context.Publisher.PublishCalls.ShouldBeEmpty();
        await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData("rejection")]
    [InlineData("success")]
    [InlineData("infrastructure")]
    [InlineData("backpressure")]
    public async Task Legacy_rejection_drain_matches_domain_disposition_and_retains_contradictory_evidence(string classification)
    {
        var state = new FaultInjectingActorStateManager();
        var statuses = new InMemoryCommandStatusStore();
        var timer = new RegisteredReminderHarness();
        CommandEnvelope command = Command();
        var record = new UnpublishedEventsRecord(command.CorrelationId, 1, 1, 1, command.CommandType, true,
            DateTimeOffset.UnixEpoch, 0, null, command.MessageId);
        var cached = ReviewTerminal(ReviewIntent(command.MessageId)) with
        {
            Accepted = false, RejectionEventType = "DomainRejectedEvent", FailureReason = "drain_publish_failed",
            Disposition = IdempotencyRecordDisposition.Recoverable,
        };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [UnpublishedEventsRecord.GetStateKey(command.MessageId)] = record,
            [IdempotencyChecker.GetRecordKey(command.MessageId)] = cached,
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([new(command.MessageId, command.CorrelationId, DateTimeOffset.UnixEpoch)]),
            ["pending_command_count"] = 1,
            [ActorIdentity + ":events:1"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain",
                1, 0, DateTimeOffset.UnixEpoch, command.CorrelationId, command.MessageId, "system", "1.0.0", "DomainRejectedEvent", 1, "json", [1], null),
            ["unrelated-aggregate-evidence"] = "unchanged",
        });
        ICommandStatusStore broken = Substitute.For<ICommandStatusStore>();
        broken.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("status unavailable")));
        var original = CreateActor(state, broken, timer.Manager);
        await ActivateAsync(original.Actor);
        timer.RegisteredNames.ShouldHaveSingleItem().ShouldBe(UnpublishedEventsRecord.GetReminderName(command.MessageId));
        cached = classification switch
        {
            "success" => cached with { Accepted = true, RejectionEventType = null },
            "infrastructure" => cached with { RejectionEventType = null, FailureReason = "DomainServiceUnavailable" },
            "backpressure" => cached with { BackpressureExceeded = true, FailureReason = "BackpressureExceeded" },
            _ => cached,
        };
        var observed = new Dictionary<string, object>(state.CommittedState)
        {
            [IdempotencyChecker.GetRecordKey(command.MessageId)] = cached,
        };
        await state.SeedCommittedStateAsync(observed);
        if (classification != "rejection")
        {
            for (int retry = 0; retry < 3; retry++) { await timer.AdvanceAsync(original.Actor, TimeSpan.FromMinutes(1)); }
            original.Publisher.PublishCalls.ShouldBeEmpty();
            foreach ((string key, object value) in observed) { state.CommittedState[key].ShouldBe(value); }
            state.Trace.ShouldNotContain("SaveState");
        }
        else
        {
            await timer.AdvanceAsync(original.Actor, TimeSpan.FromMinutes(1));
            original.Publisher.PublishCalls.ShouldHaveSingleItem().Events.ShouldHaveSingleItem().SequenceNumber.ShouldBe(1);
            state.CommittedState.ContainsKey(UnpublishedEventsRecord.GetStateKey(command.MessageId)).ShouldBeFalse();
            var intent = (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)];
            intent.Status.Status.ShouldBe(CommandStatus.Rejected);
            intent.Status.CommittedEventSequence.ShouldBeNull();
            var recreated = CreateActor(state, statuses, timer.Manager);
            await timer.AdvanceAsync(recreated.Actor, TimeSpan.FromMinutes(1));
            (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldBe(intent.Status);
            state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();
            ((UnpublishedPublicationIndex)state.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.ShouldBeEmpty();
            ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldBeEmpty();
            ((IdempotencyRecord)state.CommittedState[IdempotencyChecker.GetRecordKey(command.MessageId)]).ToResult().ShouldBe(cached.ToResult());
            recreated.Publisher.PublishCalls.ShouldBeEmpty();
            await recreated.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        }
        state.CommittedState["unrelated-aggregate-evidence"].ShouldBe("unchanged");
        await original.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReconcileFencedCommandAsync_WithPendingTerminalAdvisoryIntent_RepairsStatusPreservingCommittedSequence(
        bool seedReceivedPlaceholder)
    {
        var state = new FaultInjectingActorStateManager();
        ICommandStatusStore failingStore = Substitute.For<ICommandStatusStore>();
        failingStore.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
            .Returns(call => call.ArgAt<CommandStatusRecord>(2).Status == CommandStatus.Completed
                ? Task.FromException(new IOException("status store unavailable"))
                : Task.CompletedTask);
        var original = CreateActor(state, failingStore);
        CommandEnvelope command = Command();
        CommandProcessingResult committed = await original.Actor.ProcessCommandAsync(command);
        committed.Accepted.ShouldBeTrue();
        committed.EventCount.ShouldBe(2);
        var pendingIntent = (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)];
        pendingIntent.Status.Status.ShouldBe(CommandStatus.Completed);
        pendingIntent.Status.CommittedEventSequence.ShouldBe(2);

        var statuses = new InMemoryCommandStatusStore();
        if (seedReceivedPlaceholder)
        {
            await statuses.WriteStatusAsync(
                command.TenantId,
                command.MessageId,
                new CommandStatusRecord(
                    CommandStatus.Received,
                    DateTimeOffset.UtcNow,
                    command.AggregateId,
                    null,
                    null,
                    null,
                    null,
                    command.MessageId,
                    command.CorrelationId));
        }

        (IdempotencyExecutionContextProtector protector, IIdempotencyAdmissionActor authority) = CreateReconciliationProtector();
        IdempotencyExecutionContext fence = await ProtectForReconciliationAsync(protector, command);
        var restarted = CreateActor(state, statuses, executionContextProtector: protector);

        IdempotencyCheckResult reconciled = await restarted.Actor.ReconcileFencedCommandAsync(
            new FencedCommandEnvelope(command, fence));

        reconciled.Outcome.ShouldBe(IdempotencyCheckOutcome.ExactTerminalDuplicate);
        reconciled.Result.ShouldBe(committed);
        CommandStatusRecord restored = (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        restored.ShouldBe(pendingIntent.Status);
        restored.Status.ShouldBe(CommandStatus.Completed);
        restored.EventCount.ShouldBe(2);
        restored.CommittedEventSequence.ShouldBe(2);
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();
        ((TerminalAdvisoryRepairIndex)state.CommittedState[TerminalAdvisoryRepairIndex.StateKey]).Entries.ShouldBeEmpty();
        await authority.Received(1).ValidateAuthorityAsync(Arg.Is<IdempotencyAdmissionAuthorityRequest>(request =>
            request.FencingToken == 7
            && request.ExecutionMessageId == command.MessageId
            && request.ExecutionCorrelationId == command.CorrelationId
            && request.Purpose == IdempotencyExecutionPurpose.Reconcile));
        restarted.Publisher.PublishCalls.ShouldBeEmpty();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(CommandStatus.Received)]
    [InlineData(CommandStatus.PublishFailed)]
    public async Task ReconcileFencedCommandAsync_ReceiptOnlyFallback_RestoresOnlyAbsentOrReceivedPlaceholderStatus(
        CommandStatus? existingStatus)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        CommandProcessingResult committed = await original.Actor.ProcessCommandAsync(command);
        committed.Accepted.ShouldBeTrue();
        committed.ResultPayload.ShouldBeNull();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var statuses = new InMemoryCommandStatusStore();
        if (existingStatus is CommandStatus existing)
        {
            var observed = new CommandStatusRecord(
                existing,
                DateTimeOffset.UtcNow,
                command.AggregateId,
                null,
                null,
                null,
                null,
                command.MessageId,
                command.CorrelationId)
            {
                Domain = existing == CommandStatus.Received ? null : command.Domain,
            };
            await statuses.WriteStatusAsync(command.TenantId, command.MessageId, observed);
        }

        (IdempotencyExecutionContextProtector protector, _) = CreateReconciliationProtector();
        IdempotencyExecutionContext fence = await ProtectForReconciliationAsync(protector, command);
        var restarted = CreateActor(state, statuses, executionContextProtector: protector);

        IdempotencyCheckResult reconciled = await restarted.Actor.ReconcileFencedCommandAsync(
            new FencedCommandEnvelope(command, fence));

        reconciled.Outcome.ShouldBe(IdempotencyCheckOutcome.ExactTerminalDuplicate);
        reconciled.Result.ShouldBe(committed);
        CommandStatusRecord restored = (await statuses.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        restored.Status.ShouldBe(existingStatus == CommandStatus.PublishFailed ? CommandStatus.PublishFailed : CommandStatus.Completed);
        restored.Domain.ShouldBe(command.Domain);
        restored.MessageId.ShouldBe(command.MessageId);
        restored.CorrelationId.ShouldBe(command.CorrelationId);
        restored.AggregateId.ShouldBe(command.AggregateId);
        restored.EventCount.ShouldBe(existingStatus == CommandStatus.PublishFailed ? (int?)null : 2);
        restored.CommittedEventSequence.ShouldBeNull();
        restarted.Publisher.PublishCalls.ShouldBeEmpty();
        await restarted.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
    }

    [Theory]
    [InlineData("domain", false)]
    [InlineData("aggregate", false)]
    [InlineData("domain-and-aggregate", false)]
    [InlineData("domain-case", false)]
    [InlineData("aggregate-case", false)]
    [InlineData("domain", true)]
    [InlineData("aggregate", true)]
    public async Task ReconcileFencedCommandAsync_MismatchedAggregateIdentity_DoesNotObserveOrWriteAdvisoryStatus(
        string mismatch,
        bool hasPendingIntent)
    {
        var state = new FaultInjectingActorStateManager();
        ICommandStatusStore initialStore = hasPendingIntent
            ? Substitute.For<ICommandStatusStore>()
            : new InMemoryCommandStatusStore();
        if (hasPendingIntent)
        {
            initialStore.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
                .Returns(call => call.ArgAt<CommandStatusRecord>(2).Status == CommandStatus.Completed
                    ? Task.FromException(new IOException("status unavailable"))
                    : Task.CompletedTask);
        }

        var original = CreateActor(state, initialStore);
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBe(hasPendingIntent);
        TerminalAdvisoryIntent? pendingIntent = hasPendingIntent
            ? (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)]
            : null;

        CommandEnvelope mismatched = mismatch switch
        {
            "domain" => command with { Domain = "other-domain" },
            "aggregate" => command with { AggregateId = "agg-999" },
            "domain-and-aggregate" => command with { Domain = "other-domain", AggregateId = "agg-999" },
            "domain-case" => command with { Domain = "TEST-DOMAIN" },
            _ => command with { AggregateId = "AGG-001" },
        };

        IConditionalCommandStatusStore statusStore = Substitute.For<IConditionalCommandStatusStore>();
        _ = statusStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CommandStatusObservation.NotFound());
        var captureLogger = new SnapshotCaptureLogger();
        (IdempotencyExecutionContextProtector protector, _) = CreateReconciliationProtector();
        IdempotencyExecutionContext fence = await ProtectForReconciliationAsync(protector, mismatched);
        var restarted = CreateActor(state, statusStore, logger: captureLogger, executionContextProtector: protector);

        IdempotencyCheckResult reconciled = await restarted.Actor.ReconcileFencedCommandAsync(
            new FencedCommandEnvelope(mismatched, fence));

        reconciled.Outcome.ShouldBe(IdempotencyCheckOutcome.ExactTerminalDuplicate);
        _ = await statusStore.DidNotReceive().ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _ = await statusStore.DidNotReceive().TryWriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        await statusStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        if (hasPendingIntent)
        {
            state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)].ShouldBe(pendingIntent);
        }

        string expectedReason = hasPendingIntent ? "Reason=advisory_cached_result_conflict" : "Reason=advisory_actor_identity_mismatch";
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains(expectedReason, StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("causation", false)]
    [InlineData("command-type", false)]
    [InlineData("correlation", false)]
    [InlineData("causation", true)]
    [InlineData("command-type", true)]
    [InlineData("correlation", true)]
    public async Task ReconcileFencedCommandAsync_MismatchedCommandIdentityOrCorrelation_DoesNotRepairStatus(
        string mismatch,
        bool hasPendingIntent)
    {
        var state = new FaultInjectingActorStateManager();
        ICommandStatusStore initialStore = hasPendingIntent
            ? Substitute.For<ICommandStatusStore>()
            : new InMemoryCommandStatusStore();
        if (hasPendingIntent)
        {
            initialStore.WriteStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CommandStatusRecord>(), Arg.Any<CancellationToken>())
                .Returns(call => call.ArgAt<CommandStatusRecord>(2).Status == CommandStatus.Completed
                    ? Task.FromException(new IOException("status unavailable"))
                    : Task.CompletedTask);
        }

        var original = CreateActor(state, initialStore);
        CommandEnvelope command = Command(causationId: "cause-1");
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        TerminalAdvisoryIntent? pendingIntent = hasPendingIntent
            ? (TerminalAdvisoryIntent)state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)]
            : null;

        CommandEnvelope mismatched = mismatch switch
        {
            "causation" => command with { CausationId = "other-cause" },
            "command-type" => command with { CommandType = "OtherCommand" },
            _ => command with { CorrelationId = "other-correlation" },
        };

        IConditionalCommandStatusStore statusStore = Substitute.For<IConditionalCommandStatusStore>();
        _ = statusStore.ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(CommandStatusObservation.NotFound());
        (IdempotencyExecutionContextProtector protector, _) = CreateReconciliationProtector();
        IdempotencyExecutionContext fence = await ProtectForReconciliationAsync(protector, mismatched);
        var restarted = CreateActor(state, statusStore, executionContextProtector: protector);

        IdempotencyCheckResult reconciled = await restarted.Actor.ReconcileFencedCommandAsync(
            new FencedCommandEnvelope(mismatched, fence));

        reconciled.Outcome.ShouldBe(mismatch == "correlation"
            ? IdempotencyCheckOutcome.ExactTerminalDuplicate
            : IdempotencyCheckOutcome.IdentityConflict);
        _ = await statusStore.DidNotReceive().ObserveStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _ = await statusStore.DidNotReceive().TryWriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        await statusStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        if (hasPendingIntent)
        {
            state.CommittedState[TerminalAdvisoryIntent.GetStateKey(command.MessageId)].ShouldBe(pendingIntent);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReconcileFencedCommandAsync_WithConcurrentStatusUpdate_DoesNotClobberRicherTerminalStatus(
        bool seedReceivedPlaceholder)
    {
        var state = new FaultInjectingActorStateManager();
        var original = CreateActor(state, new InMemoryCommandStatusStore());
        CommandEnvelope command = Command();
        (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        state.CommittedState.ContainsKey(TerminalAdvisoryIntent.GetStateKey(command.MessageId)).ShouldBeFalse();

        var backingStore = new InMemoryCommandStatusStore();
        if (seedReceivedPlaceholder)
        {
            await backingStore.WriteStatusAsync(
                command.TenantId,
                command.MessageId,
                new CommandStatusRecord(
                    CommandStatus.Received,
                    DateTimeOffset.UtcNow,
                    command.AggregateId,
                    null,
                    null,
                    null,
                    null,
                    command.MessageId,
                    command.CorrelationId));
        }

        var concurrentCompleted = new CommandStatusRecord(
            CommandStatus.Completed,
            DateTimeOffset.UtcNow,
            command.AggregateId,
            2,
            null,
            null,
            null,
            command.MessageId,
            command.CorrelationId)
        {
            Domain = command.Domain,
            CommittedEventSequence = 2,
        };
        var racingStore = new ConcurrentUpdateStatusStore(
            backingStore,
            async observation =>
            {
                observation.Outcome.ShouldBe(seedReceivedPlaceholder
                    ? CommandStatusObservationOutcome.Found
                    : CommandStatusObservationOutcome.NotFound);
                await backingStore.WriteStatusAsync(command.TenantId, command.MessageId, concurrentCompleted)
                    .ConfigureAwait(false);
            });
        var captureLogger = new SnapshotCaptureLogger();
        (IdempotencyExecutionContextProtector protector, _) = CreateReconciliationProtector();
        IdempotencyExecutionContext fence = await ProtectForReconciliationAsync(protector, command);
        var restarted = CreateActor(state, racingStore, logger: captureLogger, executionContextProtector: protector);

        IdempotencyCheckResult reconciled = await restarted.Actor.ReconcileFencedCommandAsync(
            new FencedCommandEnvelope(command, fence));

        reconciled.Outcome.ShouldBe(IdempotencyCheckOutcome.ExactTerminalDuplicate);
        racingStore.ConditionalWriteCount.ShouldBe(1);
        racingStore.LastConditionalWriteResult.ShouldBe(false);
        racingStore.UnconditionalWriteCount.ShouldBe(0);
        CommandStatusRecord persisted = (await backingStore.ReadStatusAsync(command.TenantId, command.MessageId)).ShouldNotBeNull();
        persisted.ShouldBe(concurrentCompleted);
        persisted.CommittedEventSequence.ShouldBe(2);
        int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
            .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
        diagnostics.Any(index => captureLogger.Messages[index].Contains("Reason=advisory_status_concurrent_update", StringComparison.Ordinal))
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData("dapr-read-failure")]
    [InlineData("non-definitive-store")]
    [InlineData("recoverable-non-terminal")]
    public async Task ReconcileFencedCommandAsync_NonDefinitiveStoreOrNonTerminalOutcome_FailsClosedWithoutWritingStatus(string scenario)
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = Command();
        if (scenario == "recoverable-non-terminal")
        {
            var original = CreateActor(state, new InMemoryCommandStatusStore());
            original.Publisher.SetupFailure("pubsub unavailable");
            _ = await original.Actor.ProcessCommandAsync(command);
        }
        else
        {
            var original = CreateActor(state, new InMemoryCommandStatusStore());
            (await original.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        }

        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                Arg.Any<string>(),
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new DaprException("Dapr state store unavailable"));
        ICommandStatusStore plainStore = Substitute.For<ICommandStatusStore>();
        IConditionalCommandStatusStore conditionalStore = Substitute.For<IConditionalCommandStatusStore>();
        ICommandStatusStore statusStore = scenario switch
        {
            "dapr-read-failure" => new DaprCommandStatusStore(
                daprClient,
                Options.Create(new CommandStatusOptions()),
                NullLogger<DaprCommandStatusStore>.Instance),
            "non-definitive-store" => plainStore,
            _ => conditionalStore,
        };

        var captureLogger = new SnapshotCaptureLogger();
        (IdempotencyExecutionContextProtector protector, _) = CreateReconciliationProtector();
        IdempotencyExecutionContext fence = await ProtectForReconciliationAsync(protector, command);
        var restarted = CreateActor(state, statusStore, logger: captureLogger, executionContextProtector: protector);

        IdempotencyCheckResult reconciled = await restarted.Actor.ReconcileFencedCommandAsync(
            new FencedCommandEnvelope(command, fence));

        reconciled.Outcome.ShouldBe(scenario == "recoverable-non-terminal"
            ? IdempotencyCheckOutcome.RetryableRecoverable
            : IdempotencyCheckOutcome.ExactTerminalDuplicate);
        await daprClient.DidNotReceive().SaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = await daprClient.DidNotReceive().TrySaveStateAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        await plainStore.DidNotReceive().WriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<CancellationToken>());
        _ = await conditionalStore.DidNotReceive().ObserveStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        _ = await conditionalStore.DidNotReceive().TryWriteStatusAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CommandStatusRecord>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        if (scenario != "recoverable-non-terminal")
        {
            string expectedReason = scenario == "dapr-read-failure"
                ? "Reason=advisory_status_read_failed"
                : "Reason=advisory_status_observation_unsupported";
            int[] diagnostics = Enumerable.Range(0, captureLogger.EventIds.Count)
                .Where(index => captureLogger.EventIds[index].Id == 8030).ToArray();
            diagnostics.Any(index => captureLogger.Messages[index].Contains(expectedReason, StringComparison.Ordinal))
                .ShouldBeTrue();
        }
    }
}
