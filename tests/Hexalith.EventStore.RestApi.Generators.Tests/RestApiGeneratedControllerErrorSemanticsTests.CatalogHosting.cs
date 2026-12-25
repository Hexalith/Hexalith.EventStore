using System.Net;
using System.Net.Http.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.RestApi.Generators.Tests;

public sealed partial class RestApiGeneratedControllerErrorSemanticsTests
{
    [Theory]
    [InlineData("Production", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    public async Task GeneratedReceiverRejectsInvalidSigningModeBeforeServing(string environment, bool allow)
    {
        WebApplicationBuilder builder = CatalogFixtureAuthenticationHandler.CreateBuilder(environment);
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers().AddApplicationPart(CreateController().Assembly);
        builder.Configuration["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = allow.ToString();
        await using WebApplication app = builder.Build();
        Exception? failure = await Record.ExceptionAsync(() => app.StartAsync(TestContext.Current.CancellationToken));
        failure.ShouldNotBeNull().ToString().ShouldContain(environment == "Production" ? "forbidden in Production" : "Development-only");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActualEmittedControllerRequiresExplicitHostingValidationBeforeGatewayEffects(bool installed)
    {
        var controller = CreateController();
        var builder = CatalogFixtureAuthenticationHandler.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton<IEventStoreGatewayClient>(controller.Gateway);
        builder.Services.AddSingleton<ICommandStatusLocationBuilder>(new FakeCommandStatusLocationBuilder(null));
        builder.Services.AddControllers().AddApplicationPart(controller.Assembly);
        await using var app = builder.Build();
        app.Use(async (context, next) =>
        {
            if (installed) context.Items[RouteCatalogGeneratedAction.ValidatorKey] = (Func<Type, string, string, bool>)((_, _, tenant) => tenant == "tenant-a");
            await next();
        });
        app.UseAuthentication();
        app.UseAuthorization(); app.MapControllers(); await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await JwtHostConformance.CheckHumanAsync(app.Services, "catalog-test", "generated", CatalogFixtureAuthenticationHandler.Key);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CatalogFixtureAuthenticationHandler.Token("wrong"));
        using var denied = await client.PostAsJsonAsync("api/tenant-a/counter/counter-1/increment", new { counterId = "counter-1", amount = 2 });
        denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        controller.Gateway.CommandCallCount.ShouldBe(0);
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", CatalogFixtureAuthenticationHandler.Token());
        using var response = await client.PostAsJsonAsync("api/tenant-a/counter/counter-1/increment", new { counterId = "counter-1", amount = 2 });
        response.StatusCode.ShouldBe(installed ? HttpStatusCode.Accepted : HttpStatusCode.ServiceUnavailable, await response.Content.ReadAsStringAsync());
        controller.Gateway.CommandCallCount.ShouldBe(installed ? 1 : 0);
    }
}
