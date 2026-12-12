using System.Net;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Regression tests proving canonical domain-service guards evaluate effective selected request paths and
/// parameterized/catch-all route templates consistently at startup and runtime.
/// </summary>
public sealed class DomainServiceCanonicalPathGuardTests : DomainServiceTrustBoundaryTestBase
{
    /// <summary>
    /// Parameterized, catch-all, optional-segment, and complex-segment templates overlapping canonical routes must
    /// not fall into the noncanonical policy bucket during inventory validation.
    /// </summary>
    /// <param name="template">The route template to validate.</param>
    /// <param name="httpMethod">The HTTP method bound to the endpoint.</param>
    /// <param name="policy">The explicit policy attached to the endpoint.</param>
    /// <param name="expectedCanonicalRoute">A canonical route that must be named in the violations.</param>
    /// <param name="expectedRequiredPolicy">The canonical policy that must be required.</param>
    [Theory]
    [InlineData("/{action}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/{action}", "GET", EventStoreDomainServicePolicies.AnyWorkload, "/project", EventStoreDomainServicePolicies.Project)]
    [InlineData("/{**path}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/{*slug}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/query", EventStoreDomainServicePolicies.Query)]
    [InlineData("/process/{*rest}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/process/{sub?}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/process/{sub=authorize}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/process/{sub}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process/authorize", EventStoreDomainServicePolicies.Process)]
    [InlineData("/project/{version}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/project/v2", EventStoreDomainServicePolicies.Project)]
    [InlineData("/project/{*rest}", "POST", EventStoreDomainServicePolicies.Query, "/project", EventStoreDomainServicePolicies.Project)]
    [InlineData("/project/{id:int?}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/project", EventStoreDomainServicePolicies.Project)]
    [InlineData("/pro{suffix}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/{first}/{second}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process/authorize", EventStoreDomainServicePolicies.Process)]
    [InlineData("/admin/{section}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/admin/operational-index-metadata", EventStoreDomainServicePolicies.Metadata)]
    [InlineData("/{action}/", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    [InlineData("/PROCESS/{sub?}", "POST", EventStoreDomainServicePolicies.AnyWorkload, "/process", EventStoreDomainServicePolicies.Process)]
    public void EndpointInventory_RejectsParameterizedRoutesOverlappingCanonicalPaths(
        string template,
        string httpMethod,
        string policy,
        string expectedCanonicalRoute,
        string expectedRequiredPolicy)
    {
        RouteEndpoint endpoint = CreateRouteEndpoint(template, [httpMethod], policy, hasCatalogGuard: false);

        IReadOnlyList<string> violations = EventStoreDomainServiceEndpointInventory.Validate([endpoint], fallbackPolicy: null);

        violations.ShouldNotBeEmpty();
        violations.ShouldContain(violation =>
            violation.Contains(expectedCanonicalRoute, StringComparison.Ordinal)
            && violation.Contains(expectedRequiredPolicy, StringComparison.Ordinal));
    }

    /// <summary>Parameterized routes matching sidecar exact routes must carry the sidecar-channel policy.</summary>
    /// <param name="template">The route template.</param>
    /// <param name="policy">The policy attached to the endpoint.</param>
    /// <param name="expectCompliant">Whether the endpoint should pass inventory validation.</param>
    [Theory]
    [InlineData("/dapr/{action}", EventStoreDomainServicePolicies.AnyWorkload, false)]
    [InlineData("/dapr/{action}", EventStoreDomainServicePolicies.SidecarChannel, true)]
    [InlineData("/dapr/{id:int}", EventStoreDomainServicePolicies.AnyWorkload, true)]
    public void EndpointInventory_ClassifiesParameterizedSidecarRoutesCorrectly(
        string template,
        string policy,
        bool expectCompliant)
    {
        RouteEndpoint endpoint = CreateRouteEndpoint(template, [HttpMethods.Get], policy, hasCatalogGuard: false);

        IReadOnlyList<string> violations = EventStoreDomainServiceEndpointInventory.Validate([endpoint], fallbackPolicy: null);

        if (expectCompliant)
        {
            violations.ShouldBeEmpty();
        }
        else
        {
            violations.ShouldHaveSingleItem().ShouldContain(EventStoreDomainServicePolicies.SidecarChannel);
        }
    }

    /// <summary>Legitimate parameterized routes that cannot match canonical or sidecar paths remain compliant.</summary>
    /// <param name="template">The noncanonical parameterized route template.</param>
    /// <param name="httpMethod">The HTTP method.</param>
    /// <param name="policy">The explicit named policy.</param>
    [Theory]
    [InlineData("/faults/{id}", "GET", EventStoreDomainServicePolicies.AnyWorkload)]
    [InlineData("/custom/{**slug}", "POST", EventStoreDomainServicePolicies.AnyWorkload)]
    [InlineData("/api/{tenant}/items/{id}", "GET", EventStoreDomainServicePolicies.AnyWorkload)]
    [InlineData("/project/{id:int}", "GET", EventStoreDomainServicePolicies.AnyWorkload)]
    [InlineData("/admin/{id:guid}", "GET", EventStoreDomainServicePolicies.AnyWorkload)]
    [InlineData("/process/{sub:regex(^(?!authorize$).*)}", "POST", EventStoreDomainServicePolicies.AnyWorkload)]
    [InlineData("/project/{version}", "GET", EventStoreDomainServicePolicies.Project)]
    public void EndpointInventory_AllowsLegitimateNonOverlappingOrProperlyPolicedParameterizedRoutes(
        string template,
        string httpMethod,
        string policy)
    {
        RouteEndpoint endpoint = CreateRouteEndpoint(template, [httpMethod], policy, hasCatalogGuard: false);

        EventStoreDomainServiceEndpointInventory.Validate([endpoint], fallbackPolicy: null).ShouldBeEmpty();
    }

    /// <summary>Custom or host-replaced route constraints fail closed during inventory validation.</summary>
    [Fact]
    public void EndpointInventory_FailsClosedForCustomOrReplacedRouteConstraints()
    {
        RouteEndpoint customConstraintEndpoint = CreateRouteEndpoint(
            "/project/{id:customFilter}",
            [HttpMethods.Get],
            EventStoreDomainServicePolicies.AnyWorkload,
            hasCatalogGuard: false);

        EventStoreDomainServiceEndpointInventory.Validate([customConstraintEndpoint], fallbackPolicy: null)
            .ShouldContain(violation => violation.Contains("/project/v2", StringComparison.Ordinal));

        RouteEndpoint builtInIntEndpoint = CreateRouteEndpoint(
            "/project/{id:int}",
            [HttpMethods.Get],
            EventStoreDomainServicePolicies.AnyWorkload,
            hasCatalogGuard: false);
        var tamperedRouteOptions = new RouteOptions();
        tamperedRouteOptions.ConstraintMap["int"] = typeof(AlwaysMatchRouteConstraint);

        EventStoreDomainServiceEndpointInventory.Validate([builtInIntEndpoint], fallbackPolicy: null, tamperedRouteOptions)
            .ShouldContain(violation => violation.Contains("/project/v2", StringComparison.Ordinal));
    }

    /// <summary>Startup validation rejects parameterized endpoints that overlap canonical paths with weaker policies or without the POST catalog guard.</summary>
    /// <param name="scenario">The overlapping parameterized endpoint scenario.</param>
    /// <param name="expectedErrorFragment">Expected substring in the startup failure message.</param>
    [Theory]
    [InlineData("action-any-workload", EventStoreDomainServicePolicies.Process)]
    [InlineData("catchall-any-workload", EventStoreDomainServicePolicies.Process)]
    [InlineData("process-catchall-any-workload", EventStoreDomainServicePolicies.Process)]
    [InlineData("process-optional-no-guard", "RequireEventStoreDomainServicePolicy")]
    [InlineData("project-catchall-no-guard", "RequireEventStoreDomainServicePolicy")]
    [InlineData("project-version-wrong-policy", EventStoreDomainServicePolicies.Project)]
    [InlineData("get-action-any-workload", EventStoreDomainServicePolicies.Project)]
    [InlineData("dapr-action-any-workload", EventStoreDomainServicePolicies.SidecarChannel)]
    public async Task Startup_RejectsParameterizedRoutesViolatingCanonicalOrSidecarGuards(
        string scenario,
        string expectedErrorFragment)
    {
        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(beforeSdk: app =>
        {
            switch (scenario)
            {
                case "action-any-workload":
                    _ = app.MapPost("/{action}", (string action) => Results.Ok(action))
                        .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                    break;
                case "catchall-any-workload":
                    _ = app.MapPost("/{**path}", (string path) => Results.Ok(path))
                        .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                    break;
                case "process-catchall-any-workload":
                    _ = app.MapPost("/process/{*rest}", () => Results.Ok())
                        .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                    break;
                case "process-optional-no-guard":
                    _ = app.MapPost("/process/{sub?}", () => Results.Ok())
                        .RequireAuthorization(EventStoreDomainServicePolicies.Process);
                    break;
                case "project-catchall-no-guard":
                    _ = app.MapPost("/project/{*rest}", () => Results.Ok())
                        .RequireAuthorization(EventStoreDomainServicePolicies.Project);
                    break;
                case "project-version-wrong-policy":
                    _ = app.MapPost("/project/{version}", () => Results.Ok())
                        .RequireAuthorization(EventStoreDomainServicePolicies.Query);
                    break;
                case "get-action-any-workload":
                    _ = app.MapGet("/{action}", (string action) => Results.Ok(action))
                        .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                    break;
                case "dapr-action-any-workload":
                    _ = app.MapGet("/dapr/{action}", (string action) => Results.Ok(action))
                        .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
            }
        }));

        failure.Message.ShouldContain(expectedErrorFragment);
    }

    /// <summary>
    /// A parameterized route matching only canonical routes sharing one policy passes startup when guarded via
    /// <see cref="EventStoreDomainServiceSecurityExtensions.RequireEventStoreDomainServicePolicy{TBuilder}"/>,
    /// and fails startup if that policy is weakened.
    /// </summary>
    [Fact]
    public async Task Startup_AllowsGuardedSingleOperationParameterizedRoute_AndRejectsWeakenedPolicy()
    {
        await using WebApplication validApp = await StartAsync(beforeSdk: app =>
            app.MapPost("/process/{sub?}", () => Results.Ok())
                .RequireEventStoreDomainServicePolicy("/process"));
        validApp.ShouldNotBeNull();

        InvalidOperationException weakenedFailure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            configureServices: services => services.PostConfigure<AuthorizationOptions>(options =>
                options.AddPolicy(
                    EventStoreDomainServicePolicies.Process,
                    EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(
                        EventStoreWorkloadAuthenticationDefaults.WorkloadScheme))),
            beforeSdk: app => app.MapPost("/process/{sub?}", () => Results.Ok())
                .RequireEventStoreDomainServicePolicy("/process")));

        weakenedFailure.Message.ShouldContain("resolved policy must require the cataloged workload operation");
    }

    /// <summary>
    /// A late parameterized or catch-all endpoint selected to serve a canonical or sidecar path is denied with 403
    /// before executing the handler rather than falling into the noncanonical policy bucket.
    /// </summary>
    /// <param name="template">The late route template.</param>
    /// <param name="endpointHttpMethod">The HTTP method metadata on the late endpoint (<see langword="null"/> for unrestricted).</param>
    /// <param name="requestMethod">The HTTP method sent by the client.</param>
    /// <param name="requestPath">The effective request path sent by the client.</param>
    /// <param name="endpointPolicy">The policy attached to the late endpoint.</param>
    /// <param name="hasCatalogGuard">Whether the late endpoint carries <see cref="DomainRouteCatalogGuardMetadata"/>.</param>
    /// <param name="tokenOperation">The workload operation carried by the caller's valid assertion.</param>
    /// <param name="expectedBoundary">The refusal boundary recorded by the domain-service security guard.</param>
    [Theory]
    [InlineData("/{action}", "POST", "POST", "/process", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceQuery, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/process", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{action}", null, "POST", "/process", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "", "POST", "/process", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/query", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceQuery, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/project", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProject, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/replay-state", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceReplayState, "domain-catalog-guard-missing")]
    [InlineData("/{**slug}", "POST", "POST", "/process/authorize", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{**slug}", "POST", "POST", "/project/v2", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProject, "domain-catalog-guard-missing")]
    [InlineData("/{**slug}", "POST", "POST", "/admin/operational-index-metadata", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceMetadata, "domain-catalog-guard-missing")]
    [InlineData("/process/{*rest}", "POST", "POST", "/process", EventStoreDomainServicePolicies.Process, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/process/{*rest}", "POST", "POST", "/process/authorize", EventStoreDomainServicePolicies.Process, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/process", EventStoreDomainServicePolicies.Project, true, EventStoreWorkloadOperations.DomainServiceProject, "domain-endpoint-inventory")]
    [InlineData("/{action}", "GET", "GET", "/project", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceQuery, "domain-endpoint-inventory")]
    [InlineData("/{action}", "GET", "GET", "/process", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceQuery, "domain-endpoint-inventory")]
    [InlineData("/{action}", "POST", "POST", "/PROCESS", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/process/", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{action}", "POST", "POST", "/%70rocess", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceProcess, "domain-catalog-guard-missing")]
    [InlineData("/{**slug}", "GET", "GET", "/actors/Counter/1/method/Get", EventStoreDomainServicePolicies.AnyWorkload, false, EventStoreWorkloadOperations.DomainServiceQuery, "domain-endpoint-inventory")]
    public async Task LateParameterizedEndpoint_ServingCanonicalOrSidecarPath_IsDeniedBeforeHandler(
        string template,
        string? endpointHttpMethod,
        string requestMethod,
        string requestPath,
        string endpointPolicy,
        bool hasCatalogGuard,
        string tokenOperation,
        string expectedBoundary)
    {
        int calls = 0;
        var logs = new CapturingLoggerProvider();
        RouteEndpoint initial = CreateRouteEndpoint(
            "/initial-placeholder",
            [HttpMethods.Get],
            EventStoreDomainServicePolicies.AnyWorkload,
            hasCatalogGuard: false);
        var source = new HttpHostSecurityMutableEndpointSource(initial);

        await using WebApplication app = await StartAsync(
            logs: logs,
            beforeSdk: application => ((IEndpointRouteBuilder)application).DataSources.Add(source));

        IReadOnlyList<string>? methods = endpointHttpMethod switch
        {
            null => null,
            "" => [],
            _ => [endpointHttpMethod],
        };
        RouteEndpoint replacement = CreateRouteEndpoint(
            template,
            methods,
            endpointPolicy,
            hasCatalogGuard,
            order: -1,
            handler: _ =>
            {
                Interlocked.Increment(ref calls);
                return Task.CompletedTask;
            });
        source.Replace(replacement);

        using HttpRequestMessage request = string.Equals(requestMethod, HttpMethods.Post, StringComparison.OrdinalIgnoreCase)
            ? JsonPost(requestPath, "{}")
            : new HttpRequestMessage(HttpMethod.Get, requestPath);
        AddInternalHeaders(request, Assertion([tokenOperation]), [ChannelToken]);

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        calls.ShouldBe(0);
        // POST /query suppresses detailed request diagnostics via ReadDiagnosticsPrivacy.
        if (!string.Equals(requestPath, "/query", StringComparison.OrdinalIgnoreCase))
        {
            logs.Messages.ShouldContain(message => message.Contains($"Boundary={expectedBoundary}", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// A custom non-<see cref="RouteEndpoint"/> selected for a canonical request path is still governed by the
    /// canonical domain-service guard and denied before execution.
    /// </summary>
    [Fact]
    public async Task NonRouteEndpoint_ServingCanonicalPath_IsDeniedBeforeHandler()
    {
        int calls = 0;
        var logs = new CapturingLoggerProvider();
        var customEndpoint = new Endpoint(
            _ =>
            {
                Interlocked.Increment(ref calls);
                return Task.CompletedTask;
            },
            new EndpointMetadataCollection(new AuthorizeAttribute(EventStoreDomainServicePolicies.AnyWorkload)),
            "custom-non-route-endpoint");

        await using WebApplication app = await StartAsync(
            logs: logs,
            beforeSdk: application =>
            {
                _ = application.UseRouting();
                _ = application.Use((context, next) =>
                {
                    if (HttpMethods.IsPost(context.Request.Method) && context.Request.Path == "/process")
                    {
                        context.SetEndpoint(customEndpoint);
                    }

                    return next(context);
                });
                _ = application.UseAuthentication();
                _ = application.UseAuthorization();
            });

        using HttpRequestMessage request = JsonPost("/process", "{}");
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceProcess]), [ChannelToken]);

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        calls.ShouldBe(0);
        logs.Messages.ShouldContain(static message => message.Contains("Boundary=domain-catalog-guard-missing", StringComparison.Ordinal));
    }

    /// <summary>
    /// When <c>UsePathBase</c> combines with a relative route to serve a canonical path such as
    /// <c>/process/authorize</c>, the runtime canonical guard still denies an unguarded/under-policed endpoint.
    /// </summary>
    [Fact]
    public async Task PathBaseMountedEndpoint_ServingCanonicalEffectivePath_IsDeniedBeforeHandler()
    {
        int calls = 0;
        await using WebApplication app = await StartAsync(beforeSdk: application =>
        {
            _ = application.UsePathBase("/process");
            _ = application.UseRouting();
            _ = application.UseAuthentication();
            _ = application.UseAuthorization();
            _ = application.MapPost("/authorize", () =>
            {
                Interlocked.Increment(ref calls);
                return Results.Ok();
            }).RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
        });

        using HttpRequestMessage request = JsonPost("/process/authorize", "{}");
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceProcess]), [ChannelToken]);

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        calls.ShouldBe(0);
    }

    /// <summary>
    /// When a host is mounted under a noncanonical <c>PathBase</c> (e.g. <c>/tenant-service</c>), the SDK's
    /// canonical <c>/process</c> endpoint continues to work for authorized callers and deny wrong operations.
    /// </summary>
    [Fact]
    public async Task NonCanonicalPathBase_PreservesCanonicalSdkEndpointBehavior()
    {
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(
            processor: processor,
            beforeSdk: application =>
            {
                _ = application.UsePathBase("/tenant-service");
                _ = application.UseRouting();
                _ = application.UseAuthentication();
                _ = application.UseAuthorization();
            });

        using HttpRequestMessage allowed = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]));
        allowed.RequestUri = new Uri("/tenant-service/process", UriKind.Relative);
        using HttpResponseMessage allowedResponse = await app.GetTestClient()
            .SendAsync(allowed, TestContext.Current.CancellationToken);

        allowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        processor.Commands.Count.ShouldBe(1);

        using HttpRequestMessage forbidden = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceQuery]));
        forbidden.RequestUri = new Uri("/tenant-service/process", UriKind.Relative);
        using HttpResponseMessage forbiddenResponse = await app.GetTestClient()
            .SendAsync(forbidden, TestContext.Current.CancellationToken);

        forbiddenResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        processor.Commands.Count.ShouldBe(1);
    }

    /// <summary>
    /// Legitimate parameterized noncanonical endpoints, properly policed parameterized GET endpoints, anonymous
    /// probes, and canonical domain-service endpoints continue to work end to end.
    /// </summary>
    [Fact]
    public async Task LegitimateParameterizedEndpointsAndCanonicalEndpoints_ContinueToWork()
    {
        var processor = new CapturingWidgetProcessor();
        await using WebApplication app = await StartAsync(
            processor: processor,
            beforeSdk: application =>
            {
                _ = application.MapGet("/custom/{slug}", (string slug) => Results.Text(slug))
                    .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                _ = application.MapGet("/project/{id:int}", (int id) => Results.Text(id.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                    .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                _ = application.MapPost("/process/{sub:regex(^(?!authorize$).*)}", (string sub) => Results.Text(sub))
                    .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);
                _ = application.MapGet("/project/{segment}", (string segment) => Results.Text(segment))
                    .RequireAuthorization(EventStoreDomainServicePolicies.Project);
            });

        HttpClient client = app.GetTestClient();

        using var customRequest = new HttpRequestMessage(HttpMethod.Get, "/custom/hello");
        AddInternalHeaders(customRequest, Assertion([EventStoreWorkloadOperations.DomainServiceQuery]), [ChannelToken]);
        using HttpResponseMessage customResponse = await client.SendAsync(customRequest, TestContext.Current.CancellationToken);
        customResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await customResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("hello");

        using var intProjectRequest = new HttpRequestMessage(HttpMethod.Get, "/project/42");
        AddInternalHeaders(intProjectRequest, Assertion([EventStoreWorkloadOperations.DomainServiceQuery]), [ChannelToken]);
        using HttpResponseMessage intProjectResponse = await client.SendAsync(intProjectRequest, TestContext.Current.CancellationToken);
        intProjectResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await intProjectResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("42");

        using HttpRequestMessage processSubRequest = JsonPost("/process/custom-sub", "{}");
        AddInternalHeaders(processSubRequest, Assertion([EventStoreWorkloadOperations.DomainServiceQuery]), [ChannelToken]);
        using HttpResponseMessage processSubResponse = await client.SendAsync(processSubRequest, TestContext.Current.CancellationToken);
        processSubResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await processSubResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("custom-sub");

        using var getProjectV2Allowed = new HttpRequestMessage(HttpMethod.Get, "/project/v2");
        AddInternalHeaders(getProjectV2Allowed, Assertion([EventStoreWorkloadOperations.DomainServiceProject]), [ChannelToken]);
        using HttpResponseMessage getProjectV2AllowedResponse = await client.SendAsync(getProjectV2Allowed, TestContext.Current.CancellationToken);
        getProjectV2AllowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await getProjectV2AllowedResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("v2");

        using var getProjectV2Forbidden = new HttpRequestMessage(HttpMethod.Get, "/project/v2");
        AddInternalHeaders(getProjectV2Forbidden, Assertion([EventStoreWorkloadOperations.DomainServiceQuery]), [ChannelToken]);
        using HttpResponseMessage getProjectV2ForbiddenResponse = await client.SendAsync(getProjectV2Forbidden, TestContext.Current.CancellationToken);
        getProjectV2ForbiddenResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using HttpResponseMessage aliveResponse = await client.GetAsync("/alive", TestContext.Current.CancellationToken);
        aliveResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using HttpRequestMessage canonicalAllowed = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceProcess]));
        using HttpResponseMessage canonicalAllowedResponse = await client.SendAsync(canonicalAllowed, TestContext.Current.CancellationToken);
        canonicalAllowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        processor.Commands.Count.ShouldBe(1);

        using HttpRequestMessage canonicalWrongOp = ProcessRequest(Assertion([EventStoreWorkloadOperations.DomainServiceQuery]));
        using HttpResponseMessage canonicalWrongOpResponse = await client.SendAsync(canonicalWrongOp, TestContext.Current.CancellationToken);
        canonicalWrongOpResponse.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        processor.Commands.Count.ShouldBe(1);
    }

    private static RouteEndpoint CreateRouteEndpoint(
        string template,
        IReadOnlyList<string>? httpMethods,
        string policy,
        bool hasCatalogGuard,
        int order = 0,
        RequestDelegate? handler = null)
    {
        var builder = new RouteEndpointBuilder(
            handler ?? (static _ => Task.CompletedTask),
            RoutePatternFactory.Parse(template),
            order);
        if (httpMethods is not null)
        {
            builder.Metadata.Add(new HttpMethodMetadata(httpMethods));
        }

        builder.Metadata.Add(new AuthorizeAttribute(policy));
        if (hasCatalogGuard)
        {
            builder.Metadata.Add(new DomainRouteCatalogGuardMetadata());
        }

        return (RouteEndpoint)builder.Build();
    }
}
