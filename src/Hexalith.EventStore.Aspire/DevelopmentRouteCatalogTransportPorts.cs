using System.Net;
using System.Net.Sockets;

namespace Hexalith.EventStore.Aspire;

/// <summary>Keeps all listeners selected by one Development control plane distinct throughout startup.</summary>
internal sealed class DevelopmentRouteCatalogTransportPorts
{
    private readonly HashSet<int> _selected = [];
    private readonly Func<int> _selectEphemeral;

    /// <summary>Reserves configured addresses before allocating any automatic listener.</summary>
    internal DevelopmentRouteCatalogTransportPorts(
        string? placementAddress,
        string? schedulerAddress,
        Func<int>? selectEphemeral = null)
    {
        _selectEphemeral = selectEphemeral ?? SelectEphemeral;
        ReserveConfiguredAddress(placementAddress);
        ReserveConfiguredAddress(schedulerAddress);
        PlacementAddress = placementAddress ?? FormatAddress(Allocate());
        SchedulerAddress = schedulerAddress ?? FormatAddress(Allocate());
        SentryAddress = FormatAddress(Allocate());
    }

    /// <summary>The selected Sentry endpoint.</summary>
    internal string SentryAddress { get; }

    /// <summary>The selected placement endpoint.</summary>
    internal string PlacementAddress { get; }

    /// <summary>The selected scheduler endpoint.</summary>
    internal string SchedulerAddress { get; }

    /// <summary>Selects another ephemeral loopback port and excludes ports already handed to this startup.</summary>
    internal int Allocate()
    {
        for (int attempt = 0; attempt < 128; attempt++)
        {
            int candidate = _selectEphemeral();
            if (IsAllowedPort(candidate) && _selected.Add(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not allocate a distinct owned control-plane port.");
    }

    private void ReserveConfiguredAddress(string? selected)
    {
        if (selected is null)
        {
            return;
        }

        if (!IPEndPoint.TryParse(selected, out IPEndPoint? endpoint)
            || !endpoint.Address.Equals(IPAddress.Loopback)
            || selected != FormatAddress(endpoint.Port)
            || !IsAllowedPort(endpoint.Port))
        {
            throw new InvalidOperationException("Owned control-plane addresses must select distinct unused private loopback ports.");
        }

        if (!_selected.Add(endpoint.Port))
        {
            throw new InvalidOperationException("Owned control-plane endpoints must be distinct.");
        }
    }

    private static bool IsAllowedPort(int port) => port is >= 1024 and <= 65535 and not (50005 or 50006 or 6050 or 6060);

    private static string FormatAddress(int port) => "127.0.0.1:" + port;

    private static int SelectEphemeral()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
