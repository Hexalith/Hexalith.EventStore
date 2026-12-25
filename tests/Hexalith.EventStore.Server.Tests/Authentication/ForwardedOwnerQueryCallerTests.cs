using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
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
    [InlineData("wrong-signature")]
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
        string wrongSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var logs = new CapturingLoggerProvider();
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ForwardedOwnerQueryCaller.AudienceKey] = ForwardedAudience,
        });
        builder.Logging.AddProvider(logs);
        builder.Services.AddSingleton<IOptions<EventStoreAuthenticationOptions>>(Options.Create(new EventStoreAuthenticationOptions
        {
            Issuer = Issuer,
            Audience = HumanAudience,
            AllowedAlgorithms = ["HS256"],
            SigningKey = signingKey,
        }));
        builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
        builder.Services.AddTransient<IClaimsTransformation, EventStoreClaimsTransformation>();
        builder.Services.AddAuthentication().AddJwtBearer().AddJwtBearer(ForwardedOwnerQueryCaller.Scheme, static _ => { });
        await using WebApplication app = builder.Build();
        await using AsyncServiceScope services = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = services.ServiceProvider };
        context.Request.Path = "/api/v1/queries/owner-authority/workload";
        context.Request.Headers["X-Correlation-ID"] = "qcl6-forwarded-correlation";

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
        string? token = null;
        if (scenario != "missing")
        {
            string keyToUse = scenario == "wrong-signature" ? wrongSigningKey : signingKey;
            token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Issuer = scenario == "wrong-issuer" ? "https://other.test/" : Issuer,
                Audience = scenario == "wrong-audience" ? HumanAudience : ForwardedAudience,
                IssuedAt = now.AddMinutes(-10),
                NotBefore = now.AddMinutes(-10),
                Expires = scenario == "expired" ? now.AddMinutes(-5) : now.AddMinutes(5),
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyToUse)), SecurityAlgorithms.HmacSha256),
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
            bearer.Principal.ShouldNotBeNull().FindAll("eventstore:tenant").ShouldBeEmpty();
        }
        ForwardedOwnerQueryAuthenticationResult forwarded = await ForwardedOwnerQueryCaller.AuthenticateAsync(context, request,
            tenantScope || scenario == "invalid-scope" ? "tenant" : "tenant-subject");
        forwarded.VerifierUnavailable.ShouldBeFalse();
        QueryCallerAuthority? authority = forwarded.Authority;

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

        string? expectedFailureReason = scenario switch
        {
            "wrong-audience" => WorkloadAuthenticationReasons.AudienceInvalid,
            "wrong-issuer" => WorkloadAuthenticationReasons.IssuerInvalid,
            "wrong-signature" => WorkloadAuthenticationReasons.SignatureInvalid,
            "expired" => WorkloadAuthenticationReasons.AssertionExpired,
            "duplicate-tenant" => WorkloadAuthenticationReasons.AssertionInvalid,
            _ => null,
        };
        if (expectedFailureReason is not null)
        {
            string denial = logs.Messages
                .Where(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal))
                .ShouldHaveSingleItem(scenario);
            denial.ShouldContain($"Scheme={ForwardedOwnerQueryCaller.Scheme}", Case.Sensitive, scenario);
            denial.ShouldContain($"Reason={expectedFailureReason}", Case.Sensitive, scenario);
            denial.ShouldContain("StatusCode=403", Case.Sensitive, scenario);
            denial.ShouldContain("CorrelationId=qcl6-forwarded-correlation", Case.Sensitive, scenario);
            if (token is not null)
            {
                logs.Messages.ShouldAllBe(message => !message.Contains(token, StringComparison.Ordinal));
            }
        }
    }

    /// <summary>Prefetches OIDC configuration and reports verifier unavailability with bounded telemetry on outages.</summary>
    [Fact]
    public async Task AuthorityModeOutage_ReturnsVerifierUnavailableWithBoundedTelemetryAndRecoversWhenAvailable()
    {
        using RSA rsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(rsa) { KeyId = "qcl6-oidc-key" };
        var logs = new CapturingLoggerProvider();
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ForwardedOwnerQueryCaller.AudienceKey] = ForwardedAudience,
        });
        builder.Logging.AddProvider(logs);
        builder.Services.AddSingleton<IOptions<EventStoreAuthenticationOptions>>(Options.Create(new EventStoreAuthenticationOptions
        {
            Authority = Issuer,
            Issuer = Issuer,
            Audience = HumanAudience,
            AllowedAlgorithms = [SecurityAlgorithms.RsaSha256],
            RequireHttpsMetadata = true,
        }));
        builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
        builder.Services.AddTransient<IClaimsTransformation, EventStoreClaimsTransformation>();
        builder.Services.AddAuthentication().AddJwtBearer().AddJwtBearer(ForwardedOwnerQueryCaller.Scheme, static _ => { });
        await using WebApplication app = builder.Build();
        JwtBearerOptions bearerOptions = app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(ForwardedOwnerQueryCaller.Scheme);

        DateTime now = DateTime.UtcNow;
        string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new("sub", "actor-a"),
                new("eventstore:surface", "ui"),
                new("eventstore:tenant", "tenant-a"),
            ]),
            Issuer = Issuer,
            Audience = ForwardedAudience,
            IssuedAt = now.AddMinutes(-1),
            NotBefore = now.AddMinutes(-1),
            Expires = now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256),
        });
        var request = new BoundOwnerQueryRequest(
            new SubmitQueryRequest("tenant-a", "owners", "tenant-a", "ResolveOwner"),
            "actor-a");

        bearerOptions.ConfigurationManager = new UnavailableConfigurationManager();
        await using (AsyncServiceScope outageScope = app.Services.CreateAsyncScope())
        {
            using var activity = new Activity("qcl6-oidc-outage-test").Start();
            var outageContext = new DefaultHttpContext { RequestServices = outageScope.ServiceProvider };
            outageContext.Request.Path = "/api/v1/queries/owner-authority/workload";
            outageContext.Request.Headers["X-Correlation-ID"] = "qcl6-oidc-outage";
            outageContext.Request.Headers.Authorization = $"Bearer {token}";

            ForwardedOwnerQueryAuthenticationResult outage = await ForwardedOwnerQueryCaller.AuthenticateAsync(
                outageContext, request, "tenant");

            outage.VerifierUnavailable.ShouldBeTrue();
            outage.Authority.ShouldBeNull();
            activity.GetTagItem(WorkloadAuthenticationTelemetry.SchemeTagName).ShouldBe(ForwardedOwnerQueryCaller.Scheme);
            activity.GetTagItem(WorkloadAuthenticationTelemetry.DenialReasonTagName)
                .ShouldBe(WorkloadAuthenticationReasons.VerifierUnavailable);
            string denial = logs.Messages
                .Where(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal))
                .ShouldHaveSingleItem();
            denial.ShouldContain($"Scheme={ForwardedOwnerQueryCaller.Scheme}", Case.Sensitive);
            denial.ShouldContain($"Reason={WorkloadAuthenticationReasons.VerifierUnavailable}", Case.Sensitive);
            denial.ShouldContain("StatusCode=503", Case.Sensitive);
            denial.ShouldContain("CorrelationId=qcl6-oidc-outage", Case.Sensitive);
            logs.Messages.ShouldAllBe(message => !message.Contains(token, StringComparison.Ordinal));
        }

        var oidcConfiguration = new OpenIdConnectConfiguration { Issuer = Issuer };
        oidcConfiguration.SigningKeys.Add(signingKey);
        bearerOptions.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(oidcConfiguration);
        await using (AsyncServiceScope healthyScope = app.Services.CreateAsyncScope())
        {
            var healthyContext = new DefaultHttpContext { RequestServices = healthyScope.ServiceProvider };
            healthyContext.Request.Path = "/api/v1/queries/owner-authority/workload";
            healthyContext.Request.Headers["X-Correlation-ID"] = "qcl6-oidc-healthy";
            healthyContext.Request.Headers.Authorization = $"Bearer {token}";

            ForwardedOwnerQueryAuthenticationResult healthy = await ForwardedOwnerQueryCaller.AuthenticateAsync(
                healthyContext, request, "tenant");

            healthy.VerifierUnavailable.ShouldBeFalse();
            healthy.Authority.ShouldNotBeNull();
            healthy.Authority.Origin.ShouldBe("delegated-owner-query");
            healthy.Authority.OriginatingContext.ShouldNotBeNull().OriginalActorId.ShouldBe("actor-a");
        }
    }

    private sealed class UnavailableConfigurationManager : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("Simulated OIDC discovery outage.");

        public void RequestRefresh()
        {
        }
    }
}
