using System.Net;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests;

/// <summary>Checks downstream and receiver eligibility against explicit protocol outcomes.</summary>
public sealed class DaprReadinessTests
{
    /// <summary>A response with successful HTTP status must still satisfy the health protocol.</summary>
    [Theory]
    [InlineData(200, "Healthy", "text/plain", HealthStatus.Healthy)]
    [InlineData(200, "Healthy", "Text/Plain", HealthStatus.Healthy)]
    [InlineData(200, "Degraded", "text/plain", HealthStatus.Degraded)]
    [InlineData(200, "Healthy", "text/html", HealthStatus.Unhealthy)]
    [InlineData(200, "healthy ", "text/plain", HealthStatus.Unhealthy)]
    [InlineData(200, "{}", "application/json", HealthStatus.Unhealthy)]
    [InlineData(200, "{", "application/json", HealthStatus.Unhealthy)]
    [InlineData(200, """{"status":"Healthy","results":{}}""", "application/json", HealthStatus.Unhealthy)]
    [InlineData(200, """{"status":"Healthy","results":{"store":{"status":"Unhealthy"}}}""", "application/json", HealthStatus.Unhealthy)]
    [InlineData(200, """{"status":"Healthy","results":{"store":{"status":"Degraded"}}}""", "application/json", HealthStatus.Unhealthy)]
    [InlineData(200, """{"status":"Degraded","results":{"store":{"status":"Healthy"}}}""", "application/json", HealthStatus.Unhealthy)]
    [InlineData(200, """{"status":"Degraded","results":{"store":{"status":"Degraded"}}}""", "application/json", HealthStatus.Degraded)]
    [InlineData(200, """{"status":"Healthy","results":{"store":{"status":"Healthy"}}}""", "application/json", HealthStatus.Healthy)]
    [InlineData(200, """{"status":"Healthy","results":{"store":{"status":"Healthy"}}}""", "Application/Json", HealthStatus.Healthy)]
    [InlineData(200, """{"status":"Unhealthy","status":"Healthy","results":{"store":{"status":"Healthy"}}}""", "application/json", HealthStatus.Unhealthy)]
    [InlineData(307, "Healthy", "text/plain", HealthStatus.Unhealthy)]
    [InlineData(401, "private-token", "text/plain", HealthStatus.Unhealthy)]
    [InlineData(403, "private-secret", "text/plain", HealthStatus.Unhealthy)]
    [InlineData(503, "private-provider", "text/plain", HealthStatus.Unhealthy)]
    public async Task DownstreamStatusAndRecoveryAsync(int code, string body, string mediaType, HealthStatus expected)
    {
        using var transport = new ProbeTransport { Status = (HttpStatusCode)code, Body = body, MediaType = mediaType };
        using var client = new HttpClient(transport);
        var check = new DaprReadinessCheck(client, new ConfigurationBuilder().Build(), "eventstore");
        var result = await check.CheckHealthAsync(new());
        transport.Path.ShouldBe("/v1.0/invoke/eventstore/method/ready");
        result.Status.ShouldBe(expected);
        result.Description.ShouldBeNull();
        result.Exception.ShouldBeNull();
        result.Data.ShouldBeEmpty();
        transport.Status = HttpStatusCode.OK;
        transport.Body = "Healthy";
        transport.MediaType = "text/plain";
        (await check.CheckHealthAsync(new())).Status.ShouldBe(HealthStatus.Healthy);
    }

    /// <summary>Use the configured app ID for routing and a stable public name for reporting.</summary>
    [Theory]
    [InlineData("eventstore-admin-session-a")]
    [InlineData("eventstore-session-b")]
    public async Task ConfiguredTargetIsUsedWithoutLeakingSessionAsync(string target)
    {
        using var transport = new ProbeTransport();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddEventStoreDaprReadiness(target);
        services.AddKeyedSingleton("EventStore.Readiness", (_, _) => new HttpClient(transport));
        await using var provider = services.BuildServiceProvider();
        var report = await provider.GetRequiredService<HealthCheckService>().CheckHealthAsync();
        report.Entries.Keys.ShouldBe(["dapr-downstream"]);
        report.Status.ShouldBe(HealthStatus.Healthy);
        transport.Path.ShouldBe($"/v1.0/invoke/{target}/method/ready");
    }

    /// <summary>Blank endpoints fall back to the same port that the gateway client uses.</summary>
    [Theory]
    [InlineData(" ", "3501", "http://localhost:3501")]
    [InlineData("", " ", "http://localhost:3500")]
    [InlineData("https://localhost:3600", "3501", "https://localhost:3600")]
    [InlineData("https://localhost:3600/path", "3501", null)]
    [InlineData("", "+3501", null)]
    public async Task SidecarOriginMatchesTheGatewayAsync(string endpoint, string port, string? expected)
    {
        using var transport = new ProbeTransport();
        using var client = new HttpClient(transport);
        var configuration = new ConfigurationManager { ["DAPR_HTTP_ENDPOINT"] = endpoint, ["DAPR_HTTP_PORT"] = port };
        var check = new DaprReadinessCheck(client, configuration, "eventstore");
        var result = await check.CheckHealthAsync(new());
        result.Status.ShouldBe(expected is null ? HealthStatus.Unhealthy : HealthStatus.Healthy);
        (transport.Destination?.GetLeftPart(UriPartial.Authority)).ShouldBe(expected);
    }

    /// <summary>Receiver readiness depends only on the outbound API and fails closed on cancellation.</summary>
    [Fact]
    public async Task ReceiverChecksOutboundOnlyAsync()
    {
        using var transport = new ProbeTransport { Status = HttpStatusCode.NoContent, Body = "" };
        using var client = new HttpClient(transport);
        var check = new DaprReadinessCheck(client, new ConfigurationBuilder().Build(), null);
        (await check.CheckHealthAsync(new())).Status.ShouldBe(HealthStatus.Healthy);
        transport.Path.ShouldBe("/v1.0/healthz/outbound");
        (await check.CheckHealthAsync(new(), new CancellationToken(true))).Status.ShouldBe(HealthStatus.Unhealthy);
        transport.Status = HttpStatusCode.ServiceUnavailable;
        (await check.CheckHealthAsync(new())).Status.ShouldBe(HealthStatus.Unhealthy);
    }

    /// <summary>Forwards a non-blank DAPR_API_TOKEN header and omits null or whitespace values.</summary>
    [Theory]
    [InlineData("sidecar-token", "sidecar-token")]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public async Task SidecarTokenHeaderMatchesNonBlankConfigurationAsync(string? configured, string? expected)
    {
        using var transport = new ProbeTransport();
        using var client = new HttpClient(transport);
        var configuration = new ConfigurationManager { ["DAPR_API_TOKEN"] = configured };
        var check = new DaprReadinessCheck(client, configuration, "eventstore");
        (await check.CheckHealthAsync(new())).Status.ShouldBe(HealthStatus.Healthy);
        transport.ApiToken.ShouldBe(expected);
    }

    /// <summary>Rejects invalid or path-traversal target app IDs at registration time.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("../other")]
    [InlineData("bad/id")]
    [InlineData("bad id")]
    public void RejectsInvalidTargetAppIds(string target)
    {
        var services = new ServiceCollection();
        Should.Throw<ArgumentOutOfRangeException>(() => services.AddEventStoreDaprReadiness(target));
    }
}
