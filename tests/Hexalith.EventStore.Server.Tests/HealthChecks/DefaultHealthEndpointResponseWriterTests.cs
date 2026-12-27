using System.Net;

using Hexalith.EventStore.ServiceDefaults;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

using Hexalith.EventStore.Server.Tests.TestUtilities;
using Microsoft.Extensions.Logging;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.HealthChecks;

public sealed class DefaultHealthEndpointResponseWriterTests {
    [Fact]
    public async Task EveryDefaultProbe_HasExplicitAnonymousMetadata()
    {
        await using WebApplication app = CreateApplication(Environments.Production);
        await app.StartAsync().ConfigureAwait(true);
        EndpointDataSource endpoints = app.Services.GetRequiredService<EndpointDataSource>();

        foreach (string path in new[] { "/health", "/alive", "/ready" })
        {
            RouteEndpoint endpoint = endpoints.Endpoints
                .OfType<RouteEndpoint>()
                .Single(candidate => string.Equals(candidate.RoutePattern.RawText, path, StringComparison.Ordinal));

            endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Development_UsesCustomWriterForHealthAndReadyEndpoints() {
        List<HealthReport> capturedReports = [];
        await using WebApplication app = CreateApplication(
            Environments.Development,
            options => options.DevelopmentHealthResponseWriter = async (context, report) => {
                capturedReports.Add(report);
                await context.Response.WriteAsync("custom-health-response").ConfigureAwait(false);
            },
            addCustomPrivateCheck: true);
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();

        foreach (string path in new[] { "/health", "/ready" }) {
            using HttpResponseMessage response = await client.GetAsync(path).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            body.ShouldBe("custom-health-response");
        }

        capturedReports.Count.ShouldBe(2);
        foreach (HealthReport report in capturedReports) {
            report.Entries.Keys.ShouldContain("dapr-sidecar");
            report.Entries.Keys.ShouldContain("dependency-1");
            report.Entries.Keys.ShouldNotContain("tenant-private-check");
            foreach (HealthReportEntry entry in report.Entries.Values) {
                entry.Description.ShouldBeNull();
                entry.Exception.ShouldBeNull();
                entry.Data.ShouldBeEmpty();
            }
        }
    }

    [Fact]
    public async Task Development_UsesDefaultJsonWriterForHealthAndReadyEndpoints() {
        await using WebApplication app = CreateApplication(Environments.Development);
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();

        foreach (string path in new[] { "/health", "/ready" }) {
            using HttpResponseMessage response = await client.GetAsync(path).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
            body.ShouldContain("\"status\": \"Unhealthy\"");
            body.ShouldContain("\"dapr-sidecar\"");
        }
    }

    [Fact]
    public async Task Development_NullWriterLeavesHealthAndReadyResponsesUndetailed() {
        await using WebApplication app = CreateApplication(
            Environments.Development,
            static options => options.DevelopmentHealthResponseWriter = null);
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();

        foreach (string path in new[] { "/health", "/ready" }) {
            using HttpResponseMessage response = await client.GetAsync(path).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            body.ShouldBe("Unhealthy");
        }
    }

    [Fact]
    public async Task Production_DoesNotUseConfiguredDevelopmentWriter() {
        await using WebApplication app = CreateApplication(
            Environments.Production,
            static options => options.DevelopmentHealthResponseWriter = static async (context, _) =>
                await context.Response.WriteAsync("must-not-be-written").ConfigureAwait(false));
        await app.StartAsync().ConfigureAwait(true);
        using HttpClient client = app.GetTestClient();

        foreach (string path in new[] { "/health", "/ready" }) {
            using HttpResponseMessage response = await client.GetAsync(path).ConfigureAwait(true);
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(true);

            response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            body.ShouldBe("Unhealthy");
            body.ShouldNotContain("must-not-be-written");
        }
    }

    /// <summary>A misspelled readiness tag must never make the host eligible for traffic.</summary>
    [Fact]
    public async Task EmptyReadinessFailsValidationAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddDefaultHealthChecks();
        builder.Services.AddHealthChecks().AddCheck("dependency", () => HealthCheckResult.Healthy(), ["read"]);
        await using var app = builder.Build();
        Should.Throw<InvalidOperationException>(() => app.MapDefaultEndpoints()).Message.ShouldContain("ready");
    }

    /// <summary>Dependency loss, degradation and recovery must be independent of liveness.</summary>
    [Fact]
    public async Task DependencyFailureAndRecoveryAreIsolatedAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.AddServiceDefaults();
        using var logs = new CapturingLoggerProvider();
        builder.Logging.AddProvider(logs);
        HealthStatus state = HealthStatus.Healthy;
        int calls = 0;
        builder.Services.AddHealthChecks()
            .AddCheck("dependency", () =>
            {
                calls++;
                return new HealthCheckResult(state, "private-provider", new Exception("private-token"));
            }, ["ready"])
            .AddCheck("observation", () => HealthCheckResult.Unhealthy("private-monitor"));
        await using var app = builder.Build();
        app.MapDefaultEndpoints();
        await app.StartAsync();
        using var client = app.GetTestClient();
        foreach (var next in new[] { HealthStatus.Healthy, HealthStatus.Degraded, HealthStatus.Unhealthy, HealthStatus.Healthy })
        {
            state = next;
            int before = calls;
            (await client.GetStringAsync("/alive")).ShouldBe("Healthy");
            calls.ShouldBe(before);
            using var response = await client.GetAsync("/ready");
            response.StatusCode.ShouldBe(next == HealthStatus.Unhealthy ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
            string body = await response.Content.ReadAsStringAsync();
            body.ShouldContain(next.ToString());
            body.ShouldNotContain("private");
            body.ShouldNotContain("observation");
            using var overall = await client.GetAsync("/health");
            overall.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            (await overall.Content.ReadAsStringAsync()).ShouldNotContain("private");
        }
        logs.Entries.ShouldNotContain(entry => entry.Message.Contains("private-")
            || (entry.Exception != null && entry.Exception.ToString().Contains("private-")));
    }

    /// <summary>A timed out registration must not disclose its private key through the framework logger.</summary>
    [Fact]
    public async Task TimedOutDependencyIsRedactedAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.AddServiceDefaults();
        using var logs = new CapturingLoggerProvider();
        builder.Logging.AddProvider(logs);
        builder.Services.AddHealthChecks().AddAsyncCheck("private-provider", async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return HealthCheckResult.Healthy();
        }, tags: ["ready"], timeout: TimeSpan.FromMilliseconds(50));
        await using var app = builder.Build();
        app.MapDefaultEndpoints();
        await app.StartAsync();
        using var client = app.GetTestClient();
        using var response = await client.GetAsync("/ready");
        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        string body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("unavailable");
        body.ShouldNotContain("private-provider");
        (await client.GetStringAsync("/alive")).ShouldBe("Healthy");
        logs.Entries.ShouldNotContain(entry => entry.Message.Contains("private-provider")
            || (entry.Exception != null && entry.Exception.ToString().Contains("private-provider")));
    }

    private static WebApplication CreateApplication(
        string environment,
        Action<EventStoreServiceDefaultsOptions>? configure = null,
        bool addCustomPrivateCheck = false) {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions {
            EnvironmentName = environment,
        });
        _ = builder.WebHost.UseTestServer();
        IHealthChecksBuilder healthChecks = builder.Services
            .AddHealthChecks()
            .AddCheck(
                "dapr-sidecar",
                static () => HealthCheckResult.Unhealthy("Dependency unavailable."),
                tags: ["ready"]);
        if (addCustomPrivateCheck) {
            _ = healthChecks.AddCheck(
                "tenant-private-check",
                static () => HealthCheckResult.Unhealthy(
                    "private-provider-detail",
                    new InvalidOperationException("raw-diagnostic"),
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["providerDetail"] = "opaque-diagnostic-marker" }),
                tags: ["ready"]);
        }
        if (configure is not null) {
            _ = builder.Services.Configure(configure);
        }

        WebApplication app = builder.Build();
        _ = app.MapDefaultEndpoints();
        return app;
    }
}
