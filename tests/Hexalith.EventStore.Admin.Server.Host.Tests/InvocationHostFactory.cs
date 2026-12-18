using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Hexalith.EventStore.Admin.Server.Host.Tests;

/// <summary>Optionally selects the invocation profile before the minimal host chooses its services.</summary>
internal sealed class InvocationHostFactory(bool explicitProfile) : WebApplicationFactory<Program>
{
    /// <inheritdoc/>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        if (explicitProfile)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["AdminServer:Profile"] = "InvocationOnly" }));
        }

        return base.CreateHost(builder);
    }
}
