using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Testing.Builders;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Commands;

/// <summary>Stored-end-state verification over the real PostgreSQL transactional component.</summary>
[Collection("PathC1PostgresqlLive")]
[Trait("Category", "LiveSidecar")]
public sealed class GovernedCommandOwnerLiveTests(PathC1PostgresqlLiveFixture fixture)
{
    [Fact]
    public async Task LifetimeReceiptAuditOutboxAndStreamCommitTogetherAndSurviveRestart()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var installation = await fixture.ProvisionGovernedAsync(token);
        var first = Request(installation, "counter-1", "key-one", 0);
        var owner = Owner;
        (await RunAsync(owner, first, token, lookup: true)).Status.ShouldBe(GovernedCommandStatus.NotFound);
        var initial = (await RunAsync(owner, first, token)).Receipt.ShouldNotBeNull();
        initial.DomainRevision.ShouldBe(3);
        initial.LastEventSequence.ShouldBe(2);
        initial.AuditSequence.ShouldBe(1);
        fixture.EventPublisher.GetEventsForTopic(Identity(first).PubSubTopic).ShouldBeEmpty();

        var second = Request(installation, "counter-1", "key-two", 3);
        var newer = (await RunAsync(owner, second, token)).Receipt.ShouldNotBeNull();
        newer.DomainRevision.ShouldBe(6);
        newer.LastEventSequence.ShouldBe(4);
        newer.AuditSequence.ShouldBe(2);

        var storedFirst = await RecordAsync(installation, first, token);
        var storedSecond = await RecordAsync(installation, second, token);
        storedSecond.Audit.PreviousDigest.ShouldBe(storedFirst.Receipt.AuditDigest);
        storedFirst.Audit.Origin.ShouldBe("owner-workload");
        storedFirst.Metadata.ShouldNotBeNull()["origin-note"].ShouldBe("first-provenance");
        storedFirst.Evidence.GetProperty("caseId").GetString().ShouldBe("case-live-a13");
        string ciphertext = await fixture.ExecuteGovernedSqlAsync(
            $"SELECT value::text FROM public.governed_state WHERE key = '{await PhysicalRecordAsync(installation, first, token)}';");
        ciphertext.ShouldNotBeNullOrWhiteSpace();
        ciphertext.ShouldNotContain("first-provenance");
        ciphertext.ShouldNotContain("case-live-a13");
        ciphertext.ShouldNotContain(first.OperationKey);
        (await fixture.ExecuteGovernedSqlAsync(
            $"SELECT expiredate IS NULL FROM public.governed_state WHERE key = '{await PhysicalRecordAsync(installation, first, token)}';")).ShouldBe("t");

        await fixture.RestartHostAndSidecarAsync();
        owner = Owner;
        var reissued = first with { Command = first.Command with { MessageId = "new-message", CorrelationId = "new-correlation",
            Extensions = new() { ["origin-note"] = "new-provenance" } } };
        var replay = (await RunAsync(owner, reissued, token, lookup: true, origin: "rotated-owner-workload")).Receipt.ShouldNotBeNull();
        JsonSerializer.Serialize(replay).ShouldBe(JsonSerializer.Serialize(initial));
        (await owner.ReadStreamAsync(Identity(first), token)).Select(item => item.SequenceNumber).ShouldBe(new long[] { 1, 2, 3, 4 });
        IAggregateActor actor = fixture.CreateAggregateActorProxy(Identity(first));
        (await actor.GetCurrentSequenceAsync()).ShouldBe(4);
        (await actor.GetEventsAsync(2)).Length.ShouldBe(2);

        // A raw legacy actor call cannot append to the opt-in aggregate or create its old actor state.
        await Should.ThrowAsync<Exception>(() => actor.ProcessCommandAsync(new CommandEnvelopeBuilder()
            .WithTenantId(first.Command.Tenant).WithDomain(first.Command.Domain).WithAggregateId(first.Command.AggregateId)
            .WithCommandType(first.Command.CommandType).Build()));
        (await fixture.TryReadActorMetadataAsync(Identity(first))).ShouldBeNull();

        fixture.EventPublisher.SetupFailure();
        await owner.DrainAsync(installation.Tenant, fixture.EventPublisher, token);
        fixture.EventPublisher.GetEventsForTopic(Identity(first).PubSubTopic).ShouldBeEmpty();
        fixture.EventPublisher.Reset();
        await owner.DrainAsync(installation.Tenant, fixture.EventPublisher, token);
        await owner.DrainAsync(installation.Tenant, fixture.EventPublisher, token);
        await owner.DrainAsync(installation.Tenant, fixture.EventPublisher, token);
        fixture.EventPublisher.GetEventsForTopic(Identity(first).PubSubTopic).Count.ShouldBe(4);

        (await owner.EraseAsync(Identity(first), "exact-erasure-approval", token)).ShouldBeFalse();
        fixture.GovernedAuthority.ErasureApproved = true;
        (await owner.EraseAsync(Identity(first), "exact-erasure-approval", token)).ShouldBeTrue();
        (await owner.ReadStreamAsync(Identity(first), token)).ShouldBeEmpty();
        (await RunAsync(owner, first, token, lookup: true)).Status.ShouldBe(GovernedCommandStatus.NotFound);
        (await RunAsync(owner, first, token)).Status.ShouldBe(GovernedCommandStatus.NotFound);
        (await fixture.ExecuteGovernedSqlAsync(
            $"SELECT value::text FROM public.governed_state WHERE key = '{await PhysicalRecordAsync(installation, first, token)}';"))
            .ShouldBeEmpty();
        fixture.EventPublisher.Reset();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ContestedOperationOrPredecessorHasExactlyOneWinner(bool crossStream)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var installation = await fixture.ProvisionGovernedAsync(token);
        var left = Request(installation, "counter-left", "contested-one", 0);
        var right = Request(installation, crossStream ? "counter-right" : "counter-left",
            crossStream ? "contested-one" : "contested-two", 0);
        var rendezvous = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int ready = 0;
        fixture.GovernedContract.BeforeEvaluate = _ =>
        {
            if (Interlocked.Increment(ref ready) == 2)
                rendezvous.TrySetResult();
            return rendezvous.Task;
        };
        var writerA = Owner;
        var writerB = fixture.CreateGovernedOwner(fixture.Services.GetRequiredService<DaprClient>());
        var results = await Task.WhenAll(RunAsync(writerA, left, token), RunAsync(writerB, right, token));
        results.Select(item => item.Status).Order().ShouldBe(new[] { GovernedCommandStatus.Committed, GovernedCommandStatus.Conflict });
        var winner = results[0].Receipt is not null ? left : right;
        var loser = results[0].Receipt is not null ? right : left;
        (await writerA.ReadStreamAsync(Identity(winner), token)).Length.ShouldBe(2);
        (await RecordAsync(installation, winner, token)).Audit.Sequence.ShouldBe(1);
        if (crossStream)
            (await writerA.ReadStreamAsync(Identity(loser), token)).ShouldBeEmpty();
        (await RunAsync(writerB, loser, token, lookup: true)).Status
            .ShouldBe(crossStream ? GovernedCommandStatus.Conflict : GovernedCommandStatus.NotFound);
        fixture.GovernedContract.BeforeEvaluate = null;
    }

    [Fact]
    public async Task MissingAuthorityAndRejectedProviderTransactionDoNotLeavePartialWrites()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var installation = await fixture.ProvisionGovernedAsync(token);
        var request = Request(installation, "counter-fail", "forbidden-key", 0);
        var owner = Owner;
        var invalid = request with { Evidence = JsonSerializer.SerializeToElement(new { }) };
        (await RunAsync(owner, invalid, token)).Status.ShouldBe(GovernedCommandStatus.Refused);
        var forgedOrigin = request with { Command = request.Command with
        {
            Extensions = new() { [EventStoreGatewayVerifiedOrigin.ExtensionKey] = "forged-workload" },
        } };
        (await RunAsync(owner, forgedOrigin, token)).Status.ShouldBe(GovernedCommandStatus.Refused);
        fixture.GovernedAuthority.DeniedPhase = GovernedCommandPhase.Commit;
        (await RunAsync(owner, request, token)).Status.ShouldBe(GovernedCommandStatus.Refused);
        fixture.GovernedAuthority.DeniedPhase = null;
        fixture.GovernedAuthority.Installation = installation with { Fence = "stale-owner-fence" };
        (await RunAsync(owner, request, token)).Status.ShouldBe(GovernedCommandStatus.Refused);
        fixture.GovernedAuthority.Installation = installation with { Component = "statestore" };
        (await RunAsync(owner, request, token)).Status.ShouldBe(GovernedCommandStatus.Refused);
        fixture.GovernedAuthority.Installation = installation;

        string physical = await PhysicalRecordAsync(installation, request, token);
        string initialAnchorEtag = await AnchorEtagAsync(installation);
        _ = await fixture.ExecuteGovernedSqlAsync(
            $"ALTER TABLE public.governed_state ADD CONSTRAINT a13_abort_record CHECK (key <> '{physical}');");
        try
        {
            (await RunAsync(owner, request, token)).Status.ShouldBe(GovernedCommandStatus.Unknown);
            (await RunAsync(owner, request, token, lookup: true)).Status.ShouldBe(GovernedCommandStatus.NotFound);
            (await owner.ReadStreamAsync(Identity(request), token)).ShouldBeEmpty();
            (await AnchorEtagAsync(installation)).ShouldBe(initialAnchorEtag);
            fixture.EventPublisher.GetEventsForTopic(Identity(request).PubSubTopic).ShouldBeEmpty();
        }
        finally
        {
            _ = await fixture.ExecuteGovernedSqlAsync("ALTER TABLE public.governed_state DROP CONSTRAINT a13_abort_record;");
        }

        (await RunAsync(owner, request, token)).Status.ShouldBe(GovernedCommandStatus.Committed);
        fixture.GovernedAuthority.DeniedPhase = GovernedCommandPhase.Receipt;
        var unauthorized = await RunAsync(owner, request, token, lookup: true);
        unauthorized.Status.ShouldBe(GovernedCommandStatus.Refused);
        unauthorized.Receipt.ShouldBeNull();
        (await owner.ReadStreamAsync(Identity(request), token)).Length.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LostAcknowledgementCannotCauseAnotherAppend(bool blockReconciliation)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var installation = await fixture.ProvisionGovernedAsync(token);
        var request = Request(installation, "counter-lost-ack", "lost-ack", 0);
        var owner = Owner;
        string operation = await OperationAsync(installation, request, token);
        string index = DaprGovernedCommandStore.Address(installation, operation);
        string record = DaprGovernedCommandStore.Address(installation, "record/" + operation);
        fixture.WireFaultProxy.Reset();
        fixture.WireFaultProxy.ArmGovernedCommitAckDrop(record, index, blockReconciliation);
        try
        {
            var result = await RunAsync(owner, request, token);
            result.Status.ShouldBe(blockReconciliation ? GovernedCommandStatus.Unknown : GovernedCommandStatus.Committed);
        }
        finally
        {
            fixture.WireFaultProxy.Disarm();
        }
        fixture.WireFaultProxy.CommitAckDropsInjected.ShouldBe(1);
        if (blockReconciliation)
            fixture.WireFaultProxy.ReadbackDropsInjected.ShouldBeGreaterThanOrEqualTo(1);

        var lookup = await RunAsync(owner, request, token, lookup: true);
        lookup.Status.ShouldBe(GovernedCommandStatus.Committed);
        (await RunAsync(owner, request, token)).Status.ShouldBe(GovernedCommandStatus.Committed);
        (await owner.ReadStreamAsync(Identity(request), token)).Length.ShouldBe(2);
        (await RecordAsync(installation, request, token)).Audit.Sequence.ShouldBe(1);
        fixture.WireFaultProxy.Reset();
    }

    private GovernedCommandOwner Owner => fixture.Services.GetRequiredService<GovernedCommandOwner>();

    private static Task<GovernedCommandResponse> RunAsync(GovernedCommandOwner owner, GovernedCommandRequest request,
        CancellationToken token, bool lookup = false, string origin = "owner-workload")
        => owner.ExecuteAsync(new(request, origin), lookup, static () => true, token);

    private GovernedCommandRequest Request(GovernedCommandInstallation installation, string id, string operation, long revision)
        => new(new("message-" + operation, installation.Tenant, fixture.GovernedContract.Domain, id, fixture.GovernedContract.CommandType,
                JsonSerializer.SerializeToElement(new { amount = 2 }), "correlation-" + operation, new() { ["origin-note"] = "first-provenance" }),
            "operator-1", "human", fixture.GovernedContract.Id, operation, revision,
            JsonSerializer.SerializeToElement(new { caseId = "case-live-a13" }));

    private static AggregateIdentity Identity(GovernedCommandRequest request)
        => new(request.Command.Tenant, request.Command.Domain, request.Command.AggregateId);

    private async Task<string> OperationAsync(GovernedCommandInstallation installation, GovernedCommandRequest request,
        CancellationToken token)
    {
        byte[] key = await fixture.GovernedAuthority.RentIndexKeyAsync(installation, token);
        try
        {
            return "operation/" + GovernedRecordCodec.Index(key, "operation", installation.Tenant, request.Contract, request.OperationKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private async Task<GovernedCommitRecord> RecordAsync(GovernedCommandInstallation installation, GovernedCommandRequest request,
        CancellationToken token)
    {
        string address = "record/" + await OperationAsync(installation, request, token);
        byte[] key = await fixture.GovernedAuthority.RentProtectionKeyAsync(installation, token);
        try
        {
            var store = new DaprGovernedCommandStore(fixture.Services.GetRequiredService<DaprClient>());
            byte[] encrypted = (await store.ReadAsync<byte[]>(installation, address, token)).Value.ShouldNotBeNull();
            return GovernedRecordCodec.Open(encrypted, key, installation, address);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private async Task<string> PhysicalRecordAsync(GovernedCommandInstallation installation, GovernedCommandRequest request,
        CancellationToken token)
        => installation.SidecarAppId + "||" + DaprGovernedCommandStore.Address(installation,
            "record/" + await OperationAsync(installation, request, token));

    private Task<string> AnchorEtagAsync(GovernedCommandInstallation installation)
        => fixture.ExecuteGovernedSqlAsync($"SELECT xmin::text FROM public.governed_state WHERE key = '{installation.SidecarAppId}||{DaprGovernedCommandStore.Address(installation, "owner-fence")}';");
}
