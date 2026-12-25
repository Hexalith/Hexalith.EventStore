using System.Reflection;
using System.Security.Claims;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Controllers;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

/// <summary>Protects the separation between external history credentials and regular gateway credentials.</summary>
public sealed class TenantHistoryBearerTests
{
    private const string Authority = "https://issuer.example/realms/history";
    private const string Audience = "hexalith-eventstore";
    private const string ClientId = "history-worker";

    [Theory]
    [InlineData(nameof(StreamsController.ReadStreamAsync), "POST", "platform:tenants", "RS256", true)]
    [InlineData(nameof(StreamsController.ReadStreamAsync), "POST", "platform:tenants", "HS256", false)]
    [InlineData(nameof(StreamsController.ReadStreamAsync), "POST", "platform:tenants", "none", false)]
    [InlineData(nameof(StreamsController.ReadStreamAsync), "POST", "platform:other", "RS256", false)]
    [InlineData(nameof(StreamsController.ReadStreamAsync), "GET", "platform:tenants", "RS256", false)]
    [InlineData(nameof(StreamsController.ReadWorkloadStreamAsync), "POST", "platform:tenants", "RS256", false)]
    public void SelectorDoesNotChangeOtherGatewayAuthentication(
        string action, string method, string scope, string algorithm, bool expected)
    {
        var context = new DefaultHttpContext();
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(StreamsController).GetTypeInfo(),
            MethodInfo = typeof(StreamsController).GetMethod(action)!,
        }), action));
        context.Request.Method = method;
        context.Request.Headers["X-Hexalith-Scope"] = scope;
        context.Request.Headers.Authorization =
            $"Bearer {Base64UrlEncoder.Encode($$"""{"alg":"{{algorithm}}"}""")}.e30.eA";

        TenantHistoryBearer.Select(context).ShouldBe(expected ? TenantHistoryBearer.Scheme : null);
    }

    [Fact]
    public void ExternalHistoryVerifierRequiresExactRsaIssuerAudienceAndSignature()
    {
        var options = Configure();
        options.RequireHttpsMetadata.ShouldBeTrue();
        options.TokenValidationParameters.ValidAlgorithms.ShouldBe([SecurityAlgorithms.RsaSha256]);
        options.TokenValidationParameters.ValidAudiences.ShouldBe([Audience]);
        options.TokenValidationParameters.RequireSignedTokens.ShouldBeTrue();
        options.TokenValidationParameters.ValidateIssuerSigningKey.ShouldBeTrue();
        options.TokenValidationParameters.ValidateIssuer.ShouldBeTrue();
        options.TokenValidationParameters.ValidateAudience.ShouldBeTrue();
        options.TokenValidationParameters.ValidateLifetime.ShouldBeTrue();
        var validIssuer = options.TokenValidationParameters.IssuerValidator.ShouldNotBeNull();
        validIssuer(Authority, null!, options.TokenValidationParameters).ShouldBe(Authority);
        Should.Throw<SecurityTokenInvalidIssuerException>(
            () => validIssuer(Authority + "/", null!, options.TokenValidationParameters));
    }

    [Theory]
    [InlineData(ClientId, 1, true)]
    [InlineData("other-client", 1, false)]
    [InlineData(ClientId, 0, false)]
    [InlineData(ClientId, 2, false)]
    public async Task ValidatedTokenMustNameTheClientAndCarryOneHistoryPermission(
        string client, int count, bool expected)
    {
        var options = Configure();
        var scheme = new AuthenticationScheme(TenantHistoryBearer.Scheme, null, typeof(JwtBearerHandler));
        IEnumerable<Claim> claims = [new("sub", "reader"), new("azp", client), .. Enumerable.Repeat(new Claim("eventstore:permission", "tenants:read"), count)];
        var context = new TokenValidatedContext(new DefaultHttpContext(), scheme, options)
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, scheme.Name)),
            SecurityToken = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(
                """{"alg":"RS256"}""", """{"sub":"reader","eventstore:permission":"tenants:read"}"""),
        };
        await options.Events.TokenValidated(context);

        (context.Result?.Failure is null).ShouldBe(expected);
    }

    private static JwtBearerOptions Configure()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{TenantHistoryBearer.Section}:Authority"] = Authority,
            [$"{TenantHistoryBearer.Section}:Audience"] = Audience,
            [$"{TenantHistoryBearer.Section}:ClientId"] = ClientId,
        }).Build();
        var options = new JwtBearerOptions();
        TenantHistoryBearer.Configure(options, configuration.GetSection(TenantHistoryBearer.Section));
        return options;
    }
}
