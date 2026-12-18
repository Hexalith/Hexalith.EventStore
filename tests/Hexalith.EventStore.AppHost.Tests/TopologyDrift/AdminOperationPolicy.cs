namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>Application requirements separate from the transport ACL.</summary>
/// <param name="PrincipalType">Required principal kind.</param>
/// <param name="Permission">Human grant, if applicable.</param>
/// <param name="Operation">Workload grant, if applicable.</param>
/// <param name="DeadlineMs">Request deadline in milliseconds.</param>
/// <param name="Retries">Additional permitted attempts.</param>
/// <param name="RequireAppChannel">Whether the application must authenticate the app channel.</param>
public sealed record AdminOperationPolicy(
    string PrincipalType,
    string? Permission,
    string? Operation,
    int DeadlineMs,
    int Retries,
    bool RequireAppChannel);
