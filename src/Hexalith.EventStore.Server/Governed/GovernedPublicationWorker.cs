using Hexalith.EventStore.Server.Events;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>Recovers publication from the authoritative governed outbox, including across restart.</summary>
internal sealed partial class GovernedPublicationWorker(IServiceScopeFactory scopes, ILogger<GovernedPublicationWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var tick = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await tick.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            using IServiceScope scope = scopes.CreateScope();
            if (scope.ServiceProvider.GetService<GovernedCommandOwner>() is not { } owner)
                return;
            foreach (string tenant in owner.PublicationTenants)
            {
                try
                {
                    await owner.DrainAsync(tenant, scope.ServiceProvider.GetRequiredService<IEventPublisher>(), stoppingToken)
                        .ConfigureAwait(false);
                }
                catch (Exception) when (!stoppingToken.IsCancellationRequested)
                {
                    DrainRetained(logger);
                }
            }
        }
    }

    [LoggerMessage(EventId = 3710, Level = LogLevel.Warning, Message = "Governed publication work retained for recovery.")]
    private static partial void DrainRetained(ILogger logger);
}
