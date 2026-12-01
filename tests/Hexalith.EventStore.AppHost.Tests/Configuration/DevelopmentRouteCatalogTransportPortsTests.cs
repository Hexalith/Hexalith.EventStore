using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Verifies Development control-plane ports without launching applications or native services.</summary>
public sealed class DevelopmentRouteCatalogTransportPortsTests
{
    /// <summary>Duplicate ephemeral results cannot be shared by the public or auxiliary listeners.</summary>
    [Fact]
    public void RepeatedEphemeralCandidatesAreSkippedAcrossTheWholeStartup()
    {
        Queue<int> candidates = new([41001, 41001, 41002, 41001, 41002, 41003, 41002, 41004, 41003, 41004, 41005]);
        var ports = new DevelopmentRouteCatalogTransportPorts(null, null, candidates.Dequeue);

        ports.PlacementAddress.ShouldBe("127.0.0.1:41001");
        ports.SchedulerAddress.ShouldBe("127.0.0.1:41002");
        ports.SentryAddress.ShouldBe("127.0.0.1:41003");
        ports.Allocate().ShouldBe(41004);
        ports.Allocate().ShouldBe(41005);
        candidates.ShouldBeEmpty();
    }

    /// <summary>An explicit scheduler port is reserved before allocating a missing placement port or Sentry.</summary>
    [Fact]
    public void ConfiguredSchedulerPortIsReservedBeforeSelectingPlacementOrSentry()
    {
        Queue<int> candidates = new([42001, 42002, 42001, 42003]);
        var ports = new DevelopmentRouteCatalogTransportPorts(null, "127.0.0.1:42001", candidates.Dequeue);

        ports.PlacementAddress.ShouldBe("127.0.0.1:42002");
        ports.SchedulerAddress.ShouldBe("127.0.0.1:42001");
        ports.SentryAddress.ShouldBe("127.0.0.1:42003");
        candidates.ShouldBeEmpty();
    }

    /// <summary>Duplicate explicit addresses fail before automatic allocation.</summary>
    [Fact]
    public void DuplicateConfiguredEndpointsAreRefusedBeforeAllocation()
    {
        Should.Throw<InvalidOperationException>(() => new DevelopmentRouteCatalogTransportPorts(
            "127.0.0.1:42001", "127.0.0.1:42001", () => throw new NotSupportedException()))
            .Message.ShouldBe("Owned control-plane endpoints must be distinct.");
    }

    /// <summary>Noncanonical or reserved explicit addresses fail before automatic allocation.</summary>
    [Theory]
    [InlineData("127.0.0.1:50005")]
    [InlineData("127.0.0.1:06060")]
    [InlineData("127.0.0.2:42001")]
    [InlineData("localhost:42001")]
    public void InvalidConfiguredEndpointsAreRefusedBeforeAllocation(string address)
    {
        Should.Throw<InvalidOperationException>(() => new DevelopmentRouteCatalogTransportPorts(
            address, null, () => throw new NotSupportedException()))
            .Message.ShouldBe("Owned control-plane addresses must select distinct unused private loopback ports.");
    }

    /// <summary>An exhausted ephemeral selector fails within the startup's attempt bound.</summary>
    [Fact]
    public void ExhaustedEphemeralCandidatesFailWithinTheAttemptBound()
    {
        int calls = 0;
        Should.Throw<InvalidOperationException>(() => new DevelopmentRouteCatalogTransportPorts(
            "127.0.0.1:42001", null, () =>
            {
                calls++;
                return 42001;
            }))
            .Message.ShouldBe("Could not allocate a distinct owned control-plane port.");
        calls.ShouldBe(128);
    }
}
