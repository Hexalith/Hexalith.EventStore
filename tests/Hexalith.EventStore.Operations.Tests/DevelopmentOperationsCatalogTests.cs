using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.Operations.Tests;

/// <summary>Checks actual executable operator delegates, retaining the existing human/channel/role trust boundaries.</summary>
public sealed class DevelopmentOperationsCatalogTests
{
    [Fact]
    public void FiveNonShadowingOperatorEndpointsHaveClosedCodeWitnesses()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        { builder.UseEnvironment("Development"); OperationsTestCredentials.Configure(builder); });
        using var client = factory.CreateClient();
        var actual = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.StartsWith("/internal/dead-letters", StringComparison.Ordinal) == true).ToArray();
        actual.Length.ShouldBe(6);
        var legacyList = actual.Single(endpoint => endpoint.RoutePattern.RawText == "/internal/dead-letters");
        DevelopmentTechnicalHttpTransport.Observe(legacyList).ShouldBeNull();
        legacyList.Metadata.GetOrderedMetadata<IAuthorizeData>().ShouldNotBeEmpty();
        foreach (var endpoint in actual.Where(endpoint => !ReferenceEquals(endpoint, legacyList)))
        {
            var owner = DevelopmentTechnicalHttpTransport.Observe(endpoint).ShouldNotBeNull();
            owner.Owner.ShouldBe("Hexalith.EventStore.Operations.Endpoints.DeadLetterOperationsEndpointExtensions");
            owner.CodeDigest.Length.ShouldBe(64);
            DevelopmentTechnicalHttpTransport.GrantReaches("/internal/dead-letters/**", endpoint.RoutePattern.RawText!).ShouldBeTrue();
            RouteCatalogDaprGrant.Allows("/internal/dead-letters/**", endpoint.RoutePattern.RawText!).ShouldBeTrue();
            RouteCatalogDaprGrant.Allows("/internal/dead-letters/**", "/internal/dead-letters-other/count").ShouldBeFalse();
            owner.Verbs.ShouldBe(endpoint.RoutePattern.RawText is "/internal/dead-letters/list" or "/internal/dead-letters/count" ? "GET" : "POST");
            var foreign = new RouteEndpoint(static _ => Task.CompletedTask, endpoint.RoutePattern, endpoint.Order, endpoint.Metadata, endpoint.DisplayName);
            DevelopmentTechnicalHttpTransport.Observe(foreign).ShouldBeNull();
            var renamed = new RouteEndpoint(endpoint.RequestDelegate!, RoutePatternFactory.Parse("/internal/dead-letters/foreign"),
                endpoint.Order, endpoint.Metadata, endpoint.DisplayName);
            DevelopmentTechnicalHttpTransport.Observe(renamed).ShouldBeNull();
            var unprotected = new RouteEndpoint(endpoint.RequestDelegate!, endpoint.RoutePattern, endpoint.Order,
                new EndpointMetadataCollection(endpoint.Metadata.Where(item => item is not IAuthorizeData)), endpoint.DisplayName);
            DevelopmentTechnicalHttpTransport.Observe(unprotected).ShouldBeNull();
        }
    }
}
