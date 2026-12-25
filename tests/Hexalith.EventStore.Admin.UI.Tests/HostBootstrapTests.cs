using Hexalith.EventStore.Admin.UI.Routing;
using Hexalith.EventStore.Admin.UI.Services;
using Hexalith.FrontComposer.Contracts.Registration;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.UI.Tests;

/// <summary>
/// Verifies Blazor Server host bootstrap, DAPR subscription probe, FrontComposer registration,
/// static asset serving, and compatibility route conflict freedom.
/// </summary>
public class HostBootstrapTests : IClassFixture<WebApplicationFactory<Program>> {
    private readonly WebApplicationFactory<Program> _factory;
    private static readonly string TestKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

    public HostBootstrapTests(WebApplicationFactory<Program> factory) => _factory = (factory ?? throw new ArgumentNullException(nameof(factory))).WithWebHostBuilder(builder => {
        _ = builder.UseSetting("EventStore:Authentication:Issuer", "https://localhost/dev-issuer");
        _ = builder.UseSetting("EventStore:Authentication:Audience", "eventstore-admin");
        _ = builder.UseSetting("EventStore:Authentication:AllowedAlgorithms:0", "HS256");
        _ = builder.UseSetting("EventStore:Authentication:SigningKey", TestKey);
        _ = builder.UseSetting("EventStore:Authentication:Subject", "host-bootstrap-operator");
        _ = builder.UseSetting("EventStore:Authentication:Tenants:0", "acme");
        _ = builder.UseSetting("EventStore:Authentication:Domains:0", "orders");
        _ = builder.UseSetting("EventStore:Authentication:Permissions:0", "command:submit");
    });

    [Fact]
    public Task InvalidSigningPosturesPreventUiStartup()
        => JwtHostStartupConformance.CheckAsync(_factory, "EventStore:Authentication");

    [Fact]
    public async Task BlazorServerHost_BootstrapsWithoutErrors() {
        WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DAPR_HTTP_PORT", "3500"));
        HttpClient client = factory.CreateClient();

        await JwtHostConformance.CheckHumanAsync(factory.Services, "https://localhost/dev-issuer", "eventstore-admin", TestKey);
        using var invalid = new HttpRequestMessage(HttpMethod.Get, "https://localhost/");
        invalid.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Guid.NewGuid().ToString("N"));
        using var browser = factory.CreateClient();
        using HttpResponseMessage refused = await browser.SendAsync(invalid, TestContext.Current.CancellationToken);
        refused.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
        HttpResponseMessage response = await client.GetAsync("/");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
    }

    [Fact]
    public async Task DaprSubscribeProbe_ReturnsEmptySubscriptionListWithoutHttpsRedirect() {
        WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DAPR_HTTP_PORT", "3500"));
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions {
            AllowAutoRedirect = false,
        });

        HttpResponseMessage response = await client.GetAsync("/dapr/subscribe");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        string content = await response.Content.ReadAsStringAsync();
        content.ShouldBe("[]");
    }

    [Fact]
    public void HostServices_RegisterSingleEventStoreAdminModuleAndPreserveTokenAuthenticationStateProvider() {
        WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DAPR_HTTP_PORT", "3500"));

        IFrontComposerRegistry registry = factory.Services.GetRequiredService<IFrontComposerRegistry>();
        DomainManifest manifest = registry.GetManifests().ShouldHaveSingleItem();
        manifest.BoundedContext.ShouldBe(EventStoreAdminDomainRegistration.ModuleId);
        manifest.Name.ShouldBe(EventStoreAdminDomainRegistration.ModuleName);

        FrontComposerNavEntry navEntry = registry.GetNavEntries().ShouldHaveSingleItem();
        navEntry.BoundedContext.ShouldBe(EventStoreAdminDomainRegistration.ModuleId);
        navEntry.Href.ShouldBe("/");

        using IServiceScope scope = factory.Services.CreateScope();
        AuthenticationStateProvider authProvider = scope.ServiceProvider.GetRequiredService<AuthenticationStateProvider>();
        authProvider.ShouldBeOfType<TokenAuthenticationStateProvider>();
    }

    [Theory]
    [InlineData("/event-store-admin")]
    [InlineData("/event-store-admin/overview")]
    [InlineData("/event-store-admin/commands")]
    public async Task CompatibilityRoutes_RespondWithoutAmbiguousRouteConflicts(string path) {
        WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DAPR_HTTP_PORT", "3500"));
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(path);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/does-not-exist", "does-not-exist")]
    [InlineData("/does-not-exist/a/b", "does-not-exist")]
    [InlineData("/streams/only-tenant", "only-tenant")]
    [InlineData("/home", null)]
    public async Task UnknownAndRemovedShellRoutes_RenderSupportSafeNotFoundStateWithoutRawPathEcho(
        string path,
        string? forbiddenEcho) {
        WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DAPR_HTTP_PORT", "3500"));
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(path);

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
        string html = await response.Content.ReadAsStringAsync();
        html.ShouldContain("data-testid=\"admin-route-not-found\"");
        html.ShouldContain("Page not found");
        html.ShouldNotContain("data-testid=\"admin-dashboard-tabs\"");
        if (!string.IsNullOrEmpty(forbiddenEcho)) {
            html.ShouldNotContain(forbiddenEcho);
        }
    }

    [Fact]
    public async Task FrontComposerShellStylesheetAsset_IsServedByStaticAssets() {
        WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DAPR_HTTP_PORT", "3500"));
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            "/_content/Hexalith.FrontComposer.Shell/Hexalith.FrontComposer.Shell.bundle.scp.css");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
    }
}
