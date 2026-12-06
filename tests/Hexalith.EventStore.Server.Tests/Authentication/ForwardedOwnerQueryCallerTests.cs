using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Contracts.Queries;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

public sealed class ForwardedOwnerQueryCallerTests
{
    private const string Issuer = "https://identity.test/";
    private const string HumanAudience = "eventstore-human";
    private const string ForwardedAudience = "chatbot-human";

    [Theory]
    [InlineData("valid-subject")]
    [InlineData("valid-tenant")]
    [InlineData("wrong-actor")]
    [InlineData("wrong-tenant")]
    [InlineData("wrong-audience")]
    [InlineData("wrong-issuer")]
    [InlineData("expired")]
    [InlineData("service")]
    [InlineData("delegated")]
    [InlineData("duplicate-tenant")]
    [InlineData("tenants")]
    [InlineData("tenant_id")]
    [InlineData("tid")]
    [InlineData("missing")]
    [InlineData("invalid-scope")]
    public async Task ReauthenticatesOnlyTheExactUnprivilegedHuman(string scenario)
    {
        string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ForwardedOwnerQueryCaller.AudienceKey] = ForwardedAudience,
        });
        builder.Services.AddSingleton<IOptions<EventStoreAuthenticationOptions>>(Options.Create(new EventStoreAuthenticationOptions
        {
            Issuer = Issuer,
            Audience = HumanAudience,
            SigningKey = signingKey,
        }));
        builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
        builder.Services.AddTransient<IClaimsTransformation, EventStoreClaimsTransformation>();
        builder.Services.AddAuthentication().AddJwtBearer().AddJwtBearer(ForwardedOwnerQueryCaller.Scheme, static _ => { });
        await using WebApplication app = builder.Build();
        await using AsyncServiceScope services = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = services.ServiceProvider };

        Claim[] claims =
        [
            new("sub", scenario == "wrong-actor" ? "actor-b" : "actor-a"),
            new("eventstore:surface", scenario == "service" ? "service" : "ui"),
            new("eventstore:tenant", scenario == "wrong-tenant" ? "tenant-b" : "tenant-a"),
            new("eventstore:permission", "permission-that-must-not-be-forwarded"),
        ];
        bool tenantAlias = scenario is "tenants" or "tenant_id" or "tid";
        if (tenantAlias)
        {
            claims = [claims[0], claims[1], new(scenario, "tenant-a")];
        }
        if (scenario == "delegated") claims = [.. claims, new("act", "{\"sub\":\"delegator\"}")];
        if (scenario == "duplicate-tenant") claims = [.. claims, new("eventstore:tenant", "TENANT-A")];
        DateTime now = DateTime.UtcNow;
        if (scenario != "missing")
        {
            string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Issuer = scenario == "wrong-issuer" ? "https://other.test/" : Issuer,
                Audience = scenario == "wrong-audience" ? HumanAudience : ForwardedAudience,
                IssuedAt = now.AddMinutes(-10),
                NotBefore = now.AddMinutes(-10),
                Expires = scenario == "expired" ? now.AddMinutes(-5) : now.AddMinutes(5),
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
            });
            context.Request.Headers.Authorization = $"Bearer {token}";
        }

        bool tenantScope = scenario == "valid-tenant";
        var query = new SubmitQueryRequest(tenantScope ? "tenant-a" : "system", "owners", "tenant-a", "ResolveOwner");
        var request = new BoundOwnerQueryRequest(query, "actor-a");
        if (tenantAlias)
        {
            AuthenticateResult bearer = await context.AuthenticateAsync(ForwardedOwnerQueryCaller.Scheme);
            bearer.Succeeded.ShouldBeTrue();
            bearer.Principal.ShouldNotBeNull().Identities.Single(identity => !identity.IsAuthenticated)
                .FindFirst("eventstore:tenant").ShouldNotBeNull().Value.ShouldBe("tenant-a");
        }
        QueryCallerAuthority? authority = await ForwardedOwnerQueryCaller.AuthenticateAsync(context, request,
            tenantScope || scenario == "invalid-scope" ? "tenant" : "tenant-subject");

        if (scenario is "valid-subject" or "valid-tenant")
        {
            authority.ShouldNotBeNull();
            authority.Origin.ShouldBe("delegated-owner-query");
            authority.Roles.ShouldBeEmpty();
            authority.Permissions.ShouldBeEmpty();
            authority.OriginatingContext.ShouldNotBeNull().OriginalActorId.ShouldBe("actor-a");
            (await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme)).Succeeded.ShouldBeFalse();
        }
        else
        {
            authority.ShouldBeNull();
        }
    }
}
