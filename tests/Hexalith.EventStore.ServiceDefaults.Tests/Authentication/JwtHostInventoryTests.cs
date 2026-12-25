using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests.Authentication;

/// <summary>Runs the same public host registrations with real signed HTTP requests, without an external issuer.</summary>
public sealed class JwtHostInventoryTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "receiver";
    private const string Human = "Bearer/human-bearer";

    [Fact]
    public void ContractAndProfilesMatchTheReviewedInventory()
    {
        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "JwtHosts.json")));
        var inventory = document.RootElement;
        inventory.GetProperty("version").GetString().ShouldBe(JwtBearerAuthenticationContract.Version);
        inventory.GetProperty("contract").GetString().ShouldBe(JwtBearerAuthenticationContract.Fingerprint);
        foreach (string profile in new[] { "human-bearer", "workload-assertion", "resource-bound-delegation" })
        {
            inventory.GetProperty("profiles").GetProperty(profile).GetString()
                .ShouldBe(JwtBearerAuthenticationContract.ProfileFingerprint(profile));
        }
    }

    [Fact]
    public async Task UnavailableWorkloadCannotReportProductionReadiness()
    {
        WebApplicationBuilder builder = CreateBuilder("Authentication:JwtBearer", "Production", string.Empty, true);
        builder.Services.AddAuthentication().AddEventStoreWorkloadScheme("unconfigured", "missing");
        await using WebApplication app = builder.Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
        JwtHostInventory inventory = app.Services.GetRequiredService<JwtHostInventory>();
        inventory.Report["unconfigured/workload-assertion"].ShouldBe("unavailable");
        (await inventory.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken)).Status.ShouldBe(HealthStatus.Unhealthy);
    }

    [Theory]
    [InlineData("Authentication:JwtBearer", "Development", false)]
    [InlineData("Authentication:JwtBearer", "Staging", false)]
    [InlineData("Authentication:JwtBearer", "Production", true)]
    [InlineData("EventStore:Authentication", "Development", false)]
    [InlineData("EventStore:Authentication", "Staging", false)]
    [InlineData("EventStore:Authentication", "Production", true)]
    public async Task HostAcceptsOnlyTheConfiguredCredential(string section, string environment, bool authority)
    {
        using RSA rsa = RSA.Create(2048);
        using RSA other = RSA.Create(2048);
        string secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        SecurityKey key = authority ? new RsaSecurityKey(rsa) : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        SecurityKey wrong = authority ? new RsaSecurityKey(other) : new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64));
        WebApplicationBuilder builder = CreateBuilder(section, environment, secret, authority);
        if (authority)
        {
            var metadata = new OpenIdConnectConfiguration { Issuer = Issuer };
            metadata.SigningKeys.Add(key);
            builder.Services.PostConfigure<JwtBearerOptions>("Bearer", options =>
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata));
        }

        await using WebApplication app = builder.Build();
        app.UseAuthentication();
        app.MapGet("/", (HttpContext http) => http.User.Identity?.IsAuthenticated == true
            ? Results.Ok() : Results.Unauthorized());
        await app.StartAsync(TestContext.Current.CancellationToken);
        JwtHostInventory inventory = app.Services.GetRequiredService<JwtHostInventory>();
        inventory.Report.Keys.ShouldBe([Human]);
        inventory.Report[Human].ShouldMatch("^[a-f0-9]{64}/[a-f0-9]{64}$");
        inventory.Report[Human].ShouldNotContain(secret);
        using var client = new HttpClient { BaseAddress = new Uri(app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single()) };
        foreach (string scenario in new[] { "valid", "algorithm", "issuer", "audience", "slash", "signature", "expired", "role", "tenant" })
        {
            DateTime now = DateTime.UtcNow;
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = scenario == "issuer" ? Issuer + "/other" : Issuer,
                Audience = scenario switch { "audience" => "other", "slash" => Audience + "/", _ => Audience },
                IssuedAt = now.AddMinutes(-5),
                NotBefore = now.AddMinutes(-5),
                Expires = scenario == "expired" ? now.AddMinutes(-2) : now.AddMinutes(2),
                SigningCredentials = new(scenario == "signature" ? wrong : key, authority
                    ? scenario == "algorithm" ? "RS384" : "RS256"
                    : scenario == "algorithm" ? "HS512" : "HS256"),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = "subject",
                    ["role"] = scenario == "role" ? true : "Reader",
                    ["eventstore:tenant"] = scenario == "tenant" ? "*" : "tenant-one",
                },
            };
            using var request = new HttpRequestMessage(HttpMethod.Get, "/");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JsonWebTokenHandler().CreateToken(descriptor));
            using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(scenario == "valid" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, scenario);
        }

        var health = new HealthCheckContext();
        (await inventory.CheckHealthAsync(health, TestContext.Current.CancellationToken)).Status.ShouldBe(HealthStatus.Healthy);
        app.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer").TokenValidationParameters.ValidateLifetime = false;
        (await inventory.CheckHealthAsync(health, TestContext.Current.CancellationToken)).Status.ShouldBe(HealthStatus.Unhealthy);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    public async Task SymmetricModeRequiresAnExplicitAlgorithm(string environment)
    {
        WebApplicationBuilder builder = CreateBuilder("Authentication:JwtBearer", environment,
            Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), false, omitAlgorithms: true);
        await using WebApplication app = builder.Build();
        await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    public async Task RejectsSymmetricModeBeforeServing(string environment, bool exception)
    {
        WebApplicationBuilder builder = CreateBuilder("Authentication:JwtBearer", environment,
            Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), false);
        builder.Configuration["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = exception.ToString();
        await using WebApplication app = builder.Build();
        await Should.ThrowAsync<OptionsValidationException>(() => app.StartAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("unregistered")]
    [InlineData("contract")]
    [InlineData("config")]
    [InlineData("extra")]
    [InlineData("algorithm")]
    [InlineData("issuer")]
    [InlineData("claims")]
    [InlineData("audience")]
    [InlineData("signed")]
    [InlineData("signature")]
    public async Task StartupRefusesUnknownOrDriftingValidators(string drift)
    {
        WebApplicationBuilder builder = CreateBuilder("Authentication:JwtBearer", "Production", string.Empty, true);
        switch (drift)
        {
            case "contract": builder.Configuration["Authentication:JwtInventory:Contract"] = "other"; break;
            case "config": builder.Configuration["Authentication:JwtInventory:Profiles:" + Human] = "other"; break;
            case "extra": builder.Configuration["Authentication:JwtInventory:Profiles:missing"] = "other"; break;
            case "unregistered": builder.Services.AddAuthentication().AddJwtBearer("unregistered", _ => { }); break;
            default:
                builder.Services.PostConfigure<JwtBearerOptions>("Bearer", options =>
                {
                    switch (drift)
                    {
                        case "algorithm": options.TokenValidationParameters.ValidAlgorithms = ["RS512"]; break;
                        case "issuer": options.TokenValidationParameters.ValidIssuer = "other"; break;
                        case "audience": options.TokenValidationParameters.ValidAudiences = ["other"]; break;
                        case "claims": options.Events.OnTokenValidated = _ => Task.CompletedTask; break;
                        case "signed": options.TokenValidationParameters.RequireSignedTokens = false; break;
                        case "signature": options.TokenValidationParameters.ValidateIssuerSigningKey = false; break;
                    }
                });
                break;
        }

        await using WebApplication app = builder.Build();
        await Should.ThrowAsync<InvalidOperationException>(() => app.StartAsync(TestContext.Current.CancellationToken));
    }

    private static WebApplicationBuilder CreateBuilder(string section, string environment, string secret, bool authority, bool omitAlgorithms = false)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration[section + ":Issuer"] = Issuer;
        builder.Configuration[section + ":Audience"] = Audience;
        builder.Configuration[section + ":AllowInsecureSymmetricKey"] = "true";
        if (authority)
        {
            builder.Configuration[section + ":Authority"] = Issuer;
            builder.Configuration[section + ":AllowedAlgorithms:0"] = "RS256";
        }
        else
        {
            builder.Configuration[section + ":SigningKey"] = secret;
            if (!omitAlgorithms) builder.Configuration[section + ":AllowedAlgorithms:0"] = "HS256";
        }

        builder.Services.AddEventStoreHumanBearer(section);
        return builder;
    }
}
