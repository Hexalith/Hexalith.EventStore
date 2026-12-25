using System.Text;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore;

/// <summary>Exercises the actual host's bearer handler with isolated request scopes and fixture-only signing material.</summary>
internal static class JwtHostConformance
{
    internal static async Task CheckHumanAsync(IServiceProvider services, string issuer, string audience, string testKey)
    {
        services.GetRequiredService<JwtHostInventory>().Report["Bearer/human-bearer"].ShouldMatch("^[a-f0-9]{64}/[a-f0-9]{64}$");
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(testKey));
        var wrong = new SymmetricSecurityKey(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
        foreach (string scenario in new[] { "valid", "algorithm", "issuer", "audience", "signature", "expired", "role", "tenant" })
        {
            DateTime now = DateTime.UtcNow;
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = scenario == "issuer" ? issuer + "/other" : issuer,
                Audience = scenario == "audience" ? audience + "/other" : audience,
                IssuedAt = now.AddMinutes(-5),
                NotBefore = now.AddMinutes(-5),
                Expires = scenario == "expired" ? now.AddMinutes(-2) : now.AddMinutes(2),
                SigningCredentials = new(scenario == "signature" ? wrong : key, scenario == "algorithm" ? "HS384" : "HS256"),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "subject",
                    ["role"] = scenario == "role" ? true : "Reader",
                    ["eventstore:tenant"] = scenario == "tenant" ? "*" : "tenant-one",
                },
            };
            await using AsyncServiceScope scope = services.CreateAsyncScope();
            var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            http.Request.Headers.Authorization = "Bearer " + new JsonWebTokenHandler().CreateToken(descriptor);
            AuthenticateResult result = await http.AuthenticateAsync("Bearer");
            result.Succeeded.ShouldBe(scenario == "valid", scenario);
        }
    }
}
