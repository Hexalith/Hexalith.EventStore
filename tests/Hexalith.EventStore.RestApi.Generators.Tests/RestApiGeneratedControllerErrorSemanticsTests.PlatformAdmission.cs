using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Routing;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

namespace Hexalith.EventStore.RestApi.Generators.Tests;

public sealed partial class RestApiGeneratedControllerErrorSemanticsTests
{
    /// <summary>Exercises the emitted reader and SDK filter over HTTP with a signed human bearer.</summary>
    /// <param name="scenario">The request or catalog condition to vary.</param>
    /// <param name="expected">The public status before any unauthorized gateway effect.</param>
    [Theory]
    [InlineData("authorized", HttpStatusCode.OK)]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    [InlineData("missing-permission", HttpStatusCode.Forbidden)]
    [InlineData("wrong-permission", HttpStatusCode.Forbidden)]
    [InlineData("permission-case-mismatch", HttpStatusCode.Forbidden)]
    [InlineData("duplicate-permission", HttpStatusCode.OK)]
    [InlineData("missing-surface", HttpStatusCode.Forbidden)]
    [InlineData("wrong-scope", HttpStatusCode.Forbidden)]
    [InlineData("malformed-scope", HttpStatusCode.BadRequest)]
    [InlineData("catalog-unavailable", HttpStatusCode.ServiceUnavailable)]
    [InlineData("gateway-unavailable", HttpStatusCode.ServiceUnavailable)]
    [InlineData("catalog-drift", HttpStatusCode.ServiceUnavailable)]
    public async Task GeneratedPlatformReadDistinguishesDenialFromCatalogFailureAsync(string scenario, HttpStatusCode expected)
    {
        const string permission = "global-administrators:read";
        const string scope = "platform:global-administrators";
        int queries = 0;
        var gateway = new FakeEventStoreGatewayClient();
        gateway.QueryHandler = (request, _, _) =>
        {
            queries++;
            request.Tenant.ShouldBe(scope);
            request.QueryType.ShouldBe("get-global-administrators");
            if (scenario == "gateway-unavailable")
            {
                throw new EventStoreGatewayException(503, "Service Unavailable");
            }

            return Task.FromResult(new EventStoreQueryResult("correlation", JsonSerializer.SerializeToElement("roster-entry"), false, null));
        };
        await using var app = await StartPlatformHostAsync(gateway, "query", scenario);
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        if (scenario != "anonymous")
        {
            string[] permissions = scenario switch
            {
                "missing-permission" => [],
                "wrong-permission" => ["tenants:read"],
                "permission-case-mismatch" => ["global-administrators:Read"],
                // HumanClaimsNormalization projects identical signed values as one grant.
                "duplicate-permission" => [permission, permission],
                _ => [permission],
            };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                CatalogFixtureAuthenticationHandler.Token(surface: scenario == "missing-surface" ? null : "ui", permissions: permissions));
        }

        client.DefaultRequestHeaders.Add("X-Hexalith-Scope", scenario switch
        {
            "wrong-scope" => "platform:tenants",
            "malformed-scope" => "platform:bad--scope",
            _ => scope,
        });
        using var response = await client.GetAsync("api/global-administrators?pageSize=100", cancellation);
        queries.ShouldBe(expected == HttpStatusCode.OK || scenario == "gateway-unavailable" ? 1 : 0);
        gateway.CommandCallCount.ShouldBe(0);
        string body = await response.Content.ReadAsStringAsync(cancellation);
        body.Contains("roster-entry", StringComparison.Ordinal).ShouldBe(expected == HttpStatusCode.OK);
        if (expected == HttpStatusCode.Forbidden)
        {
            body.ShouldNotContain(permission);
            body.ShouldNotContain(scope);
        }

        response.StatusCode.ShouldBe(expected);
    }

    /// <summary>Checks the same admission boundary on an emitted platform command.</summary>
    /// <param name="scope">The submitted platform namespace.</param>
    /// <param name="permission">The caller's permission, if any.</param>
    /// <param name="expected">The HTTP status returned by the generated host.</param>
    /// <param name="scenario">The catalog failure to simulate, if any.</param>
    [Theory]
    [InlineData("platform:reports", "reports:archive", HttpStatusCode.Accepted)]
    [InlineData("platform:reports", null, HttpStatusCode.Forbidden)]
    [InlineData("platform:reports", "reports:Archive", HttpStatusCode.Forbidden)]
    [InlineData("platform:tenants", "reports:archive", HttpStatusCode.Forbidden)]
    [InlineData("platform:bad--scope", "reports:archive", HttpStatusCode.BadRequest)]
    [InlineData("platform:reports", null, HttpStatusCode.ServiceUnavailable, "catalog-unavailable")]
    [InlineData("platform:reports", "reports:archive", HttpStatusCode.ServiceUnavailable, "catalog-drift")]
    public async Task GeneratedPlatformCommandRequiresScopeAndPermissionAsync(
        string scope, string? permission, HttpStatusCode expected, string? scenario = null)
    {
        var gateway = new FakeEventStoreGatewayClient();
        await using var app = await StartPlatformHostAsync(gateway, "command", scenario);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            CatalogFixtureAuthenticationHandler.Token(surface: "ui", permissions: permission is null ? [] : [permission]));
        client.DefaultRequestHeaders.Add("X-Hexalith-Scope", scope);
        using var response = await client.PostAsJsonAsync("api/reports/one/archive", new { reportId = "one" }, TestContext.Current.CancellationToken);
        gateway.CommandCallCount.ShouldBe(expected == HttpStatusCode.Accepted ? 1 : 0);
        response.StatusCode.ShouldBe(expected);
        if (expected == HttpStatusCode.Forbidden)
        {
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            body.ShouldNotContain("reports:archive");
            body.ShouldNotContain("platform:reports");
        }
    }

    private static readonly Lazy<Assembly> PlatformAssembly = new(() =>
    {
        var compilation = RestApiGeneratorTestHarness.CreateCompilation(
            RestApiControllerGenerationTests.ReferencedBoundTenantsQuerySource, PlatformCatalogSource);
        var output = RestApiGeneratorTestHarness.RunAndUpdateCompilation(compilation, out _, out var diagnostics);
        ShouldHaveNoErrors(diagnostics);
        return RestApiGeneratorTestHarness.EmitToAssembly(output);
    });

    private static async Task<WebApplication> StartPlatformHostAsync(FakeEventStoreGatewayClient gateway, string kind, string? scenario = null)
    {
        Assembly assembly = PlatformAssembly.Value;
        RouteContractDeclaration route = CompiledRouteCatalogDeclarations.Read([assembly]).Single(d => d.Kind == kind);
        if (scenario == "catalog-drift")
        {
            route = route with { PlatformAdmission = new(route.PlatformAdmission!.Namespace, route.Domain + ":other") };
        }

        var operation = RouteOperationSchema.Create(route, assembly.GetType(route.Execution!.HandlerType, true)!,
            typeof(string), "public", "UI-only", JsonSerializerOptions.Web);
        var catalog = VersionedRouteCatalogBuilder.Build(new(1, "Development", [route], [operation],
            [new(route.RouteId, "fixture", kind == "command" ? "process" : "query", "v1", false, "*")],
            kind == "command" ? [CommandAdmission(route)] : []));
        var snapshot = new CommittedRouteCatalogSnapshot(RouteCatalogCodec.Encode(catalog), RouteCatalogCodec.ComputeRootDigest(catalog), 1);
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(_ => scenario == "catalog-unavailable"
            ? throw new RouteCatalogUnavailableException("Unavailable")
            : new RouteCatalogDispatchLease(snapshot, () => Task.CompletedTask));

        var builder = CatalogFixtureAuthenticationHandler.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(authority);
        builder.Services.AddSingleton<IEventStoreGatewayClient>(gateway);
        builder.Services.AddSingleton<ICommandStatusLocationBuilder>(new FakeCommandStatusLocationBuilder(null));
        builder.Services.AddScoped<GeneratedRouteCatalogFilter>();
        builder.Services.AddControllers(options => options.Filters.AddService<GeneratedRouteCatalogFilter>()).AddApplicationPart(assembly);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static IdempotencyCatalogEntry CommandAdmission(RouteContractDeclaration route)
    {
        var descriptor = new IdempotencyDescriptorSchema(route.RouteId, 1, [new("report-id", "string")]);
        var entry = new IdempotencyCatalogEntry(route.RouteId, 1, route.Domain, route.MessageType!, "reports-adapter",
            "reports:archive", "v1", descriptor, RouteCatalogCodec.ComputeDescriptorDigest(descriptor), "mutation",
            "v1", ["v1"], "secretstore", "fixture", "v1", [new("v1", "fixture-v1")], "eventstore", string.Empty);
        return entry with { ContentDigest = RouteCatalogCodec.ComputeIdempotencyEntryDigest(entry) };
    }

    private const string PlatformCatalogSource = """
        using System.Collections.Generic;
        using Hexalith.EventStore.Contracts.Authorization;
        using Hexalith.EventStore.Contracts.Commands;
        using Hexalith.EventStore.Contracts.Rest;
        using Hexalith.EventStore.Contracts.Routing;
        using Hexalith.Tenants.Contracts.Queries;

        [assembly: RestApi("api/tenants", "tenants", RestTenantSource.Platform)]
        [assembly: RouteCatalogDeclarationSource(typeof(Smoke.PlatformCatalog))]

        namespace Smoke;

        [RestRoute(RestVerb.Post, "~/api/reports/{reportId}/archive", ApiScope = "tenants")]
        public sealed record ArchiveReport(string ReportId) : ICommandContract
        {
            public static string Domain => "reports";
            public static string CommandType => "archive-report";
            public string AggregateId => ReportId;
        }

        public static class PlatformCatalog
        {
            public static IReadOnlyList<RouteContractDeclaration> Routes { get; } =
                [new("global-administrators-get-global-administrators", "query", "global-administrators",
                    "get-global-administrators", "global-administrators", "v1", null, "workload",
                    EventStoreOperationIdentifiers.DomainServiceQuery, new("platform:global-administrators", "global-administrators:read"),
                    [], new(typeof(GetGlobalAdministratorsQuery).FullName!, "exact", ["get-global-administrators"], "domain-service", "projection", [])),
                 new("reports-archive-report", "command", "reports", "archive-report", null, "v1", 1, "workload",
                    EventStoreOperationIdentifiers.DomainServiceProcess, new("platform:reports", "reports:archive"),
                    [], new(typeof(ArchiveReport).FullName!, "exact", ["archive-report"], "domain-service", null, []))];
        }
        """;
}
