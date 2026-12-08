using global::Aspire.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Runs only native model readiness monitoring and stops it before its service provider is disposed.</summary>
internal sealed class DevelopmentCatalogModelReadiness : IAsyncDisposable
{
    private static readonly Type ResourceHealthCheckServiceType = typeof(DistributedApplication).Assembly
        .GetTypes()
        .Single(type => type.Name == "ResourceHealthCheckService" && typeof(IHostedService).IsAssignableFrom(type));

    private readonly IHostedService _service;
    private readonly bool _ownsInstance;

    private DevelopmentCatalogModelReadiness(IHostedService service, bool ownsInstance)
    {
        _service = service;
        _ownsInstance = ownsInstance;
    }

    /// <summary>Starts Aspire's readiness monitor without starting DCP or application resources.</summary>
    /// <param name="services">The model application's services.</param>
    /// <param name="token">The startup cancellation token.</param>
    /// <returns>The scope that awaits monitor shutdown.</returns>
    internal static async Task<DevelopmentCatalogModelReadiness> StartAsync(IServiceProvider services, CancellationToken token)
    {
        // Resolve ResourceHealthCheckService directly instead of enumerating IEnumerable<IHostedService>,
        // which eagerly activates Aspire's OrchestratorHostService/DcpExecutor and triggers a 10s dispose timeout.
        IHostedService? registered = services.GetService(ResourceHealthCheckServiceType) as IHostedService;
        bool ownsInstance = registered is null;
        IHostedService service = registered ?? (IHostedService)ActivatorUtilities.CreateInstance(services, ResourceHealthCheckServiceType);
        await service.StartAsync(token).ConfigureAwait(false);
        return new(service, ownsInstance);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await _service.StopAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            if (_ownsInstance)
            {
                if (_service is IAsyncDisposable asyncDisposable)
                {
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                }
                else if (_service is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }
    }
}
