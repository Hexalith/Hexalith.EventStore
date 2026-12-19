using System.Net;
using System.Text;

using Hexalith.EventStore.Admin.UI.Services;
using Hexalith.EventStore.Contracts.Secrets;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

/// <summary>
/// Verifies Admin.UI <see cref="AdminApiAccessTokenProvider"/> retrieves production OIDC client credentials
/// through <see cref="IApplicationSecretProvider"/> (OpenBao/DAPR) and fails closed without plaintext fallback.
/// </summary>
public sealed class AdminApiAccessTokenProviderOpenBaoTests
{
    [Fact]
    public async Task GetAccessTokenAsync_WithOpenBaoSecretCoordinates_UsesSecretProviderAndNotPlaintextConfig()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EventStore:Authentication:Authority"] = "https://idp.example.test",
                ["EventStore:Authentication:TokenEndpoint"] = "https://idp.example.test/oauth/token",
                ["EventStore:Authentication:GrantType"] = "client_credentials",
                ["EventStore:Authentication:Scope"] = "admin.read",
                ["EventStore:Authentication:ClientSecretStoreName"] = "openbao",
                ["EventStore:Authentication:ClientSecretName"] = "eventstore-admin-ui/oidc-client",
                ["EventStore:Authentication:ClientSecretGeneration"] = "gen-1",
            })
            .Build();

        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        _ = environment.EnvironmentName.Returns(Environments.Production);

        string runtimeSecret = $"admin-ui-{Guid.NewGuid():N}";
        IApplicationSecretProvider secretProvider = Substitute.For<IApplicationSecretProvider>();
        _ = secretProvider.GetSecretAsync(Arg.Any<SecretMapDescriptor>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromResult(new SecretRetrievalResult(
                "eventstore-admin-ui/oidc-client",
                "gen-1",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddMinutes(5),
                new Dictionary<string, SecretBuffer>(StringComparer.Ordinal)
                {
                    ["clientSecret"] = SecretBuffer.FromUtf8(runtimeSecret),
                },
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["generation"] = "gen-1",
                    ["clientId"] = "admin-ui-prod-client",
                })));

        string? capturedForm = null;
        using var handler = new StubHandler(async request =>
        {
            capturedForm = await request.Content!.ReadAsStringAsync().ConfigureAwait(false);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"access_token":"header.payload.sig","expires_in":300}""", Encoding.UTF8, "application/json"),
            };
        });
        IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
        _ = httpClientFactory.CreateClient(nameof(AdminApiAccessTokenProvider))
            .Returns(_ => new HttpClient(handler, disposeHandler: false));

        var provider = new AdminApiAccessTokenProvider(
            configuration,
            environment,
            httpClientFactory,
            roleState: null,
            secretProvider: secretProvider);

        string token = await provider.GetAccessTokenAsync();

        token.ShouldBe("header.payload.sig");
        capturedForm.ShouldNotBeNull();
        capturedForm.ShouldContain("client_id=admin-ui-prod-client");
        capturedForm.ShouldContain($"client_secret={runtimeSecret}");
    }

    [Fact]
    public async Task GetAccessTokenAsync_WhenOpenBaoSecretProviderFails_FailsClosedEvenIfPlaintextPresent()
    {
        string unusedFallbackSecret = $"fallback-{Guid.NewGuid():N}";
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EventStore:Authentication:Authority"] = "https://idp.example.test",
                ["EventStore:Authentication:TokenEndpoint"] = "https://idp.example.test/oauth/token",
                ["EventStore:Authentication:GrantType"] = "client_credentials",
                ["EventStore:Authentication:Scope"] = "admin.read",
                ["EventStore:Authentication:ClientId"] = "fallback-client-must-not-be-used",
                ["EventStore:Authentication:ClientSecret"] = unusedFallbackSecret,
                ["EventStore:Authentication:ClientSecretStoreName"] = "openbao",
                ["EventStore:Authentication:ClientSecretName"] = "eventstore-admin-ui/oidc-client",
            })
            .Build();

        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        _ = environment.EnvironmentName.Returns(Environments.Production);

        IApplicationSecretProvider secretProvider = Substitute.For<IApplicationSecretProvider>();
        _ = secretProvider.GetSecretAsync(Arg.Any<SecretMapDescriptor>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<SecretRetrievalResult>(
                new SecretRetrievalException("eventstore-admin-ui/oidc-client", "store-unavailable", "Store unavailable.")));

        IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
        var provider = new AdminApiAccessTokenProvider(
            configuration,
            environment,
            httpClientFactory,
            roleState: null,
            secretProvider: secretProvider);

        SecretRetrievalException ex = await Should.ThrowAsync<SecretRetrievalException>(
            async () => await provider.GetAccessTokenAsync());

        ex.FailureCategory.ShouldBe("store-unavailable");
        _ = httpClientFactory.DidNotReceive().CreateClient(Arg.Any<string>());
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request);
    }
}
