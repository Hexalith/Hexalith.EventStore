using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Shouldly;

using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Events;

/// <summary>Persisted Redis proof for synthetic target receipts.</summary>
[Collection("DaprTestContainer")]
[Trait("Category", "LiveSidecar")]
public sealed class TrustedEffectPersistenceTests(DaprTestContainerFixture fixture)
{
    /// <summary>Receipt and first event survive an actor turn and stop duplicate target handling.</summary>
    [Fact]
    public async Task EffectReceiptAndEventPersistTogether()
    {
        fixture.SetupCounterDomain();
        string targetId = "trusted-effect-" + Guid.NewGuid().ToString("N");
        var identity = new EffectIdentity(
            "tenant-a", "counter", "source-1", 1,
            EffectKindCatalog.ChildCompletionResume, "counter", targetId, 0);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        var submission = new TrustedEffectSubmission(identity, "IncrementCounter", [123, 125], messageId, messageId);
        var context = new TrustedEffectContext("synthetic-test", "synthetic-integration", "source-cause", "fixture-only");
        var aggregate = new AggregateIdentity(identity.Tenant, identity.TargetDomain, identity.TargetAggregate);
        var factory = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint });
        IAggregateActor actor = factory.CreateActorProxy<IAggregateActor>(
            new ActorId(aggregate.ActorId), fixture.AggregateActorTypeName);
        fixture.ThrowIfHostStopped();
        var admission = new TrustedEffectAdmission(submission, context, "SYNTHETIC-INTENT-V1");
        string proof = await fixture.Services.GetRequiredService<ITrustedEffectGatewayProof>()
            .SignAsync(admission);

        _ = await Should.ThrowAsync<Exception>(
            () => actor.ProcessTrustedEffectAsync(submission, context, "forged-proof"));

        TrustedEffectResult first = await actor.ProcessTrustedEffectAsync(submission, context, proof);
        TrustedEffectResult replay = await actor.ProcessTrustedEffectAsync(submission, context, proof);

        first.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        first.Replayed.ShouldBeFalse();
        replay.Replayed.ShouldBeTrue();
        string receiptJson = await fixture.GetActorStateJsonAsync(
            fixture.AggregateActorTypeName,
            aggregate.ActorId,
            "effect_receipt_" + first.EffectId);
        using JsonDocument receipt = JsonDocument.Parse(receiptJson);
        JsonElement root = receipt.RootElement;
        (root.TryGetProperty("EffectId", out JsonElement effectId)
            ? effectId.GetString()
            : root.GetProperty("effectId").GetString()).ShouldBe(first.EffectId);
        (root.TryGetProperty("SemanticDigest", out JsonElement semanticDigest)
            ? semanticDigest.GetString()
            : root.GetProperty("semanticDigest").GetString()).ShouldBe("SYNTHETIC-INTENT-V1");
        (await actor.GetCurrentSequenceAsync()).ShouldBe(1);
        _ = await fixture.GetActorStateJsonAsync(
            fixture.AggregateActorTypeName,
            aggregate.ActorId,
            aggregate.EventStreamKeyPrefix + "1");
    }

    /// <summary>Qualifies Registry admission and conflicts over the persisted SDK actor path.</summary>
    [Fact]
    public async Task RegistryCreationAndConflictEvidenceSurvivesRestart()
    {
        await fixture.ConfigureRegistryEffectsAsync(enabled: true);
        try
        {
            await RunRegistryMatrixAsync();
        }
        finally
        {
            await fixture.ConfigureRegistryEffectsAsync(enabled: false);
        }
    }

    /// <summary>Locks the synthetic owner adapter's version-one semantic and byte vectors.</summary>
    [Fact]
    public void RegistryFixtureGoldenVectors()
    {
        var identity = new EffectIdentity("tenant-a", "work-tree", "registry", 42, EffectKindCatalog.Registry, "work", "child-1", 0);
        const string raw = """{"coordinates":{"Tenant":"tenant-a","Parent":"parent-1","Child":"child-1","ReservationId":"reservation-1","FencingToken":7,"ReservedPayloadDigest":"4H661RF4H52B43QJ43BFBPSY5AJG6728Q6T79F53H4GD1DAHRJSG"},"childPayload":"prepare child"}""";
        byte[] bytes = Encoding.UTF8.GetBytes(raw);
        string key = EffectIdentityCodec.ComputeMessageId(identity);
        key.ShouldBe("wrk-ZKR60YKPZEHS0V85HQ50GDD2Y2C9Y9TD0JFR2VNHE0JGBY8QYKYG");
        var submission = new TrustedEffectSubmission(identity, "CreateWorkItem", bytes, key, key);

        LiveRegistryIntentAdapter.ComputeDigest(submission).ShouldBe("ZPXWA6SYDX1K9A4R007STZADBAC4Z2FE0MNPCY1PAN4WZBFC0BZ0");
        EffectIdentityCodec.RenderDigest(SHA256.HashData(bytes)).ShouldBe("6KNXY8J49JSXCTTN4FFJ5KN19NZBWK4VGR54JQRGW2N1W9H8ZM50");
        new LiveRegistryCreationEvidenceAdapter().ReadCommand(bytes)!.ReservedPayloadDigest
            .ShouldBe("4H661RF4H52B43QJ43BFBPSY5AJG6728Q6T79F53H4GD1DAHRJSG");
    }

    /// <summary>Checks signed admission for every Works leg and drains past a missing parent across a restart.</summary>
    [Fact]
    public async Task RegistryWireContractsAndMissingParentRecovery()
    {
        await fixture.ConfigureRegistryEffectsAsync(enabled: true, useRegistryVectors: true);
        try
        {
            ITrustedEffectAdmissionPolicy policy = fixture.Services.GetRequiredService<ITrustedEffectAdmissionPolicy>();
            RegistryContractVector.All.Select(vector => vector.CommandType).Distinct(StringComparer.Ordinal).Count().ShouldBe(7);
            foreach (RegistryContractVector vector in RegistryContractVector.All)
            {
                EffectIdentity identity = vector.Identity;
                identity.EffectKind.ShouldBe(EffectKindCatalog.Registry);
                identity.Ordinal.ShouldBe(EffectKindCatalog.PrimaryTargetOrdinal);
                EffectIdentityCodec.ComputeMessageId(identity).ShouldBe(vector.MessageId);
                byte[] payload = Encoding.UTF8.GetBytes(vector.Payload);
                EffectIdentityCodec.RenderDigest(SHA256.HashData(payload)).ShouldBe(vector.PayloadDigest);
                var submission = new TrustedEffectSubmission(identity, vector.CommandType, payload, vector.MessageId, vector.MessageId);
                const string cause = "committed-message";
                string token = fixture.SignRegistryDelegation(submission, cause, "works", vector.Purpose);
                var context = new TrustedEffectContext("works", vector.Purpose, cause, token);
                (await policy.PrepareAsync(submission, context)).SemanticDigest.ShouldBe(vector.SemanticDigest);

                // Re-key the altered occurrence. The signature must still bind the primary ordinal.
                EffectIdentity changed = identity with { Ordinal = 1 };
                string key = EffectIdentityCodec.ComputeMessageId(changed);
                await Should.ThrowAsync<InvalidOperationException>(() => policy.PrepareAsync(
                    submission with { Identity = changed, MessageId = key, IdempotencyKey = key }, context));
                string otherPurpose = vector.CommandType == "AdmitChild" ? "works.registry-conflict" : "works.registry-admit";
                string otherToken = fixture.SignRegistryDelegation(submission, cause, "works", otherPurpose);
                await Should.ThrowAsync<InvalidOperationException>(() => policy.PrepareAsync(
                    submission, new TrustedEffectContext("works", otherPurpose, cause, otherToken)));
            }

            await VerifyMissingParentDrainAsync();
        }
        finally
        {
            await fixture.ConfigureRegistryEffectsAsync(enabled: false);
        }
    }

    private sealed record ParentMissing : Hexalith.EventStore.Contracts.Events.IRejectionEvent;

    private async Task VerifyMissingParentDrainAsync()
    {
        RegistryContractVector admit = RegistryContractVector.All.Single(v => v.CommandType == "AdmitChild");
        var source = new AggregateIdentity(admit.Identity.Tenant, "work-tree", "registry");
        string missing = "missing-" + Guid.NewGuid().ToString("N");
        string existing = "existing-" + Guid.NewGuid().ToString("N");
        var parent = new AggregateIdentity(source.TenantId, "work", existing);
        await AppendFactAsync(parent, "WorkItemCreated", "{}"u8.ToArray());
        fixture.DomainServiceInvoker.SetupHandler("AdmitChild", (_, state) => Task.FromResult(state is null
            ? DomainResult.Rejection([new ParentMissing()])
            : DomainResult.Success([new LiveRegistryProofEvent("ChildAdmitted", "{}"u8.ToArray())])));

        async Task<(TrustedEffectSubmission Submission, string Cause)> RequestAsync(string target)
        {
            JsonNode request = JsonNode.Parse(admit.Payload)!;
            request["RequestId"] = "request-" + target;
            request["Request"]!["Parent"]!["Value"] = target;
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(request);
            (long sequence, string cause) = await AppendFactAsync(source, "ChildRequested", payload);
            EffectIdentity identity = admit.Identity with { TargetAggregate = target, SourceEnvelopeSequence = sequence };
            string key = EffectIdentityCodec.ComputeMessageId(identity);
            return (new TrustedEffectSubmission(identity, admit.CommandType, payload, key, key), cause);
        }

        (TrustedEffectSubmission first, string cause) = await RequestAsync(missing);
        (TrustedEffectSubmission second, string nextCause) = await RequestAsync(existing);
        second.Identity.SourceEnvelopeSequence.ShouldBe(first.Identity.SourceEnvelopeSequence + 1);
        TrustedEffectResult rejection = Result(await SubmitAsync(first, cause, "works", admit.Purpose));
        rejection.Disposition.ShouldBe(TrustedEffectDisposition.Rejection);
        rejection.Replayed.ShouldBeFalse();
        AggregateIdentity absent = Target(first.Identity);
        string[] keys = ["effect_receipt_" + rejection.EffectId, absent.EventStreamKeyPrefix + "1", absent.MetadataKey];
        string[] committed = await ReadStateAsync(absent, keys);
        EffectReceipt receipt = JsonSerializer.Deserialize<EffectReceipt>(committed[0], JsonSerializerOptions.Web).ShouldNotBeNull();
        receipt.Identity.ShouldBe(first.Identity);
        receipt.Workload.ShouldBe("works");
        receipt.EffectId.ShouldBe(EffectIdentityCodec.ComputeEffectId(first.Identity));
        receipt.Disposition.ShouldBe(TrustedEffectDisposition.Rejection);
        receipt.Purpose.ShouldBe(admit.Purpose);
        receipt.CausationId.ShouldBe(cause);
        receipt.SemanticDigest.ShouldBe(LiveRegistryIntentAdapter.ComputeDigest(first, admit));
        (await Actor(absent).ReadEventsRangeAsync(0, 1, 1)).ShouldHaveSingleItem().EventTypeName.ShouldEndWith(nameof(ParentMissing));

        await fixture.RestartHostAndSidecarAsync();
        AssertReplay(Result(await SubmitAsync(first, cause, "works", admit.Purpose)), TrustedEffectDisposition.Rejection);
        TrustedEffectResult next = Result(await SubmitAsync(second, nextCause, "works", admit.Purpose));
        next.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        next.Replayed.ShouldBeFalse();
        AssertReplay(Result(await SubmitAsync(second, nextCause, "works", admit.Purpose)), TrustedEffectDisposition.Success);
        (await Actor(parent).GetCurrentSequenceAsync()).ShouldBe(2);
        (await Actor(parent).ReadEventsRangeAsync(1, 2, 1)).ShouldHaveSingleItem().EventTypeName.ShouldBe("ChildAdmitted");
        (await Actor(absent).GetCurrentSequenceAsync()).ShouldBe(1);
        (await ReadStateAsync(absent, keys)).ShouldBe(committed);
        foreach (string target in new[] { missing, existing })
        {
            fixture.DomainServiceInvoker.Invocations.Count(command => command.CommandType == "AdmitChild"
                && command.AggregateId == target).ShouldBe(1);
        }
    }

    private async Task RunRegistryMatrixAsync()
    {
        string prefix = "registry-" + Guid.NewGuid().ToString("N");
        const string payload = "reserved child body";
        var source = new AggregateIdentity("tenant-a", "work-tree", "registry");
        var fields = new RegistryChildCreation(source.TenantId, "parent", prefix, "reservation", 1,
            LiveRegistryCreationEvidenceAdapter.Digest(payload));

        fixture.DomainServiceInvoker.SetupHandler("CreateWorkItem", (command, _) =>
            Task.FromResult(command.AggregateId switch
            {
                var id when id.EndsWith("-noop", StringComparison.Ordinal) => DomainResult.NoOp(),
                var id when id.EndsWith("-reject", StringComparison.Ordinal) =>
                    DomainResult.Rejection([new Hexalith.EventStore.Sample.Counter.Events.CounterCannotGoNegative()]),
                _ => DomainResult.Success([new LiveRegistryProofEvent("WorkItemCreated", command.Payload)]),
            }));

        (EffectIdentity reserved, string reservedCause) = await AppendRegistryAsync(source, fields, "EdgeReserved");
        TrustedEffectSubmission reservedOnly = Submission(reserved, fields, payload);
        await AssertDeniedAsync(reservedOnly, reservedCause);

        (EffectIdentity authorized, string cause) = await AppendRegistryAsync(source, fields, "ChildCreateAuthorized");
        TrustedEffectSubmission original = Submission(authorized, fields, payload);
        foreach (int adapterCount in new[] { 0, 2 })
        {
            await fixture.ConfigureRegistryEffectsAsync(enabled: true, adapterCount: adapterCount);
            (await SubmitAsync(original, cause)).ShouldBeOfType<StatusCodeResult>()
                .StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
            await AssertNoChildEventsAsync(authorized, expectReceipt: false);
        }

        await fixture.ConfigureRegistryEffectsAsync(enabled: true);
        (await SubmitAsync(original, cause, workload: "wrong-workload")).ShouldBeOfType<ForbidResult>();
        (await SubmitAsync(original, cause, purpose: "wrong-purpose")).ShouldBeOfType<ForbidResult>();
        (await SubmitAsync(original, cause, token: "missing-delegation")).ShouldBeOfType<ForbidResult>();

        string token = fixture.SignRegistryDelegation(original, cause, DaprTestContainerFixture.RegistryWorkload,
            TrustedRegistryCreationPolicy.Purpose);
        var context = new TrustedEffectContext(DaprTestContainerFixture.RegistryWorkload,
            TrustedRegistryCreationPolicy.Purpose, cause, token);
        await Should.ThrowAsync<Exception>(() => Actor(Target(authorized)).ProcessTrustedEffectAsync(original, context, string.Empty));
        await AssertNoChildEventsAsync(authorized, expectReceipt: false);

        Func<RegistryChildCreation, RegistryChildCreation>[] mismatches =
        [
            value => value with { Tenant = "tenant-b" },
            value => value with { Parent = "other-parent" },
            value => value with { Child = "other-child" },
            value => value with { ReservationId = "other-reservation" },
            value => value with { FencingToken = 2 },
            value => value with { ReservedPayloadDigest = LiveRegistryCreationEvidenceAdapter.Digest("different child body") },
        ];
        for (int i = 0; i < mismatches.Length; i++)
        {
            var mismatchFields = fields with { Child = prefix + "-mismatch-" + i };
            (EffectIdentity attempt, string attemptCause) = await AppendRegistryAsync(source, mismatchFields, "ChildCreateAuthorized");
            await AssertDeniedAsync(Submission(attempt, mismatches[i](mismatchFields), payload), attemptCause);
        }

        var digestFields = fields with { Child = prefix + "-valid-digest-mismatch" };
        (EffectIdentity digestIdentity, string digestCause) = await AppendRegistryAsync(source, digestFields, "ChildCreateAuthorized");
        const string differentPayload = "different child body";
        await AssertDeniedAsync(Submission(digestIdentity,
            digestFields with { ReservedPayloadDigest = LiveRegistryCreationEvidenceAdapter.Digest(differentPayload) },
            differentPayload), digestCause);

        // Make the earlier Registry prefix unreadable while retaining the exact source occurrence.
        // Restoring that prefix must let the same receipt miss proceed.
        string? precedingJson = await fixture.ReadRegistryProofStateAsync(source.ActorId, source.EventStreamKeyPrefix + reserved.SourceEnvelopeSequence);
        precedingJson.ShouldNotBeNull();
        await fixture.WriteRegistryProofStateAsync(source.ActorId, source.EventStreamKeyPrefix + reserved.SourceEnvelopeSequence, null);
        await fixture.RestartHostAndSidecarAsync();
        (await SubmitAsync(original, cause)).ShouldBeOfType<StatusCodeResult>()
            .StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        await AssertNoChildEventsAsync(authorized, expectReceipt: false);
        await fixture.WriteRegistryProofStateAsync(source.ActorId, source.EventStreamKeyPrefix + reserved.SourceEnvelopeSequence, precedingJson);
        await fixture.RestartHostAndSidecarAsync();

        await Should.ThrowAsync<IOException>(() => SubmitAndLoseAcknowledgementAsync(original, cause));
        AggregateIdentity target = Target(authorized);
        string receiptKey = "effect_receipt_" + EffectIdentityCodec.ComputeEffectId(authorized);
        string[] stateKeys = [receiptKey, target.EventStreamKeyPrefix + "1", target.MetadataKey];
        string[] before = await ReadStateAsync(target, stateKeys);
        EffectReceipt first = JsonSerializer.Deserialize<EffectReceipt>(before[0], JsonSerializerOptions.Web).ShouldNotBeNull();
        first.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        first.Identity.ShouldBe(authorized);
        first.EffectId.ShouldBe(EffectIdentityCodec.ComputeEffectId(authorized));
        first.CausationId.ShouldBe(cause);
        first.Workload.ShouldBe(DaprTestContainerFixture.RegistryWorkload);
        first.Purpose.ShouldBe(TrustedRegistryCreationPolicy.Purpose);
        first.SemanticDigest.ShouldBe(LiveRegistryIntentAdapter.ComputeDigest(original));
        string originalPayloadDigest = EffectIdentityCodec.RenderDigest(SHA256.HashData(original.CommandPayload));
        first.PayloadDigest.ShouldBe(originalPayloadDigest);
        ChildInvocations(authorized).ShouldBe(1);

        // A signed semantic change under the original tuple.
        (await SubmitAsync(Submission(authorized, fields, "other payload"), cause)).ShouldBeOfType<ConflictResult>();
        (await ReadStateAsync(target, stateKeys)).ShouldBe(before);

        // The adapter normalizes whitespace, but the guarded receipt binds the exact command bytes.
        TrustedEffectSubmission equivalentJson = original with { CommandPayload = [.. original.CommandPayload, (byte)' '] };
        LiveRegistryIntentAdapter.ComputeDigest(equivalentJson).ShouldBe(first.SemanticDigest);
        string equivalentPayloadDigest = EffectIdentityCodec.RenderDigest(SHA256.HashData(equivalentJson.CommandPayload));
        equivalentPayloadDigest.ShouldNotBe(originalPayloadDigest);
        (await SubmitAsync(equivalentJson, cause)).ShouldBeOfType<ConflictResult>();
        (await ReadStateAsync(target, stateKeys)).ShouldBe(before);

        (EffectIdentity changedTuple, string changedCause) = await AppendRegistryAsync(source, fields, "EdgeAttached");
        IIdempotencyTenantLifecycleActor lifecycle = Proxy<IIdempotencyTenantLifecycleActor>(
            source.TenantId, IdempotencyTenantLifecycleActor.ActorTypeName);
        EffectIdentity[] retainedBeforeAlternateLookup = (await lifecycle.GetAsync()).TrustedEffects;
        TrustedEffectSubmission collision = Submission(changedTuple, fields, payload, original.MessageId);
        (await SubmitAsync(collision, changedCause)).ShouldBeOfType<ForbidResult>();
        (await SubmitAsync(collision, changedCause, receiptKey: original.MessageId)).ShouldBeOfType<ConflictResult>();
        (await ReadStateAsync(target, stateKeys)).ShouldBe(before);
        string absentKey = EffectIdentityCodec.ComputeMessageId(changedTuple with { Ordinal = 21 });
        TrustedEffectSubmission noReceipt = Submission(changedTuple, fields, payload, absentKey);
        (await SubmitAsync(noReceipt, changedCause, receiptKey: absentKey)).ShouldBeOfType<ConflictResult>();
        (await fixture.ReadRegistryProofStateAsync(target.ActorId, "effect_receipt_" + absentKey[4..])).ShouldBeNull();

        var otherSource = new AggregateIdentity(source.TenantId, source.Domain, prefix + "-other-source");
        (EffectIdentity otherPartition, string otherCause) = await AppendRegistryAsync(
            otherSource, fields with { Child = prefix + "-other" }, "ChildCreateAuthorized");
        TrustedEffectSubmission elsewhere = Submission(otherPartition, fields with { Child = otherPartition.TargetAggregate }, payload, original.MessageId);
        (await SubmitAsync(elsewhere, otherCause, receiptKey: original.MessageId)).ShouldBeOfType<ConflictResult>();
        await AssertNoChildEventsAsync(otherPartition, expectReceipt: false);
        ChildInvocations(authorized).ShouldBe(1);
        (await ReadStateAsync(target, stateKeys)).ShouldBe(before);
        (await Actor(target).GetCurrentSequenceAsync()).ShouldBe(1);
        IdempotencyTenantLifecycleRecord retained = await lifecycle.GetAsync();
        retained.PendingTrustedEffectIds.ShouldBeEmpty();
        retained.TrustedEffects.ShouldBe(retainedBeforeAlternateLookup);

        TrustedEffectEvidenceIndex index = JsonSerializer.Deserialize<TrustedEffectEvidenceIndex>(
            (await fixture.ReadRegistryProofStateAsync(target.ActorId, TrustedEffectEvidenceIndex.StateName))!,
            JsonSerializerOptions.Web)!;
        index.CollisionKeys.Length.ShouldBe(3);
        string[] collisionRecords = await ReadStateAsync(target, index.CollisionKeys);
        EffectCollisionRecord[] collisions = [.. collisionRecords.Select(json =>
            JsonSerializer.Deserialize<EffectCollisionRecord>(json, JsonSerializerOptions.Web).ShouldNotBeNull())];
        collisions.ShouldAllBe(record => record.EffectId == first.EffectId && record.OriginalSemanticDigest == first.SemanticDigest);
        collisions.ShouldContain(record => record.AttemptedIdentity == changedTuple && record.CausationId == changedCause);
        collisions.ShouldContain(record => record.AttemptedIdentity == authorized && record.OriginalSemanticDigest != record.AttemptedSemanticDigest);
        collisions.ShouldContain(record => record.AttemptedIdentity == authorized && record.OriginalSemanticDigest == record.AttemptedSemanticDigest
                && record.OriginalPayloadDigest == originalPayloadDigest
                && record.AttemptedPayloadDigest == equivalentPayloadDigest);

        var noopFields = fields with { Child = prefix + "-noop" };
        (EffectIdentity noop, string noopCause) = await AppendRegistryAsync(source, noopFields, "ChildCreateAuthorized");
        TrustedEffectSubmission noopSubmission = Submission(noop, noopFields, payload);
        await Should.ThrowAsync<IOException>(() => SubmitAndLoseAcknowledgementAsync(noopSubmission, noopCause));
        string noopReceiptKey = "effect_receipt_" + EffectIdentityCodec.ComputeEffectId(noop);
        string noopReceipt = await fixture.GetActorStateJsonAsync(fixture.AggregateActorTypeName, Target(noop).ActorId, noopReceiptKey);
        JsonSerializer.Deserialize<EffectReceipt>(noopReceipt, JsonSerializerOptions.Web)!.Disposition.ShouldBe(TrustedEffectDisposition.NoOp);

        var rejectFields = fields with { Child = prefix + "-reject" };
        (EffectIdentity rejected, string rejectCause) = await AppendRegistryAsync(source, rejectFields, "ChildCreateAuthorized");
        TrustedEffectSubmission rejection = Submission(rejected, rejectFields, payload);
        await Should.ThrowAsync<IOException>(() => SubmitAndLoseAcknowledgementAsync(rejection, rejectCause));
        AggregateIdentity rejectedTarget = Target(rejected);
        string[] rejectKeys = ["effect_receipt_" + EffectIdentityCodec.ComputeEffectId(rejected),
            rejectedTarget.EventStreamKeyPrefix + "1", rejectedTarget.MetadataKey];
        string[] rejectState = await ReadStateAsync(rejectedTarget, rejectKeys);
        JsonSerializer.Deserialize<EffectReceipt>(rejectState[0], JsonSerializerOptions.Web)!.Disposition
            .ShouldBe(TrustedEffectDisposition.Rejection);

        var staleFields = fields with { Child = prefix + "-stale" };
        (EffectIdentity superseded, string supersededCause) = await AppendRegistryAsync(source, staleFields, "ChildCreateAuthorized");
        _ = await AppendRegistryAsync(source, staleFields with { FencingToken = 2 }, "ChildCreateAuthorized");
        await AssertDeniedAsync(Submission(superseded, staleFields, payload), supersededCause);

        var releasedFields = fields with { Child = prefix + "-released" };
        (EffectIdentity release, string releaseCause) = await AppendRegistryAsync(source, releasedFields, "EdgeReserved");
        (EffectIdentity beforeRelease, string beforeReleaseCause) = await AppendRegistryAsync(source, releasedFields, "ChildCreateAuthorized");
        _ = await AppendRegistryAsync(source, releasedFields, "EdgeReleased");
        await AssertDeniedAsync(Submission(beforeRelease, releasedFields, payload), beforeReleaseCause);
        TrustedEffectSubmission released = Submission(release, releasedFields, payload);
        await AssertDeniedAsync(released, releaseCause);

        // An old valid authorization still decodes after the synthetic reservation is ended.
        var endedFields = fields with { Child = prefix + "-ended" };
        _ = await AppendRegistryAsync(source, endedFields, "EdgeReserved");
        (EffectIdentity ended, string endedCause) = await AppendRegistryAsync(source, endedFields, "ChildCreateAuthorized");
        TrustedEffectSubmission endedSubmission = Submission(ended, endedFields, payload);
        // Admit and sign while Creating is current. Attachment intervenes before the first target turn.
        string endedToken = fixture.SignRegistryDelegation(endedSubmission, endedCause,
            DaprTestContainerFixture.RegistryWorkload, TrustedRegistryCreationPolicy.Purpose);
        var endedContext = new TrustedEffectContext(DaprTestContainerFixture.RegistryWorkload,
            TrustedRegistryCreationPolicy.Purpose, endedCause, endedToken);
        TrustedEffectAdmission prepared = await fixture.Services.GetRequiredService<ITrustedEffectAdmissionPolicy>()
            .AdmitAsync(endedSubmission, endedContext);
        string gatewayProof = await fixture.Services.GetRequiredService<ITrustedEffectGatewayProof>().SignAsync(prepared);
        await AssertNoChildEventsAsync(ended, expectReceipt: false);
        _ = await AppendRegistryAsync(source, endedFields, "EdgeAttached");
        TrustedEffectResult denied = await fixture.Services.GetRequiredService<ITrustedEffectRouter>()
            .RouteAsync(endedSubmission, endedContext, gatewayProof);
        denied.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        denied.Replayed.ShouldBeFalse();
        await AssertNoChildEventsAsync(ended, expectReceipt: true);
        string deniedKey = "effect_receipt_" + denied.EffectId;
        string deniedReceipt = (await fixture.ReadRegistryProofStateAsync(Target(ended).ActorId, deniedKey)).ShouldNotBeNull();

        await fixture.RestartHostAndSidecarAsync();
        AssertReplay(Result(await SubmitAsync(original, cause)), TrustedEffectDisposition.Success);
        AssertReplay(Result(await SubmitAsync(noopSubmission, noopCause)), TrustedEffectDisposition.NoOp);
        AssertReplay(Result(await SubmitAsync(rejection, rejectCause)), TrustedEffectDisposition.Rejection);
        (await ReadStateAsync(rejectedTarget, rejectKeys)).ShouldBe(rejectState);
        (await Actor(rejectedTarget).GetCurrentSequenceAsync()).ShouldBe(1);
        ChildInvocations(rejected).ShouldBe(1);
        (await fixture.GetActorStateJsonAsync(fixture.AggregateActorTypeName, Target(noop).ActorId, noopReceiptKey)).ShouldBe(noopReceipt);
        (await Actor(Target(noop)).GetCurrentSequenceAsync()).ShouldBe(0);
        AssertReplay(Result(await SubmitAsync(released, releaseCause)), TrustedEffectDisposition.Denied);
        AssertReplay(Result(await SubmitAsync(endedSubmission, endedCause)), TrustedEffectDisposition.Denied);
        (await fixture.ReadRegistryProofStateAsync(Target(ended).ActorId, deniedKey)).ShouldBe(deniedReceipt);
        (await ReadStateAsync(target, index.CollisionKeys)).ShouldBe(collisionRecords);
        ChildInvocations(ended).ShouldBe(0);
        ChildInvocations(authorized).ShouldBe(1);
        ChildInvocations(noop).ShouldBe(1);
        ChildInvocations(release).ShouldBe(0);
        (await ReadStateAsync(target, stateKeys)).ShouldBe(before);

        string metadataJson = (await fixture.ReadRegistryProofStateAsync(source.ActorId, source.MetadataKey))!;
        JsonObject metadata = JsonNode.Parse(metadataJson)!.AsObject();
        string floorKey = metadata.ContainsKey("RetainedFloor") ? "RetainedFloor" : "retainedFloor";
        metadata[floorKey] = authorized.SourceEnvelopeSequence + 1;
        await fixture.WriteRegistryProofStateAsync(source.ActorId, source.MetadataKey, metadata.ToJsonString());
        try
        {
            await fixture.RestartHostAndSidecarAsync();
            (await Actor(source).GetRetainedFloorAsync()).ShouldBe(authorized.SourceEnvelopeSequence + 1);
            (await SubmitAsync(original, cause)).ShouldBeOfType<ForbidResult>();
            ChildInvocations(authorized).ShouldBe(1);
            (await ReadStateAsync(target, stateKeys)).ShouldBe(before);
        }
        finally
        {
            await fixture.WriteRegistryProofStateAsync(source.ActorId, source.MetadataKey, metadataJson);
        }

        string? evidenceDirectory = Environment.GetEnvironmentVariable("EVENTSTORE_WORKS_REGISTRY_EVIDENCE_DIRECTORY");
        if (evidenceDirectory is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(evidenceDirectory, "committed-state-assertions.json"),
                JsonSerializer.Serialize(new
                {
                    target = target.ActorId,
                    comparedByteForByteAfter = new[] { "semantic digest conflict", "exact payload digest conflict", "signed tuple conflict", "restart and replay", "retained floor refusal" },
                    committedStateSha256 = stateKeys.Zip(before).ToDictionary(
                        entry => entry.First, entry => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(entry.Second)))),
                    collisionCount = index.CollisionKeys.Length,
                    replayedDispositions = new[] { "Success", "Rejection", "NoOp", "Denied" },
                    rejectionStateSha256 = rejectKeys.Zip(rejectState).ToDictionary(
                        entry => entry.First, entry => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(entry.Second)))),
                    alternateLookupInventoryUnchanged = true,
                    childInvocations = ChildInvocations(authorized),
                    retainedFloor = authorized.SourceEnvelopeSequence + 1,
                }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private static void AssertReplay(TrustedEffectResult result, TrustedEffectDisposition disposition)
    {
        result.Disposition.ShouldBe(disposition);
        result.Replayed.ShouldBeTrue();
    }

    private async Task AssertDeniedAsync(TrustedEffectSubmission submission, string cause)
    {
        TrustedEffectResult denied = Result(await SubmitAsync(submission, cause));
        denied.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        denied.Replayed.ShouldBeFalse();
        await AssertNoChildEventsAsync(submission.Identity, expectReceipt: true);
    }

    private async Task AssertNoChildEventsAsync(EffectIdentity identity, bool expectReceipt)
    {
        AggregateIdentity target = Target(identity);
        string key = "effect_receipt_" + EffectIdentityCodec.ComputeEffectId(identity);
        string? receipt = await fixture.ReadRegistryProofStateAsync(target.ActorId, key);
        (receipt is not null).ShouldBe(expectReceipt);
        (await fixture.ReadRegistryProofStateAsync(target.ActorId, target.EventStreamKeyPrefix + "1")).ShouldBeNull();
        (await Actor(target).GetCurrentSequenceAsync()).ShouldBe(0);
        ChildInvocations(identity).ShouldBe(0);
    }

    private int ChildInvocations(EffectIdentity identity) => fixture.DomainServiceInvoker.Invocations.Count(command =>
        command.TenantId == identity.Tenant && command.Domain == identity.TargetDomain
        && command.AggregateId == identity.TargetAggregate && command.CommandType == "CreateWorkItem");

    private async Task<string[]> ReadStateAsync(AggregateIdentity identity, string[] keys)
    {
        var result = new string[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            result[i] = await fixture.GetActorStateJsonAsync(fixture.AggregateActorTypeName, identity.ActorId, keys[i]);
        }

        return result;
    }

    private async Task<(EffectIdentity Identity, string MessageId)> AppendRegistryAsync(
        AggregateIdentity source,
        RegistryChildCreation fields,
        string eventType)
    {
        (long head, string cause) = await AppendFactAsync(source, eventType, JsonSerializer.SerializeToUtf8Bytes(fields));
        return (new EffectIdentity(source.TenantId, source.Domain, source.AggregateId, head,
            EffectKindCatalog.Registry, "work", fields.Child, EffectKindCatalog.PrimaryTargetOrdinal), cause);
    }

    private async Task<(long Sequence, string MessageId)> AppendFactAsync(AggregateIdentity source, string eventType, byte[] bytes)
    {
        string commandType = "WriteRegistryProof";
        fixture.DomainServiceInvoker.SetupResponse(commandType, DomainResult.Success([new LiveRegistryProofEvent(eventType, bytes)]));
        string id = Guid.NewGuid().ToString("N");
        IAggregateActor actor = Actor(source);
        CommandProcessingResult result = await actor.ProcessCommandAsync(
            new CommandEnvelope(id, source.TenantId, source.Domain, source.AggregateId, commandType, bytes,
                id, id, DaprTestContainerFixture.RegistryWorkload, null));
        result.Accepted.ShouldBeTrue(result.ErrorMessage);
        long head = await actor.GetCurrentSequenceAsync();
        var envelope = (await actor.ReadEventsRangeAsync(head - 1, head, 1)).ShouldHaveSingleItem();
        return (head, envelope.MessageId);
    }

    private async Task SubmitAndLoseAcknowledgementAsync(TrustedEffectSubmission submission, string cause)
    {
        Result(await SubmitAsync(submission, cause)).Replayed.ShouldBeFalse();
        throw new IOException("Synthetic client response loss after gateway routing.");
    }

    private async Task<IActionResult> SubmitAsync(
        TrustedEffectSubmission submission,
        string causation,
        string workload = DaprTestContainerFixture.RegistryWorkload,
        string purpose = TrustedRegistryCreationPolicy.Purpose,
        string? receiptKey = null,
        string? token = null)
    {
        var controller = new TrustedEffectsController(
            fixture.Services.GetRequiredService<ITrustedEffectAdmissionPolicy>(),
            fixture.Services.GetRequiredService<ITrustedEffectGatewayProof>(),
            fixture.Services.GetRequiredService<ITrustedEffectRouter>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, workload)], "fixture-attested")),
                },
            },
        };
        token ??= fixture.SignRegistryDelegation(submission, causation, workload, purpose, receiptKey);
        return await controller.SubmitAsync(new TrustedEffectSubmitRequest(submission, purpose, causation, token), CancellationToken.None);
    }

    private static TrustedEffectResult Result(IActionResult result)
        => result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<TrustedEffectResult>();

    private TActor Proxy<TActor>(string id, string actorType) where TActor : IActor
        => new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.DaprHttpEndpoint })
            .CreateActorProxy<TActor>(new ActorId(id), actorType);

    private IAggregateActor Actor(AggregateIdentity identity)
        => Proxy<IAggregateActor>(identity.ActorId, fixture.AggregateActorTypeName);

    private static AggregateIdentity Target(EffectIdentity identity)
        => new(identity.Tenant, identity.TargetDomain, identity.TargetAggregate);

    private static TrustedEffectSubmission Submission(
        EffectIdentity identity,
        RegistryChildCreation coordinates,
        string childPayload,
        string? address = null)
    {
        address ??= EffectIdentityCodec.ComputeMessageId(identity);
        return new TrustedEffectSubmission(identity, "CreateWorkItem",
            JsonSerializer.SerializeToUtf8Bytes(new { coordinates, childPayload }), address, address);
    }
}
