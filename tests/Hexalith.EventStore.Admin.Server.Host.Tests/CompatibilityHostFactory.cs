using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Hexalith.EventStore.Admin.Server.Host.Tests;

/// <summary>Sets the legacy profile before the minimal host chooses its service graph.</summary>
public class CompatibilityHostFactory : WebApplicationFactory<Program>
{
    /// <inheritdoc/>
    protected override IHost CreateHost(IHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["AdminServer:Profile"] = "Compatibility" }));
        return base.CreateHost(builder);
    }
}
