using Hexalith.EventStore.Server.Projections;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Configuration;

/// <summary>Explicitly binds the roster actor and installation operator to the same authority.</summary>
public static class SharedProjectionCoverageServiceCollectionExtensions
{
    /// <summary>Requires a trusted provider for the exact actor store. Does not enable domains or install a roster.</summary>
    public static IServiceCollection AddEventStoreSharedProjectionCoverage(
        this IServiceCollection services, string storageIdentity, ISharedProjectionCoverageSource source)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(storageIdentity);
        ArgumentNullException.ThrowIfNull(source);
        if (services.Any(item => item.ServiceType == typeof(IInstallationCoverageAuthority)
            || item.ServiceType == typeof(SharedProjectionCoverageAuthority)))
            throw new InvalidOperationException("A shared projection installation authority is already registered.");
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new SharedProjectionCoverageAuthority(source,
            provider.GetRequiredService<IOptions<SharedProjectionSourceCaptureOptions>>(),
            provider.GetRequiredService<TimeProvider>(), storageIdentity));
        services.AddSingleton<IInstallationCoverageAuthority>(provider => provider.GetRequiredService<SharedProjectionCoverageAuthority>());
        return services;
    }
}
