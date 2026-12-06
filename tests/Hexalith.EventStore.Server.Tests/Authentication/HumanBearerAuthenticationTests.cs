using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

public sealed class HumanBearerAuthenticationTests
{
    [Fact]
    public async Task ProductionConfigurationVerifiesIssuerAudienceKeyAlgorithmAndAuthoritySchema()
    {
        const string issuer = "https://authority.example.test/issuer";
        const string audience = "eventstore-human";
        using RSA rsa = RSA.Create(2048);
        using RSA wrongRsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(rsa);
        var wrongKey = new RsaSecurityKey(wrongRsa);
        var oidc = new OpenIdConnectConfiguration { Issuer = issuer };
        oidc.SigningKeys.Add(signingKey);
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
        });
        var configuration = new EventStoreAuthenticationOptions
        {
            Authority = issuer,
            Issuer = issuer,
            Audience = audience,
            AllowedAlgorithms = [SecurityAlgorithms.RsaSha256],
            RequireHttpsMetadata = true,
        };
        JwtBearerAuthenticationContract.Validate(configuration, builder.Environment, "Authentication:JwtBearer")
            .Succeeded.ShouldBeTrue();
        builder.Services.AddSingleton<IOptions<EventStoreAuthenticationOptions>>(Options.Create(configuration));
        builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
        builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(oidc));
        builder.Services.AddTransient<IClaimsTransformation, EventStoreClaimsTransformation>();
        builder.Services.AddAuthentication().AddJwtBearer();

        await using WebApplication app = builder.Build();
        foreach ((string scenario, string token, bool allowed) in new (string, string, bool)[]
        {
            ("valid", CreateToken(issuer, audience, signingKey, SecurityAlgorithms.RsaSha256, true), true),
            ("issuer", CreateToken(issuer + "/other", audience, signingKey, SecurityAlgorithms.RsaSha256, true), false),
            ("audience", CreateToken(issuer, "other-audience", signingKey, SecurityAlgorithms.RsaSha256, true), false),
            ("key", CreateToken(issuer, audience, wrongKey, SecurityAlgorithms.RsaSha256, true), false),
            ("algorithm", CreateToken(issuer, audience, signingKey, SecurityAlgorithms.RsaSha384, true), false),
            ("string schema", CreateToken(issuer, audience, signingKey, SecurityAlgorithms.RsaSha256, "true"), false),
            ("array schema", CreateToken(issuer, audience, signingKey, SecurityAlgorithms.RsaSha256, new[] { true }), false),
        })
        {
            await using AsyncServiceScope requestServices = app.Services.CreateAsyncScope();
            var http = new DefaultHttpContext { RequestServices = requestServices.ServiceProvider };
            http.Request.Headers.Authorization = $"Bearer {token}";

            AuthenticateResult result = await http.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);

            result.Succeeded.ShouldBe(allowed, scenario);
            if (allowed)
            {
                ClaimsPrincipal principal = result.Principal.ShouldNotBeNull();
                GlobalAdministratorHelper.IsGlobalAdministrator(principal).ShouldBeTrue();
                principal.FindAll("eventstore:tenant").Select(claim => claim.Value).ShouldBe(["tenant-a"]);
            }
        }

        await using AsyncServiceScope wrongKindServices = app.Services.CreateAsyncScope();
        var wrongKindContext = new DefaultHttpContext { RequestServices = wrongKindServices.ServiceProvider };
        string wrongKindToken = CreateToken(issuer, audience, signingKey, SecurityAlgorithms.RsaSha256, true, workload: true);
        wrongKindContext.Request.Headers.Authorization = $"Bearer {wrongKindToken}";
        AuthenticateResult wrongKindResult = await wrongKindContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
        wrongKindResult.Succeeded.ShouldBeTrue();
        ClaimsPrincipal wrongKind = wrongKindResult.Principal.ShouldNotBeNull();
        EventStoreHttpHostSecurityExtensions.IsHuman(wrongKind).ShouldBeFalse();
        GlobalAdministratorHelper.IsGlobalAdministrator(wrongKind).ShouldBeFalse();
        wrongKind.FindAll("eventstore:tenant").ShouldBeEmpty();
    }

    private static string CreateToken(string issuer, string audience, SecurityKey key, string algorithm, object global, bool workload = false)
    {
        var token = new JwtSecurityToken(issuer, audience, [new Claim("sub", "admin"), new Claim("tenant_id", "TENANT-A")],
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5), new SigningCredentials(key, algorithm));
        token.Payload["global_admin"] = global;
        if (workload)
        {
            token.Payload[EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType] = "test-workload";
            token.Payload["eventstore:tenant"] = "tenant-a";
        }

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
