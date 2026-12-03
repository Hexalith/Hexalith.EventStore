using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>
/// Owner-supplied current authority. Register only for independently qualified fresh installations with
/// no legacy or raw writers, owner-isolated component credentials, and lifetime key/erasure custody.
/// </summary>
public interface IGovernedCommandAuthority
{
    /// <summary>Lists independently enrolled tenants for downstream publication recovery.</summary>
    IReadOnlyList<string> EnrolledTenants { get; }

    /// <summary>Returns the current exact qualified installation, or null if unqualified or revoked.</summary>
    ValueTask<GovernedCommandInstallation?> ResolveAsync(string tenant, CancellationToken cancellationToken);

    /// <summary>Verifies current actor, origin, exact typed binding and evidence for this phase.</summary>
    ValueTask<bool> AuthorizeAsync(GovernedCommandInstallation installation, GovernedCommandContext context,
        GovernedCommandPhase phase, CancellationToken cancellationToken);

    /// <summary>Returns a copy of the stable 32-byte owner index key (never rotate it in place).</summary>
    ValueTask<byte[]> RentIndexKeyAsync(GovernedCommandInstallation installation, CancellationToken cancellationToken);

    /// <summary>Returns a copy of the exact retained 32-byte owner protection key for the installation.</summary>
    ValueTask<byte[]> RentProtectionKeyAsync(GovernedCommandInstallation installation, CancellationToken cancellationToken);

    /// <summary>Verifies exact owner-authorized aggregate erasure, retention eligibility and absence of applicable holds.</summary>
    ValueTask<bool> AuthorizeErasureAsync(GovernedCommandInstallation installation, AggregateIdentity target,
        string evidence, CancellationToken cancellationToken);
}
