extern alias eventstore;

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

using EventStoreProgram = eventstore::Program;

namespace Hexalith.EventStore.Server.Tests.Authentication;

/// <summary>
/// Verifies the EventStore HTTP pipeline against the Production authority-mode token matrix.
/// </summary>
public sealed class ProductionAuthorityAuthenticationTests
{
    private const string AdditionalAudience = "hexalith-eventstore-secondary";
    private const string Audience = "hexalith-eventstore";
    private const string AuthorityIssuer = "https://identity.example.test/realms/hexalith";
    private const string ProtectedRoute = "/api/v1/commands/status/test-message";

    /// <summary>
    /// Story 5.5 (P-5): in authority mode EventStore cannot prove itself to any domain service without its workload
    /// client, so the real host refuses to start instead of starting healthy and having every invocation denied. The
    /// failure names the missing settings and never a configured value.
    /// </summary>
    /// <param name="missing">Which client setting is absent.</param>
    [Theory]
    [InlineData("client-id")]
    [InlineData("client-secret")]
    [InlineData("both")]
    public void EventStoreHost_InAuthorityModeWithoutWorkloadClient_FailsStartup(string missing)
    {
        string appChannelToken = Guid.NewGuid().ToString("N");
        string clientSecret = Guid.NewGuid().ToString("N");
        var settings = new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
            ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
            ["Authentication:JwtBearer:Audience"] = Audience,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
            ["Authentication:JwtBearer:SigningKey"] = null,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            ["Authentication:WorkloadIssuer:ClientId"] = "eventstore",
            ["Authentication:WorkloadIssuer:ClientSecret"] = clientSecret,
            [Hexalith.EventStore.Authentication.DaprAppChannelTokenValidator.ConfigurationKey] = appChannelToken,
        };
        if (missing is "client-id" or "both")
        {
            settings["Authentication:WorkloadIssuer:ClientId"] = null;
        }

        if (missing is "client-secret" or "both")
        {
            settings["Authentication:WorkloadIssuer:ClientSecret"] = null;
        }

        using WebApplicationFactory<EventStoreProgram> factory = new WebApplicationFactory<EventStoreProgram>()
            .WithWebHostBuilder(builder =>
            {
                _ = builder.UseEnvironment(Environments.Production);
                _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(settings));
                builder.ConfigureTestServices(WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService);
            });

        Exception failure = Should.Throw<Exception>(() => factory.CreateClient());
        Exception? validationFailure = failure;
        while (validationFailure is not null && validationFailure is not OptionsValidationException)
        {
            validationFailure = validationFailure.InnerException;
        }

        validationFailure.ShouldBeOfType<OptionsValidationException>();

        string message = failure.ToString();
        message.ShouldContain("Authentication:WorkloadIssuer:ClientId");
        message.ShouldNotContain(clientSecret);
        message.ShouldNotContain(appChannelToken);
    }

    /// <summary>
    /// Proves that the real EventStore host accepts an additional configured audience and rejects
    /// every invalid authority-mode token dimension before protected controller work.
    /// </summary>
    [Fact]
    public async Task EventStoreHttpPipeline_InProductionAuthorityMode_EnforcesEveryTokenValidationDimension()
    {
        using RSA rsa = RSA.Create(2048);
        using RSA wrongRsa = RSA.Create(2048);
        var signingKey = new RsaSecurityKey(rsa) { KeyId = Guid.NewGuid().ToString("N") };
        var wrongSigningKey = new RsaSecurityKey(wrongRsa) { KeyId = Guid.NewGuid().ToString("N") };
        string appChannelToken = Guid.NewGuid().ToString("N");

        await using WebApplicationFactory<EventStoreProgram> factory = new WebApplicationFactory<EventStoreProgram>()
            .WithWebHostBuilder(builder =>
            {
                _ = builder.UseEnvironment(Environments.Production);
                _ = builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Authentication:JwtBearer:Authority"] = AuthorityIssuer,
                        ["Authentication:JwtBearer:Issuer"] = AuthorityIssuer,
                        ["Authentication:JwtBearer:Audience"] = Audience,
                        ["Authentication:JwtBearer:ValidAudiences:0"] = AdditionalAudience,
                        ["Authentication:JwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.RsaSha256,
                        ["Authentication:JwtBearer:SigningKey"] = null,
                        ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
                        ["Authentication:DaprInternal:AllowedCallers:0"] = "reactor",
                        ["Authentication:WorkloadIssuer:ClientId"] = "eventstore",
                        ["Authentication:WorkloadIssuer:ClientSecret"] = Guid.NewGuid().ToString("N"),
                        [Hexalith.EventStore.Authentication.DaprAppChannelTokenValidator.ConfigurationKey] = appChannelToken,
                    }));
                builder.ConfigureTestServices(WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService);
            });
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        factory.Services.GetRequiredService<Hexalith.EventStore.ServiceDefaults.Authentication.JwtHostInventory>()
            .Report["Bearer/human-bearer"].ShouldMatch("^[a-f0-9]{64}/[a-f0-9]{64}$");
        ConfigureStaticAuthority(factory.Services, signingKey);

        using (var validRequest = CreateRequest(CreateRsaToken(signingKey, AuthorityIssuer, AdditionalAudience)))
        using (HttpResponseMessage validResponse = await client.SendAsync(
            validRequest,
            TestContext.Current.CancellationToken))
        {
            validResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using (var bearerEffectRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trusted-effects"))
        {
            bearerEffectRequest.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CreateRsaToken(signingKey, AuthorityIssuer, Audience));
            using HttpResponseMessage bearerEffectResponse = await client.SendAsync(
                bearerEffectRequest,
                TestContext.Current.CancellationToken);
            bearerEffectResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using (var spoofedInternalRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trusted-effects"))
        {
            spoofedInternalRequest.Headers.Add("dapr-caller-app-id", "reactor");
            using HttpResponseMessage spoofedResponse = await client.SendAsync(
                spoofedInternalRequest,
                TestContext.Current.CancellationToken);
            spoofedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        // FR28: the app-channel token plus a plaintext caller header is no longer an internal identity.
        using (var tokenedInternalRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trusted-effects"))
        {
            tokenedInternalRequest.Headers.Add("dapr-caller-app-id", "reactor");
            tokenedInternalRequest.Headers.Add(Hexalith.EventStore.Authentication.DaprAppChannelTokenValidator.HeaderName, appChannelToken);
            tokenedInternalRequest.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using HttpResponseMessage tokenedResponse = await client.SendAsync(
                tokenedInternalRequest,
                TestContext.Current.CancellationToken);
            tokenedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        // A short-lived RS256 workload assertion from the authority, issued for this host and naming the
        // allow-listed caller and operation, authenticates the channel-verified request; model validation then runs.
        using (var assertedInternalRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trusted-effects"))
        {
            assertedInternalRequest.Headers.Add("dapr-caller-app-id", "reactor");
            assertedInternalRequest.Headers.Add(Hexalith.EventStore.Authentication.DaprAppChannelTokenValidator.HeaderName, appChannelToken);
            assertedInternalRequest.Headers.Add(
                Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
                CreateWorkloadAssertion(signingKey, "reactor", "eventstore:trusted-effect"));
            assertedInternalRequest.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using HttpResponseMessage assertedResponse = await client.SendAsync(
                assertedInternalRequest,
                TestContext.Current.CancellationToken);
            assertedResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        // The same assertion signed by an untrusted key never authenticates.
        using (var forgedInternalRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trusted-effects"))
        {
            forgedInternalRequest.Headers.Add(Hexalith.EventStore.Authentication.DaprAppChannelTokenValidator.HeaderName, appChannelToken);
            forgedInternalRequest.Headers.Add(
                Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
                CreateWorkloadAssertion(wrongSigningKey, "reactor", "eventstore:trusted-effect"));
            forgedInternalRequest.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            using HttpResponseMessage forgedResponse = await client.SendAsync(
                forgedInternalRequest,
                TestContext.Current.CancellationToken);
            forgedResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        string symmetricKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        (string Scenario, string Token)[] invalidTokens =
        [
            ("unsigned", CreateRsaToken(signingKey, AuthorityIssuer, Audience, signed: false)),
            ("missing expiry", CreateRsaToken(signingKey, AuthorityIssuer, Audience, includeExpiry: false)),
            ("expired", CreateRsaToken(signingKey, AuthorityIssuer, Audience, expires: DateTime.UtcNow.AddMinutes(-10))),
            ("wrong issuer", CreateRsaToken(signingKey, "https://unexpected.example.test", Audience)),
            ("wrong audience", CreateRsaToken(signingKey, AuthorityIssuer, "unexpected-audience")),
            ("wrong signing key", CreateRsaToken(wrongSigningKey, AuthorityIssuer, Audience)),
            ("wrong algorithm family", CreateSymmetricToken(symmetricKey)),
            ("non-allowlisted algorithm", CreateRsaToken(
                signingKey,
                AuthorityIssuer,
                Audience,
                SecurityAlgorithms.RsaSha384)),
            ("missing algorithm", CreateTokenWithoutAlgorithm()),
        ];

        foreach ((string scenario, string token) in invalidTokens)
        {
            using HttpRequestMessage request = CreateRequest(token);
            using HttpResponseMessage response = await client.SendAsync(
                request,
                TestContext.Current.CancellationToken);

            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, scenario);
        }
    }

    private static void ConfigureStaticAuthority(IServiceProvider services, SecurityKey signingKey)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = AuthorityIssuer };
        configuration.SigningKeys.Add(signingKey);
        IOptionsMonitor<JwtBearerOptions> monitor = services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>();
        monitor.Get(JwtBearerDefaults.AuthenticationScheme).ConfigurationManager =
            new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        monitor.Get(Hexalith.EventStore.Authentication.DaprInternalAuthenticationOptions.SchemeName).ConfigurationManager =
            new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
    }

    private static string CreateWorkloadAssertion(SecurityKey signingKey, string caller, string operation)
    {
        DateTime now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            AuthorityIssuer,
            "eventstore",
            [new Claim("azp", caller), new Claim("eventstore:operation", operation)],
            now.AddSeconds(-5),
            now.AddMinutes(4),
            new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256));
        token.Payload["iat"] = new DateTimeOffset(now.AddSeconds(-5)).ToUnixTimeSeconds();
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static HttpRequestMessage CreateRequest(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, ProtectedRoute);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static string CreateRsaToken(
        SecurityKey signingKey,
        string issuer,
        string audience,
        string algorithm = SecurityAlgorithms.RsaSha256,
        DateTime? expires = null,
        bool signed = true,
        bool includeExpiry = true)
    {
        DateTime expiresAt = expires ?? DateTime.UtcNow.AddMinutes(30);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            [new Claim("sub", "authority-mode-user")],
            expiresAt < DateTime.UtcNow ? expiresAt.AddMinutes(-30) : DateTime.UtcNow.AddMinutes(-1),
            includeExpiry ? expiresAt : null,
            signed ? new SigningCredentials(signingKey, algorithm) : null);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string CreateSymmetricToken(string signingKey)
        => CreateRsaToken(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            AuthorityIssuer,
            Audience,
            SecurityAlgorithms.HmacSha256Signature);

    private static string CreateTokenWithoutAlgorithm()
    {
        string header = Base64UrlEncoder.Encode("{\"typ\":\"JWT\"}");
        string payload = Base64UrlEncoder.Encode(JsonSerializer.Serialize(new
        {
            iss = AuthorityIssuer,
            aud = Audience,
            sub = "authority-mode-user",
            exp = DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds(),
        }));
        return $"{header}.{payload}.";
    }
}
