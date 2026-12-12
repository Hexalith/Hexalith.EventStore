using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.RestApi.Generators.Tests;

public sealed partial class RestApiGeneratedControllerErrorSemanticsTests
{
    [Fact]
    public void CommandAction_CompiledMetadata_DeclaresCanonicalRequestBodyLimit()
    {
        RestApiGeneratedController controller = CreateController();
        MethodInfo method = controller.Controller.GetType().GetMethod("IncrementCounterCommandAsync")!;

        RequestSizeLimitAttribute limit = method.GetCustomAttribute<RequestSizeLimitAttribute>().ShouldNotBeNull();

        ((IRequestSizeLimitMetadata)limit).MaxRequestBodySize.ShouldBe(1_048_576);
    }

    [Fact]
    public async Task QueryAction_ArgumentException_ReturnsFixedSafeBadRequest()
    {
        RestApiGeneratedController controller = CreateController();
        string privateValue = Guid.NewGuid().ToString("N");
        string privateDetail = $"password={privateValue} /home/private/records\nAuthorization: Bearer {privateValue}";
        controller.Gateway.QueryHandler = (_, _, _) => throw new ArgumentException(privateDetail);

        IActionResult result = await InvokeQueryAsync(controller).ConfigureAwait(true);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("The query arguments are invalid.");
        problem.Extensions.ShouldBeEmpty();
    }

    [Fact]
    public async Task QueryAction_Success_ForwardsBoundedMetadataHeadersAndRawPayload()
    {
        RestApiGeneratedController controller = CreateController();
        DateTimeOffset servedAt = new(2026, 7, 5, 10, 30, 0, TimeSpan.Zero);
        controller.Gateway.QueryHandler = (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            JsonElement payload = JsonSerializer.SerializeToElement(new
            {
                counterId = "counter-1",
                value = 7,
            });

            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: "strong-version")
            {
                Metadata = new QueryResponseMetadata(
                    IsStale: false,
                    IsDegraded: true,
                    ProjectionVersion: "42",
                    ServedAt: servedAt,
                    Paging: new QueryPagingMetadata(
                        PageSize: 25,
                        Offset: 50,
                        NextCursor: "opaque-next",
                        TotalCount: 125,
                        HasMore: true),
                    WarningCodes:
                    [
                        QueryWarningCodes.DegradedSearch,
                        QueryWarningCodes.ETagUnavailable,
                    ])
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = ProjectionLifecycleState.Current,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        OkObjectResult ok = result.ShouldBeOfType<OkObjectResult>();
        JsonElement payload = ok.Value.ShouldBeOfType<JsonElement>();
        payload.GetProperty("counterId").GetString().ShouldBe("counter-1");
        payload.GetProperty("value").GetInt32().ShouldBe(7);
        controller.Gateway.LastIfNoneMatch.ShouldBeNull();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["ETag"].ToString().ShouldBe("\"strong-version\"");
        headers["X-Hexalith-Query-Provenance"].ToString().ShouldBe("ProjectionBacked");
        headers[ProjectionLifecyclePolicy.HeaderName].ToString().ShouldBe("Current");
        headers["X-Hexalith-Projection-Version"].ToString().ShouldBe("42");
        headers["X-Hexalith-Served-At"].ToString().ShouldBe(servedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        headers["X-Hexalith-Is-Stale"].ToString().ShouldBe("false");
        headers["X-Hexalith-Is-Degraded"].ToString().ShouldBe("true");
        headers["X-Hexalith-Warning-Codes"].ToString().ShouldBe("degraded_search,etag_unavailable");
        headers["X-Hexalith-Page-Size"].ToString().ShouldBe("25");
        headers["X-Hexalith-Page-Offset"].ToString().ShouldBe("50");
        headers["X-Hexalith-Page-Total-Count"].ToString().ShouldBe("125");
        headers["X-Hexalith-Page-Has-More"].ToString().ShouldBe("true");
        headers["X-Hexalith-Next-Cursor"].ToString().ShouldBe("opaque-next");
    }

    [Theory]
    [InlineData(ProjectionLifecycleState.Current)]
    [InlineData(ProjectionLifecycleState.Stale)]
    [InlineData(ProjectionLifecycleState.Rebuilding)]
    [InlineData(ProjectionLifecycleState.Degraded)]
    [InlineData(ProjectionLifecycleState.Unavailable)]
    [InlineData(ProjectionLifecycleState.LocalOnly)]
    public async Task QueryAction_ProjectionLifecycle_EmitsExactCanonicalName(ProjectionLifecycleState lifecycle)
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = (_, _, _) =>
            Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                JsonSerializer.SerializeToElement(new { counterId = "counter-1" }),
                IsNotModified: false,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = lifecycle,
                },
            });

        _ = (await InvokeQueryAsync(controller)).ShouldBeOfType<OkObjectResult>();

        controller.HttpContext.Response.Headers[ProjectionLifecyclePolicy.HeaderName]
            .ToString().ShouldBe(lifecycle.ToString());
    }

    [Fact]
    public async Task QueryAction_SuccessWithoutMetadata_DoesNotSynthesizeMetadataHeaders()
    {
        RestApiGeneratedController controller = CreateController();
        controller.HttpContext.Response.Headers[ProjectionLifecyclePolicy.HeaderName] = "Current";
        controller.Gateway.QueryHandler = static (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: null));
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        AssertMetadataHeadersAbsent(controller.HttpContext.Response.Headers);
    }

    [Theory]
    [InlineData(ProjectionLifecycleState.Unknown)]
    [InlineData((ProjectionLifecycleState)99)]
    public async Task QueryAction_UnknownOrInvalidLifecycle_RemovesPreExistingHeader(
        ProjectionLifecycleState lifecycle)
    {
        RestApiGeneratedController controller = CreateController();
        controller.HttpContext.Response.Headers[ProjectionLifecyclePolicy.HeaderName] = "Stale";
        controller.Gateway.QueryHandler = (_, _, _) =>
            Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                JsonSerializer.SerializeToElement(new { counterId = "counter-1" }),
                IsNotModified: false,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = lifecycle,
                },
            });

        _ = (await InvokeQueryAsync(controller)).ShouldBeOfType<OkObjectResult>();

        controller.HttpContext.Response.Headers.ContainsKey(ProjectionLifecyclePolicy.HeaderName).ShouldBeFalse();
    }

    [Theory]
    [InlineData(ProjectionLifecycleState.Current, true, false, "false", "false")]
    [InlineData(ProjectionLifecycleState.Stale, false, true, "true", "true")]
    [InlineData(ProjectionLifecycleState.Rebuilding, false, true, null, "true")]
    [InlineData(ProjectionLifecycleState.Degraded, false, false, null, "true")]
    public async Task QueryAction_Lifecycle_NormalizesCompatibilityHeaders(
        ProjectionLifecycleState lifecycle,
        bool staleFallback,
        bool degradedFallback,
        string? expectedStale,
        string expectedDegraded)
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = (_, _, _) =>
            Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                JsonSerializer.SerializeToElement(new { counterId = "counter-1" }),
                IsNotModified: false,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata(IsStale: staleFallback, IsDegraded: degradedFallback)
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = lifecycle,
                },
            });

        _ = (await InvokeQueryAsync(controller)).ShouldBeOfType<OkObjectResult>();

        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["X-Hexalith-Is-Stale"].ToString().ShouldBe(expectedStale ?? string.Empty);
        headers["X-Hexalith-Is-Degraded"].ToString().ShouldBe(expectedDegraded);
    }

    [Fact]
    public async Task QueryAction_SuccessWithMetadataETag_ForwardsStrongETagHeader()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata(ETag: "metadata-version")
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        controller.HttpContext.Response.Headers["ETag"].ToString().ShouldBe("\"metadata-version\"");
    }

    [Theory]
    [InlineData(QueryResponseProvenance.HandlerComputed, "HandlerComputed")]
    [InlineData(QueryResponseProvenance.Unknown, "Unknown")]
    [InlineData((QueryResponseProvenance)999, "Unknown")]
    public async Task QueryAction_NonProjectionProvenance_OmitsProjectionEvidenceAndPreservesSafeMetadata(
        QueryResponseProvenance provenance,
        string expectedHeader)
    {
        RestApiGeneratedController controller = CreateController();
        DateTimeOffset servedAt = new(2026, 7, 11, 10, 0, 0, TimeSpan.Zero);
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: "contradictory-etag")
            {
                Metadata = new QueryResponseMetadata(
                    ETag: "metadata-etag",
                    IsNotModified: true,
                    IsStale: false,
                    IsDegraded: true,
                    ProjectionVersion: "v9",
                    ServedAt: servedAt,
                    Paging: new QueryPagingMetadata(PageSize: 25, HasMore: false),
                    WarningCodes: [QueryWarningCodes.DegradedSearch])
                {
                    Provenance = provenance,
                    Lifecycle = ProjectionLifecycleState.Current,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["X-Hexalith-Query-Provenance"].ToString().ShouldBe(expectedHeader);
        headers.ContainsKey("ETag").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Projection-Version").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Stale").ShouldBeFalse();
        headers.ContainsKey(ProjectionLifecyclePolicy.HeaderName).ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Served-At").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Degraded").ShouldBeFalse();
        headers["X-Hexalith-Warning-Codes"].ToString().ShouldBe(QueryWarningCodes.DegradedSearch);
        headers["X-Hexalith-Page-Size"].ToString().ShouldBe("25");
        headers["X-Hexalith-Page-Has-More"].ToString().ShouldBe("false");
    }

    [Theory]
    [InlineData(QueryResponseProvenance.HandlerComputed, ProjectionLifecycleState.Unknown, true, "HandlerComputed")]
    [InlineData(QueryResponseProvenance.HandlerComputed, ProjectionLifecycleState.Unknown, false, "HandlerComputed")]
    [InlineData(QueryResponseProvenance.HandlerComputed, ProjectionLifecycleState.Degraded, true, "HandlerComputed")]
    [InlineData(QueryResponseProvenance.HandlerComputed, ProjectionLifecycleState.Degraded, false, "HandlerComputed")]
    [InlineData(QueryResponseProvenance.Unknown, ProjectionLifecycleState.Unknown, true, "Unknown")]
    [InlineData(QueryResponseProvenance.Unknown, ProjectionLifecycleState.Unknown, false, "Unknown")]
    [InlineData(QueryResponseProvenance.Unknown, ProjectionLifecycleState.Degraded, true, "Unknown")]
    [InlineData(QueryResponseProvenance.Unknown, ProjectionLifecycleState.Degraded, false, "Unknown")]
    public async Task QueryAction_NonProjectionProvenanceWithHostileFreshnessMetadata_OmitsServedAtAndIsDegraded(
        QueryResponseProvenance provenance,
        ProjectionLifecycleState lifecycle,
        bool isDegraded,
        string expectedProvenanceHeader)
    {
        RestApiGeneratedController controller = CreateController();
        DateTimeOffset servedAt = new(2026, 12, 12, 15, 0, 0, TimeSpan.Zero);
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata(
                    IsStale: true,
                    IsDegraded: isDegraded,
                    ProjectionVersion: "v9",
                    ServedAt: servedAt)
                {
                    Provenance = provenance,
                    Lifecycle = lifecycle,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers[QueryResponseProvenancePolicy.HeaderName].ToString().ShouldBe(expectedProvenanceHeader);
        headers.ContainsKey("X-Hexalith-Served-At").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Degraded").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Stale").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Projection-Version").ShouldBeFalse();
        headers.ContainsKey(ProjectionLifecyclePolicy.HeaderName).ShouldBeFalse();
    }

    [Theory]
    [InlineData(ProjectionLifecycleState.Current, true, "true")]
    [InlineData(ProjectionLifecycleState.Current, false, "false")]
    [InlineData(ProjectionLifecycleState.Degraded, false, "true")]
    [InlineData(ProjectionLifecycleState.Unknown, true, "true")]
    [InlineData(ProjectionLifecycleState.Unknown, false, "false")]
    public async Task QueryAction_ProjectionBackedProvenance_EmitsServedAtAndIsDegraded(
        ProjectionLifecycleState lifecycle,
        bool isDegraded,
        string expectedDegradedHeader)
    {
        RestApiGeneratedController controller = CreateController();
        DateTimeOffset servedAt = new(2026, 12, 12, 15, 0, 0, TimeSpan.Zero);
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata(
                    IsDegraded: isDegraded,
                    ServedAt: servedAt)
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = lifecycle,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers[QueryResponseProvenancePolicy.HeaderName].ToString().ShouldBe("ProjectionBacked");
        headers["X-Hexalith-Served-At"].ToString().ShouldBe(servedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        headers["X-Hexalith-Is-Degraded"].ToString().ShouldBe(expectedDegradedHeader);
    }

    [Fact]
    public async Task QueryAction_SuccessWithOversizedOrUnsafeMetadata_OmitsOnlyInvalidHeaders()
    {
        RestApiGeneratedController controller = CreateController();
        string oversizedValue = new('x', QueryPolicyLimits.MaxCursorLength + 1);
        string unsafeCursorValue = "unsafe\r\nvalue";
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: "W/\"weak-version\"")
            {
                Metadata = new QueryResponseMetadata(
                    ProjectionVersion: oversizedValue,
                    Paging: new QueryPagingMetadata(
                        PageSize: QueryPolicyLimits.MaxPageSize + 1,
                        Offset: -1,
                        NextCursor: unsafeCursorValue,
                        TotalCount: -1,
                        HasMore: true),
                    WarningCodes: Enumerable
                        .Range(0, 17)
                        .Select(static value => "warning_" + value.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .ToArray()) {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers.ContainsKey("ETag").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Projection-Version").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Warning-Codes").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Next-Cursor").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Size").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Offset").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Total-Count").ShouldBeFalse();
        headers["X-Hexalith-Page-Has-More"].ToString().ShouldBe("true");
    }

    [Fact]
    public async Task QueryAction_SuccessWithInvalidWarningCodeToken_OmitsWarningCodeHeader()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: "strong-version")
            {
                Metadata = new QueryResponseMetadata(
                    WarningCodes:
                    [
                        QueryWarningCodes.DegradedSearch,
                        "dégradé",
                    ])
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["ETag"].ToString().ShouldBe("\"strong-version\"");
        headers.ContainsKey("X-Hexalith-Warning-Codes").ShouldBeFalse();
    }

    [Theory]
    [InlineData("bad\"etag")]
    [InlineData("bad etag")]
    [InlineData("\"bad etag\"")]
    [InlineData("W/\"weak-version\"")]
    [InlineData(" strong-version")]
    [InlineData("strong-version ")]
    public async Task QueryAction_SuccessWithInvalidETag_OmitsETagHeader(string etag)
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            JsonElement payload = JsonSerializer.SerializeToElement(new { counterId = "counter-1" });
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                payload,
                IsNotModified: false,
                ETag: etag));
        };

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<OkObjectResult>();
        controller.HttpContext.Response.Headers.ContainsKey("ETag").ShouldBeFalse();
    }

    [Fact]
    public async Task QueryAction_GatewayUnsafeTopLevelProblemFields_NeutralizesUnsafeProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status500InternalServerError,
                "Bearer " + new string(['t', 'o', 'k', 'e', 'n']) + " leaked",
                type: "https://hexalith.dev/problems/token-leak",
                detail: "invalid cursor eyJwYWdlIjoxLCJza2lwIjoyNX0",
                correlationId: "unsafe cursor metadata",
                tenantId: "tenant payload fragment",
                reason: "bad reason",
                retryAfter: "bearer-secret",
                reasonCode: "bad,code");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        controller.HttpContext.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status500InternalServerError);
        problem.Title.ShouldBe("Gateway Error");
        problem.Type.ShouldBe("about:blank");
        problem.Detail.ShouldBeNull();
        problem.Extensions.ContainsKey("correlationId").ShouldBeFalse();
        problem.Extensions.ContainsKey("tenantId").ShouldBeFalse();
        problem.Extensions.ContainsKey("reason").ShouldBeFalse();
        problem.Extensions.ContainsKey("reasonCode").ShouldBeFalse();
    }

    [Fact]
    public async Task QueryAction_GatewayOversizedTopLevelProblemFields_NeutralizesUnsafeProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        string oversizedDetail = new('x', QueryPolicyLimits.MaxCursorLength + 1);
        controller.Gateway.QueryHandler = (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                detail: oversizedDetail,
                reason: "gateway-unavailable",
                reasonCode: "gateway-unavailable");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Title.ShouldBe("Service Unavailable");
        problem.Detail.ShouldBeNull();
        problem.Extensions["reason"].ShouldBe("gateway-unavailable");
    }

    [Fact]
    public async Task QueryAction_GatewayForbidden_ReturnsSafeProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        string oversizedError = new('x', QueryPolicyLimits.MaxCursorLength + 1);
        string token = Guid.NewGuid().ToString("N");
        controller.Gateway.QueryHandler = (_, _, _) =>
        {
            IReadOnlyDictionary<string, JsonElement> unsafeExtensions = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["stackTrace"] = JsonSerializer.SerializeToElement("internal stack"),
                ["token"] = JsonSerializer.SerializeToElement("bearer " + token),
                ["cursor"] = JsonSerializer.SerializeToElement("protected cursor"),
                ["etag"] = JsonSerializer.SerializeToElement("\"internal\""),
            };
            IReadOnlyDictionary<string, string> errors = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["name"] = "Name is required.",
                ["cursor"] = "protected cursor",
                ["safe"] = "raw payload fragment",
                ["control"] = "line1\r\nline2",
                ["oversized"] = oversizedError,
            };

            throw new EventStoreGatewayException(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                type: "https://hexalith.dev/problems/forbidden",
                detail: "Tenant access denied.",
                correlationId: "01KTESTFORBIDDEN000000000000",
                tenantId: "tenant-a",
                errors: errors,
                reason: "tenant-denied",
                extensions: unsafeExtensions,
                reasonCode: "tenant-denied");
        };

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status403Forbidden);
        problem.Title.ShouldBe("Forbidden");
        problem.Detail.ShouldBe("Tenant access denied.");
        problem.Extensions["correlationId"].ShouldBe("01KTESTFORBIDDEN000000000000");
        problem.Extensions["tenantId"].ShouldBe("tenant-a");
        problem.Extensions["reason"].ShouldBe("tenant-denied");
        problem.Extensions["reasonCode"].ShouldBe("tenant-denied");
        problem.Extensions.ContainsKey("stackTrace").ShouldBeFalse();
        problem.Extensions.ContainsKey("token").ShouldBeFalse();
        problem.Extensions.ContainsKey("cursor").ShouldBeFalse();
        problem.Extensions.ContainsKey("etag").ShouldBeFalse();
        var safeErrors = problem.Extensions["errors"].ShouldBeAssignableTo<IReadOnlyDictionary<string, string>>();
        safeErrors.ShouldBe(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["name"] = "Name is required.",
        });
    }

    [Theory]
    [InlineData("-1", false)]
    [InlineData("86400", true)]
    [InlineData("86401", false)]
    [InlineData("9223372036854775807", false)]
    [InlineData("999999999999999999999999999999", false)]
    [InlineData("Tue, 07 Jul 2026 10:30:00 GMT", true)]
    public async Task QueryAction_GatewayUnavailable_EmitsOnlyValidRetryAfterHeaderValues(
        string retryAfter,
        bool expectHeader)
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                detail: "The query gateway is unavailable.",
                retryAfter: retryAfter);

        IActionResult result = await InvokeQueryAsync(controller);

        _ = result.ShouldBeOfType<ObjectResult>();
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        if (expectHeader)
        {
            headers["Retry-After"].ToString().ShouldBe(retryAfter);
        }
        else
        {
            headers.ContainsKey("Retry-After").ShouldBeFalse();
        }
    }

    [Fact]
    public async Task QueryAction_GatewayValidationFailure_DoesNotEmitRetryAfterAndCapsErrors()
    {
        RestApiGeneratedController controller = CreateController();
        IReadOnlyDictionary<string, string> errors = Enumerable
            .Range(0, 20)
            .ToDictionary(
                static value => "field" + value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                static value => "Value " + value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " is invalid.",
                StringComparer.Ordinal);
        controller.Gateway.QueryHandler = (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                detail: "The query request is invalid.",
                errors: errors,
                retryAfter: "5");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        controller.HttpContext.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        var safeErrors = problem.Extensions["errors"].ShouldBeAssignableTo<IReadOnlyDictionary<string, string>>();
        safeErrors.Count.ShouldBe(16);
        safeErrors.ContainsKey("field0").ShouldBeTrue();
        safeErrors.ContainsKey("field15").ShouldBeTrue();
        safeErrors.ContainsKey("field16").ShouldBeFalse();
    }

    [Fact]
    public async Task QueryAction_GatewayUnavailable_ReturnsSafeProblemDetailsAndRetryHeader()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                detail: "The query gateway is unavailable.",
                correlationId: "01KTESTUNAVAILABLE000000000",
                reason: "gateway-unavailable",
                retryAfter: "5",
                reasonCode: "gateway-unavailable",
                innerException: new HttpRequestException("Connection refused with internal endpoint detail."));

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        controller.HttpContext.Response.Headers.RetryAfter.ToString().ShouldBe("5");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("The query gateway is unavailable.");
        problem.Extensions["correlationId"].ShouldBe("01KTESTUNAVAILABLE000000000");
        problem.Extensions["reason"].ShouldBe("gateway-unavailable");
        problem.Extensions.ContainsKey("stackTrace").ShouldBeFalse();
    }

    [Fact]
    public async Task QueryAction_InvalidCursorFailure_ReturnsSafeBadRequestProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                detail: "The supplied cursor is invalid.",
                correlationId: "01KTESTINVALIDCURSOR00000",
                reason: "invalid-cursor",
                reasonCode: "invalid-cursor");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBeNull();
        problem.Extensions["reason"].ShouldBe("invalid-cursor");
        problem.Extensions["reasonCode"].ShouldBe("invalid-cursor");
    }

    [Fact]
    public async Task QueryAction_SemanticGatewayFailureWithSuccessStatus_ReturnsBadGatewayProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status200OK,
                "Query semantic failure",
                detail: "Query response reported failure.");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status502BadGateway);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status502BadGateway);
        problem.Title.ShouldBe("Query semantic failure");
        problem.Detail.ShouldBe("Query response reported failure.");
    }

    [Fact]
    public async Task QueryAction_GatewayNotImplemented_ReturnsSafeProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status501NotImplemented,
                "Not Implemented",
                detail: "The query handler is not implemented.",
                reason: "query-not-implemented",
                reasonCode: "query-not-implemented");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status501NotImplemented);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status501NotImplemented);
        problem.Detail.ShouldBe("The query handler is not implemented.");
        problem.Extensions["reason"].ShouldBe("query-not-implemented");
        problem.Extensions["reasonCode"].ShouldBe("query-not-implemented");
    }

    [Fact]
    public async Task QueryAction_GatewayNotFound_ReturnsSafeProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status404NotFound,
                "Not Found",
                detail: "The requested counter was not found.",
                correlationId: "01KTESTNOTFOUND000000000",
                tenantId: "tenant-a",
                reason: "query-not-found",
                reasonCode: "query-not-found");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status404NotFound);
        problem.Title.ShouldBe("Not Found");
        problem.Detail.ShouldBe("The requested counter was not found.");
        problem.Extensions["correlationId"].ShouldBe("01KTESTNOTFOUND000000000");
        problem.Extensions["tenantId"].ShouldBe("tenant-a");
        problem.Extensions["reason"].ShouldBe("query-not-found");
        problem.Extensions["reasonCode"].ShouldBe("query-not-found");
    }

    [Fact]
    public async Task QueryAction_GatewayValidationFailure_ReturnsSafeValidationProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        IReadOnlyDictionary<string, string> errors = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["pageSize"] = "Page size is invalid.",
            ["cursor"] = "protected cursor",
            ["payload"] = "raw payload fragment",
        };
        controller.Gateway.QueryHandler = (_, _, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                detail: "The query request is invalid.",
                correlationId: "01KTESTVALIDATION0000000",
                errors: errors,
                reason: "query-validation",
                reasonCode: "query-validation");

        IActionResult result = await InvokeQueryAsync(controller);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Detail.ShouldBe("The query request is invalid.");
        problem.Extensions["reason"].ShouldBe("query-validation");
        problem.Extensions["reasonCode"].ShouldBe("query-validation");
        var safeErrors = problem.Extensions["errors"].ShouldBeAssignableTo<IReadOnlyDictionary<string, string>>();
        safeErrors.ShouldBe(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["pageSize"] = "Page size is invalid.",
        });
    }

    [Fact]
    public async Task QueryAction_NotModified_ForwardsIfNoneMatchAndPreservesAvailableHeaders()
    {
        RestApiGeneratedController controller = CreateController();
        DateTimeOffset servedAt = new(2026, 7, 5, 10, 30, 0, TimeSpan.Zero);
        controller.Gateway.QueryHandler = static (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTNOTMODIFIED0000000",
                null,
                IsNotModified: true,
                ETag: "strong-version")
            {
                Metadata = new QueryResponseMetadata(
                    IsStale: false,
                    IsDegraded: true,
                    ProjectionVersion: "42",
                    ServedAt: new DateTimeOffset(2026, 7, 5, 10, 30, 0, TimeSpan.Zero),
                    Paging: new QueryPagingMetadata(
                        PageSize: 25,
                        Offset: 50,
                        NextCursor: "opaque-next",
                        TotalCount: 125,
                        HasMore: true),
                    WarningCodes: [QueryWarningCodes.DegradedSearch])
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = ProjectionLifecycleState.Degraded,
                },
            });
        };

        IActionResult result = await InvokeQueryAsync(controller, "\"strong-version\"");

        StatusCodeResult statusCodeResult = result.ShouldBeOfType<StatusCodeResult>();
        statusCodeResult.StatusCode.ShouldBe(StatusCodes.Status304NotModified);
        controller.Gateway.LastIfNoneMatch.ShouldBe("\"strong-version\"");
        controller.Gateway.LastQueryRequest.ShouldNotBeNull();
        controller.Gateway.LastQueryRequest.Tenant.ShouldBe("tenant-a");
        controller.Gateway.LastQueryRequest.AggregateId.ShouldBe("counter-1");
        controller.Gateway.LastQueryRequest.EntityId.ShouldBe("counter-1");
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["ETag"].ToString().ShouldBe("\"strong-version\"");
        headers["X-Hexalith-Query-Provenance"].ToString().ShouldBe("ProjectionBacked");
        headers[ProjectionLifecyclePolicy.HeaderName].ToString().ShouldBe("Degraded");
        headers["X-Hexalith-Projection-Version"].ToString().ShouldBe("42");
        headers["X-Hexalith-Served-At"].ToString().ShouldBe(servedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        headers["X-Hexalith-Is-Stale"].ToString().ShouldBeEmpty();
        headers["X-Hexalith-Is-Degraded"].ToString().ShouldBe("true");
        headers["X-Hexalith-Warning-Codes"].ToString().ShouldBe("degraded_search");
        headers["X-Hexalith-Page-Size"].ToString().ShouldBe("25");
        headers["X-Hexalith-Page-Offset"].ToString().ShouldBe("50");
        headers["X-Hexalith-Page-Total-Count"].ToString().ShouldBe("125");
        headers["X-Hexalith-Page-Has-More"].ToString().ShouldBe("true");
        headers["X-Hexalith-Next-Cursor"].ToString().ShouldBe("opaque-next");
    }

    [Fact]
    public async Task QueryAction_NotModifiedWithoutMetadata_FailsClosed()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTNOTMODIFIED0000000",
                null,
                IsNotModified: true,
                ETag: "strong-version"));
        };

        IActionResult result = await InvokeQueryAsync(controller, "\"strong-version\"");

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status502BadGateway);
        controller.Gateway.LastIfNoneMatch.ShouldBe("\"strong-version\"");
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers.ContainsKey("ETag").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Projection-Version").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Served-At").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Stale").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Degraded").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Warning-Codes").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Size").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Offset").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Total-Count").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Has-More").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Next-Cursor").ShouldBeFalse();
    }

    [Fact]
    public async Task QueryAction_NotModifiedWithMetadataETag_ReturnsNotModified()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            Task.FromResult(new EventStoreQueryResult(
                "01KTESTNOTMODIFIED0000000",
                null,
                IsNotModified: true,
                ETag: null)
            {
                Metadata = new QueryResponseMetadata(ETag: "metadata-version")
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                },
            });

        IActionResult result = await InvokeQueryAsync(controller, "\"metadata-version\"");

        StatusCodeResult statusCodeResult = result.ShouldBeOfType<StatusCodeResult>();
        statusCodeResult.StatusCode.ShouldBe(StatusCodes.Status304NotModified);
        controller.HttpContext.Response.Headers["ETag"].ToString().ShouldBe("\"metadata-version\"");
    }

    [Fact]
    public async Task QueryAction_NotModifiedWithoutStrongETag_ReturnsBadGatewayProblemDetails()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (_, _, _) =>
            Task.FromResult(new EventStoreQueryResult(
                "01KTESTNOTMODIFIED0000000",
                null,
                IsNotModified: true,
                ETag: "W/\"weak-version\"")
            {
                Metadata = new QueryResponseMetadata(
                    IsStale: false,
                    ProjectionVersion: "42",
                    ServedAt: new DateTimeOffset(2026, 7, 5, 10, 30, 0, TimeSpan.Zero))
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                },
            });

        IActionResult result = await InvokeQueryAsync(controller, "\"weak-version\"");

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status502BadGateway);
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("Not-modified query response requires a strong ETag.");
        AssertMetadataHeadersAbsent(controller.HttpContext.Response.Headers);
    }

    [Fact]
    public async Task CommandAction_RouteBodyMismatch_ReturnsBadRequestBeforeGatewayCall()
    {
        RestApiGeneratedController controller = CreateController();
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "body-counter",
            5)!;

        IActionResult result = await InvokeCommandAsync(controller, "route-counter", body);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("Route value 'counterId' does not match the command body.");
        controller.Gateway.CommandCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData("Claims", "Inherit", "other-domain-tenant", false)]
    [InlineData("Route", "Claims", "other-domain-tenant", false)]
    [InlineData("Route", "Claims", "tenant-a", true)]
    public async Task CommandAction_ClaimsTenantMode_ReconcilesTenantNamedRouteValueWithBody(
        string assemblyMode, string commandMode, string routeTenant, bool matches)
    {
        RestApiGeneratedController controller = CreateController(tenantMode: assemblyMode, commandTenantMode: commandMode);
        controller.HttpContext.Request.Headers["X-Hexalith-Tenant"] = "tenant-a";
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        IActionResult result = await InvokeCommandAsync(controller, "counter-1", body, routeTenant);

        if (matches)
        {
            _ = result.ShouldBeOfType<AcceptedResult>();
        }
        else
        {
            ObjectResult response = result.ShouldBeOfType<ObjectResult>();
            response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
            response.Value.ShouldBeOfType<ProblemDetails>().Detail.ShouldBe("Route value 'tenant' does not match the command body.");
        }

        controller.Gateway.CommandCallCount.ShouldBe(matches ? 1 : 0);
    }

    [Fact]
    public async Task CommandAction_NullBody_ReturnsBadRequestBeforeGatewayCall()
    {
        RestApiGeneratedController controller = CreateController();

        IActionResult result = await InvokeCommandAsync(controller, "counter-1", null);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("Request body is required.");
        controller.Gateway.CommandCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task CommandAction_GatewayFailure_ReturnsProblemDetailsWithoutSuccessHeaders()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.CommandHandler = (_, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                detail: "The command gateway is unavailable.",
                correlationId: "01KTESTCOMMANDFAIL000000",
                reason: "gateway-unavailable",
                retryAfter: "5",
                reasonCode: "gateway-unavailable");
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        IActionResult result = await InvokeCommandAsync(controller, "counter-1", body);

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("The command gateway is unavailable.");
        problem.Extensions["correlationId"].ShouldBe("01KTESTCOMMANDFAIL000000");
        problem.Extensions["reason"].ShouldBe("gateway-unavailable");
        controller.Gateway.CommandCallCount.ShouldBe(1);
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["Retry-After"].ToString().ShouldBe("5");
        headers.ContainsKey("Location").ShouldBeFalse();
    }

    [Fact]
    public async Task CommandAction_ValidBody_WithConfiguredStatusBase_SubmitsGatewayCommandAndReturnsAbsoluteLocation()
    {
        RestApiGeneratedController controller = CreateController(
            new FakeCommandStatusLocationBuilder("https://gateway.example"));
        SubmitCommandRequest? capturedRequest = null;
        controller.Gateway.CommandHandler = (request, _) =>
        {
            capturedRequest = request;
            return Task.FromResult(new SubmitCommandResponse(
                "01KTESTCOMMANDCORRELATION000",
                MessageId: "01KTESTCOMMANDSTATUS000000"));
        };
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        IActionResult result = await InvokeCommandAsync(controller, "counter-1", body);

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        SubmitCommandResponse response = accepted.Value.ShouldBeOfType<SubmitCommandResponse>();
        response.CorrelationId.ShouldBe("01KTESTCOMMANDCORRELATION000");
        response.MessageId.ShouldBe("01KTESTCOMMANDSTATUS000000");
        controller.Gateway.CommandCallCount.ShouldBe(1);
        SubmitCommandRequest request = capturedRequest.ShouldNotBeNull();
        request.MessageId.ShouldNotBeNullOrWhiteSpace();
        request.Tenant.ShouldBe("tenant-a");
        request.Domain.ShouldBe("counter");
        request.AggregateId.ShouldBe("counter-1");
        request.CommandType.ShouldBe("increment-counter");
        request.Payload.GetProperty("counterId").GetString().ShouldBe("counter-1");
        request.Payload.GetProperty("amount").GetInt32().ShouldBe(5);
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["Retry-After"].ToString().ShouldBe("1");
        headers["Location"].ToString().ShouldBe("https://gateway.example/api/v1/commands/status/01KTESTCOMMANDSTATUS000000");
        headers["Location"].ToString().ShouldNotStartWith("/");
    }

    [Theory]
    [InlineData(StatusCodes.Status404NotFound, "tenant-not-found", "tenant-not-found", "Verify the identifier and tenant context, then retry with an existing resource.")]
    [InlineData(StatusCodes.Status409Conflict, "Sample.Commands.Events+CounterAlreadyExists", "events-counter-already-exists", "Use a different identifier or treat the existing resource as the current state.")]
    [InlineData(StatusCodes.Status422UnprocessableEntity, "invalid-payload", "invalid-payload", "Correct the command payload and retry.")]
    [InlineData(StatusCodes.Status422UnprocessableEntity, "Sample.CounterRejected", "counter-rejected", "Review the rejection detail, correct the request, and retry when appropriate.")]
    public async Task CommandAction_DomainRejection_ForwardsPublishedExtensions(
        int status, string rejectionType, string reasonCode, string correctiveAction)
    {
        string problemType = "https://hexalith.io/problems/domain-rejections/" + reasonCode;
        using var http = new HttpClient(new GatewayTestHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = JsonContent.Create(new
                {
                    status,
                    title = "Counter Rejected",
                    type = problemType,
                    reasonCode,
                    rejectionType,
                    correctiveAction,
                    internalDetail = "not public",
                }, mediaType: new MediaTypeHeaderValue("application/problem+json")),
            })))
        {
            BaseAddress = new Uri("https://gateway.example"),
        };
        var gateway = new EventStoreGatewayClient(http, Options.Create(new EventStoreGatewayClientOptions()));
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.CommandHandler = gateway.SubmitCommandAsync;
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        ObjectResult response = (await InvokeCommandAsync(controller, "counter-1", body)).ShouldBeOfType<ObjectResult>();

        response.StatusCode.ShouldBe(status);
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe(problemType);
        problem.Extensions["reasonCode"].ShouldBe(reasonCode);
        problem.Extensions["rejectionType"].ShouldBe(rejectionType);
        problem.Extensions["correctiveAction"].ShouldBe(correctiveAction);
        problem.Extensions.ContainsKey("internalDetail").ShouldBeFalse();
    }

    [Theory]
    [InlineData(true, StatusCodes.Status422UnprocessableEntity, "https://hexalith.io/problems/domain-rejections/counter-rejected", "counter-rejected", "\"Unsafe\\r\\nType\"", "\"Unpublished action\"")]
    [InlineData(true, StatusCodes.Status422UnprocessableEntity, "https://hexalith.io/problems/domain-rejections/counter-rejected", "counter-rejected", "123", "{}")]
    [InlineData(true, StatusCodes.Status409Conflict, "https://hexalith.io/problems/concurrency-conflict", "counter-already-exists", "\"Sample.CounterRejected\"", "\"Correct the command payload and retry.\"")]
    [InlineData(true, StatusCodes.Status422UnprocessableEntity, "https://hexalith.io/problems/domain-rejections/", "", "\"Sample.CounterRejected\"", "\"Correct the command payload and retry.\"")]
    [InlineData(true, StatusCodes.Status422UnprocessableEntity, "https://hexalith.io/problems/domain-rejections/---", "---", "\"Sample.CounterRejected\"", "\"Correct the command payload and retry.\"")]
    [InlineData(true, StatusCodes.Status422UnprocessableEntity, "https://hexalith.io/problems/domain-rejections/Counter--Rejected", "Counter--Rejected", "\"Sample.CounterRejected\"", "\"Correct the command payload and retry.\"")]
    [InlineData(true, StatusCodes.Status422UnprocessableEntity, "https://hexalith.io/problems/domain-rejections/counter-rejected/extra", "counter-rejected", "\"Sample.CounterRejected\"", "\"Correct the command payload and retry.\"")]
    [InlineData(true, StatusCodes.Status503ServiceUnavailable, "https://hexalith.io/problems/domain-rejections/counter-rejected", "counter-rejected", "\"Sample.CounterRejected\"", "\"Correct the command payload and retry.\"")]
    [InlineData(false, StatusCodes.Status404NotFound, "https://hexalith.io/problems/domain-rejections/counter-not-found", "counter-not-found", "\"Sample.CounterRejected\"", "\"Verify the identifier and tenant context, then retry with an existing resource.\"")]
    public async Task GeneratedAction_OmitsRejectionExtensionsOutsidePublishedContract(
        bool command, int status, string type, string reasonCode, string rejectionTypeJson, string correctiveActionJson)
    {
        RestApiGeneratedController controller = CreateController();
        var exception = new EventStoreGatewayException(
            status,
            "Gateway Error",
            type: type,
            extensions: new Dictionary<string, JsonElement>(StringComparer.Ordinal)
            {
                ["rejectionType"] = JsonSerializer.Deserialize<JsonElement>(rejectionTypeJson),
                ["correctiveAction"] = JsonSerializer.Deserialize<JsonElement>(correctiveActionJson),
            },
            reasonCode: reasonCode);
        controller.Gateway.CommandHandler = (_, _) => Task.FromException<SubmitCommandResponse>(exception);
        controller.Gateway.QueryHandler = (_, _, _) => Task.FromException<EventStoreQueryResult>(exception);
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        IActionResult result = command ? await InvokeCommandAsync(controller, "counter-1", body) : await InvokeQueryAsync(controller);

        ObjectResult response = result.ShouldBeOfType<ObjectResult>();
        response.StatusCode.ShouldBe(status);
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions.ContainsKey("rejectionType").ShouldBeFalse();
        problem.Extensions.ContainsKey("correctiveAction").ShouldBeFalse();
    }

    [Theory]
    [InlineData("Sample/CounterRejected", "Correct the command payload and retry.", false, true)]
    [InlineData(null, "Correct the command payload and retry.", false, true)]
    [InlineData("Sample.CounterRejected", "Verify the identifier and tenant context, then retry with an existing resource.", true, false)]
    public async Task CommandAction_ValidatesEachDomainRejectionExtensionIndependently(
        string? rejectionType, string correctiveAction, bool keepsType, bool keepsAction)
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.CommandHandler = (_, _) =>
            throw new EventStoreGatewayException(
                StatusCodes.Status422UnprocessableEntity,
                "Invalid Command",
                type: "https://hexalith.io/problems/domain-rejections/invalid-command",
                extensions: new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    ["rejectionType"] = JsonSerializer.SerializeToElement(rejectionType ?? new string('x', QueryPolicyLimits.MaxCursorLength + 1)),
                    ["correctiveAction"] = JsonSerializer.SerializeToElement(correctiveAction),
                },
                reasonCode: "invalid-command");
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        ObjectResult response = (await InvokeCommandAsync(controller, "counter-1", body)).ShouldBeOfType<ObjectResult>();
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();

        problem.Extensions.ContainsKey("rejectionType").ShouldBe(keepsType);
        problem.Extensions.ContainsKey("correctiveAction").ShouldBe(keepsAction);
    }

    [Fact]
    public async Task CommandAction_ValidBody_WithoutConfiguredStatusBase_ReturnsAcceptedAndOmitsLocation()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.CommandHandler = (_, _) =>
            Task.FromResult(new SubmitCommandResponse(
                "01KTESTCOMMANDCORRELATION000",
                MessageId: "01KTESTCOMMANDSTATUS000000"));
        object body = Activator.CreateInstance(
            controller.Assembly.GetType("Smoke.IncrementCounter", throwOnError: true)!,
            "counter-1",
            5)!;

        IActionResult result = await InvokeCommandAsync(controller, "counter-1", body);

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        SubmitCommandResponse response = accepted.Value.ShouldBeOfType<SubmitCommandResponse>();
        response.MessageId.ShouldBe("01KTESTCOMMANDSTATUS000000");
        controller.Gateway.CommandCallCount.ShouldBe(1);
        IHeaderDictionary headers = controller.HttpContext.Response.Headers;
        headers["Retry-After"].ToString().ShouldBe("1");
        headers.ContainsKey("Location").ShouldBeFalse();
    }

    private static RestApiGeneratedController CreateController(
        ICommandStatusLocationBuilder? statusLocationBuilder = null,
        string tenantMode = "Route",
        string routeTenantMode = "Inherit",
        string? queryBinding = null,
        string commandTenantMode = "Inherit")
    {
        string source = ControllerExerciseSource.Replace("RestTenantSource.Route", "RestTenantSource." + tenantMode, StringComparison.Ordinal)
            .Replace("[RestRoute(RestVerb.Post, \"{counterId}/increment\")]", "[RestRoute(RestVerb.Post, \"{counterId}/increment\", TenantSource = RestTenantSource." + commandTenantMode + ")]", StringComparison.Ordinal)
            .Replace("[RestRoute(RestVerb.Get, \"{entityId}\")]", "[RestRoute(RestVerb.Get, \"{entityId}\", TenantSource = RestTenantSource." + routeTenantMode + ")]"
                + (queryBinding is null ? string.Empty : Environment.NewLine + "[RestQueryBinding(" + queryBinding + ")]"), StringComparison.Ordinal);
        CSharpCompilation compilation = RestApiGeneratorTestHarness.CreateCompilation(source);
        CSharpCompilation outputCompilation = RestApiGeneratorTestHarness.RunAndUpdateCompilation(
            compilation,
            out _,
            out ImmutableArray<Diagnostic> updateDiagnostics);
        ShouldHaveNoErrors(updateDiagnostics);
        ShouldHaveNoErrors(outputCompilation.GetDiagnostics(TestContext.Current.CancellationToken));

        Assembly assembly = RestApiGeneratorTestHarness.EmitToAssembly(outputCompilation);
        Type controllerType = assembly
            .GetTypes()
            .Single(static type => string.Equals(type.Name, "CounterRestController", StringComparison.Ordinal));
        var gateway = new FakeEventStoreGatewayClient();
        var controller = (ControllerBase)Activator.CreateInstance(
            controllerType,
            gateway,
            statusLocationBuilder ?? new FakeCommandStatusLocationBuilder(gatewayStatusBase: null))!;
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = CreateCatalogIsolatedContext(),
        };

        return new RestApiGeneratedController(assembly, gateway, controller);
    }

    private static async Task<IActionResult> InvokeQueryAsync(
        RestApiGeneratedController controller,
        string? ifNoneMatch = null,
        string routeTenant = "tenant-a")
    {
        MethodInfo method = controller.Controller.GetType().GetMethod("GetCounterStatusQueryQueryAsync")!;
        var task = (Task<IActionResult>)method.Invoke(
            controller.Controller,
            [routeTenant, "counter-1", ifNoneMatch, TestContext.Current.CancellationToken])!;
        return await task.ConfigureAwait(false);
    }

    private static async Task<IActionResult> InvokeCommandAsync(
        RestApiGeneratedController controller,
        string counterId,
        object? body,
        string routeTenant = "tenant-a")
    {
        MethodInfo method = controller.Controller.GetType().GetMethod("IncrementCounterCommandAsync")!;
        var task = (Task<IActionResult>)method.Invoke(
            controller.Controller,
            [routeTenant, counterId, body, TestContext.Current.CancellationToken])!;
        return await task.ConfigureAwait(false);
    }

    private static void AssertMetadataHeadersAbsent(IHeaderDictionary headers)
    {
        headers.ContainsKey("ETag").ShouldBeFalse();
        headers.ContainsKey(ProjectionLifecyclePolicy.HeaderName).ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Projection-Version").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Served-At").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Stale").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Is-Degraded").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Warning-Codes").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Size").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Offset").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Total-Count").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Page-Has-More").ShouldBeFalse();
        headers.ContainsKey("X-Hexalith-Next-Cursor").ShouldBeFalse();
    }

    private static void ShouldHaveNoErrors(IEnumerable<Diagnostic> diagnostics)
    {
        Diagnostic[] errors = diagnostics
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToArray();
        errors.ShouldBeEmpty(string.Join(Environment.NewLine, errors.Select(static diagnostic => diagnostic.ToString())));
    }

    // Fake of the PUBLIC ICommandStatusLocationBuilder — this project references Client as a project but
    // has no InternalsVisibleTo access to the real internal CommandStatusLocationBuilder. A null base is
    // fail-closed; a configured base mirrors the real absolute composition.
    private sealed class FakeCommandStatusLocationBuilder(string? gatewayStatusBase) : ICommandStatusLocationBuilder
    {
        public bool TryBuild(string statusKey, [NotNullWhen(true)] out string? location)
        {
            if (string.IsNullOrWhiteSpace(gatewayStatusBase))
            {
                location = null;
                return false;
            }

            location = gatewayStatusBase.TrimEnd('/') + "/api/v1/commands/status/" + Uri.EscapeDataString(statusKey);
            return true;
        }
    }

    private const string ControllerExerciseSource = """
        using Hexalith.EventStore.Contracts.Commands;
        using Hexalith.EventStore.Contracts.Queries;
        using Hexalith.EventStore.Contracts.Rest;

        [assembly: RestApi("api/{tenant}/counter", "counter", RestTenantSource.Route)]

        namespace Smoke;

        [RestRoute(RestVerb.Post, "{counterId}/increment")]
        public sealed record IncrementCounter(string CounterId, int Amount) : ICommandContract
        {
            public static string Domain => "counter";
            public static string CommandType => "increment-counter";
            public string AggregateId => CounterId;
            public string Tenant { get; init; } = "tenant-a";
        }

        [RestRoute(RestVerb.Get, "{entityId}")]
        public sealed record GetCounterStatusQuery(string EntityId) : IQueryContract
        {
            public static string QueryType => "get-counter-status";
            public static string Domain => "counter";
            public static string ProjectionType => "counter";
        }
        """;
    private static DefaultHttpContext CreateCatalogIsolatedContext()
    {
        var context = new DefaultHttpContext();
        context.User = new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
                [new System.Security.Claims.Claim("eventstore:tenant", "tenant-a")], "test"));
        context.Items[Hexalith.EventStore.Contracts.Routing.RouteCatalogGeneratedAction.ValidatorKey] =
            (Func<Type, string, string, bool>)((_, _, _) => true);
        // The isolated Smoke fixture runs under the v1 grammar, standing in for the real filter's publication.
        context.Items[Hexalith.EventStore.Contracts.Routing.RouteCatalogGeneratedAction.MessageIdVersionKey] = 1;
        return context;
    }

}
