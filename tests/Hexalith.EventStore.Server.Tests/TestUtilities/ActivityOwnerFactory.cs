extern alias eventstore;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;

using Dapr.Client;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.Server.Tests.TestUtilities;

/// <summary>Boots the actual receiver with ephemeral credentials and a specified operational store.</summary>
internal sealed class ActivityOwnerFactory(DaprClient state, Action<IServiceCollection>? configure = null)
    : WebApplicationFactory<eventstore::Program>
{
    /// <summary>Independent receiver channel.</summary>
    internal string Channel { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Shared trusted test issuer settings.</summary>
    internal Dictionary<string, string?> Settings { get; } = new()
    {
        ["Authentication:JwtBearer:Authority"] = "",
        ["Authentication:JwtBearer:Issuer"] = "activity-issuer",
        ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
        ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
        ["Authentication:JwtBearer:SigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
    };

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["APP_API_TOKEN"] = Channel,
                ["EventStore:CommandStatus:StateStoreName"] = "statestore",
            }));
        builder.ConfigureTestServices(services =>
        {
            WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService(services);
            services.RemoveAll<DaprClient>();
            services.AddSingleton(state);
            configure?.Invoke(services);
        });
    }

    /// <summary>Issues a locally signed test bearer with explicit permissions and tenant restrictions.</summary>
    internal string Human(string subject = "alice", string tenant = "tenant-a", bool global = false,
        string permission = "admin:streams:activity:read", string domain = "orders")
        => Token("hexalith-eventstore", new()
        {
            ["sub"] = subject, ["global_admin"] = global, ["eventstore:tenant"] = tenant,
            ["eventstore:domain"] = domain, ["eventstore:permission"] = new[] { "admin:read", permission },
        });

    /// <summary>Signs the supplied assertion claims.</summary>
    internal string Token(string audience, Dictionary<string, object> claims, int lifetime = 120)
    {
        DateTime now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Issuer = Settings["Authentication:JwtBearer:Issuer"],
            Audience = audience, Claims = claims, IssuedAt = now, Expires = now.AddSeconds(lifetime),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(Settings["Authentication:JwtBearer:SigningKey"]!)), SecurityAlgorithms.HmacSha256),
        });
    }
}
