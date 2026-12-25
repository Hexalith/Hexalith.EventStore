using System.Security.Cryptography;
using System.Text;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Identity;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Projections;

/// <summary>Admits only the exact independently certified tenant census under mandatory write fencing.</summary>
public sealed class SharedProjectionCoverageAuthority(
    ISharedProjectionCoverageSource source,
    IOptions<SharedProjectionSourceCaptureOptions> capture,
    TimeProvider clock,
    string storageIdentity) : IInstallationCoverageAuthority
{
    /// <summary>Scans the frozen source, reconciles the complete inventory, then requests durable installation.</summary>
    public async Task<bool> InstallAsync(SharedProjectionSourceScope scope, IActorProxyFactory proxies,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(proxies);
        cancellationToken.ThrowIfCancellationRequested();
        if (Current(scope) is not { AllowInstallation: true } grant) return false;
        var owners = new SortedDictionary<string, AggregateIdentity>(StringComparer.Ordinal);
        await foreach (string key in source.ScanMetadataKeysAsync(grant, cancellationToken)
            .WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (owners.Count >= grant.InitialOwnerCount || string.IsNullOrEmpty(key)
                || key.Split(':') is not [var tenant, var domain, var id, "metadata"]
                || tenant != scope.TenantId || domain != scope.Domain) return false;
            AggregateIdentity owner;
            try { owner = new(tenant, domain, id); }
            catch (ArgumentException) { return false; }
            if (owner.MetadataKey != key || !owners.TryAdd(owner.ActorId, owner)) return false;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var installation = new SharedProjectionSourceInstallation(scope, grant.CoverageReceipt,
            grant.WriterEnforcementReceipt, grant.InitialOwnerCount == 0, [.. owners.Values]);
        if (Current(scope) != grant || !await AuthorizeInstallationAsync(installation).ConfigureAwait(false)) return false;
        var actor = proxies.CreateActorProxy<ISharedProjectionSourceRosterActor>(
            new ActorId(scope.ActorId), SharedProjectionSourceRosterActor.ActorTypeName);
        return await actor.InstallAsync(installation).ConfigureAwait(false) && Current(scope) == grant;
    }

    /// <inheritdoc/>
    public Task<bool> AuthorizeInstallationAsync(SharedProjectionSourceInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (Current(installation.Scope) is not { AllowInstallation: true } grant
            || installation.CoverageReceipt != grant.CoverageReceipt
            || installation.WriterEnforcementReceipt != grant.WriterEnforcementReceipt
            || installation.IsCleanInstall != (grant.InitialOwnerCount == 0)
            || installation.InitialOwners is null || installation.InitialOwners.Count != grant.InitialOwnerCount)
            return Task.FromResult(false);

        string? preceding = null;
        foreach (var owner in installation.InitialOwners)
        {
            if (owner is null || owner.TenantId != grant.Scope.TenantId || owner.Domain != grant.Scope.Domain
                || string.CompareOrdinal(preceding, owner.ActorId) >= 0) return Task.FromResult(false);
            preceding = owner.ActorId;
        }
        return Task.FromResult(OwnersDigest(installation.InitialOwners) == grant.InitialOwnersDigest);
    }

    /// <inheritdoc/>
    public Task<bool> AuthorizeWriteAsync(SharedProjectionSourceScope scope, AggregateIdentity identity, string intentId)
        => Task.FromResult(scope is not null && identity is not null && identity.TenantId == scope.TenantId && identity.Domain == scope.Domain
            && !string.IsNullOrWhiteSpace(intentId) && intentId.Length <= 256
            && Current(scope) is { AllowInstallation: false });

    /// <inheritdoc/>
    public Task<bool> AuthorizeCaptureAsync(SharedProjectionSourceScope scope, string operationId)
        => Task.FromResult(scope is not null && !string.IsNullOrWhiteSpace(operationId) && operationId.Length <= 256
            && Current(scope) is { AllowInstallation: false } grant && grant.CaptureOperationId == operationId);

    /// <summary>Rejects replacement evidence that belongs to a different installed census.</summary>
    internal bool Matches(SharedProjectionSourceScope scope, SharedProjectionSourceRosterState root)
        => Current(scope) is { } grant && root.CoverageReceipt == grant.CoverageReceipt
            && root.WriterEnforcementReceipt == grant.WriterEnforcementReceipt
            && root.InitialOwnersDigest == grant.InitialOwnersDigest
            && root.IsCleanInstall == (grant.InitialOwnerCount == 0)
            && root.OwnerCount >= grant.InitialOwnerCount && root.OwnerCount <= SharedProjectionSourceRosterActor.MaxOwners;

    /// <summary>Computes the canonical identity used by both the census verifier and the roster.</summary>
    internal static string OwnersDigest(IEnumerable<AggregateIdentity> owners)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n',
            owners.Select(owner => owner.ActorId).Order(StringComparer.Ordinal)))));

    private SharedProjectionCoverageGrant? Current(SharedProjectionSourceScope scope)
    {
        if (scope is null || string.IsNullOrWhiteSpace(storageIdentity) || !capture.Value.RequiresRegistration(scope.Domain)
            || source.GetCurrent(scope) is not { } grant || grant.Scope != scope
            || grant.StorageIdentity != storageIdentity || string.IsNullOrWhiteSpace(grant.CoverageReceipt)
            || string.IsNullOrWhiteSpace(grant.WriterEnforcementReceipt)
            || grant.WriterEnforcementReceipt == grant.CoverageReceipt
            || grant.InitialOwnerCount is < 0 or > SharedProjectionSourceRosterActor.MaxOwners
            || grant.InitialOwnersDigest is not { Length: 64 }
            || !grant.InitialOwnersDigest.All(char.IsAsciiHexDigitUpper)) return null;
        DateTimeOffset now = clock.GetUtcNow();
        return grant.ValidFrom <= now && now < grant.ValidUntil ? grant : null;
    }
}
