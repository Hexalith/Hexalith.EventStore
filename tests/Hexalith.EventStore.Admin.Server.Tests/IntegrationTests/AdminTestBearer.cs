using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;

internal static class AdminTestBearer
{
    internal const string Scheme = JwtBearerDefaults.AuthenticationScheme;
    private static readonly JwtBearerAuthenticationOptions Options = new()
    {
        Issuer = "integration-test",
        Audience = "admin-integration",
        AllowedAlgorithms = ["HS256"],
        SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
    };

    internal static void Configure(JwtBearerOptions options)
    {
        JwtBearerAuthenticationContract.Configure(options, Options);
        options.Events.OnTokenValidated = HumanClaimsNormalization.OnHumanTokenValidatedAsync;
        options.IncludeErrorDetails = false;
    }

    internal static AuthenticationHeaderValue Header(IEnumerable<Claim> claims, string subject = "admin-test-user")
    {
        var token = new JwtSecurityToken(
            Options.Issuer, Options.Audience, claims.Prepend(new Claim("sub", subject)),
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
            new SigningCredentials(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(Options.SigningKey!)),
                SecurityAlgorithms.HmacSha256));
        return new AuthenticationHeaderValue(Scheme, new JwtSecurityTokenHandler().WriteToken(token));
    }
}
