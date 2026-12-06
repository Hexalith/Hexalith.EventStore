using System.Text.Json;

using FluentValidation.Results;

using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.ErrorHandling;

public class QueryProblemDetailsTests {
    private const string PrivateMarker = "protected-adapter-marker";

    [Theory]
    [InlineData(QueryAdapterFailureReason.Forbidden, false, 403, ProblemTypeUris.Forbidden, AuthorizationFailureReasonExtensions.InsufficientPermission, "Forbidden", "Forbidden")]
    [InlineData("forbidden", false, 403, ProblemTypeUris.Forbidden, AuthorizationFailureReasonExtensions.InsufficientPermission, "Forbidden", "Forbidden")]
    [InlineData("invalid-page: " + PrivateMarker + " not implemented", false, 400, ProblemTypeUris.BadRequest, QueryProblemReasonCodes.InvalidPage, "The supplied page is invalid.", "invalid-page", "invalid-page")]
    [InlineData("invalid-cursor: " + PrivateMarker + " not found", false, 400, ProblemTypeUris.BadRequest, QueryProblemReasonCodes.InvalidPage, "The supplied cursor is invalid.", "invalid-cursor", "invalid-cursor")]
    [InlineData("invalid-envelope: " + PrivateMarker, false, 400, ProblemTypeUris.BadRequest, QueryProblemReasonCodes.MalformedRequest, "The supplied query request is invalid.", "invalid-envelope")]
    [InlineData(QueryAdapterFailureReason.MissingProjectionState, false, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", QueryAdapterFailureReason.MissingProjectionState)]
    [InlineData(QueryAdapterFailureReason.MissingProjectionState + ": " + PrivateMarker, false, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", QueryAdapterFailureReason.MissingProjectionState)]
    [InlineData("invalid-envelope: " + PrivateMarker, false, 400, ProblemTypeUris.BadRequest, QueryProblemReasonCodes.MalformedRequest, "The supplied query request is invalid.", "invalid-envelope", null, "validated-query-correlation")]
    [InlineData(QueryAdapterFailureReason.MissingProjectionState, false, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", QueryAdapterFailureReason.MissingProjectionState, null, "validated-not-found-correlation")]
    [InlineData("Forbidden: " + PrivateMarker, true, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", QueryAdapterFailureReason.MissingProjectionState)]
    [InlineData("unsupported-query-type: " + PrivateMarker, false, 501, ProblemTypeUris.NotImplemented, QueryProblemReasonCodes.NotImplemented, "The requested operation is not yet implemented.", "unsupported-query-type")]
    [InlineData("unknown-query-type: " + PrivateMarker, false, 501, ProblemTypeUris.NotImplemented, QueryProblemReasonCodes.NotImplemented, "The requested operation is not yet implemented.", "unknown-query-type")]
    [InlineData("missing-payload: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "missing-payload")]
    [InlineData("actor-response-mismatch: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "actor-response-mismatch")]
    [InlineData("serialization-failure: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "serialization-failure")]
    [InlineData("actor-exception: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "actor-exception")]
    [InlineData("actor-not-found-infrastructure: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "actor-not-found-infrastructure")]
    [InlineData("tEnAnT nOt FoUnD", false, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", "legacy-not-found")]
    [InlineData("no projection state available", false, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", "legacy-not-found")]
    [InlineData("NOT FOUND", false, 404, ProblemTypeUris.NotFound, QueryProblemReasonCodes.ProjectionMissing, "The requested resource was not found.", "legacy-not-found")]
    [InlineData("NOT IMPLEMENTED", false, 501, ProblemTypeUris.NotImplemented, QueryProblemReasonCodes.NotImplemented, "The requested operation is not yet implemented.", "legacy-not-implemented")]
    [InlineData("not yet implemented", false, 501, ProblemTypeUris.NotImplemented, QueryProblemReasonCodes.NotImplemented, "The requested operation is not yet implemented.", "legacy-not-implemented")]
    [InlineData("Config key not found: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData("Tenant not found: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData("Not implemented: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData("Forbidden: " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData(QueryAdapterFailureReason.SafeDenialForbidden, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData(QueryAdapterFailureReason.SafeDenialForbidden + ": " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData(QueryAdapterFailureReason.SafeDenialMissingProjectionState, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData(QueryAdapterFailureReason.SafeDenialMissingProjectionState + ": " + PrivateMarker, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData(null, false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    [InlineData("   ", false, 500, ProblemTypeUris.InternalServerError, QueryProblemReasonCodes.InternalError, "Projection query execution failed.", "unknown-adapter-failure")]
    public async Task SubmitQueryFailure_ReturnsSafeProblemDetailsAndStructuredLogs(
        string? adapterMessage,
        bool notFound,
        int status,
        string type,
        string reasonCode,
        string detail,
        string logToken,
        string? pagingReason = null,
        string? correlationHeader = null)
    {
        IQueryRouter router = Substitute.For<IQueryRouter>();
        _ = router.RouteQueryAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>())
            .Returns(new QueryRouterResult(Success: false, Payload: null, NotFound: notFound, ErrorMessage: adapterMessage));
        var query = new SubmitQuery("tenant-a", "party", "party-1", "GetParty", [], "query-failure-correlation", "user-1", null);

        using var logs = new CapturingLoggerProvider();
        var builder = WebApplication.CreateSlimBuilder();
        _ = builder.WebHost.UseTestServer();
        _ = builder.Logging.ClearProviders().AddProvider(logs);
        _ = builder.Services.AddSingleton(router);
        _ = builder.Services.AddSingleton<SubmitQueryHandler>();
        _ = builder.Services.AddProblemDetails();
        _ = builder.Services.AddExceptionHandler<QueryNotFoundExceptionHandler>();
        _ = builder.Services.AddExceptionHandler<QueryExecutionFailedExceptionHandler>();
        await using WebApplication app = builder.Build();
        if (correlationHeader is not null)
        {
            _ = app.UseMiddleware<CorrelationIdMiddleware>();
        }

        _ = app.UseExceptionHandler();
        _ = app.MapGet("/query", (HttpContext context, SubmitQueryHandler handler, CancellationToken cancellationToken) =>
            handler.Handle(query with
            {
                CorrelationId = context.Items[CorrelationIdMiddleware.HttpContextKey] as string ?? query.CorrelationId,
            }, cancellationToken));
        await app.StartAsync();

        using HttpClient client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/query");
        if (correlationHeader is not null)
        {
            request.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationHeader);
        }

        using HttpResponseMessage response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();
        ProblemDetails problem = JsonSerializer.Deserialize<ProblemDetails>(body).ShouldNotBeNull();

        ((int)response.StatusCode).ShouldBe(status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        problem.Status.ShouldBe(status);
        problem.Type.ShouldBe(type);
        problem.Detail.ShouldBe(detail);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode).ShouldBe(reasonCode);
        string correlationId = correlationHeader ?? query.CorrelationId;
        GetExtensionString(problem, GatewayProblemDetailsExtensions.CorrelationId).ShouldBe(correlationId);
        if (correlationHeader is not null)
        {
            response.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single().ShouldBe(correlationHeader);
        }

        if (pagingReason is not null)
        {
            GetExtensionString(problem, GatewayProblemDetailsExtensions.Reason).ShouldBe(pagingReason);
        }

        if (status == StatusCodes.Status403Forbidden)
        {
            GetExtensionString(problem, GatewayProblemDetailsExtensions.TenantId).ShouldBe("tenant-a");
        }

        if (status == StatusCodes.Status500InternalServerError)
        {
            response.Headers.RetryAfter?.Delta.ShouldBe(TimeSpan.FromSeconds(30));
            GetExtensionString(problem, GatewayProblemDetailsExtensions.RetryAfter).ShouldBe("30");
            GetExtensionString(problem, GatewayProblemDetailsExtensions.Degradation).ShouldBe("projection-query-unavailable");
            GetExtensionString(problem, GatewayProblemDetailsExtensions.Reason)
                .ShouldBe("Projection query could not be completed safely. Retry after the advised interval.");
        }
        else
        {
            response.Headers.RetryAfter.ShouldBeNull();
            problem.Extensions.ContainsKey(GatewayProblemDetailsExtensions.RetryAfter).ShouldBeFalse();
            problem.Extensions.ContainsKey(GatewayProblemDetailsExtensions.Degradation).ShouldBeFalse();
        }

        var failureLog = logs.Entries.Single(entry => entry.EventId.Id == 1211);
        failureLog.Properties.Single(property => property.Key == "ErrorMessage").Value.ShouldBe(logToken);
        failureLog.Properties.Single(property => property.Key == "CorrelationId").Value.ShouldBe(correlationId);
        body.ShouldNotContain(PrivateMarker);
        foreach (var entry in logs.Entries)
        {
            entry.Message.ShouldNotContain(PrivateMarker);
            foreach (var property in entry.Properties)
            {
                property.Value?.ToString()?.ShouldNotContain(PrivateMarker);
            }
        }
    }

    [Theory]
    [InlineData(400, QueryProblemReasonCodes.MalformedRequest, ProblemTypeUris.BadRequest, "The supplied query request is invalid.")]
    [InlineData(400, PrivateMarker, ProblemTypeUris.BadRequest, "The supplied query request is invalid.", QueryProblemReasonCodes.MalformedRequest)]
    [InlineData(400, QueryProblemReasonCodes.UnsupportedFilter, ProblemTypeUris.BadRequest, "The supplied query request is invalid.")]
    [InlineData(400, QueryProblemReasonCodes.UnsupportedSearch, ProblemTypeUris.BadRequest, "The supplied query request is invalid.")]
    [InlineData(400, QueryProblemReasonCodes.UnsupportedOrder, ProblemTypeUris.BadRequest, "The supplied query request is invalid.")]
    [InlineData(400, QueryProblemReasonCodes.ProjectionStale, ProblemTypeUris.BadRequest, "Projection freshness could not be verified for this query response.")]
    [InlineData(403, AuthorizationFailureReasonExtensions.InsufficientPermission, ProblemTypeUris.Forbidden, "Forbidden")]
    [InlineData(403, PrivateMarker, ProblemTypeUris.Forbidden, "Forbidden", AuthorizationFailureReasonExtensions.InsufficientPermission)]
    [InlineData(404, null, ProblemTypeUris.NotFound, "The requested resource was not found.", QueryProblemReasonCodes.ProjectionMissing, "Not Found")]
    [InlineData(404, QueryProblemReasonCodes.InvalidPage, ProblemTypeUris.NotFound, "The requested resource was not found.", QueryProblemReasonCodes.ProjectionMissing, "Not Found")]
    [InlineData(501, QueryProblemReasonCodes.NotImplemented, ProblemTypeUris.NotImplemented, "The requested operation is not yet implemented.")]
    [InlineData(501, PrivateMarker, ProblemTypeUris.NotImplemented, "The requested operation is not yet implemented.", QueryProblemReasonCodes.NotImplemented)]
    [InlineData(500, QueryProblemReasonCodes.InternalError, ProblemTypeUris.InternalServerError, "Projection query execution failed.")]
    [InlineData(500, QueryProblemReasonCodes.MalformedProjectionResponse, ProblemTypeUris.InternalServerError, "Projection query execution failed.")]
    [InlineData(500, PrivateMarker, ProblemTypeUris.InternalServerError, "Projection query execution failed.", QueryProblemReasonCodes.InternalError)]
    [InlineData(503, QueryProblemReasonCodes.ProjectionTimeout, ProblemTypeUris.InternalServerError, "Projection query execution failed.", QueryProblemReasonCodes.InternalError, "Query Failed", 500)]
    [InlineData(502, PrivateMarker, ProblemTypeUris.InternalServerError, "Projection query execution failed.", QueryProblemReasonCodes.InternalError, "Query Failed", 500)]
    public async Task QueryExecutionFailedExceptionHandler_DirectException_SerializesOnlySafeProblemDetails(
        int status, string? reasonCode, string type, string detail, string? expectedReasonCode = null, string? title = null, int? expectedStatus = null)
    {
        using var logs = new CapturingLoggerProvider();
        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        var handler = new QueryExecutionFailedExceptionHandler(loggerFactory.CreateLogger<QueryExecutionFailedExceptionHandler>());
        DefaultHttpContext context = CreateHttpContext();
        var failure = new QueryExecutionFailedException(
            "exception-correlation", "tenant-a", "party", "party-1", "GetParty", status, "raw " + PrivateMarker, reasonCode)
        {
            AdapterFailureReason = PrivateMarker,
        };

        (await handler.TryHandleAsync(context, failure, CancellationToken.None)).ShouldBeTrue();

        ProblemDetails problem = await ReadProblemDetailsAsync(context);
        int resolvedStatus = expectedStatus ?? status;
        string resolvedReasonCode = expectedReasonCode ?? reasonCode!;
        context.Response.StatusCode.ShouldBe(resolvedStatus);
        problem.Status.ShouldBe(resolvedStatus);
        problem.Type.ShouldBe(type);
        problem.Detail.ShouldBe(detail);
        if (title is not null)
        {
            problem.Title.ShouldBe(title);
        }

        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode).ShouldBe(resolvedReasonCode);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.CorrelationId).ShouldBe("corr-1");
        if (resolvedStatus == StatusCodes.Status500InternalServerError)
        {
            context.Response.Headers.RetryAfter.ToString().ShouldBe("30");
            GetExtensionString(problem, GatewayProblemDetailsExtensions.RetryAfter).ShouldBe("30");
            GetExtensionString(problem, GatewayProblemDetailsExtensions.Degradation).ShouldBe("projection-query-unavailable");
        }
        else if (resolvedReasonCode != QueryProblemReasonCodes.InvalidPage)
        {
            problem.Extensions.ContainsKey(GatewayProblemDetailsExtensions.Reason).ShouldBeFalse();
        }

        JsonSerializer.Serialize(problem).ShouldNotContain(PrivateMarker);
        var entry = logs.Entries.Single();
        entry.Message.ShouldNotContain(PrivateMarker);
        entry.Properties.ShouldAllBe(property => property.Value == null || !property.Value.ToString()!.Contains(PrivateMarker, StringComparison.Ordinal));
    }

    [Fact]
    public void ValidationProblemDetailsFactory_WithQueryPolicyFailure_AddsStableReasonCode() {
        var failure = new ValidationFailure("Paging.PageSize", "PageSize cannot exceed the maximum.") {
            ErrorCode = QueryProblemReasonCodes.InvalidPage,
        };

        ProblemDetails problem = ValidationProblemDetailsFactory.Create(
            "The query has 1 validation error.",
            [failure],
            "corr-1",
            "tenant-a");

        problem.Type.ShouldBe(ProblemTypeUris.ValidationError);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(QueryProblemReasonCodes.InvalidPage);
    }

    [Fact]
    public async Task QueryNotFoundExceptionHandler_ResponseBody_IncludesProjectionMissingReasonCode() {
        var handler = new QueryNotFoundExceptionHandler(NullLogger<QueryNotFoundExceptionHandler>.Instance);
        DefaultHttpContext httpContext = CreateHttpContext();

        _ = await handler.TryHandleAsync(
            httpContext,
            new QueryNotFoundException("tenant-a", "party", "party-1", "GetParty"),
            CancellationToken.None);

        ProblemDetails problem = await ReadProblemDetailsAsync(httpContext);

        problem.Type.ShouldBe(ProblemTypeUris.NotFound);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(QueryProblemReasonCodes.ProjectionMissing);
    }

    [Fact]
    public async Task QueryExecutionFailedExceptionHandler_NotImplemented_IncludesQueryReasonCode() {
        var handler = new QueryExecutionFailedExceptionHandler(NullLogger<QueryExecutionFailedExceptionHandler>.Instance);
        DefaultHttpContext httpContext = CreateHttpContext();
        var exception = new QueryExecutionFailedException(
            "corr-1",
            "tenant-a",
            "party",
            "party-1",
            "SearchParties",
            StatusCodes.Status501NotImplemented,
            "Query type is not implemented.",
            QueryProblemReasonCodes.NotImplemented);

        _ = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        ProblemDetails problem = await ReadProblemDetailsAsync(httpContext);

        problem.Type.ShouldBe(ProblemTypeUris.NotImplemented);
        problem.Status.ShouldBe(StatusCodes.Status501NotImplemented);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(QueryProblemReasonCodes.NotImplemented);
    }

    [Fact]
    public async Task QueryExecutionFailedExceptionHandler_InvalidCursor_UsesBadRequestProblemTypeAndDoesNotEchoCursor() {
        var handler = new QueryExecutionFailedExceptionHandler(NullLogger<QueryExecutionFailedExceptionHandler>.Instance);
        DefaultHttpContext httpContext = CreateHttpContext();
        const string RawCursor = "protected.cursor.payload";
        var exception = new QueryExecutionFailedException(
            "corr-1",
            "tenant-a",
            "party",
            "party-1",
            "SearchParties",
            StatusCodes.Status400BadRequest,
            "invalid-cursor: " + RawCursor,
            QueryProblemReasonCodes.InvalidPage);

        _ = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        ProblemDetails problem = await ReadProblemDetailsAsync(httpContext);

        problem.Type.ShouldBe(ProblemTypeUris.BadRequest);
        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Detail.ShouldBe("The supplied cursor is invalid.");
        problem.Detail.ShouldNotContain(RawCursor);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(QueryProblemReasonCodes.InvalidPage);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.Reason)
            .ShouldBe(QueryAdapterFailureReason.InvalidCursor);
    }

    /// <summary>
    /// Verifies explicit and fallback paging categories produce safe HTTP responses.
    /// </summary>
    /// <param name="adapterReason">The optional adapter failure discriminator.</param>
    /// <param name="expectedReason">The expected public reason.</param>
    /// <param name="expectedDetail">The expected safe detail.</param>
    /// <returns>A task that represents the verification.</returns>
    [Theory]
    [InlineData(QueryAdapterFailureReason.InvalidPage, "invalid-page", "The supplied page is invalid.")]
    [InlineData(QueryAdapterFailureReason.InvalidCursor, "invalid-cursor", "The supplied cursor is invalid.")]
    [InlineData("unknown-category", "invalid-cursor", "The supplied cursor is invalid.")]
    public async Task QueryExecutionFailedExceptionHandler_PaginationDiscriminator_UsesSafe400(
        string adapterReason,
        string expectedReason,
        string expectedDetail)
    {
        var handler = new QueryExecutionFailedExceptionHandler(NullLogger<QueryExecutionFailedExceptionHandler>.Instance);
        DefaultHttpContext context = CreateHttpContext();
        var exception = new QueryExecutionFailedException(
            "corr-1", "tenant-a", "party", "party-1", "SearchParties",
            StatusCodes.Status400BadRequest,
            "protected.cursor.payload not found not implemented",
            QueryProblemReasonCodes.InvalidPage)
        {
            AdapterFailureReason = adapterReason,
        };

        (await handler.TryHandleAsync(context, exception, CancellationToken.None)).ShouldBeTrue();

        ProblemDetails problem = await ReadProblemDetailsAsync(context);
        context.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Type.ShouldBe(ProblemTypeUris.BadRequest);
        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Detail.ShouldBe(expectedDetail);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(QueryProblemReasonCodes.InvalidPage);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.Reason).ShouldBe(expectedReason);
        JsonSerializer.Serialize(problem).ShouldNotContain("protected.cursor.payload");
    }

    /// <summary>
    /// Verifies existing exception callers do not need an adapter discriminator.
    /// </summary>
    [Fact]
    public void QueryExecutionFailedException_ExistingConstructor_DefaultsDiscriminatorToNull()
    {
        var exception = new QueryExecutionFailedException(
            "corr-1", "tenant-a", "party", "party-1", "SearchParties", 400,
            "legacy detail", QueryProblemReasonCodes.InvalidPage);

        exception.AdapterFailureReason.ShouldBeNull();
        exception.Detail.ShouldBe("legacy detail");
    }

    [Fact]
    public async Task QueryExecutionFailedExceptionHandler_Forbidden_IncludesInsufficientPermissionReasonCode() {
        var handler = new QueryExecutionFailedExceptionHandler(NullLogger<QueryExecutionFailedExceptionHandler>.Instance);
        DefaultHttpContext httpContext = CreateHttpContext();
        var exception = new QueryExecutionFailedException(
            "corr-1",
            "tenant-a",
            "party",
            "party-1",
            "GetParty",
            StatusCodes.Status403Forbidden,
            "Forbidden",
            AuthorizationFailureReasonExtensions.InsufficientPermission);

        _ = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        ProblemDetails problem = await ReadProblemDetailsAsync(httpContext);

        problem.Type.ShouldBe(ProblemTypeUris.Forbidden);
        problem.Status.ShouldBe(StatusCodes.Status403Forbidden);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(AuthorizationFailureReasonExtensions.InsufficientPermission);
    }

    [Fact]
    public async Task QueryExecutionFailedExceptionHandler_ForbiddenWithoutExplicitReasonCode_FallsBackToInsufficientPermission() {
        var handler = new QueryExecutionFailedExceptionHandler(NullLogger<QueryExecutionFailedExceptionHandler>.Instance);
        DefaultHttpContext httpContext = CreateHttpContext();
        var exception = new QueryExecutionFailedException(
            "corr-1",
            "tenant-a",
            "party",
            "party-1",
            "GetParty",
            StatusCodes.Status403Forbidden,
            "Forbidden");

        _ = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        ProblemDetails problem = await ReadProblemDetailsAsync(httpContext);

        problem.Type.ShouldBe(ProblemTypeUris.Forbidden);
        problem.Status.ShouldBe(StatusCodes.Status403Forbidden);
        GetExtensionString(problem, GatewayProblemDetailsExtensions.ReasonCode)
            .ShouldBe(AuthorizationFailureReasonExtensions.InsufficientPermission);
    }

    private static DefaultHttpContext CreateHttpContext() {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "corr-1";
        httpContext.Request.Path = "/api/v1/queries";
        return httpContext;
    }

    private static async Task<ProblemDetails> ReadProblemDetailsAsync(DefaultHttpContext httpContext) {
        _ = httpContext.Response.Body.Seek(0, SeekOrigin.Begin);
        ProblemDetails? problem = await JsonSerializer
            .DeserializeAsync<ProblemDetails>(httpContext.Response.Body)
            .ConfigureAwait(false);
        return problem.ShouldNotBeNull();
    }

    private static string? GetExtensionString(ProblemDetails problem, string extensionName) {
        problem.Extensions.TryGetValue(extensionName, out object? value).ShouldBeTrue();
        return value switch {
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            _ => value?.ToString(),
        };
    }
}
