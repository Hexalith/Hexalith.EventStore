using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Resolves and validates local DAPR placement and scheduler endpoints for Aspire-managed sidecars.
/// </summary>
public static class AspireDaprLocalServiceEndpoints
{
    /// <summary>
    /// Gets the configuration key for the DAPR placement service host address.
    /// </summary>
    public const string PlacementHostAddressKey = "Dapr:PlacementHostAddress";

    /// <summary>
    /// Gets the configuration key for the DAPR scheduler service host address.
    /// </summary>
    public const string SchedulerHostAddressKey = "Dapr:SchedulerHostAddress";

    private const int ContainerizedPlacementPort = 6050;
    private const int NativePlacementPort = 50005;
    private const int ContainerizedSchedulerPort = 6060;
    private const int NativeSchedulerPort = 50006;

    private static readonly int[] PlacementCandidatePorts = [ContainerizedPlacementPort, NativePlacementPort];
    private static readonly int[] SchedulerCandidatePorts = [ContainerizedSchedulerPort, NativeSchedulerPort];
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Resolves configured or reachable local DAPR placement and scheduler host addresses.
    /// </summary>
    /// <param name="placementHostAddress">The configured placement service host address.</param>
    /// <param name="schedulerHostAddress">The configured scheduler service host address.</param>
    /// <returns>The resolved placement and scheduler service host addresses.</returns>
    public static (string? PlacementHostAddress, string? SchedulerHostAddress) Resolve(
        string? placementHostAddress,
        string? schedulerHostAddress)
        => Resolve(placementHostAddress, schedulerHostAddress, IsPortReachable);

    internal static (string? PlacementHostAddress, string? SchedulerHostAddress) Resolve(
        string? placementHostAddress,
        string? schedulerHostAddress,
        Func<int, bool> isPortReachable)
    {
        ArgumentNullException.ThrowIfNull(isPortReachable);

        string? resolvedPlacement = ResolveHostAddress(
            placementHostAddress,
            PlacementHostAddressKey,
            PlacementCandidatePorts,
            isPortReachable);
        string? resolvedScheduler = ResolveHostAddress(
            schedulerHostAddress,
            SchedulerHostAddressKey,
            SchedulerCandidatePorts,
            isPortReachable);

        ValidateEndpointPair(resolvedPlacement, resolvedScheduler);

        return (resolvedPlacement, resolvedScheduler);
    }

    /// <summary>
    /// Validates and normalizes configured DAPR placement and scheduler host addresses,
    /// rejecting malformed endpoints and conflicting containerized/native local runtime modes.
    /// </summary>
    /// <param name="placementHostAddress">The configured placement service host address, if any.</param>
    /// <param name="schedulerHostAddress">The configured scheduler service host address, if any.</param>
    /// <returns>The trimmed, null-normalized placement and scheduler host addresses.</returns>
    internal static (string? PlacementHostAddress, string? SchedulerHostAddress) ValidateConfiguredEndpoints(
        string? placementHostAddress,
        string? schedulerHostAddress)
    {
        string? normalizedPlacement = ValidateOptionalConfiguredAddress(placementHostAddress, PlacementHostAddressKey);
        string? normalizedScheduler = ValidateOptionalConfiguredAddress(schedulerHostAddress, SchedulerHostAddressKey);
        ValidateEndpointPair(normalizedPlacement, normalizedScheduler);
        return (normalizedPlacement, normalizedScheduler);
    }

    private static string? ResolveHostAddress(
        string? configuredHostAddress,
        string optionName,
        int[] candidatePorts,
        Func<int, bool> isPortReachable)
    {
        string? validatedConfigured = ValidateOptionalConfiguredAddress(configuredHostAddress, optionName);
        if (validatedConfigured is not null)
        {
            return validatedConfigured;
        }

        List<int> reachablePorts = [];
        foreach (int candidatePort in candidatePorts)
        {
            if (isPortReachable(candidatePort))
            {
                reachablePorts.Add(candidatePort);
            }
        }

        if (reachablePorts.Count > 1)
        {
            string detected = string.Join(
                ", ",
                reachablePorts.Select(static port => "localhost:" + port.ToString(CultureInfo.InvariantCulture)));
            throw new InvalidOperationException(
                $"Conflicting local DAPR runtime modes detected for option '{optionName}' (detected: {detected}): "
                + "both containerized and native ports are reachable. Configure explicit endpoints or stop the conflicting runtime.");
        }

        return reachablePorts.Count == 1
            ? "localhost:" + reachablePorts[0].ToString(CultureInfo.InvariantCulture)
            : null;
    }

    private static string? ValidateOptionalConfiguredAddress(string? configuredHostAddress, string optionName)
    {
        if (configuredHostAddress is null || configuredHostAddress.Length == 0)
        {
            return null;
        }

        string trimmed = configuredHostAddress.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException(
                $"Invalid DAPR endpoint for option '{optionName}' (value '{configuredHostAddress}'): endpoint must not be whitespace-only.",
                optionName);
        }

        _ = ParseValidatedHostPort(trimmed, optionName);
        return trimmed;
    }

    private static (string Host, int Port) ParseValidatedHostPort(string value, string optionName)
    {
        if (value.Contains("://", StringComparison.Ordinal)
            || value.IndexOfAny(['/', '?', '#', '@', ' ', '\t', '\r', '\n']) >= 0)
        {
            throw new ArgumentException(
                $"Invalid DAPR endpoint for option '{optionName}' (value '{value}'): expected 'host:port' with no URI scheme, path, query, fragment, userinfo, or whitespace.",
                optionName);
        }

        string host;
        string portText;

        if (value[0] == '[')
        {
            int closingBracket = value.IndexOf(']');
            if (closingBracket <= 1
                || closingBracket + 2 >= value.Length
                || value[closingBracket + 1] != ':')
            {
                throw new ArgumentException(
                    $"Invalid DAPR endpoint for option '{optionName}' (value '{value}'): bracketed IPv6 literal must be formatted as '[ipv6]:port'.",
                    optionName);
            }

            host = value[1..closingBracket];
            portText = value[(closingBracket + 2)..];
            if (!IPAddress.TryParse(host, out IPAddress? ipv6) || ipv6.AddressFamily != AddressFamily.InterNetworkV6)
            {
                throw new ArgumentException(
                    $"Invalid DAPR endpoint for option '{optionName}' (value '{value}'): invalid IPv6 host literal.",
                    optionName);
            }
        }
        else
        {
            int colonIndex = value.LastIndexOf(':');
            if (colonIndex <= 0 || colonIndex != value.IndexOf(':') || colonIndex == value.Length - 1)
            {
                throw new ArgumentException(
                    $"Invalid DAPR endpoint for option '{optionName}' (value '{value}'): expected 'host:port' with a non-empty host and numeric TCP port.",
                    optionName);
            }

            host = value[..colonIndex];
            portText = value[(colonIndex + 1)..];
            UriHostNameType hostType = Uri.CheckHostName(host);
            if (hostType is not (UriHostNameType.Dns or UriHostNameType.IPv4))
            {
                throw new ArgumentException(
                    $"Invalid DAPR endpoint for option '{optionName}' (value '{value}'): invalid host '{host}'.",
                    optionName);
            }
        }

        if (!int.TryParse(portText, NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            || port < 1
            || port > 65535)
        {
            throw new ArgumentException(
                $"Invalid DAPR endpoint for option '{optionName}' (value '{value}'): port must be an integer between 1 and 65535.",
                optionName);
        }

        return (host, port);
    }

    private static void ValidateEndpointPair(string? placementHostAddress, string? schedulerHostAddress)
    {
        if (string.IsNullOrEmpty(placementHostAddress) || string.IsNullOrEmpty(schedulerHostAddress))
        {
            return;
        }

        (string placementHost, int placementPort) = ParseValidatedHostPort(placementHostAddress, PlacementHostAddressKey);
        (string schedulerHost, int schedulerPort) = ParseValidatedHostPort(schedulerHostAddress, SchedulerHostAddressKey);

        LocalDaprRuntimeMode placementMode = ClassifyLocalMode(placementHost, placementPort, ContainerizedPlacementPort, NativePlacementPort);
        LocalDaprRuntimeMode schedulerMode = ClassifyLocalMode(schedulerHost, schedulerPort, ContainerizedSchedulerPort, NativeSchedulerPort);

        if (placementMode != LocalDaprRuntimeMode.Custom
            && schedulerMode != LocalDaprRuntimeMode.Custom
            && placementMode != schedulerMode)
        {
            throw new InvalidOperationException(
                $"Conflicting local DAPR runtime modes between '{PlacementHostAddressKey}' ('{placementHostAddress}', {placementMode}) "
                + $"and '{SchedulerHostAddressKey}' ('{schedulerHostAddress}', {schedulerMode}): "
                + "cannot mix containerized (6050/6060) and native (50005/50006) local DAPR endpoints.");
        }
    }

    private static LocalDaprRuntimeMode ClassifyLocalMode(
        string host,
        int port,
        int containerizedPort,
        int nativePort)
    {
        if (!IsLoopbackHost(host))
        {
            return LocalDaprRuntimeMode.Custom;
        }

        if (port == containerizedPort)
        {
            return LocalDaprRuntimeMode.Containerized;
        }

        if (port == nativePort)
        {
            return LocalDaprRuntimeMode.Native;
        }

        return LocalDaprRuntimeMode.Custom;
    }

    private static bool IsLoopbackHost(string host)
    {
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IPAddress.TryParse(host, out IPAddress? ip) && IPAddress.IsLoopback(ip);
    }

    private static bool IsPortReachable(int port)
    {
        try
        {
            using CancellationTokenSource timeout = new(ProbeTimeout);
            using TcpClient client = new();
            client.ConnectAsync("localhost", port, timeout.Token).GetAwaiter().GetResult();
            return client.Connected;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
