using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using Shouldly;

namespace Hexalith.EventStore;

/// <summary>Starts the application entry point and verifies the cause of each configuration refusal.</summary>
internal static class JwtHostStartupConformance
{
    internal static async Task CheckAsync<T>(WebApplicationFactory<T> application, string section)
        where T : class
    {
        foreach ((string environment, bool allow) in new[] { ("Production", true), ("Production", false), ("Staging", false) })
        {
            string secret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            await using var factory = application.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environment);
                builder.UseSetting("DAPR_HTTP_PORT", "3500");
                builder.UseSetting("APP_API_TOKEN", Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [section + ":Authority"] = null,
                    [section + ":Issuer"] = "fixture",
                    [section + ":Audience"] = "test-host",
                    [section + ":SigningKey"] = secret,
                    [section + ":AllowedAlgorithms:0"] = "HS256",
                    [section + ":AllowInsecureSymmetricKey"] = allow.ToString(),
                }));
            });
            Exception? failure = Record.Exception(() => { using HttpClient client = factory.CreateClient(); });
            string message = failure.ShouldNotBeNull().ToString();
            message.ShouldContain(environment == "Production" ? "forbidden in Production" : "Development-only");
            message.ShouldNotContain(secret);
        }
    }
}
