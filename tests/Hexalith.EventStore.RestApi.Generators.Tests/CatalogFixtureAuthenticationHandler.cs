using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.RestApi.Generators.Tests;

/// <summary>Real JWT authentication for the generated controller's Kestrel fixtures.</summary>
internal static class CatalogFixtureAuthenticationHandler
{
    internal static readonly string Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    internal static WebApplicationBuilder CreateBuilder(string environment = "Development")
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Logging.ClearProviders().AddSimpleConsole().AddFilter((category, _) => category == typeof(JwtHostInventory).FullName);
        builder.Configuration["Authentication:JwtBearer:Issuer"] = "catalog-test";
        builder.Configuration["Authentication:JwtBearer:Audience"] = "generated";
        builder.Configuration["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256";
        builder.Configuration["Authentication:JwtBearer:SigningKey"] = Key;
        builder.Services.AddEventStoreHumanBearer();
        builder.Services.AddEventStoreWorkloadPolicies(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme, []);
        builder.Services.AddAuthorization(options => options.AddPolicy(EventStoreHttpHostSecurityExtensions.HumanPolicy,
            EventStoreHttpHostSecurityExtensions.CreateHumanPolicy()));
        return builder;
    }

    /// <summary>Signs a human bearer with only the requested surface and permission grants.</summary>
    internal static string Token(string audience = "generated", string? surface = null, params string[] permissions)
    {
        var claims = new Dictionary<string, object> { ["sub"] = "test-user", ["eventstore:tenant"] = "tenant-a" };
        if (surface is not null)
        {
            claims["eventstore:surface"] = surface;
        }

        if (permissions.Length > 0)
        {
            claims["eventstore:permission"] = permissions;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "catalog-test",
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(2),
            Claims = claims,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256),
        });
    }
}
