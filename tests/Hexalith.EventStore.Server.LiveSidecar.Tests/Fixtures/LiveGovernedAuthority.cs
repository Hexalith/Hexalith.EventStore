using System.Security.Cryptography;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Governed;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>Disposable tests only. No product registration or approval is implied.</summary>
internal sealed class LiveGovernedAuthority : IGovernedCommandAuthority
{
    private readonly byte[] _index = RandomNumberGenerator.GetBytes(32);
    private readonly byte[] _protection = RandomNumberGenerator.GetBytes(32);

    internal GovernedCommandInstallation? Installation { get; set; }
    internal GovernedCommandPhase? DeniedPhase { get; set; }
    internal bool ErasureApproved { get; set; }

    public IReadOnlyList<string> EnrolledTenants => Installation is { } current ? [current.Tenant] : [];

    public ValueTask<GovernedCommandInstallation?> ResolveAsync(string tenant, CancellationToken cancellationToken)
        => ValueTask.FromResult(Installation?.Tenant == tenant ? Installation : null);

    public ValueTask<bool> AuthorizeAsync(GovernedCommandInstallation installation, GovernedCommandContext context,
        GovernedCommandPhase phase, CancellationToken cancellationToken)
        => ValueTask.FromResult(phase != DeniedPhase && context.Request.Command.Tenant == installation.Tenant
            && context.Request.PrincipalId == "operator-1" && context.Request.PrincipalType == "human"
            && context.Origin is "owner-workload" or "rotated-owner-workload"
            && context.Request.Evidence.TryGetProperty("caseId", out var evidence)
            && evidence.GetString() == "case-live-a13");

    public ValueTask<byte[]> RentIndexKeyAsync(GovernedCommandInstallation installation, CancellationToken cancellationToken)
        => ValueTask.FromResult(_index.ToArray());

    public ValueTask<byte[]> RentProtectionKeyAsync(GovernedCommandInstallation installation, CancellationToken cancellationToken)
        => ValueTask.FromResult(_protection.ToArray());

    public ValueTask<bool> AuthorizeErasureAsync(GovernedCommandInstallation installation, AggregateIdentity target,
        string evidence, CancellationToken cancellationToken)
        => ValueTask.FromResult(ErasureApproved && target.TenantId == installation.Tenant && evidence == "exact-erasure-approval");
}
