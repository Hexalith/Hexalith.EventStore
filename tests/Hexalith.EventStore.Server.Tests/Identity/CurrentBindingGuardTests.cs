using System.Text;
using System.Text.Json;

using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.Server.Tests.Actors;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Identity;

/// <summary>Ordinary execution cannot substitute for a conditional binding owner.</summary>
public sealed class CurrentBindingGuardTests
{
    private const string Operation = "Hexalith.Parties.Contracts.Commands.RebindHumanActorBinding";
    private const string Receipt = """{"bindingPurpose":"receipt-v1"}""";

    [Fact]
    public async Task DirectIdempotencyCallsRefuseBeforeIntentKeysOrActorAccess()
    {
        var actors = Substitute.For<IActorProxyFactory>();
        var keys = Substitute.For<IIdempotencyDigestKeyProvider>();
        var adapters = Substitute.For<IIdempotencyIntentAdapterRegistry>();
        var coordinator = new IdempotencyAdmissionCoordinator(actors, new IdempotencyKeyProtector(keys), adapters);
        var command = new SubmitCommand("message", "tenant", "party", "party-1", Operation,
            Encoding.UTF8.GetBytes(Receipt), "correlation", "principal", IdempotencyKey: "key");
        var session = new IdempotencyAdmissionSession("actor", 1, IdempotencyAdmissionDecision.Execute);
        var token = TestContext.Current.CancellationToken;

        await Should.ThrowAsync<OwnerCommandRefusedException>(() => coordinator.AdmitAsync(command, token));
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => coordinator.BeginAsync(session, command, token));
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => coordinator.ValidateExecutionCapabilityAsync(session, command, token));
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => coordinator.ValidateExecutionAsync(
            session with { Decision = IdempotencyAdmissionDecision.UnknownProviderOutcome }, command, token));
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => coordinator.CompleteAsync(session, command, new(true), token));

        actors.ReceivedCalls().ShouldBeEmpty();
        keys.ReceivedCalls().ShouldBeEmpty();
        adapters.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("EstablishHumanActorBinding", """{"bindingPurpose":"write-v1"}""")]
    [InlineData(Operation, Receipt)]
    [InlineData("RevokeHumanActorBinding", """{"BindingPurpose":"cleanup-v1"}""")]
    [InlineData(Operation + ", Hexalith.Parties.Contracts", """{"bindingPurpose":"cleanup-receipt-v1"}""")]
    [InlineData(Operation, """{"BINDINGPURPOSE":null}""")]
    [InlineData(Operation, """{"policyId":"party-actor-current-v1","policyId":"other"}""")]
    [InlineData(Operation, """{"bindingPurpose":"future"}""")]
    [InlineData(Operation, "{")]
    [InlineData(Operation, "{}", true)]
    public async Task RefusesBeforeIdempotencyArchiveStatusOrDispatch(string operation, string payload, bool conditions = false)
    {
        var status = Substitute.For<ICommandStatusStore>();
        var archive = Substitute.For<ICommandArchiveStore>();
        var router = Substitute.For<ICommandRouter>();
        var admission = Substitute.For<IIdempotencyAdmissionCoordinator>();
        var handler = new SubmitCommandHandler(status, archive, router, NullLogger<SubmitCommandHandler>.Instance, admission);
        var command = new SubmitCommand("message", "tenant", "party", "party-1", operation,
            Encoding.UTF8.GetBytes(payload), "correlation", "principal",
            conditions ? new() { ["Identity:Current-v1"] = "conditions" } : null, IdempotencyKey: "key");

        var error = await Should.ThrowAsync<OwnerCommandRefusedException>(
            () => handler.Handle(command, TestContext.Current.CancellationToken));

        error.Code.ShouldBe("current_binding_unavailable");
        status.ReceivedCalls().ShouldBeEmpty();
        archive.ReceivedCalls().ShouldBeEmpty();
        router.ReceivedCalls().ShouldBeEmpty();
        admission.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("ProvisionAgentParty")]
    [InlineData("EstablishHumanActorBinding")]
    [InlineData("RebindHumanActorBinding")]
    [InlineData("RevokeHumanActorBinding")]
    [InlineData("ResolvePartyIdentity")]
    [InlineData("ResolveHumanActorBindingAt")]
    public void ExistingContractsStillRequireAdmissionWithoutCurrentMarkers(string operation)
    {
        IdentityOperationCatalog.RequiresAdmission(operation).ShouldBeTrue();
        CurrentBindingGuard.RequiresConditionalOwner(operation, """{"policyId":"history"}"""u8.ToArray(), null)
            .ShouldBeFalse();
    }

    [Theory]
    [InlineData("VerifyPartyCaller")]
    [InlineData("Hexalith.Parties.Contracts.Queries.ResolvePredefinedApprover")]
    public async Task NeverRoutesProtectedReadToProjection(string operation)
    {
        var router = Substitute.For<IQueryRouter>();
        var handler = new SubmitQueryHandler(router, NullLogger<SubmitQueryHandler>.Instance);
        var query = new SubmitQuery("tenant", "party", "party-1", operation, "{}"u8.ToArray(), "correlation", "principal");

        var error = await Should.ThrowAsync<QueryExecutionFailedException>(
            () => handler.Handle(query, TestContext.Current.CancellationToken));

        error.StatusCode.ShouldBe(403);
        router.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task DirectActorAndReceiptReconciliationRefuseBeforeStateOrDomainWork()
    {
        var state = Substitute.For<IActorStateManager>();
        var context = AggregateActorTestHelper.CreateActor(stateManager: state);
        var command = AggregateActorTestHelper.CreateTestEnvelope() with
        {
            CommandType = Operation,
            Payload = Encoding.UTF8.GetBytes(Receipt),
        };
        var fence = new IdempotencyExecutionContext(1, "admission", 1, "version", command.MessageId,
            command.CorrelationId, command.TenantId, command.Domain, command.AggregateId, Operation, "proof");
        var request = new FencedCommandEnvelope(command, fence) { ReceiptOnly = true };
        state.ClearReceivedCalls();

        await Should.ThrowAsync<OwnerCommandRefusedException>(() => context.Actor.ProcessCommandAsync(command));
        await Should.ThrowAsync<OwnerCommandRefusedException>(() => context.Actor.ReconcileFencedCommandAsync(request));

        state.ReceivedCalls().ShouldBeEmpty();
        context.Invoker.ReceivedCalls().ShouldBeEmpty();
        context.StatusStore.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GovernedOwnerRefusesBeforeContractOrStoreAccess(bool lookup)
    {
        var client = Substitute.For<DaprClient>();
        var authority = Substitute.For<IGovernedCommandAuthority>();
        var contract = Substitute.For<IGovernedCommandContract>();
        var owner = new GovernedCommandOwner(client, authority, [contract], TimeProvider.System, new GovernedCommandDomains(["party"]));
        var request = new GovernedCommandRequest(new("message", "tenant", "party", "party-1", Operation,
            JsonSerializer.Deserialize<JsonElement>(Receipt)), "principal", "human", "contract-v1", "operation", 0,
            JsonSerializer.SerializeToElement(new { proof = "proof" }));

        var result = await owner.ExecuteAsync(new(request, "workload"), lookup, static () => true, TestContext.Current.CancellationToken);

        result.Status.ShouldBe(GovernedCommandStatus.Refused);
        result.Receipt.ShouldBeNull();
        contract.ReceivedCalls().ShouldBeEmpty();
        authority.ReceivedCalls().ShouldBeEmpty();
        client.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task OrdinaryBatchContainingSealedTransitionCannotStageEvenItsFirstEvent()
    {
        var state = Substitute.For<IActorStateManager>();
        var protection = Substitute.For<IEventPayloadProtectionService>();
        var positions = Substitute.For<IGlobalPositionAllocator>();
        var persister = new EventPersister(state, NullLogger<EventPersister>.Instance, protection, positions);
        var command = AggregateActorTestHelper.CreateTestEnvelope();
        var identity = new AggregateIdentity(command.TenantId, command.Domain, command.AggregateId);
        var result = DomainResult.Success([
            new SerializedDomainEventPayload("Ordinary", "{}"u8.ToArray(), "json", null, null, null),
            new SerializedDomainEventPayload("Hexalith.Parties.Contracts.Events.CurrentHumanBindingChanged",
                "{}"u8.ToArray(), "json", null, null, null),
        ]);

        var error = await Should.ThrowAsync<InvalidOperationException>(() => persister.PersistEventsAsync(
            identity, "Party", command, result, "v1", TestContext.Current.CancellationToken));

        error.Message.ShouldContain("conditional persistence");
        state.ReceivedCalls().ShouldBeEmpty();
        positions.ReceivedCalls().ShouldBeEmpty();
        protection.ReceivedCalls().ShouldBeEmpty();
    }
}
