using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.DomainServices;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>Checks capture requests fall back through both default interface members.</summary>
public sealed class LegacyInvokerDelegationTests
{
    [Fact]
    public async Task CaptureOverloadsDelegateToLegacyInvokerAndPreserveResult()
    {
        DomainResult response = DomainResult.NoOp();
        var implementation = new LegacyOnlyDomainServiceInvoker(response);
        IDomainServiceInvoker invoker = implementation;
        var command = new CommandEnvelope("01HZX6FKA8B3YTX6MBQ3AYT3PT", "tenant", "domain", "aggregate",
            "Do", [], "01HZX6FKA8B3YTX6MBQ3AYT3PT", null, "user", null);

        (await invoker.InvokeAsync(command, null, true, "qualified-v1")).ShouldBeSameAs(response);
        (await invoker.InvokeAsync(command, null, true)).ShouldBeSameAs(response);
        implementation.CallCount.ShouldBe(2);
        response.PostCommandStateJson.ShouldBeNull();
    }

    /// <summary>Verifies that the default six-argument overload fails closed when a non-null human-authority receipt is supplied.</summary>
    /// <param name="humanAuthorityReceipt">The non-null human-authority receipt value under test.</param>
    [Theory]
    [InlineData("signed-human-receipt")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SixArgumentOverloadFailsClosedForLegacyInvokerWhenHumanAuthorityReceiptIsNonNull(string humanAuthorityReceipt)
    {
        DomainResult response = DomainResult.NoOp();
        var implementation = new LegacyOnlyDomainServiceInvoker(response);
        IDomainServiceInvoker invoker = implementation;
        var command = new CommandEnvelope("01HZX6FKA8B3YTX6MBQ3AYT3PT", "tenant", "domain", "aggregate",
            "Do", [], "01HZX6FKA8B3YTX6MBQ3AYT3PT", null, "user", null);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => invoker.InvokeAsync(command, null, true, "qualified-v1", humanAuthorityReceipt));

        ex.Message.ShouldContain("human authority");
        implementation.CallCount.ShouldBe(0);
    }

    /// <summary>Verifies that the default six-argument overload delegates cleanly when no human-authority receipt is present.</summary>
    [Fact]
    public async Task SixArgumentOverloadDelegatesToLegacyInvokerWhenHumanAuthorityReceiptIsNull()
    {
        DomainResult response = DomainResult.NoOp();
        var implementation = new LegacyOnlyDomainServiceInvoker(response);
        IDomainServiceInvoker invoker = implementation;
        var command = new CommandEnvelope("01HZX6FKA8B3YTX6MBQ3AYT3PT", "tenant", "domain", "aggregate",
            "Do", [], "01HZX6FKA8B3YTX6MBQ3AYT3PT", null, "user", null);

        DomainResult result = await invoker.InvokeAsync(command, null, true, "qualified-v1", humanAuthorityReceipt: null);

        result.ShouldBeSameAs(response);
        implementation.CallCount.ShouldBe(1);
    }

    /// <summary>Verifies that a five-argument invoker still fails closed without running when a non-null human-authority receipt is passed.</summary>
    /// <param name="humanAuthorityReceipt">The non-null human-authority receipt value under test.</param>
    [Theory]
    [InlineData("signed-human-receipt")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SixArgumentOverloadFailsClosedForFiveArgumentInvokerWhenHumanAuthorityReceiptIsNonNull(string humanAuthorityReceipt)
    {
        DomainResult response = DomainResult.NoOp();
        var implementation = new FiveArgOnlyDomainServiceInvoker(response);
        IDomainServiceInvoker invoker = implementation;
        var command = new CommandEnvelope("01HZX6FKA8B3YTX6MBQ3AYT3PT", "tenant", "domain", "aggregate",
            "Do", [], "01HZX6FKA8B3YTX6MBQ3AYT3PT", null, "user", null);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => invoker.InvokeAsync(command, null, true, "qualified-v1", humanAuthorityReceipt));

        ex.Message.ShouldContain("human authority");
        implementation.FiveArgCallCount.ShouldBe(0);
    }

    /// <summary>Verifies that a five-argument invoker receives capture parameters when the six-argument overload is called with a null receipt.</summary>
    [Fact]
    public async Task SixArgumentOverloadDelegatesToFiveArgumentInvokerWhenHumanAuthorityReceiptIsNull()
    {
        DomainResult response = DomainResult.NoOp();
        var implementation = new FiveArgOnlyDomainServiceInvoker(response);
        IDomainServiceInvoker invoker = implementation;
        var command = new CommandEnvelope("01HZX6FKA8B3YTX6MBQ3AYT3PT", "tenant", "domain", "aggregate",
            "Do", [], "01HZX6FKA8B3YTX6MBQ3AYT3PT", null, "user", null);

        DomainResult result = await invoker.InvokeAsync(command, null, true, "qualified-v1", humanAuthorityReceipt: null);

        result.ShouldBeSameAs(response);
        implementation.FiveArgCallCount.ShouldBe(1);
        implementation.LastIncludePostCommandState.ShouldBeTrue();
        implementation.LastSnapshotCaptureProfileId.ShouldBe("qualified-v1");
    }
}
