extern alias admin;

using Dapr.Client;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Runs the compatibility controller with its production service and a durable command receiver.</summary>
internal sealed class ProvisioningAdminFactory(DaprClient state, Dictionary<string, string?> settings)
    : WebApplicationFactory<admin::Program>
{
    /// <summary>Gets the number of commands sent by this host.</summary>
    internal int Dispatches => _receivers.Sum(receiver => receiver.Attempts);

    /// <summary>Optional transport to the receiving HTTP host for tests that exercise the downstream business service.</summary>
    internal Func<HttpMessageHandler>? Receiver { get; init; }

    /// <summary>Gets whether to simulate a lost acknowledgement.</summary>
    internal bool LoseResponse { get; init; }

    private readonly System.Collections.Concurrent.ConcurrentBag<ProvisioningReceiver> _receivers = [];

    /// <inheritdoc/>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["AdminServer:Profile"] = "Compatibility" }));
        return base.CreateHost(builder);
    }

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton(state);
            // Keep the periodic health writer stationary while comparing two store snapshots.
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(DateTimeOffset.UtcNow));
            services.AddHttpClient(string.Empty).ConfigurePrimaryHttpMessageHandler(() =>
            {
                if (Receiver is not null)
                {
                    return Receiver();
                }

                var receiver = new ProvisioningReceiver(state, LoseResponse);
                _receivers.Add(receiver);
                return receiver;
            });
        });
    }
}
