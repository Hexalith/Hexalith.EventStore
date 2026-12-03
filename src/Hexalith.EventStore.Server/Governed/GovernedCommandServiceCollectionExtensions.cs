using Dapr.Client;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>Opt-in registration for the independently qualified owner implementation.</summary>
public static class GovernedCommandServiceCollectionExtensions
{
    /// <summary>
    /// Adds the owner and publication recovery. Also register a current <see cref="IGovernedCommandAuthority"/>
    /// and exact <see cref="IGovernedCommandContract"/> implementations, and configure owner-exclusive domains.
    /// Registration alone grants no qualification or authorization.
    /// </summary>
    public static IServiceCollection AddEventStoreGovernedCommands(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(sp => new GovernedCommandOwner(sp.GetRequiredService<DaprClient>(),
            sp.GetRequiredService<IGovernedCommandAuthority>(), sp.GetServices<IGovernedCommandContract>(),
            sp.GetService<TimeProvider>() ?? TimeProvider.System, sp.GetRequiredService<GovernedCommandDomains>()));
        _ = services.AddHostedService<GovernedPublicationWorker>();
        return services;
    }
}
