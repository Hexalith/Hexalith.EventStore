using System.Net;
using System.Net.Sockets;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Verifies the transport owns each automatic socket until its native service can bind it.</summary>
public sealed class DevelopmentRouteCatalogTransportPortsTests
{
    /// <summary>Concurrent topologies reserve different endpoints and release one native service's ports at a time.</summary>
    [Fact]
    public void AutomaticPortsStayReservedUntilTheirServiceLaunch()
    {
        using var first = new DevelopmentRouteCatalogTransportPorts(null, null);
        using var second = new DevelopmentRouteCatalogTransportPorts(null, null);
        int[] firstPorts = AllPorts(first);
        int[] secondPorts = AllPorts(second);

        firstPorts.Concat(secondPorts).Distinct().Count().ShouldBe(18);
        AssertReserved(firstPorts);
        AssertReserved(secondPorts);

        first.ReleaseSentry();
        using var sentry = Bind(first.Sentry);
        using var sentryHealth = Bind(first.SentryHealth);
        AssertReserved(firstPorts.Except([first.Sentry, first.SentryHealth]));
        AssertReserved(secondPorts);

        first.ReleasePlacement();
        using var placement = Bind(first.Placement);
        using var placementHealth = Bind(first.PlacementHealth);
        using var placementRaft = Bind(first.PlacementRaft);
        AssertReserved([first.Scheduler, first.SchedulerHealth, first.SchedulerEtcdClient, first.SchedulerEtcdPeer]);
        AssertReserved(secondPorts);

        first.ReleaseScheduler();
        using var scheduler = Bind(first.Scheduler);
        using var schedulerHealth = Bind(first.SchedulerHealth);
        using var schedulerEtcdClient = Bind(first.SchedulerEtcdClient);
        using var schedulerEtcdPeer = Bind(first.SchedulerEtcdPeer);
        AssertReserved(secondPorts);

        // A failed startup disposes every remaining reservation.
        second.Dispose();
        foreach (int port in secondPorts)
        {
            using var rebound = Bind(port);
        }
    }

    /// <summary>Explicit addresses are respected even when owned by another process, so native startup can report a bind failure.</summary>
    [Fact]
    public void ExplicitEndpointsAreExcludedFromAutomaticReservations()
    {
        using var caller = new DevelopmentRouteCatalogTransportPorts(null, null);
        using var transport = new DevelopmentRouteCatalogTransportPorts("127.0.0.1:" + caller.Placement, "127.0.0.1:" + caller.Scheduler);

        transport.Placement.ShouldBe(caller.Placement);
        transport.Scheduler.ShouldBe(caller.Scheduler);
        AllPorts(transport).Distinct().Count().ShouldBe(9);
        AllPorts(transport).Intersect(AllPorts(caller)).ShouldBe([caller.Placement, caller.Scheduler]);

        transport.ReleasePlacement();
        transport.ReleaseScheduler();
        AssertReserved(AllPorts(caller));
    }

    /// <summary>Rejects malformed, non-loopback, noncanonical and known shared service addresses.</summary>
    [Theory]
    [InlineData("localhost:51000")]
    [InlineData("127.0.0.2:51000")]
    [InlineData("127.0.0.1:051000")]
    [InlineData("127.0.0.1:50005")]
    public void ExplicitAddressesMustUseCanonicalPrivateLoopback(string address)
    {
        Should.Throw<InvalidOperationException>(() => new DevelopmentRouteCatalogTransportPorts(address, null))
            .Message.ShouldBe("Owned control-plane addresses must select distinct unused private loopback ports.");
    }

    /// <summary>Refuses two identical caller-selected endpoints before opening sockets.</summary>
    [Fact]
    public void DuplicateExplicitAddressesAreRefused()
    {
        Should.Throw<InvalidOperationException>(() => new DevelopmentRouteCatalogTransportPorts("127.0.0.1:51000", "127.0.0.1:51000"))
            .Message.ShouldBe("Owned control-plane endpoints must be distinct.");
    }

    private static int[] AllPorts(DevelopmentRouteCatalogTransportPorts ports)
        => [ports.Sentry, ports.SentryHealth, ports.Placement, ports.PlacementHealth, ports.PlacementRaft,
            ports.Scheduler, ports.SchedulerHealth, ports.SchedulerEtcdClient, ports.SchedulerEtcdPeer];

    private static void AssertReserved(IEnumerable<int> ports)
    {
        foreach (int port in ports)
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            SocketError error = Should.Throw<SocketException>(() => listener.Start()).SocketErrorCode;
            if (OperatingSystem.IsWindows())
                error.ShouldBeOneOf(SocketError.AddressAlreadyInUse, SocketError.AccessDenied);
            else
                error.ShouldBe(SocketError.AddressAlreadyInUse);
        }
    }

    private static TcpListener Bind(int port)
    {
        var listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
            return listener;
        }
        catch
        {
            listener.Dispose();
            throw;
        }
    }
}
