using System.Net;
using System.Net.Sockets;

namespace Hexalith.EventStore.Aspire;

/// <summary>Holds the automatic loopback ports for one transport until each native service is launched.</summary>
internal sealed class DevelopmentRouteCatalogTransportPorts : IDisposable
{
    private readonly Dictionary<int, TcpListener> _reservations = [];
    private readonly int? _configuredPlacement;
    private readonly int? _configuredScheduler;

    /// <summary>Reserves all automatic ports together while respecting caller-selected endpoints.</summary>
    /// <param name="placementAddress">The optional explicit placement address.</param>
    /// <param name="schedulerAddress">The optional explicit scheduler address.</param>
    internal DevelopmentRouteCatalogTransportPorts(string? placementAddress, string? schedulerAddress)
    {
        _configuredPlacement = ParseConfiguredPort(placementAddress);
        _configuredScheduler = ParseConfiguredPort(schedulerAddress);
        if (_configuredPlacement.HasValue && _configuredPlacement == _configuredScheduler)
            throw new InvalidOperationException("Owned control-plane endpoints must be distinct.");

        try
        {
            Sentry = Reserve();
            SentryHealth = Reserve();
            Placement = _configuredPlacement ?? Reserve();
            PlacementHealth = Reserve();
            PlacementRaft = Reserve();
            Scheduler = _configuredScheduler ?? Reserve();
            SchedulerHealth = Reserve();
            SchedulerEtcdClient = Reserve();
            SchedulerEtcdPeer = Reserve();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Gets the Sentry service port.</summary>
    internal int Sentry { get; }
    /// <summary>Gets the Sentry health port.</summary>
    internal int SentryHealth { get; }
    /// <summary>Gets the placement service port.</summary>
    internal int Placement { get; }
    /// <summary>Gets the placement health port.</summary>
    internal int PlacementHealth { get; }
    /// <summary>Gets the placement Raft port.</summary>
    internal int PlacementRaft { get; }
    /// <summary>Gets the scheduler service port.</summary>
    internal int Scheduler { get; }
    /// <summary>Gets the scheduler health port.</summary>
    internal int SchedulerHealth { get; }
    /// <summary>Gets the scheduler etcd client port.</summary>
    internal int SchedulerEtcdClient { get; }
    /// <summary>Gets the scheduler etcd peer port.</summary>
    internal int SchedulerEtcdPeer { get; }

    /// <summary>Releases only the Sentry ports so the native process can bind them.</summary>
    internal void ReleaseSentry() => Release(Sentry, SentryHealth);
    /// <summary>Releases only the automatic placement ports for the native process.</summary>
    internal void ReleasePlacement() => Release(Placement, PlacementHealth, PlacementRaft);
    /// <summary>Releases only the automatic scheduler ports for the native process.</summary>
    internal void ReleaseScheduler() => Release(Scheduler, SchedulerHealth, SchedulerEtcdClient, SchedulerEtcdPeer);

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (TcpListener reservation in _reservations.Values)
            reservation.Dispose();
        _reservations.Clear();
    }

    private static int? ParseConfiguredPort(string? selected)
    {
        if (selected is null)
            return null;

        if (!IPEndPoint.TryParse(selected, out IPEndPoint? endpoint) || !endpoint.Address.Equals(IPAddress.Loopback)
            || selected != "127.0.0.1:" + endpoint.Port || !IsPrivatePort(endpoint.Port))
            throw new InvalidOperationException("Owned control-plane addresses must select distinct unused private loopback ports.");

        return endpoint.Port;
    }

    private static bool IsPrivatePort(int port) => port is >= 1024 and not (50005 or 50006 or 6050 or 6060);

    private int Reserve()
    {
        // Hold rejected sockets until the kernel returns a usable port. In particular,
        // an unbound explicit endpoint may be returned by an ephemeral bind.
        List<TcpListener> excluded = [];
        try
        {
            while (true)
            {
                var listener = new TcpListener(IPAddress.Loopback, 0) { ExclusiveAddressUse = true };
                try
                {
                    // Listening prevents a competing rebind even when the runtime enables address reuse.
                    listener.Start();
                    int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    if (port == _configuredPlacement || port == _configuredScheduler || !IsPrivatePort(port))
                    {
                        excluded.Add(listener);
                        continue;
                    }

                    _reservations.Add(port, listener);
                    return port;
                }
                catch
                {
                    listener.Dispose();
                    throw;
                }
            }
        }
        finally
        {
            foreach (TcpListener listener in excluded)
                listener.Dispose();
        }
    }

    private void Release(params ReadOnlySpan<int> ports)
    {
        foreach (int port in ports)
        {
            if (_reservations.Remove(port, out TcpListener? listener))
                listener.Dispose();
        }
    }
}
