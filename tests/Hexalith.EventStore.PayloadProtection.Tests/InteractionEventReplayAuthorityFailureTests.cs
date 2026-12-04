using System.Text.Json;

using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;

using NSubstitute;

namespace Hexalith.EventStore.PayloadProtection.Tests;

/// <summary>Unavailable independent loss-proof authority stays unreadable and caller cancellation remains observable.</summary>
public sealed class InteractionEventReplayAuthorityFailureTests
{
    /// <summary>Only the exact persisted reference, source occurrence and target can produce typed Erased.</summary>
    [Theory]
    [InlineData("exact")]
    [InlineData("owner")]
    [InlineData("sequence")]
    [InlineData("kind")]
    [InlineData("type")]
    [InlineData("alias")]
    [InlineData("reference")]
    public async Task ErasedReplayRequiresExactOccurrenceAndReference(string changed)
    {
        var fixture = new InteractionOccurrenceProtectorFixture();
        var identity = fixture.Identity;
        var token = TestContext.Current.CancellationToken;
        var binding = new InteractionProtectionBinding(identity, "digest-v1", 1,
            InteractionOccurrenceProtectorFixture.Reference, InteractionOccurrenceProtectorFixture.Reference, 1);
        var bindings = Substitute.For<IInteractionProtectionBindingProvider>();
        var occurrence = new PayloadProtectionOccurrenceContext(identity.Sequence, identity.Kind, identity.PayloadTypeId);
        bindings.ResolveAsync(identity.Owner, occurrence, identity.Target, true, token).Returns(binding);
        var engine = new InteractionPayloadProtectionService(fixture.Registry, fixture.Keys, bindings, TimeProvider.System);
        byte[] clear = JsonSerializer.SerializeToUtf8Bytes(new { ProtectedContent = new { Target = identity.Target, Value = "canary" } });
        var write = await engine.ProtectEventPayloadAsync(identity.Owner, Substitute.For<IEventPayload>(), identity.PayloadTypeId,
            clear, "json", occurrence, token);
        InteractionProtectionBinding returned = changed switch
        {
            "owner" => binding with { Identity = identity with { Owner = new AggregateIdentity(identity.Owner.TenantId, identity.Owner.Domain, "other-owner") } },
            "sequence" => binding with { Identity = identity with { Sequence = identity.Sequence + 1 } },
            "kind" => binding with { Identity = identity with { Kind = PayloadProtectionPayloadKind.Snapshot } },
            "type" => binding with { Identity = identity with { PayloadTypeId = "other-event" } },
            "alias" => binding with { Identity = identity with { Target = identity.Target with { TargetProtectionKeyAlias = "other-alias" } } },
            "reference" => binding with { KeyReference = "01ARZ3NDEKTSV4RRFFQ69G5FAW" },
            _ => binding,
        };
        bindings.IsCustodyPermanentlyLostAsync(identity.Owner, token).Returns(true);
        bindings.ResolveErasedStoredAsync(identity.Owner, occurrence, write.ProtectionResult.PayloadBytes, binding.KeyReference, token)
            .Returns(returned);
        bindings.IsIrreversiblyErasedAsync(returned, token).Returns(true);

        var replay = await engine.TryReplayEventPayloadAsync(identity.Owner, identity.PayloadTypeId, write.ProtectionResult.PayloadBytes,
            write.ProtectionResult.SerializationFormat, write.ProtectionResult.Metadata, occurrence, token);

        if (changed == "exact")
        {
            replay.HasErasedContent.ShouldBeTrue();
            using var erased = JsonDocument.Parse(replay.Outcome.PayloadBytes!);
            erased.RootElement.GetProperty("ProtectedContent").GetProperty("Value").GetProperty("State").GetString().ShouldBe("Erased");
        }
        else
        {
            replay.HasErasedContent.ShouldBeFalse();
            replay.Outcome.IsUnreadable.ShouldBeTrue();
            await bindings.DidNotReceive().IsIrreversiblyErasedAsync(Arg.Any<InteractionProtectionBinding>(), Arg.Any<CancellationToken>());
        }
    }

    /// <summary>A proof failure cannot expose plaintext, mutate a retained original or swallow caller cancellation.</summary>
    [Theory]
    [InlineData("outage")]
    [InlineData("cancel-outage")]
    [InlineData("cancel-return")]
    [InlineData("foreign-cancel")]
    public async Task LossProofFailureIsTypedAndCallerCancellationKeepsItsToken(string mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        var fixture = new InteractionOccurrenceProtectorFixture();
        var identity = fixture.Identity;
        var binding = new InteractionProtectionBinding(identity, "digest-v1", 1,
            InteractionOccurrenceProtectorFixture.Reference, InteractionOccurrenceProtectorFixture.Reference, 1);
        var bindings = Substitute.For<IInteractionProtectionBindingProvider>();
        bindings.ResolveAsync(identity.Owner, Arg.Any<PayloadProtectionOccurrenceContext>(), Arg.Any<ProtectionTarget?>(),
            Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(binding);
        bindings.AcquireCompletionLeaseAsync(binding, Arg.Any<CancellationToken>()).Returns(true);
        var engine = new InteractionPayloadProtectionService(fixture.Registry, fixture.Keys, bindings, TimeProvider.System);
        var occurrence = new PayloadProtectionOccurrenceContext(identity.Sequence, identity.Kind, identity.PayloadTypeId);
        byte[] clear = JsonSerializer.SerializeToUtf8Bytes(new { ProtectedContent = new { Target = identity.Target, Value = new { Secret = "__HEXALITH_TEST_SECRET__" } } });
        var write = await engine.ProtectEventPayloadAsync(identity.Owner, Substitute.For<IEventPayload>(), identity.PayloadTypeId,
            clear, "json", occurrence, TestContext.Current.CancellationToken);
        await engine.CompletePayloadProtectionAsync(write.CompletionContext!, PayloadProtectionPersistenceOutcome.Persisted,
            TestContext.Current.CancellationToken);
        byte[] original = fixture.Record!.Sealed!.PayloadBytes.ToArray();
        int registryCalls = fixture.Registry.ReceivedCalls().Count();
        using var cancellation = new CancellationTokenSource();
        bindings.IsCustodyPermanentlyLostAsync(identity.Owner, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (mode.StartsWith("cancel-", StringComparison.Ordinal)) { cancellation.Cancel(); }
            return mode == "cancel-return" ? Task.FromResult(false)
                : Task.FromException<bool>(mode == "foreign-cancel" ? new OperationCanceledException() : new IOException("proof authority unavailable"));
        });

        Task<PayloadReplayResult> Replay() => engine.TryReplayEventPayloadAsync(identity.Owner, identity.PayloadTypeId,
            write.ProtectionResult.PayloadBytes, write.ProtectionResult.SerializationFormat, write.ProtectionResult.Metadata, occurrence, cancellation.Token);
        if (mode.StartsWith("cancel-", StringComparison.Ordinal))
        {
            var error = await Should.ThrowAsync<OperationCanceledException>(Replay);
            error.CancellationToken.ShouldBe(cancellation.Token);
        }
        else
        {
            var replay = await Replay();
            replay.Outcome.IsUnreadable.ShouldBeTrue();
            replay.Outcome.UnreadableReason.ShouldBe(UnreadableProtectedDataReason.ProviderUnavailable);
            replay.Outcome.PayloadBytes.ShouldBeNull(); replay.HasErasedContent.ShouldBeFalse();
        }
        fixture.Record.Sealed.PayloadBytes.ShouldBe(original);
        fixture.Record.WriterState.ShouldBe(InteractionOccurrenceWriterState.Active);
        fixture.Registry.ReceivedCalls().Count().ShouldBe(registryCalls);
        fixture.OwnedBuffers.All(bytes => bytes.All(value => value == 0)).ShouldBeTrue();
    }
}
