using System.ComponentModel;
using System.Net;
using System.Reflection;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Mcp.Tools;
using Hexalith.EventStore.Testing.Http;

namespace Hexalith.EventStore.Admin.Mcp.Tests;

public class BackupWriteToolsTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TriggerBackup_ReturnsUnavailableWithZeroHttpCalls_RegardlessOfConfirm(bool confirm) {
        CancellationToken ct = TestContext.Current.CancellationToken;
        int requestCount = 0;
        using var handler = new MockHttpMessageHandler((_, _) => {
            _ = Interlocked.Increment(ref requestCount);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:5443") };
        var client = new AdminApiClient(httpClient);

        string result = await BackupWriteTools.TriggerBackup(
            client,
            "acme-corp",
            description: "Pre-release",
            includeSnapshots: false,
            confirm: confirm,
            cancellationToken: ct);

        requestCount.ShouldBe(0);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.TryGetProperty("preview", out _).ShouldBeFalse();
        doc.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("unavailable");
        string message = doc.RootElement.GetProperty("message").GetString()!;
        message.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        message.ShouldContain("NFR15");
        message.ShouldContain("7.22");
    }

    [Fact]
    public async Task TriggerBackup_DoesNotOfferConfirmPreview_WhenConfirmOmitted() {
        CancellationToken ct = TestContext.Current.CancellationToken;
        int requestCount = 0;
        using var handler = new MockHttpMessageHandler((_, _) => {
            _ = Interlocked.Increment(ref requestCount);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:5443") };
        var client = new AdminApiClient(httpClient);

        string result = await BackupWriteTools.TriggerBackup(client, "acme-corp", cancellationToken: ct);

        requestCount.ShouldBe(0);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.TryGetProperty("preview", out _).ShouldBeFalse();
        doc.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("unavailable");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TriggerBackup_ReturnsValidationError_WhenTenantIdEmpty(string tenantId) {
        CancellationToken ct = TestContext.Current.CancellationToken;
        int requestCount = 0;
        using var handler = new MockHttpMessageHandler((_, _) => {
            _ = Interlocked.Increment(ref requestCount);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:5443") };
        var client = new AdminApiClient(httpClient);

        string result = await BackupWriteTools.TriggerBackup(client, tenantId, confirm: true, cancellationToken: ct);

        requestCount.ShouldBe(0);
        using var doc = JsonDocument.Parse(result);
        doc.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        doc.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
    }

    [Fact]
    public async Task TriggerBackup_ReturnsParseableJson() {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using HttpClient httpClient = MockHttpMessageHandler.CreateStatusClient(HttpStatusCode.NotImplemented);
        var client = new AdminApiClient(httpClient);

        string result = await BackupWriteTools.TriggerBackup(client, "t1", confirm: true, cancellationToken: ct);

        _ = Should.NotThrow(() => JsonDocument.Parse(result));
    }

    [Fact]
    public void TriggerBackup_DiscoveryDescription_DoesNotPromiseExecution() {
        DescriptionAttribute description = typeof(BackupWriteTools)
            .GetMethod(nameof(BackupWriteTools.TriggerBackup))!
            .GetCustomAttribute<DescriptionAttribute>()!;

        description.Description.ShouldContain("deferred", Case.Insensitive);
        description.Description.ShouldNotContain("full backup", Case.Insensitive);
        description.Description.ShouldContain("Unavailable in this release.");
        description.Description.ShouldNotContain("confirm", Case.Insensitive);
        string confirmation = typeof(BackupWriteTools).GetMethod(nameof(BackupWriteTools.TriggerBackup))!
            .GetParameters().Single(p => p.Name == "confirm").GetCustomAttribute<DescriptionAttribute>()!.Description;
        confirmation.ShouldContain("Unavailable in this release.");
        confirmation.ShouldNotContain("preview", Case.Insensitive);
        confirmation.ShouldNotContain("execute", Case.Insensitive);
    }

    [Fact]
    public async Task TriggerBackup_RejectsUnsafeDescriptionThatPreviewWouldRewrite() {
        await AssertPreviewMatchRejectionAsync("Password=[redacted]");
    }

    [Fact]
    public async Task TriggerBackup_RejectsOverlongDescriptionThatPreviewWouldTruncate() {
        await AssertPreviewMatchRejectionAsync(new string('x', 241));
    }

    private static async Task AssertPreviewMatchRejectionAsync(string description) {
        CancellationToken ct = TestContext.Current.CancellationToken;
        int requestCount = 0;
        using var handler = new MockHttpMessageHandler((_, _) => {
            _ = Interlocked.Increment(ref requestCount);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:5443") };
        var client = new AdminApiClient(httpClient);

        string preview = await BackupWriteTools.TriggerBackup(client, "t1", description, confirm: false, cancellationToken: ct);
        string confirmed = await BackupWriteTools.TriggerBackup(client, "t1", description, confirm: true, cancellationToken: ct);

        requestCount.ShouldBe(0);
        using var previewDocument = JsonDocument.Parse(preview);
        previewDocument.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        previewDocument.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
        using var confirmedDocument = JsonDocument.Parse(confirmed);
        confirmedDocument.RootElement.GetProperty("error").GetBoolean().ShouldBeTrue();
        confirmedDocument.RootElement.GetProperty("adminApiStatus").GetString().ShouldBe("invalid-input");
    }
}
