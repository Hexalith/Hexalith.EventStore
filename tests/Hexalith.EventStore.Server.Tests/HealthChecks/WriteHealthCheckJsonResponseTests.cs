using System.Text.Json;

using Hexalith.EventStore.ServiceDefaults;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.HealthChecks;

/// <summary>Verifies the anonymous diagnostic contract with untrusted provider output.</summary>
public sealed class WriteHealthCheckJsonResponseTests
{
    /// <summary>The bounded result must still explain the aggregate when the last dependency degrades.</summary>
    [Fact]
    public async Task OverflowPreservesSeverityAsync()
    {
        var entries = Enumerable.Range(0, 64).ToDictionary(i => $"private-{i}",
            _ => new HealthReportEntry(HealthStatus.Healthy, null, TimeSpan.Zero, null, null));
        entries.Add("private-last", new HealthReportEntry(HealthStatus.Degraded, null, TimeSpan.Zero, null, null));
        using var output = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = output;
        await Hexalith.EventStore.ServiceDefaults.Extensions.WriteHealthCheckJsonResponse(context, new HealthReport(entries, TimeSpan.Zero));
        using var report = JsonDocument.Parse(output.ToArray());
        var checks = report.RootElement.GetProperty("results").EnumerateObject().ToArray();
        checks.Length.ShouldBe(64);
        checks.ShouldContain(check => check.Value.GetProperty("status").GetString() == "Degraded");
        report.RootElement.GetRawText().ShouldNotContain("private");
    }

    /// <summary>Only fixed state, duration and reason fields may leave the process.</summary>
    [Fact]
    public async Task ProviderDetailsNeverReachJsonAsync()
    {
        DefaultHttpContext context = new();
        using MemoryStream stream = new();
        context.Response.Body = stream;
        var data = new Dictionary<string, object> { ["secret:private-name"] = "private-value" };
        data["cycle"] = data;
        var entries = new Dictionary<string, HealthReportEntry>
        {
            ["dapr-sidecar"] = new(HealthStatus.Healthy, "private-description", TimeSpan.FromSeconds(1), null, data),
            ["dapr-statestore"] = new(HealthStatus.Unhealthy, "private-provider", TimeSpan.Zero,
                new InvalidOperationException("private-error"), data),
            [new UriBuilder("https", "example.test") { UserName = "private-user", Password = Guid.NewGuid().ToString("N") }.Uri.AbsoluteUri] = new(HealthStatus.Degraded, null, TimeSpan.Zero, null, data),
        };

        await Hexalith.EventStore.ServiceDefaults.Extensions.WriteHealthCheckJsonResponse(context, new HealthReport(entries, TimeSpan.FromSeconds(1)));

        context.Response.ContentType.ShouldBe("application/json; charset=utf-8");
        using var doc = JsonDocument.Parse(stream.ToArray());
        var root = doc.RootElement;
        root.GetRawText().ShouldNotContain("private");
        root.GetProperty("status").GetString().ShouldBe("Unhealthy");
        var results = root.GetProperty("results");
        results.GetProperty("dapr-sidecar").GetProperty("duration").GetString().ShouldBe("00:00:01");
        results.GetProperty("dapr-sidecar").GetProperty("status").GetString().ShouldBe("Healthy");
        results.GetProperty("dapr-statestore").GetProperty("reason").GetString().ShouldBe("unavailable");
        foreach (var check in results.EnumerateObject())
        {
            check.Value.EnumerateObject().Select(field => field.Name).Order().ShouldBe(["duration", "reason", "status"]);
        }
    }
}
