using Dapr.Client;

using Hexalith.EventStore.Contracts.Secrets;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Client.Secrets;

/// <summary>
/// Dependency-injection registration helpers for the EventStore-owned DAPR OpenBao secret provider.
/// </summary>
public static class DaprSecretProviderServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="DaprOpenBaoSecretProvider"/> as the singleton <see cref="IApplicationSecretProvider"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional callback to configure <see cref="DaprOpenBaoSecretProviderOptions"/>.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddEventStoreDaprSecrets(
        this IServiceCollection services,
        Action<DaprOpenBaoSecretProviderOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        _ = services.AddOptions<DaprOpenBaoSecretProviderOptions>();
        if (configure is not null)
        {
            _ = services.Configure(configure);
        }

        services.TryAddSingleton<IApplicationSecretProvider>(static sp => new DaprOpenBaoSecretProvider(
            () => sp.GetService<DaprClient>(),
            sp.GetRequiredService<IOptions<DaprOpenBaoSecretProviderOptions>>(),
            sp.GetRequiredService<TimeProvider>(),
            sp.GetService<ILogger<DaprOpenBaoSecretProvider>>()));
        return services;
    }
}
