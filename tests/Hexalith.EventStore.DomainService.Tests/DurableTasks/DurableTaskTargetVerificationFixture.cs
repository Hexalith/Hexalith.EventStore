using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Runs the opt-in private single-target verification endpoint with signed workload assertions and Dapr channel verification.</summary>
internal sealed class DurableTaskTargetVerificationFixture(WebApplication app, HttpClient client) : IAsyncDisposable
{
    /// <summary>The registered verifier caller workload (for example, Platform's delegation issuer).</summary>
    internal const string VerifierWorkload = "platform-issuer";

    /// <summary>A signed workload admitted by JWT verification but not granted target verification.</summary>
    internal const string UnregisteredWorkload = "sibling-owner";

    /// <summary>The default test target domain.</summary>
    internal const string TargetDomain = "alpha-domain";

    /// <summary>A secondary target domain for multi-domain callback coverage.</summary>
    internal const string SecondaryDomain = "beta-domain";

    private const string Audience = "trusted-host-verifier";
    private const string ChannelToken = "durable-task-target-verify-channel";
    private const string Issuer = "https://durable-task-target-verify.invalid";
    private static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    /// <summary>Starts a TestServer host with the supplied grants and authoritative admission store.</summary>
    internal static async Task<DurableTaskTargetVerificationFixture> StartAsync(
        DurableTaskAdmission admission,
        params DurableTaskTargetVerificationGrant[] grants)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        const string section = DurableTaskTargetVerificationExtensions.WorkloadSection;
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
            [$"{section}:Audience"] = Audience,
            [$"{section}:AllowedCallers:0"] = VerifierWorkload,
            [$"{section}:AllowedCallers:1"] = UnregisteredWorkload,
            ["Authentication:WorkloadJwtBearer:Issuer"] = Issuer,
            ["Authentication:WorkloadJwtBearer:Audience"] = Audience,
            ["Authentication:WorkloadJwtBearer:SigningKey"] = SigningKey,
            ["Authentication:WorkloadJwtBearer:AllowedAlgorithms:0"] = SecurityAlgorithms.HmacSha256,
        });
        builder.Services.AddSingleton(admission).AddEventStoreHttpHostSecurity().AddDurableTaskTargetVerification();

        WebApplication application = builder.Build();
        application.UseEventStoreHttpHostSecurity();
        application.MapDurableTaskTargetVerification(grants);
        try
        {
            await application.StartAsync().ConfigureAwait(false);
            return new(application, application.GetTestClient());
        }
        catch
        {
            await application.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Sends a signed single-target verification request and returns the raw HTTP response.</summary>
    internal Task<HttpResponseMessage> SendAsync(
        DurableTaskTargetVerificationRequest request,
        string? signedTenant,
        string workload = VerifierWorkload,
        string operation = EventStoreWorkloadOperations.DurableTaskTargetVerify,
        bool includeChannel = true,
        bool includeAssertion = true)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, DurableTaskTargetVerificationExtensions.TargetVerifyPath)
        {
            Content = JsonContent.Create(request),
        };
        if (includeChannel)
        {
            message.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        }

        if (includeAssertion)
        {
            message.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, SignAssertion(workload, signedTenant, operation));
        }

        return client.SendAsync(message);
    }

    /// <summary>Sends raw request content to the target-verification endpoint to prove malformed bodies fail closed with empty 404.</summary>
    internal Task<HttpResponseMessage> SendRawAsync(
        string rawBody,
        string contentType,
        string signedTenant,
        string workload = VerifierWorkload)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, DurableTaskTargetVerificationExtensions.TargetVerifyPath)
        {
            Content = new StringContent(rawBody, Encoding.UTF8, contentType),
        };
        message.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        message.Headers.Add(
            EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
            SignAssertion(workload, signedTenant, EventStoreWorkloadOperations.DurableTaskTargetVerify));
        return client.SendAsync(message);
    }

    /// <summary>Verifies an expected HTTP refusal with zero response bytes and no-store cache control when handled by the endpoint.</summary>
    internal async Task ExpectRefusalAsync(
        DurableTaskTargetVerificationRequest request,
        string? signedTenant,
        HttpStatusCode expected = HttpStatusCode.NotFound,
        string workload = VerifierWorkload,
        string operation = EventStoreWorkloadOperations.DurableTaskTargetVerify,
        bool includeChannel = true,
        bool includeAssertion = true)
    {
        using HttpResponseMessage response = await SendAsync(
            request,
            signedTenant,
            workload,
            operation,
            includeChannel,
            includeAssertion).ConfigureAwait(false);
        response.StatusCode.ShouldBe(expected);
        string raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        raw.ShouldBeEmpty();
        if (expected == HttpStatusCode.NotFound)
        {
            response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.DisposeAsync().ConfigureAwait(false);
    }

    private static string SignAssertion(string workload, string? tenant, string operation)
    {
        var claims = new Dictionary<string, object>
        {
            [EventStoreWorkloadAuthenticationDefaults.CallerClaimType] = workload,
            [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = operation,
        };
        if (tenant is not null)
        {
            claims.Add(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, tenant);
        }

        DateTime now = DateTime.UtcNow;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(2),
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                SecurityAlgorithms.HmacSha256),
        });
    }
}
