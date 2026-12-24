using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>One opt-in gateway request. Only the gateway host can open the scope.</summary>
internal sealed class RestrictedGatewayCounters : IDisposable
{
    private static readonly AsyncLocal<RestrictedGatewayCounters?> Active = new();

    /// <summary>Starts observation without accepting any caller-provided tags.</summary>
    internal RestrictedGatewayCounters()
    {
        if (Active.Value is not null) throw new InvalidOperationException("Overlapping gateway observations.");
        Active.Value = this;
    }

    /// <summary>Counts attempted reads, including calls whose outcome is lost.</summary>
    internal int Metadata, Payload, Status, StreamMetadata, StreamPages, Dispatches;

    /// <summary>Storage uncertainty cannot count as a successful denial.</summary>
    internal bool Unavailable;

    /// <summary>Only successful, corresponding submissions may calibrate a dispatch.</summary>
    internal string? AdvertisedVersion;

    /// <summary>Version successfully returned by the restricted poll.</summary>
    internal string? PolledVersion;

    /// <summary>Captures the dispatched or read actor for comparison inside the host only.</summary>
    internal string? Target;

    /// <summary>Gets the opt-in request scope, if present.</summary>
    internal static RestrictedGatewayCounters? Current => Active.Value;

    /// <summary>Counts an actual dispatch after catalog, fence and actor selection.</summary>
    internal static void Dispatch(AggregateIdentity identity)
    {
        if (Current is { } counters)
        {
            counters.Target = identity.ActorId;
            Interlocked.Increment(ref counters.Dispatches);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => Active.Value = null;
}
