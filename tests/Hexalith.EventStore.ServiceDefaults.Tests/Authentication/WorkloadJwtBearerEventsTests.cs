using System.Security.Cryptography;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests.Authentication;

/// <summary>Verifies <see cref="WorkloadJwtBearerEvents"/> credential-conflict gating on bound ingress routes.</summary>
public sealed class WorkloadJwtBearerEventsTests
{
    private const string ChannelToken = "qcl6-channel-token";
    private const string SchemeName = "DaprInternal";
    private const string WorkloadAssertion = "header.payload.signature";

    /// <summary>Rejects whitespace-only Bearer headers with credential-conflict before controller dispatch.</summary>
    /// <param name="route">The bound ingress route.</param>
    /// <param name="scopeHeader">Optional platform scope header for bound platform commands.</param>
    /// <param name="authorizationHeader">The malformed or whitespace-only Authorization header value.</param>
    [Theory]
    [InlineData("/api/v1/queries/owner-authority/workload", null, "Bearer ")]
    [InlineData("/api/v1/queries/owner-authority/workload", null, "Bearer   ")]
    [InlineData("/api/v1/queries/owner-authority/workload", null, "Bearer \t  ")]
    [InlineData("/api/v1/commands/bound/workload", "platform:global-administrators", "Bearer ")]
    [InlineData("/api/v1/commands/bound/workload", "platform:global-administrators", "Bearer   ")]
    [InlineData("/api/v1/commands/bound/workload", "platform:global-administrators", "Bearer \t  ")]
    public async Task MessageReceived_RejectsWhitespaceOnlyBearerWithCredentialConflict(
        string route,
        string? scopeHeader,
        string authorizationHeader)
    {
        (WorkloadJwtBearerEvents events, MessageReceivedContext context) = CreateMessageReceivedContext(
            route,
            scopeHeader,
            authorizationHeader);

        await events.MessageReceived(context);

        context.Token.ShouldBeNull();
        AuthenticateResult result = context.Result.ShouldNotBeNull();
        result.Succeeded.ShouldBeFalse();
        WorkloadAuthenticationException failure = result.Failure.ShouldBeOfType<WorkloadAuthenticationException>();
        failure.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CredentialConflict);
    }

    /// <summary>Admits a single non-whitespace Bearer header on the bound ingress routes.</summary>
    /// <param name="route">The bound ingress route.</param>
    /// <param name="scopeHeader">Optional platform scope header for bound platform commands.</param>
    [Theory]
    [InlineData("/api/v1/queries/owner-authority/workload", null)]
    [InlineData("/api/v1/commands/bound/workload", "platform:global-administrators")]
    public async Task MessageReceived_AdmitsNonWhitespaceBearerOnBoundRoutes(
        string route,
        string? scopeHeader)
    {
        string authorizationHeader = "Bearer " + Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));
        (WorkloadJwtBearerEvents events, MessageReceivedContext context) = CreateMessageReceivedContext(
            route,
            scopeHeader,
            authorizationHeader);

        await events.MessageReceived(context);

        context.Result.ShouldBeNull();
        context.Token.ShouldBe(WorkloadAssertion);
    }

    private static (WorkloadJwtBearerEvents Events, MessageReceivedContext Context) CreateMessageReceivedContext(
        string route,
        string? scopeHeader,
        string authorizationHeader)
    {
        var workloadOptions = new WorkloadAuthenticationOptions
        {
            Audience = "eventstore-internal",
            AllowedCallers = ["reactor"],
            MaximumLifetimeSeconds = 300,
        };
        IOptionsMonitor<WorkloadAuthenticationOptions> optionsMonitor = Substitute.For<IOptionsMonitor<WorkloadAuthenticationOptions>>();
        _ = optionsMonitor.Get(SchemeName).Returns(workloadOptions);
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
            })
            .Build();
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        _ = environment.EnvironmentName.Returns(Environments.Development);

        var events = new WorkloadJwtBearerEvents(
            optionsMonitor,
            configuration,
            environment,
            new WorkloadSecurityClock(TimeProvider.System),
            NullLogger<WorkloadJwtBearerEvents>.Instance);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Path = route;
        httpContext.Request.Headers[DaprAppChannelToken.HeaderName] = ChannelToken;
        httpContext.Request.Headers[EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName] = WorkloadAssertion;
        httpContext.Request.Headers[HeaderNames.Authorization] = authorizationHeader;
        if (scopeHeader is not null)
        {
            httpContext.Request.Headers["X-Hexalith-Scope"] = scopeHeader;
        }

        var bearerOptions = new JwtBearerOptions
        {
            TokenValidationParameters = new TokenValidationParameters
            {
                PropertyBag = new Dictionary<string, object>
                {
                    [ConfigureWorkloadJwtBearerOptions.ConfiguredMarkerKey] = true,
                },
            },
        };
        var scheme = new AuthenticationScheme(SchemeName, SchemeName, typeof(JwtBearerHandler));
        var context = new MessageReceivedContext(httpContext, scheme, bearerOptions);
        return (events, context);
    }
}
