using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.PayloadProtection;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Server.Streams;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using EventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

using static Hexalith.EventStore.Server.Tests.Actors.AggregateActorTestHelper;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Verifies that <see cref="AggregateActor"/> settles the shared-projection source write fence
/// only after the actor state batch commits or aborts, using a non-canceled cleanup token.
/// </summary>
public sealed class AggregateActorSharedProjectionSourceFenceTests
{
    /// <summary>
    /// Verifies that on a normal command commit, <see cref="ISharedProjectionSourceWriteFence.CompleteWriteAsync"/>
    /// is invoked only after <c>StateManager.SaveStateAsync</c> durably commits the event batch.
    /// </summary>
    [Fact]
    public async Task ProcessCommandAsync_EnrolledDomain_SettlesWriteIntentOnlyAfterActorBatchCommits()
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = CreateTestEnvelope();
        var timeline = new List<string>();
        string? begunIntentId = null;
        int completeCalls = 0;

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
                timeline.Add("BeginWrite");
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                completeCalls++;
                call.ArgAt<AggregateIdentity>(0).ShouldBe(command.AggregateIdentity);
                call.ArgAt<string>(1).ShouldBe(begunIntentId);
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                state.CommittedState.Values.OfType<EventEnvelope>().Count().ShouldBe(1);
                state.CommittedState[command.AggregateIdentity.MetadataKey]
                    .ShouldBeOfType<AggregateMetadata>()
                    .CurrentSequence.ShouldBe(1);
                timeline.Add("CompleteWrite");
                return Task.CompletedTask;
            });

        // SaveState call 1 is Processing checkpoint; call 2 is the atomic event batch commit.
        state.ActBeforeCall("SaveState", 2, manager =>
        {
            completeCalls.ShouldBe(0);
            manager.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
            timeline.Add("BeforeEventBatchSave");
            return Task.CompletedTask;
        });

        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(
            command,
            TestContext.Current.CancellationToken);

        result.Accepted.ShouldBeTrue();
        timeline.ShouldBe(["BeginWrite", "BeforeEventBatchSave", "CompleteWrite"]);
        await fence.Received(1).BeginWriteAsync(
            command.AggregateIdentity,
            Arg.Is<string>(id => !string.IsNullOrWhiteSpace(id)),
            false,
            Arg.Any<CancellationToken>());
        await fence.Received(1).CompleteWriteAsync(
            command.AggregateIdentity,
            begunIntentId!,
            CancellationToken.None);
    }

    /// <summary>
    /// Verifies that if <c>EnsureExecutionFenceAsync</c> fails after <c>BeginWriteAsync</c>,
    /// the write intent is settled with <see cref="CancellationToken.None"/> and the fence failure is not masked.
    /// </summary>
    /// <param name="completeThrows">Whether <c>CompleteWriteAsync</c> throws during cleanup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessFencedCommandAsync_WhenExecutionFenceFailsAfterBeginWrite_SettlesIntentWithoutMaskingFailure(
        bool completeThrows)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse(
            "2026-10-12T12:00:00Z",
            System.Globalization.CultureInfo.InvariantCulture));
        CommandEnvelope command = CreateTestEnvelope();
        bool authorityValid = true;
        string? begunIntentId = null;

        IIdempotencyAdmissionActor capabilityOwner = Substitute.For<IIdempotencyAdmissionActor>();
        _ = capabilityOwner.ValidateAuthorityAsync(Arg.Any<IdempotencyAdmissionAuthorityRequest>())
            .Returns(_ => authorityValid
                ? Task.CompletedTask
                : Task.FromException(new InvalidOperationException("Execution authority withdrawn after BeginWrite.")));
        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        _ = proxies.CreateActorProxy<IIdempotencyAdmissionActor>(
                Arg.Any<ActorId>(),
                IdempotencyAdmissionActor.ActorTypeName)
            .Returns(capabilityOwner);
        using var keys = new StaticIdempotencyDigestKeyProvider(
            "v1",
            new Dictionary<string, byte[]> { ["v1"] = "0123456789abcdef0123456789abcdef"u8.ToArray() },
            []);
        var protector = new IdempotencyExecutionContextProtector(keys, proxies);
        IdempotencyExecutionContext execution = await protector.ProtectAsync(
            "test-tenant:v1:retained-key-digest",
            7,
            "v1",
            new SubmitCommand(
                command.MessageId,
                command.TenantId,
                command.Domain,
                command.AggregateId,
                command.CommandType,
                command.Payload,
                command.CorrelationId,
                command.UserId),
            TestContext.Current.CancellationToken);

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                authorityValid = false;
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                return completeThrows
                    ? Task.FromException(new TimeoutException("Roster settlement timed out."))
                    : Task.CompletedTask;
            });

        var state = new FaultInjectingActorStateManager();
        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            serviceProvider: services,
            timeProvider: clock,
            executionContextProtector: protector);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessFencedCommandAsync(
            new FencedCommandEnvelope(command, execution));

        result.Accepted.ShouldBeFalse();
        state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
        await fence.Received(1).CompleteWriteAsync(
            command.AggregateIdentity,
            begunIntentId!,
            CancellationToken.None);
        await context.DeadLetterPublisher.Received(1).PublishDeadLetterAsync(
            command.AggregateIdentity,
            Arg.Is<DeadLetterMessage>(msg => msg.ExceptionType == nameof(InvalidOperationException)),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that if <c>CompareCompleteCommandSourceAsync</c> throws after <c>BeginWriteAsync</c>,
    /// the write intent is settled cleanly and the original exception is preserved.
    /// </summary>
    /// <param name="completeThrows">Whether <c>CompleteWriteAsync</c> throws during cleanup.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProcessCommandAsync_WhenCompareCompleteCommandSourceFails_SettlesIntentWithoutMaskingFailure(
        bool completeThrows)
    {
        CommandEnvelope command = CreateTestEnvelope();
        bool authorityCurrent = true;
        string? begunIntentId = null;

        ICompleteCommandSourceAuthority sourceAuthority = Substitute.For<ICompleteCommandSourceAuthority>();
        _ = sourceAuthority.Requires(command.AggregateIdentity).Returns(true);
        _ = sourceAuthority.AuthorizeAsync(command.AggregateIdentity, Arg.Any<CancellationToken>())
            .Returns(_ => authorityCurrent
                ? new CompleteCommandSourceAuthorization(
                    command.AggregateIdentity,
                    "epoch-1",
                    DateTimeOffset.UtcNow.AddMinutes(5))
                : null);

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                authorityCurrent = false;
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                return completeThrows
                    ? Task.FromException(new TimeoutException("Roster settlement timed out."))
                    : Task.CompletedTask;
            });

        var state = new FaultInjectingActorStateManager();
        using ServiceProvider services = new ServiceCollection()
            .AddSingleton(fence)
            .AddSingleton(sourceAuthority)
            .AddSingleton(Options.Create(new SharedProjectionSourceCaptureOptions { EnabledDomains = [command.Domain] }))
            .BuildServiceProvider();
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeCompleteSourceAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object>(),
                Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(),
                Arg.Any<TrustedEffectOrigin?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(
            command,
            TestContext.Current.CancellationToken);

        result.Accepted.ShouldBeFalse();
        state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
        await fence.Received(1).CompleteWriteAsync(
            command.AggregateIdentity,
            begunIntentId!,
            CancellationToken.None);
        await context.DeadLetterPublisher.Received(1).PublishDeadLetterAsync(
            command.AggregateIdentity,
            Arg.Is<DeadLetterMessage>(msg => msg.ExceptionType == nameof(InvalidOperationException)),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that if <c>PersistEventsAsync</c> throws (including with a canceled caller token),
    /// the write intent is settled with <see cref="CancellationToken.None"/> and the original failure is not masked.
    /// </summary>
    /// <param name="cancelToken">Whether the caller's token is canceled during event persistence.</param>
    /// <param name="completeThrows">Whether <c>CompleteWriteAsync</c> throws during cleanup.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ProcessCommandAsync_WhenPersistEventsThrows_SettlesIntentEvenWhenTokenCanceled(
        bool cancelToken,
        bool completeThrows)
    {
        CommandEnvelope command = CreateTestEnvelope();
        using var cts = new CancellationTokenSource();
        string? begunIntentId = null;

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                CancellationToken cleanupToken = call.ArgAt<CancellationToken>(2);
                cleanupToken.ShouldBe(CancellationToken.None);
                cleanupToken.IsCancellationRequested.ShouldBeFalse();
                return completeThrows
                    ? Task.FromException(new TimeoutException("Roster settlement timed out."))
                    : Task.CompletedTask;
            });

        IEventPayloadProtectionService protection = Substitute.For<IEventPayloadProtectionService>();
        _ = protection.ProtectEventPayloadAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<IEventPayload>(),
                Arg.Any<string>(),
                Arg.Any<byte[]>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (cancelToken)
                {
                    cts.Cancel();
                    return Task.FromException<PayloadProtectionResult>(new OperationCanceledException(cts.Token));
                }

                return Task.FromException<PayloadProtectionResult>(new IOException("Payload protection failed."));
            });

        var state = new FaultInjectingActorStateManager();
        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            serviceProvider: services,
            payloadProtectionService: protection);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        if (cancelToken)
        {
            _ = await Should.ThrowAsync<OperationCanceledException>(() =>
                context.Actor.ProcessCommandAsync(command, cts.Token));
        }
        else
        {
            CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command, cts.Token);
            result.Accepted.ShouldBeFalse();
            await context.DeadLetterPublisher.Received(1).PublishDeadLetterAsync(
                command.AggregateIdentity,
                Arg.Is<DeadLetterMessage>(msg => msg.ExceptionType == nameof(IOException)),
                Arg.Any<CancellationToken>());
        }

        state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
        await fence.Received(1).CompleteWriteAsync(
            command.AggregateIdentity,
            begunIntentId!,
            CancellationToken.None);
    }

    /// <summary>
    /// Verifies that if <c>StateManager.SaveStateAsync</c> throws (including when the caller token is canceled),
    /// the write intent is settled with <see cref="CancellationToken.None"/> and the original failure is not masked.
    /// </summary>
    /// <param name="cancelToken">Whether the caller's token is canceled before <c>SaveStateAsync</c> fails.</param>
    /// <param name="completeThrows">Whether <c>CompleteWriteAsync</c> throws during cleanup.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ProcessCommandAsync_WhenSaveStateThrows_SettlesIntentEvenWhenTokenCanceled(
        bool cancelToken,
        bool completeThrows)
    {
        CommandEnvelope command = CreateTestEnvelope();
        using var cts = new CancellationTokenSource();
        string? begunIntentId = null;

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                CancellationToken cleanupToken = call.ArgAt<CancellationToken>(2);
                cleanupToken.ShouldBe(CancellationToken.None);
                cleanupToken.IsCancellationRequested.ShouldBeFalse();
                return completeThrows
                    ? Task.FromException(new TimeoutException("Roster settlement timed out."))
                    : Task.CompletedTask;
            });

        var state = new FaultInjectingActorStateManager();
        if (cancelToken)
        {
            state.FaultOnCall(
                "SaveState",
                2,
                new OperationCanceledException("Caller canceled during SaveState."),
                _ =>
                {
                    cts.Cancel();
                    return Task.CompletedTask;
                });
        }
        else
        {
            state.FaultOnCall("SaveState", 2, new IOException("State store write failed."));
        }

        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        if (cancelToken)
        {
            _ = await Should.ThrowAsync<OperationCanceledException>(() =>
                context.Actor.ProcessCommandAsync(command, cts.Token));
        }
        else
        {
            CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command, cts.Token);
            result.Accepted.ShouldBeFalse();
            await context.DeadLetterPublisher.Received(1).PublishDeadLetterAsync(
                command.AggregateIdentity,
                Arg.Is<DeadLetterMessage>(msg => msg.ExceptionType == nameof(IOException)),
                Arg.Any<CancellationToken>());
        }

        state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
        await fence.Received(1).CompleteWriteAsync(
            command.AggregateIdentity,
            begunIntentId!,
            CancellationToken.None);
    }

    /// <summary>
    /// Verifies that if <see cref="ISharedProjectionSourceWriteFence.CompleteWriteAsync"/> throws after
    /// <c>StateManager.SaveStateAsync</c> has already committed, the committed command is not rejected or
    /// dead-lettered and proceeds to publish its committed events.
    /// </summary>
    [Fact]
    public async Task ProcessCommandAsync_WhenCompleteWriteThrowsAfterCommit_PreservesCommittedEventsAndCompletesCommand()
    {
        CommandEnvelope command = CreateTestEnvelope();
        var state = new FaultInjectingActorStateManager();
        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Transient roster settlement failure.")));

        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(
            command,
            TestContext.Current.CancellationToken);

        result.Accepted.ShouldBeTrue();
        result.EventCount.ShouldBe(1);
        state.CommittedState.Values.OfType<EventEnvelope>().Count().ShouldBe(1);
        _ = await context.EventPublisher.Received(1).PublishEventsAsync(
            command.AggregateIdentity,
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            command.CorrelationId,
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>());
        _ = await context.DeadLetterPublisher.DidNotReceiveWithAnyArgs().PublishDeadLetterAsync(
            default!,
            default!,
            default);
        context.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Is<EventId>(id => id.Id == 2034),
            Arg.Any<object>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    /// <summary>
    /// Verifies that on a retryable persistence conflict during <c>SaveStateAsync</c>, the failed attempt's
    /// write intent is settled before retrying, and the retry settles only after the second batch commits.
    /// </summary>
    [Fact]
    public async Task ProcessCommandAsync_WhenSaveStateRetriesAfterPersistenceConflict_SettlesEachAttemptAfterResolution()
    {
        CommandEnvelope command = CreateTestEnvelope();
        var state = new FaultInjectingActorStateManager();
        var timeline = new List<string>();
        int beginCount = 0;
        int completeCount = 0;

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                beginCount++;
                timeline.Add($"BeginWrite:{beginCount}");
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                completeCount++;
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                if (completeCount == 1)
                {
                    state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
                }
                else
                {
                    state.CommittedState.Values.OfType<EventEnvelope>().Count().ShouldBe(1);
                }

                timeline.Add($"CompleteWrite:{completeCount}");
                return Task.CompletedTask;
            });

        // SaveState call 1 = Processing checkpoint, call 2 = first event-batch attempt (conflict), call 3 = retry commit.
        state.FaultOnCall("SaveState", 2, new IOException("serialization conflict (SQLSTATE 40001)"));
        state.ActBeforeCall("SaveState", 3, manager =>
        {
            completeCount.ShouldBe(1);
            manager.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
            timeline.Add("BeforeRetryEventBatchSave");
            return Task.CompletedTask;
        });

        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(
            command,
            TestContext.Current.CancellationToken);

        result.Accepted.ShouldBeTrue();
        state.CommittedState.Values.OfType<EventEnvelope>().Count().ShouldBe(1);
        timeline.ShouldBe([
            "BeginWrite:1",
            "CompleteWrite:1",
            "BeginWrite:2",
            "BeforeRetryEventBatchSave",
            "CompleteWrite:2",
        ]);
    }

    /// <summary>
    /// Verifies that if <see cref="ISharedProjectionSourceWriteFence.BeginWriteAsync"/> throws,
    /// <see cref="ISharedProjectionSourceWriteFence.CompleteWriteAsync"/> is not called and no events commit.
    /// </summary>
    [Fact]
    public async Task ProcessCommandAsync_WhenBeginWriteThrows_DoesNotCallCompleteWrite()
    {
        CommandEnvelope command = CreateTestEnvelope();
        var state = new FaultInjectingActorStateManager();
        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Shared projection source roster rejected this write.")));

        using ServiceProvider services = CreateServices(fence, command.Domain);
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(
            command,
            TestContext.Current.CancellationToken);

        result.Accepted.ShouldBeFalse();
        state.CommittedState.Values.OfType<EventEnvelope>().ShouldBeEmpty();
        await fence.Received(1).BeginWriteAsync(
            command.AggregateIdentity,
            Arg.Any<string>(),
            false,
            Arg.Any<CancellationToken>());
        await fence.DidNotReceiveWithAnyArgs().CompleteWriteAsync(default!, default!, default);
    }

    /// <summary>
    /// Verifies that when <see cref="SharedProjectionSourceCaptureOptions"/> does not include the command's
    /// domain, neither <c>BeginWriteAsync</c> nor <c>CompleteWriteAsync</c> is called.
    /// </summary>
    [Fact]
    public async Task ProcessCommandAsync_WhenDomainNotEnrolled_DoesNotInvokeSourceWriteFence()
    {
        CommandEnvelope command = CreateTestEnvelope();
        var state = new FaultInjectingActorStateManager();
        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();

        using ServiceProvider services = CreateServices(fence, "other-domain");
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services);
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(
            command,
            TestContext.Current.CancellationToken);

        result.Accepted.ShouldBeTrue();
        state.CommittedState.Values.OfType<EventEnvelope>().Count().ShouldBe(1);
        await fence.DidNotReceiveWithAnyArgs().BeginWriteAsync(default!, default!, default, default);
        await fence.DidNotReceiveWithAnyArgs().CompleteWriteAsync(default!, default!, default);
    }

    private static ServiceProvider CreateServices(ISharedProjectionSourceWriteFence fence, string enabledDomain)
        => new ServiceCollection()
            .AddSingleton(fence)
            .AddSingleton(Options.Create(new SharedProjectionSourceCaptureOptions
            {
                EnabledDomains = [enabledDomain],
            }))
            .BuildServiceProvider();
}
