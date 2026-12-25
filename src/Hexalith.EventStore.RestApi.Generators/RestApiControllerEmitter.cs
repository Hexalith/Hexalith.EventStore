using System.Collections.Immutable;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hexalith.EventStore.RestApi.Generators;

internal static class RestApiControllerEmitter
{
    private static readonly string[] ReservedActionIdentifiers =
    [
        "__hexalithAggregateId",
        "__hexalithEntityId",
        "__hexalithPayload",
        "__hexalithPayloadValues",
        "__hexalithRequest",
        "__hexalithResponse",
        "__hexalithResult",
        "__hexalithStatusLocation",
        "__hexalithTenant",
        "__hexalithTenantResult",
        "body",
        "cancellationToken",
        "ex",
        "gateway",
        "ifNoneMatch",
        "statusLocationBuilder",
    ];

    public static RestApiGeneratedSource? Emit(
        RestApiOptions options,
        string controllerNamespace,
        ImmutableArray<RestApiMessageDescriptor> messages,
        Action<Diagnostic> reportDiagnostic)
    {
        ImmutableArray<RestApiMessageDescriptor> orderedMessages = messages
            .Where(static message => message.IsCommand || message.IsQuery)
            .OrderBy(static message => message.TypeName, StringComparer.Ordinal)
            .ToImmutableArray();
        if (orderedMessages.Length == 0)
        {
            return null;
        }

        var emittedMessages = ImmutableArray.CreateBuilder<RestApiMessageDescriptor>();
        var actionMethodNames = new HashSet<string>(StringComparer.Ordinal);
        var actionRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (RestApiMessageDescriptor message in orderedMessages)
        {
            RestApiRouteDescriptor route = GetRoute(message);
            if (!RestApiAttributeParser.IsSupportedTenantSource(route.TenantSource))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateUnsupportedTenantSource(route.TenantSource, message.TypeName));
                continue;
            }

            if (message.UnsupportedReason is not null)
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateUnsupportedContractShape(message));
                continue;
            }

            if (TryFindRouteTemplateError(options, route, out string invalidRouteTemplate, out string routeTemplateError))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateInvalidRouteTemplate(message, invalidRouteTemplate, routeTemplateError));
                continue;
            }

            if (!IsSupportedRestVerb(route.Verb))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateUnsupportedRestVerb(message, route.Verb));
                continue;
            }

            ImmutableArray<RestApiRouteParameterDescriptor> effectiveRouteParameters = GetEffectiveRouteParameters(options, route);
            if (RequiresRouteTenant(options, route) && !HasTenantRouteParameter(effectiveRouteParameters))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateMissingRouteTenant(message));
                continue;
            }

            if (TryFindDuplicateParameterIdentifier(message, effectiveRouteParameters, out string? duplicateRouteParameter))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateDuplicateParameter(message, duplicateRouteParameter));
                continue;
            }

            if (message.IsCommand
                && TryFindUnmappedCommandRouteParameter(
                    message,
                    GetCommandBodyRouteParameters(options, route, effectiveRouteParameters),
                    out RestApiRouteParameterDescriptor unmappedParameter))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateUnmappedRouteParameter(message, unmappedParameter));
                continue;
            }

            if (message.IsQuery
                && TryFindUnsupportedQueryParameter(message, effectiveRouteParameters, out RestApiBindablePropertyDescriptor unsupportedProperty))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateUnsupportedQueryParameter(message, unsupportedProperty));
                continue;
            }

            if (TryFindDuplicateJsonName(message, out string duplicateJsonName))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateDuplicateJsonName(message, duplicateJsonName));
                continue;
            }

            if (TryFindAmbiguousRoutePropertyMatch(message, effectiveRouteParameters, out string ambiguousRouteParameter))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateAmbiguousRoutePropertyMatch(message, ambiguousRouteParameter));
                continue;
            }

            if (message.IsQuery
                && TryFindInvalidQueryBinding(message, out string invalidQueryBindingReason))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateInvalidQueryBinding(message, invalidQueryBindingReason));
                continue;
            }

            if (message.IsQuery
                && TryFindUnmappedQueryBindingRouteParameter(message, effectiveRouteParameters, out string queryBindingRouteParameter))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateUnmappedQueryBindingRouteParameter(message, queryBindingRouteParameter));
                continue;
            }

            if (message.IsQuery && !message.QueryBinding.HasValue && IsAmbiguousQueryRoute(effectiveRouteParameters))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateAmbiguousQueryRoute(message));
                continue;
            }

            ImmutableArray<string> methodNames = GetActionMethodNames(message);
            if (TryFindDuplicateActionMethodName(methodNames, actionMethodNames, out string duplicateMethodName))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateDuplicateParameter(message, duplicateMethodName));
                continue;
            }

            ImmutableArray<string> routeKeys = GetActionRouteKeys(options, message, route);
            if (TryFindDuplicateActionRoute(routeKeys, actionRoutes, out string duplicateActionRoute))
            {
                reportDiagnostic(RestApiDiagnosticDescriptors.CreateDuplicateRoute(message, duplicateActionRoute));
                continue;
            }

            foreach (string methodName in methodNames)
            {
                _ = actionMethodNames.Add(methodName);
            }

            foreach (string routeKey in routeKeys)
            {
                _ = actionRoutes.Add(routeKey);
            }

            emittedMessages.Add(message);
        }

        if (emittedMessages.Count == 0)
        {
            return null;
        }

        string controllerName = GetControllerName(options);
        string hintScope = RestApiNameSanitizer.ToHintPart(controllerNamespace + "." + controllerName, "RestApi");
        string hintName = "Hexalith.EventStore.RestApi." + hintScope + ".Controller.g.cs";

        bool hasCommandActions = emittedMessages.Any(static message => message.IsCommand);

        var builder = new StringBuilder();
        AppendHeader(builder, controllerNamespace);
        AppendControllerStart(builder, options, controllerName, hasCommandActions);
        foreach (RestApiMessageDescriptor message in emittedMessages)
        {
            if (message.IsCommand)
            {
                AppendCommandAction(builder, options, message);
            }

            if (message.IsQuery)
            {
                AppendQueryAction(builder, options, message);
            }
        }

        AppendHelpers(builder, options);
        builder.AppendLine("}");

        return new RestApiGeneratedSource(hintName, builder.ToString());
    }

    private static void AppendHeader(StringBuilder builder, string controllerNamespace)
    {
        builder.AppendLine("// <auto-generated />");
        builder.AppendLine("#nullable enable");
        builder.AppendLine();
        builder.AppendLine("using System;");
        builder.AppendLine("using System.Collections.Generic;");
        builder.AppendLine("using System.Diagnostics.CodeAnalysis;");
        builder.AppendLine("using System.Globalization;");
        builder.AppendLine("using System.Linq;");
        builder.AppendLine("using System.Text.Json;");
        builder.AppendLine("using System.Text.Json.Serialization;");
        builder.AppendLine("using System.Threading;");
        builder.AppendLine("using System.Threading.Tasks;");
        builder.AppendLine();
        builder.AppendLine("using Hexalith.Commons.UniqueIds;");
        builder.AppendLine("using Hexalith.EventStore.Client.Gateway;");
        builder.AppendLine("using Hexalith.EventStore.Contracts.Commands;");
        builder.AppendLine("using Hexalith.EventStore.Contracts.Problems;");
        builder.AppendLine("using Hexalith.EventStore.Contracts.Queries;");
        builder.AppendLine();
        builder.AppendLine("using Microsoft.AspNetCore.Authorization;");
        builder.AppendLine("using Microsoft.AspNetCore.Http;");
        builder.AppendLine("using Microsoft.AspNetCore.Mvc;");
        builder.AppendLine("using Microsoft.Net.Http.Headers;");
        builder.AppendLine();
        builder.Append("namespace ").Append(controllerNamespace).AppendLine(";");
        builder.AppendLine();
    }

    private static void AppendControllerStart(StringBuilder builder, RestApiOptions options, string controllerName, bool hasCommandActions)
    {
        builder.AppendLine("[ApiController]");
        builder.AppendLine("[Authorize(Policy = \"EventStoreHuman\")]");
        builder.Append("[Route(").Append(Literal(options.RoutePrefix)).AppendLine(")]");
        builder.Append("[Tags(").Append(Literal(GetTag(options))).AppendLine(")]");
        // Inject ICommandStatusLocationBuilder only when a command action reads it; a query-only controller
        // must not gain an unread primary-ctor parameter (CS9113 → build break under TreatWarningsAsErrors).
        builder.Append("public sealed partial class ").Append(controllerName)
            .AppendLine(hasCommandActions
                ? "(IEventStoreGatewayClient gateway, ICommandStatusLocationBuilder statusLocationBuilder) : ControllerBase"
                : "(IEventStoreGatewayClient gateway) : ControllerBase");
        builder.AppendLine("{");
        builder.AppendLine("    private const int MaxHeaderValueLength = QueryPolicyLimits.MaxCursorLength;");
        builder.AppendLine("    private const int MaxIfNoneMatchValues = 10;");
        builder.AppendLine("    private const int MaxProblemErrorCount = 16;");
        builder.AppendLine("    private const long MaxRetryAfterSeconds = 86_400;");
        builder.AppendLine("    private const int MaxWarningCodeCount = 16;");
        builder.AppendLine();
        builder.AppendLine("    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)");
        builder.AppendLine("    {");
        builder.AppendLine("        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,");
        builder.AppendLine("        Converters = { new JsonStringEnumConverter() },");
        builder.AppendLine("    };");
    }

    private static void AppendCommandAction(StringBuilder builder, RestApiOptions options, RestApiMessageDescriptor message)
    {
        RestApiRouteDescriptor route = GetRoute(message);
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters = GetEffectiveRouteParameters(options, route);
        string methodName = GetCommandMethodName(message);

        builder.AppendLine();
        AppendHttpAttribute(builder, route);
        builder.AppendLine("    [Consumes(\"application/json\")]");
        builder.AppendLine("    [RequestSizeLimit(1_048_576)]");
        builder.AppendLine("    [ProducesResponseType(typeof(SubmitCommandResponse), StatusCodes.Status202Accepted)]");
        builder.Append("    [global::Hexalith.EventStore.Contracts.Routing.RouteCatalogEndpoint(typeof(")
            .Append(message.FullyQualifiedTypeName).Append("), \"command\", TenantSource = global::Hexalith.EventStore.Contracts.Rest.RestTenantSource.")
            .Append(GetTenantSource(options, route)).AppendLine(")]");
        AppendCommandProblemProducesResponseTypes(builder);
        builder.Append("    public async Task<IActionResult> ").Append(methodName).AppendLine("(");
        AppendRouteParameters(builder, message, routeParameters, trailingComma: true);
        builder.Append("        [FromBody] ").Append(message.FullyQualifiedTypeName).AppendLine("? body,");
        builder.AppendLine("        CancellationToken cancellationToken)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (body is null)");
        builder.AppendLine("        {");
        builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"Request body is required.\");");
        builder.AppendLine("        }");
        AppendTenantResolution(builder, options, route, routeParameters);
        AppendCommandRouteMismatchChecks(builder, message, routeParameters, options);
        AppendCatalogTenantValidation(builder, message, "command");
        builder.AppendLine();
        builder.AppendLine("        var __hexalithRequest = new SubmitCommandRequest(");
        builder.AppendLine("            UniqueIdHelper.GenerateSortableUniqueStringId(),");
        builder.AppendLine("            __hexalithTenant,");
        builder.Append("            ").Append(message.FullyQualifiedTypeName).AppendLine(".Domain,");
        builder.AppendLine("            body.AggregateId,");
        builder.Append("            ").Append(message.FullyQualifiedTypeName).AppendLine(".CommandType,");
        builder.AppendLine("            JsonSerializer.SerializeToElement(body, JsonOptions));");
        builder.AppendLine();
        builder.AppendLine("        try");
        builder.AppendLine("        {");
        builder.AppendLine("            SubmitCommandResponse __hexalithResponse = await gateway");
        builder.AppendLine("                .SubmitCommandAsync(__hexalithRequest, cancellationToken)");
        builder.AppendLine("                .ConfigureAwait(false);");
        builder.AppendLine();
        builder.AppendLine("            Response.Headers[\"Retry-After\"] = \"1\";");
        // Status identity is the response MessageId alone, valid under the version hosting validation published
        // from the contract declaration. A correlation identifier never addresses a status resource.
        builder.AppendLine("            if (global::Hexalith.EventStore.Contracts.Routing.RouteCatalogGeneratedAction.TrySelectStatusMessageId(HttpContext.Items, __hexalithResponse.MessageId, out string? __hexalithStatusMessageId)");
        builder.AppendLine("                && statusLocationBuilder.TryBuild(__hexalithStatusMessageId, out string? __hexalithStatusLocation))");
        builder.AppendLine("            {");
        builder.AppendLine("                Response.Headers[\"Location\"] = __hexalithStatusLocation;");
        builder.AppendLine("            }");
        builder.AppendLine("            return Accepted(__hexalithResponse);");
        builder.AppendLine("        }");
        builder.AppendLine("        catch (EventStoreGatewayException ex)");
        builder.AppendLine("        {");
        builder.AppendLine("            return MapGatewayException(ex, includeCommandOnlyStatusCodes: true);");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
    }

    private static void AppendQueryAction(StringBuilder builder, RestApiOptions options, RestApiMessageDescriptor message)
    {
        RestApiRouteDescriptor route = GetRoute(message);
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters = GetEffectiveRouteParameters(options, route);
        ImmutableArray<RestApiBindablePropertyDescriptor> queryParameters = GetQueryStringProperties(message, routeParameters);
        string methodName = GetQueryMethodName(message);

        builder.AppendLine();
        AppendHttpAttribute(builder, route);
        builder.AppendLine("    [ProducesResponseType(StatusCodes.Status200OK)]");
        builder.AppendLine("    [ProducesResponseType(StatusCodes.Status304NotModified)]");
        AppendQueryProblemProducesResponseTypes(builder);
        builder.Append("    [global::Hexalith.EventStore.Contracts.Routing.RouteCatalogEndpoint(typeof(")
            .Append(message.FullyQualifiedTypeName).Append("), \"query\", TenantSource = global::Hexalith.EventStore.Contracts.Rest.RestTenantSource.")
            .Append(GetTenantSource(options, route)).AppendLine(")]");
        builder.Append("    public async Task<IActionResult> ").Append(methodName).AppendLine("(");
        bool hasEarlierParameter = AppendRouteParameters(builder, message, routeParameters, trailingComma: routeParameters.Length > 0 || queryParameters.Length > 0);
        AppendQueryParameters(builder, queryParameters, hasEarlierParameter);
        builder.AppendLine("        [FromHeader(Name = \"If-None-Match\")] string? ifNoneMatch,");
        builder.AppendLine("        CancellationToken cancellationToken)");
        builder.AppendLine("    {");
        AppendTenantResolution(builder, options, route, routeParameters);
        AppendQueryPayload(builder, queryParameters);
        AppendQueryRouteValues(builder, message, routeParameters, RequiresRouteTenant(options, route));
        AppendCatalogTenantValidation(builder, message, "query");
        builder.AppendLine();
        builder.AppendLine("        var __hexalithRequest = new SubmitQueryRequest(");
        builder.AppendLine("            __hexalithTenant,");
        builder.Append("            ").Append(message.FullyQualifiedTypeName).AppendLine(".Domain,");
        builder.AppendLine("            __hexalithAggregateId,");
        builder.Append("            ").Append(message.FullyQualifiedTypeName).AppendLine(".QueryType,");
        builder.Append("            ").Append(message.FullyQualifiedTypeName).AppendLine(".ProjectionType,");
        builder.AppendLine("            __hexalithPayload,");
        builder.AppendLine("            __hexalithEntityId);");
        builder.AppendLine();
        builder.AppendLine("        string? __hexalithIfNoneMatch = ResolveIfNoneMatch(ifNoneMatch);");
        builder.AppendLine();
        builder.AppendLine("        try");
        builder.AppendLine("        {");
        builder.AppendLine("            EventStoreQueryResult __hexalithResult = await gateway");
        builder.AppendLine("                .SubmitQueryAsync(__hexalithRequest, __hexalithIfNoneMatch, cancellationToken)");
        builder.AppendLine("                .ConfigureAwait(false);");
        builder.AppendLine();
        builder.AppendLine("            QueryResponseProvenance __hexalithProvenance = __hexalithResult.Metadata?.Provenance ?? QueryResponseProvenance.Unknown;");
        builder.AppendLine("            bool __hexalithProjectionBacked = __hexalithProvenance == QueryResponseProvenance.ProjectionBacked;");
        builder.AppendLine("            if (__hexalithResult.IsNotModified && !__hexalithProjectionBacked)");
        builder.AppendLine("            {");
        builder.AppendLine("                return CreateProblem(StatusCodes.Status502BadGateway, \"Bad Gateway\", \"Not-modified query response requires projection-backed provenance.\");");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            string? __hexalithETag = __hexalithProjectionBacked");
        builder.AppendLine("                ? __hexalithResult.ETag ?? __hexalithResult.Metadata?.ETag");
        builder.AppendLine("                : null;");
        builder.AppendLine("            bool __hexalithHasStrongETag = false;");
        builder.AppendLine("            if (!string.IsNullOrWhiteSpace(__hexalithETag))");
        builder.AppendLine("            {");
        builder.AppendLine("                if (TryFormatStrongETag(__hexalithETag, out string? __hexalithBoundedETag))");
        builder.AppendLine("                {");
        builder.AppendLine("                    Response.Headers[\"ETag\"] = __hexalithBoundedETag;");
        builder.AppendLine("                    __hexalithHasStrongETag = true;");
        builder.AppendLine("                }");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            if (__hexalithResult.IsNotModified && !__hexalithHasStrongETag)");
        builder.AppendLine("            {");
        builder.AppendLine("                return CreateProblem(StatusCodes.Status502BadGateway, \"Bad Gateway\", \"Not-modified query response requires a strong ETag.\");");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            AppendQueryMetadataHeaders(__hexalithResult.Metadata);");
        builder.AppendLine();
        builder.AppendLine("            if (__hexalithResult.IsNotModified)");
        builder.AppendLine("            {");
        builder.AppendLine("                return StatusCode(StatusCodes.Status304NotModified);");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            return Ok(__hexalithResult.Payload);");
        builder.AppendLine("        }");
        builder.AppendLine("        catch (EventStoreGatewayException ex)");
        builder.AppendLine("        {");
        builder.AppendLine("            return MapGatewayException(ex, includeCommandOnlyStatusCodes: false);");
        builder.AppendLine("        }");
        builder.AppendLine("        catch (ArgumentException)");
        builder.AppendLine("        {");
        builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"The query arguments are invalid.\");");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
    }

    private static void AppendCommandProblemProducesResponseTypes(StringBuilder builder)
    {
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, \"application/problem+json\")]");
    }

    private static void AppendQueryProblemProducesResponseTypes(StringBuilder builder)
    {
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented, \"application/problem+json\")]");
        builder.AppendLine("    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, \"application/problem+json\")]");
    }

    private static void AppendHelpers(StringBuilder builder, RestApiOptions options)
    {
        builder.AppendLine();
        builder.AppendLine("    private ActionResult<string> ResolveTenant(string? tenant, string? tenantId, string tenantSource)");
        builder.AppendLine("    {");
        builder.AppendLine("        bool hasTenantHeader = Request.Headers.TryGetValue(\"X-Hexalith-Tenant\", out var tenantHeader);");
        builder.AppendLine("        bool hasScopeHeader = Request.Headers.TryGetValue(\"X-Hexalith-Scope\", out var scopeHeader);");
        builder.AppendLine("        if (hasTenantHeader && hasScopeHeader)");
        builder.AppendLine("        {");
        builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"Tenant and platform scopes cannot be combined.\");");
        builder.AppendLine("        }");
        builder.AppendLine("        if (string.Equals(tenantSource, \"System\", StringComparison.Ordinal))");
        builder.AppendLine("        {");
        builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"A public system tenant is not supported.\");");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (string.Equals(tenantSource, \"Platform\", StringComparison.Ordinal))");
        builder.AppendLine("        {");
        builder.AppendLine("            if (hasTenantHeader || !hasScopeHeader || scopeHeader.Count != 1");
        builder.AppendLine("                || !global::Hexalith.EventStore.Contracts.Identity.TenantCanonicalizer.IsPlatformScope(scopeHeader[0]))");
        builder.AppendLine("            {");
        builder.AppendLine("                return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"An explicit canonical platform scope is required.\");");
        builder.AppendLine("            }");
        builder.AppendLine("            return scopeHeader[0]!;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        string? requestedTenant;");
        builder.AppendLine("        if (string.Equals(tenantSource, \"Route\", StringComparison.Ordinal))");
        builder.AppendLine("        {");
        builder.AppendLine("            if (hasTenantHeader || hasScopeHeader || tenant is not null && tenantId is not null)");
        builder.AppendLine("            {");
        builder.AppendLine("                return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"Duplicate or mixed tenant scopes are not allowed.\");");
        builder.AppendLine("            }");
        builder.AppendLine("            requestedTenant = tenant ?? tenantId;");
        builder.AppendLine("        }");
        builder.AppendLine("        else");
        builder.AppendLine("        {");
        builder.AppendLine("            if (hasScopeHeader || !hasTenantHeader || tenantHeader.Count != 1)");
        builder.AppendLine("            {");
        builder.AppendLine("                return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"An explicit tenant header is required.\");");
        builder.AppendLine("            }");
        builder.AppendLine("            requestedTenant = tenantHeader[0];");
        builder.AppendLine("        }");
        builder.AppendLine("        if (!global::Hexalith.EventStore.Contracts.Identity.TenantCanonicalizer.TryCanonicalize(requestedTenant, out string canonicalTenant))");
        builder.AppendLine("        {");
        builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"The tenant is invalid or reserved.\");");
        builder.AppendLine("        }");
        builder.AppendLine("        if (User.Identity?.IsAuthenticated != true || !global::Hexalith.EventStore.Contracts.Identity.TenantCanonicalizer.TryCanonicalizeGrants(");
        builder.AppendLine("            User.FindAll(\"eventstore:tenant\").Select(static claim => claim.Value), out var grants)");
        builder.AppendLine("            || !grants.Contains(canonicalTenant) && (!HttpContext.Items.TryGetValue(global::Hexalith.EventStore.Contracts.Routing.RouteCatalogGeneratedAction.RunReadTargetKey, out var runTarget) || runTarget as string != canonicalTenant))");
        builder.AppendLine("        {");
        builder.AppendLine("            return CreateProblem(StatusCodes.Status403Forbidden, \"Forbidden\", \"The tenant is not authorized.\");");
        builder.AppendLine("        }");
        builder.AppendLine("        return canonicalTenant;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private string? ResolveIfNoneMatch(string? ifNoneMatch)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (HttpContext?.Request?.Headers.TryGetValue(HeaderNames.IfNoneMatch, out var rawHeaders) == true");
        builder.AppendLine("            && rawHeaders.Count > 0)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (rawHeaders.Count == 1)");
        builder.AppendLine("            {");
        builder.AppendLine("                string? singleHeader = rawHeaders[0];");
        builder.AppendLine("                return string.IsNullOrWhiteSpace(singleHeader) ? null : singleHeader;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            var validators = new List<string>();");
        builder.AppendLine("            foreach (string? field in rawHeaders)");
        builder.AppendLine("            {");
        builder.AppendLine("                if (string.IsNullOrEmpty(field) || !TryAppendStrongIfNoneMatchValidators(field, validators))");
        builder.AppendLine("                {");
        builder.AppendLine("                    return null;");
        builder.AppendLine("                }");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            return validators.Count > 0 ? string.Join(\", \", validators) : null;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return string.IsNullOrWhiteSpace(ifNoneMatch) ? null : ifNoneMatch;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool TryAppendStrongIfNoneMatchValidators(string ifNoneMatchField, List<string> validators)");
        builder.AppendLine("    {");
        builder.AppendLine("        ReadOnlySpan<char> header = ifNoneMatchField.AsSpan();");
        builder.AppendLine("        int start = 0;");
        builder.AppendLine("        bool inQuotes = false;");
        builder.AppendLine("        for (int i = 0; i <= header.Length; i++)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (i < header.Length)");
        builder.AppendLine("            {");
        builder.AppendLine("                if (header[i] == '\"')");
        builder.AppendLine("                {");
        builder.AppendLine("                    inQuotes = !inQuotes;");
        builder.AppendLine("                }");
        builder.AppendLine();
        builder.AppendLine("                if (header[i] != ',' || inQuotes)");
        builder.AppendLine("                {");
        builder.AppendLine("                    continue;");
        builder.AppendLine("                }");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            ReadOnlySpan<char> candidate = TrimHttpOptionalWhitespace(header.Slice(start, i - start));");
        builder.AppendLine("            if (validators.Count == MaxIfNoneMatchValues || candidate.Length < 3 || inQuotes)");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            if (candidate[0] != '\"' || candidate[candidate.Length - 1] != '\"')");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            ReadOnlySpan<char> opaqueTag = candidate.Slice(1, candidate.Length - 2);");
        builder.AppendLine("            if (!IsStrongETagOpaqueTag(opaqueTag))");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            validators.Add(candidate.ToString());");
        builder.AppendLine("            start = i + 1;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return true;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static ReadOnlySpan<char> TrimHttpOptionalWhitespace(ReadOnlySpan<char> value)");
        builder.AppendLine("    {");
        builder.AppendLine("        int start = 0;");
        builder.AppendLine("        int end = value.Length - 1;");
        builder.AppendLine("        while (start <= end && (value[start] == ' ' || value[start] == '\\t'))");
        builder.AppendLine("        {");
        builder.AppendLine("            start++;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        while (end >= start && (value[end] == ' ' || value[end] == '\\t'))");
        builder.AppendLine("        {");
        builder.AppendLine("            end--;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return value.Slice(start, end - start + 1);");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool IsStrongETagOpaqueTag(ReadOnlySpan<char> opaqueTag)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (opaqueTag.Length == 0");
        builder.AppendLine("            || opaqueTag.Length > MaxHeaderValueLength");
        builder.AppendLine("            || (opaqueTag.Length == 1 && opaqueTag[0] == '*'))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        foreach (char character in opaqueTag)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (character != '!' && (character < '#' || character > '~'))");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return true;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private void AppendQueryMetadataHeaders(QueryResponseMetadata? metadata)");
        builder.AppendLine("    {");
        builder.AppendLine("        Response.Headers.Remove(ProjectionLifecyclePolicy.HeaderName);");
        builder.AppendLine("        QueryResponseProvenance provenance = metadata?.Provenance ?? QueryResponseProvenance.Unknown;");
        builder.AppendLine("        Response.Headers[QueryResponseProvenancePolicy.HeaderName] = QueryResponseProvenancePolicy.Format(provenance);");
        builder.AppendLine();
        builder.AppendLine("        if (metadata is null)");
        builder.AppendLine("        {");
        builder.AppendLine("            return;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (provenance == QueryResponseProvenance.ProjectionBacked");
        builder.AppendLine("            && TryGetBoundedHeaderValue(metadata.ProjectionVersion, out string? projectionVersion))");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Projection-Version\"] = projectionVersion;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        ProjectionLifecycleState lifecycle = ProjectionLifecyclePolicy.Normalize(metadata.Lifecycle, provenance);");
        builder.AppendLine("        bool? isStale = ProjectionLifecyclePolicy.ProjectIsStale(lifecycle, metadata.IsStale);");
        builder.AppendLine("        bool? isDegraded = ProjectionLifecyclePolicy.ProjectIsDegraded(lifecycle, metadata.IsDegraded);");
        builder.AppendLine("        if (lifecycle != ProjectionLifecycleState.Unknown)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[ProjectionLifecyclePolicy.HeaderName] = GetCanonicalProjectionLifecycleName(lifecycle);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (provenance == QueryResponseProvenance.ProjectionBacked && metadata.ServedAt is not null)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Served-At\"] = metadata.ServedAt.Value.ToString(\"O\", CultureInfo.InvariantCulture);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (provenance == QueryResponseProvenance.ProjectionBacked && isStale is not null)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Is-Stale\"] = isStale.Value ? \"true\" : \"false\";");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (provenance == QueryResponseProvenance.ProjectionBacked && isDegraded is not null)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Is-Degraded\"] = isDegraded.Value ? \"true\" : \"false\";");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (TryFormatWarningCodes(metadata.WarningCodes, out string? warningCodes))");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Warning-Codes\"] = warningCodes;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        QueryPagingMetadata? paging = metadata.Paging;");
        builder.AppendLine("        if (paging is null)");
        builder.AppendLine("        {");
        builder.AppendLine("            return;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (paging.PageSize > 0 && paging.PageSize <= QueryPolicyLimits.MaxPageSize)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Page-Size\"] = paging.PageSize.ToString(CultureInfo.InvariantCulture);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (paging.Offset.HasValue && paging.Offset.Value >= 0)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Page-Offset\"] = paging.Offset.Value.ToString(CultureInfo.InvariantCulture);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (paging.TotalCount.HasValue && paging.TotalCount.Value >= 0)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Page-Total-Count\"] = paging.TotalCount.Value.ToString(CultureInfo.InvariantCulture);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (paging.HasMore is not null)");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Page-Has-More\"] = paging.HasMore.Value ? \"true\" : \"false\";");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (TryGetBoundedHeaderValue(paging.NextCursor, out string? nextCursor))");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"X-Hexalith-Next-Cursor\"] = nextCursor;");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static string GetCanonicalProjectionLifecycleName(ProjectionLifecycleState lifecycle)");
        builder.AppendLine("        => lifecycle switch");
        builder.AppendLine("        {");
        builder.AppendLine("            ProjectionLifecycleState.Current => nameof(ProjectionLifecycleState.Current),");
        builder.AppendLine("            ProjectionLifecycleState.Stale => nameof(ProjectionLifecycleState.Stale),");
        builder.AppendLine("            ProjectionLifecycleState.Rebuilding => nameof(ProjectionLifecycleState.Rebuilding),");
        builder.AppendLine("            ProjectionLifecycleState.Degraded => nameof(ProjectionLifecycleState.Degraded),");
        builder.AppendLine("            ProjectionLifecycleState.Unavailable => nameof(ProjectionLifecycleState.Unavailable),");
        builder.AppendLine("            ProjectionLifecycleState.LocalOnly => nameof(ProjectionLifecycleState.LocalOnly),");
        builder.AppendLine("            _ => nameof(ProjectionLifecycleState.Unknown),");
        builder.AppendLine("        };");
        builder.AppendLine();
        builder.AppendLine("    private static bool TryFormatWarningCodes(IReadOnlyList<string>? warningCodes, out string? headerValue)");
        builder.AppendLine("    {");
        builder.AppendLine("        headerValue = null;");
        builder.AppendLine("        if (warningCodes is null || warningCodes.Count == 0 || warningCodes.Count > MaxWarningCodeCount)");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        var boundedCodes = new List<string>(warningCodes.Count);");
        builder.AppendLine("        foreach (string warningCode in warningCodes)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (!TryGetBoundedHeaderValue(warningCode, out string? boundedCode))");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            if (!IsWarningCodeToken(boundedCode))");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            boundedCodes.Add(boundedCode);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        string value = string.Join(\",\", boundedCodes);");
        builder.AppendLine("        if (value.Length > MaxHeaderValueLength)");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        headerValue = value;");
        builder.AppendLine("        return true;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool TryGetBoundedHeaderValue(string? value, [NotNullWhen(true)] out string? headerValue)");
        builder.AppendLine("    {");
        builder.AppendLine("        headerValue = null;");
        builder.AppendLine("        if (string.IsNullOrWhiteSpace(value))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (value.Length == 0 || value.Length > MaxHeaderValueLength)");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (ContainsHeaderControlCharacter(value))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        headerValue = value;");
        builder.AppendLine("        return true;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool IsWarningCodeToken(string value)");
        builder.AppendLine("    {");
        builder.AppendLine("        foreach (char character in value)");
        builder.AppendLine("        {");
        builder.AppendLine("            bool isAsciiLetter = character is >= 'A' and <= 'Z' or >= 'a' and <= 'z';");
        builder.AppendLine("            bool isAsciiDigit = character is >= '0' and <= '9';");
        builder.AppendLine("            if (!isAsciiLetter && !isAsciiDigit && character != '-' && character != '_' && character != '.')");
        builder.AppendLine("            {");
        builder.AppendLine("                return false;");
        builder.AppendLine("            }");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return true;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool ContainsHeaderControlCharacter(string value)");
        builder.AppendLine("    {");
        builder.AppendLine("        foreach (char character in value)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (char.IsControl(character))");
        builder.AppendLine("            {");
        builder.AppendLine("                return true;");
        builder.AppendLine("            }");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return false;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private ObjectResult MapGatewayException(EventStoreGatewayException exception, bool includeCommandOnlyStatusCodes)");
        builder.AppendLine("    {");
        builder.AppendLine("        int statusCode = NormalizeGatewayExceptionStatusCode(exception.StatusCode, includeCommandOnlyStatusCodes);");
        builder.AppendLine("        if (IsRetryableGatewayStatusCode(statusCode) && TryGetSafeRetryAfterHeaderValue(exception.RetryAfter, out string? retryAfter))");
        builder.AppendLine("        {");
        builder.AppendLine("            Response.Headers[\"Retry-After\"] = retryAfter;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        string? expectedCorrectiveAction = null;");
        builder.AppendLine("        if (includeCommandOnlyStatusCodes");
        builder.AppendLine("            && statusCode is (StatusCodes.Status404NotFound or StatusCodes.Status409Conflict or StatusCodes.Status422UnprocessableEntity)");
        builder.AppendLine("            && TryGetBoundedHeaderValue(exception.Type, out string? rejectionProblemType)");
        builder.AppendLine("            && TryGetBoundedHeaderValue(exception.ReasonCode, out string? rejectionReason)");
        builder.AppendLine("            && DomainRejectionProblemDetails.IsCanonicalReasonCode(rejectionReason)");
        builder.AppendLine("            && string.Equals(rejectionProblemType, DomainRejectionProblemDetails.TypeUri + \"/\" + rejectionReason, StringComparison.Ordinal))");
        builder.AppendLine("        {");
        builder.AppendLine("            expectedCorrectiveAction = DomainRejectionProblemDetails.GetCorrectiveAction(statusCode, rejectionReason);");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        var problem = new ProblemDetails");
        builder.AppendLine("        {");
        builder.AppendLine("            Status = statusCode,");
        builder.AppendLine("            Title = GetSafeProblemDisplayText(exception.Title) ?? \"Gateway Error\",");
        builder.AppendLine("            Type = expectedCorrectiveAction is not null ? exception.Type : GetSafeProblemDisplayText(exception.Type) ?? \"about:blank\",");
        builder.AppendLine("            Detail = GetSafeProblemDisplayText(exception.Detail),");
        builder.AppendLine("        };");
        builder.AppendLine();
        builder.AppendLine("        AddSafeProblemTokenExtension(problem, \"correlationId\", exception.CorrelationId);");
        builder.AppendLine("        AddSafeProblemTokenExtension(problem, \"tenantId\", exception.TenantId);");
        builder.AppendLine("        AddSafeProblemTokenExtension(problem, \"reason\", exception.Reason);");
        builder.AppendLine("        AddSafeProblemTokenExtension(problem, \"reasonCode\", exception.ReasonCode);");
        builder.AppendLine();
        builder.AppendLine("        if (expectedCorrectiveAction is not null)");
        builder.AppendLine("        {");
        builder.AppendLine("            AppendDomainRejectionExtensions(problem, exception.Extensions, expectedCorrectiveAction);");
        builder.AppendLine("        }");
        builder.AppendLine();
            builder.AppendLine("        IReadOnlyDictionary<string, string> __hexalithSafeErrors = FilterSafeErrors(exception.Errors);");
            builder.AppendLine("        if (__hexalithSafeErrors.Count > 0)");
            builder.AppendLine("        {");
            builder.AppendLine("            problem.Extensions[\"errors\"] = __hexalithSafeErrors;");
            builder.AppendLine("        }");
            builder.AppendLine();
            builder.AppendLine("        return new ObjectResult(problem)");
            builder.AppendLine("        {");
        builder.AppendLine("            StatusCode = problem.Status,");
        builder.AppendLine("            ContentTypes = { \"application/problem+json\" },");
        builder.AppendLine("        };");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static void AppendDomainRejectionExtensions(");
        builder.AppendLine("        ProblemDetails problem, IReadOnlyDictionary<string, JsonElement> extensions, string expectedCorrectiveAction)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (extensions.TryGetValue(GatewayProblemDetailsExtensions.RejectionType, out JsonElement type)");
        builder.AppendLine("            && type.ValueKind == JsonValueKind.String");
        builder.AppendLine("            && TryGetBoundedHeaderValue(type.GetString(), out string? rejectionType)");
        builder.AppendLine("            && rejectionType.All(static character => char.IsLetterOrDigit(character) || character is '.' or '_' or '+' or '-' or '`'))");
        builder.AppendLine("        {");
        builder.AppendLine("            problem.Extensions[GatewayProblemDetailsExtensions.RejectionType] = rejectionType;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (extensions.TryGetValue(GatewayProblemDetailsExtensions.CorrectiveAction, out JsonElement action)");
        builder.AppendLine("            && action.ValueKind == JsonValueKind.String");
        builder.AppendLine("            && string.Equals(action.GetString(), expectedCorrectiveAction, StringComparison.Ordinal))");
        builder.AppendLine("        {");
        builder.AppendLine("            problem.Extensions[GatewayProblemDetailsExtensions.CorrectiveAction] = expectedCorrectiveAction;");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static ObjectResult CreateProblem(int statusCode, string title, string detail)");
        builder.AppendLine("    {");
        builder.AppendLine("        var problem = new ProblemDetails");
        builder.AppendLine("        {");
        builder.AppendLine("            Status = statusCode,");
        builder.AppendLine("            Title = title,");
        builder.AppendLine("            Type = \"about:blank\",");
        builder.AppendLine("            Detail = detail,");
        builder.AppendLine("        };");
        builder.AppendLine();
        builder.AppendLine("        return new ObjectResult(problem)");
        builder.AppendLine("        {");
        builder.AppendLine("            StatusCode = statusCode,");
        builder.AppendLine("            ContentTypes = { \"application/problem+json\" },");
        builder.AppendLine("        };");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static void AddSafeProblemTokenExtension(ProblemDetails problem, string key, string? value)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (TryGetBoundedHeaderValue(value, out string? token) && IsWarningCodeToken(token))");
        builder.AppendLine("        {");
        builder.AppendLine("            problem.Extensions[key] = token;");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static string? GetSafeProblemDisplayText(string? value)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (string.IsNullOrWhiteSpace(value)");
        builder.AppendLine("            || value.Length > MaxHeaderValueLength");
        builder.AppendLine("            || ContainsHeaderControlCharacter(value))");
        builder.AppendLine("        {");
        builder.AppendLine("            return null;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return value.IndexOf(\"authorization\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"bear\" + \"er\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"cursor\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"etag\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"jwt\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"password\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"payload\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"secret\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"stack\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"token\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"trace\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            ? value");
        builder.AppendLine("            : null;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static IReadOnlyDictionary<string, string> FilterSafeErrors(IReadOnlyDictionary<string, string> errors)");
        builder.AppendLine("    {");
        builder.AppendLine("        var safeErrors = new Dictionary<string, string>(StringComparer.Ordinal);");
        builder.AppendLine("        foreach (KeyValuePair<string, string> error in errors)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (safeErrors.Count >= MaxProblemErrorCount)");
        builder.AppendLine("            {");
        builder.AppendLine("                break;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            if (IsSupportSafeProblemText(error.Key) && IsSupportSafeProblemText(error.Value))");
        builder.AppendLine("            {");
        builder.AppendLine("                safeErrors[error.Key] = error.Value;");
        builder.AppendLine("            }");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return safeErrors;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool IsSupportSafeProblemText(string? value)");
        builder.AppendLine("    {");
        builder.AppendLine("        if (string.IsNullOrWhiteSpace(value)");
        builder.AppendLine("            || value.Length > MaxHeaderValueLength");
        builder.AppendLine("            || ContainsHeaderControlCharacter(value))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return value.IndexOf(\"authorization\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"bear\" + \"er\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"cursor\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"etag\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"jwt\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"password\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"payload\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"secret\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"stack\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"token\", StringComparison.OrdinalIgnoreCase) < 0");
        builder.AppendLine("            && value.IndexOf(\"trace\", StringComparison.OrdinalIgnoreCase) < 0;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool TryFormatStrongETag(string etag, [NotNullWhen(true)] out string? headerValue)");
        builder.AppendLine("    {");
        builder.AppendLine("        headerValue = null;");
        builder.AppendLine("        if (!string.Equals(etag, etag.Trim(), StringComparison.Ordinal))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        string value = etag.Trim();");
        builder.AppendLine("        if (!TryGetBoundedHeaderValue(value, out string? boundedValue))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (ContainsWhitespace(boundedValue))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        string candidate = boundedValue.Length >= 2 && boundedValue[0] == '\"' && boundedValue[boundedValue.Length - 1] == '\"'");
        builder.AppendLine("            ? boundedValue");
        builder.AppendLine("            : \"\\\"\" + boundedValue + \"\\\"\";");
        builder.AppendLine("        if (!EntityTagHeaderValue.TryParse(candidate, out EntityTagHeaderValue? parsed) || parsed.IsWeak)");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        headerValue = parsed.ToString();");
        builder.AppendLine("        return true;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool ContainsWhitespace(string value)");
        builder.AppendLine("    {");
        builder.AppendLine("        foreach (char character in value)");
        builder.AppendLine("        {");
        builder.AppendLine("            if (char.IsWhiteSpace(character))");
        builder.AppendLine("            {");
        builder.AppendLine("                return true;");
        builder.AppendLine("            }");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return false;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool TryGetSafeRetryAfterHeaderValue(string? value, [NotNullWhen(true)] out string? headerValue)");
        builder.AppendLine("    {");
        builder.AppendLine("        headerValue = null;");
        builder.AppendLine("        if (!TryGetBoundedHeaderValue(value, out string? boundedValue))");
        builder.AppendLine("        {");
        builder.AppendLine("            return false;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (long.TryParse(boundedValue, NumberStyles.None, CultureInfo.InvariantCulture, out long delaySeconds) && delaySeconds is >= 0 and <= MaxRetryAfterSeconds)");
        builder.AppendLine("        {");
        builder.AppendLine("            headerValue = delaySeconds.ToString(CultureInfo.InvariantCulture);");
        builder.AppendLine("            return true;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        if (DateTimeOffset.TryParseExact(boundedValue, \"r\", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset retryDate))");
        builder.AppendLine("        {");
        builder.AppendLine("            headerValue = retryDate.ToUniversalTime().ToString(\"r\", CultureInfo.InvariantCulture);");
        builder.AppendLine("            return true;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        return false;");
        builder.AppendLine("    }");
        builder.AppendLine();
        builder.AppendLine("    private static bool IsRetryableGatewayStatusCode(int statusCode)");
        builder.AppendLine("        => statusCode is StatusCodes.Status409Conflict");
        builder.AppendLine("            or StatusCodes.Status429TooManyRequests");
        builder.AppendLine("            or StatusCodes.Status500InternalServerError");
        builder.AppendLine("            or StatusCodes.Status502BadGateway");
        builder.AppendLine("            or StatusCodes.Status503ServiceUnavailable;");
        builder.AppendLine();
        builder.AppendLine("    private static int NormalizeGatewayExceptionStatusCode(int statusCode, bool includeCommandOnlyStatusCodes)");
        builder.AppendLine("        => statusCode is StatusCodes.Status400BadRequest");
        builder.AppendLine("            or StatusCodes.Status401Unauthorized");
        builder.AppendLine("            or StatusCodes.Status403Forbidden");
        builder.AppendLine("            or StatusCodes.Status404NotFound");
        builder.AppendLine("            or StatusCodes.Status429TooManyRequests");
        builder.AppendLine("            or StatusCodes.Status500InternalServerError");
        builder.AppendLine("            or StatusCodes.Status501NotImplemented");
        builder.AppendLine("            or StatusCodes.Status502BadGateway");
        builder.AppendLine("            or StatusCodes.Status503ServiceUnavailable");
        builder.AppendLine("            || (includeCommandOnlyStatusCodes && statusCode is StatusCodes.Status409Conflict or StatusCodes.Status422UnprocessableEntity)");
        builder.AppendLine("                ? statusCode");
        builder.AppendLine("                : StatusCodes.Status502BadGateway;");
    }

    private static bool AppendRouteParameters(
        StringBuilder builder,
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        bool trailingComma)
    {
        for (int i = 0; i < routeParameters.Length; i++)
        {
            RestApiRouteParameterDescriptor parameter = routeParameters[i];
            bool appendComma = trailingComma || i < routeParameters.Length - 1;
            builder.Append("        [FromRoute(Name = ").Append(Literal(parameter.Name)).Append(")] ")
                .Append("string ").Append(parameter.Identifier);
            builder.AppendLine(appendComma ? "," : string.Empty);
        }

        return routeParameters.Length > 0;
    }

    private static void AppendQueryParameters(
        StringBuilder builder,
        ImmutableArray<RestApiBindablePropertyDescriptor> queryParameters,
        bool hasEarlierParameter)
    {
        for (int i = 0; i < queryParameters.Length; i++)
        {
            RestApiBindablePropertyDescriptor parameter = queryParameters[i];
            string identifier = RestApiNameSanitizer.ToIdentifier(parameter.Name, parameter.Name, camelCase: true);
            builder.Append("        [FromQuery(Name = ").Append(Literal(parameter.JsonName)).Append(")] ")
                .Append(parameter.TypeName).Append(' ').Append(identifier).AppendLine(",");
            hasEarlierParameter = true;
        }
    }

    private static void AppendTenantResolution(
        StringBuilder builder,
        RestApiOptions options,
        RestApiRouteDescriptor route,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters)
    {
        string tenantArgument = FindRouteParameterIdentifier(routeParameters, "tenant") ?? "null";
        string tenantIdArgument = FindRouteParameterIdentifier(routeParameters, "tenantId") ?? "null";
        builder.AppendLine();
        builder.Append("        ActionResult<string> __hexalithTenantResult = ResolveTenant(")
            .Append(RequiresRouteTenant(options, route) ? tenantArgument : "null")
            .Append(", ")
            .Append(RequiresRouteTenant(options, route) ? tenantIdArgument : "null")
            .Append(", ").Append(Literal(GetTenantSource(options, route))).AppendLine(");");
        builder.AppendLine("        if (__hexalithTenantResult.Result is not null)");
        builder.AppendLine("        {");
        builder.AppendLine("            return __hexalithTenantResult.Result;");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        string __hexalithTenant = __hexalithTenantResult.Value!;");
    }

    private static void AppendCatalogTenantValidation(StringBuilder builder, RestApiMessageDescriptor message, string kind)
    {
        builder.AppendLine();
        builder.Append("        if (!global::Hexalith.EventStore.Contracts.Routing.RouteCatalogGeneratedAction.ValidateTenant(HttpContext.Items, typeof(")
            .Append(message.FullyQualifiedTypeName).Append("), ").Append(Literal(kind)).AppendLine(", __hexalithTenant))");
        builder.AppendLine("        {");
        builder.AppendLine("            return StatusCode(StatusCodes.Status503ServiceUnavailable);");
        builder.AppendLine("        }");
    }

    private static void AppendCommandRouteMismatchChecks(
        StringBuilder builder,
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        RestApiOptions options)
    {
        // Under Route tenant source the {tenant}/{tenantId} segment is the partition tenant and is
        // validated by ResolveTenant, so it is excluded from body reconciliation here. Under any
        // non-Route source (e.g. System) the tenant-named segment is a plain domain identifier —
        // typically the tenant aggregate id — and MUST be reconciled with the command body; otherwise
        // a route/body id mismatch such as POST /api/tenants/acme/disable {"tenantId":"other"} would
        // silently dispatch against the body id. AC2 requires a 400 problem detail on such a mismatch.
        ImmutableArray<RestApiRouteParameterDescriptor> reconciledParameters =
            GetCommandBodyRouteParameters(options, GetRoute(message), routeParameters);
        foreach (RestApiRouteParameterDescriptor parameter in reconciledParameters)
        {
            string routeValue = "Convert.ToString(" + parameter.Identifier + ", CultureInfo.InvariantCulture)";
            if (string.Equals(parameter.Name, "aggregateId", StringComparison.OrdinalIgnoreCase))
            {
                builder.AppendLine();
                builder.Append("        if (!string.Equals(").Append(routeValue)
                    .AppendLine(", body.AggregateId, StringComparison.Ordinal))");
                builder.AppendLine("        {");
                builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"Route aggregate id does not match the command body.\");");
                builder.AppendLine("        }");
                continue;
            }

            if (TryFindProperty(message, parameter.Name, out RestApiBindablePropertyDescriptor property))
            {
                builder.AppendLine();
                builder.Append("        if (!string.Equals(").Append(routeValue)
                    .Append(", Convert.ToString(body.").Append(RestApiNameSanitizer.EscapeIdentifier(property.Name))
                    .AppendLine(", CultureInfo.InvariantCulture), StringComparison.Ordinal))");
                builder.AppendLine("        {");
                builder.Append("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", ")
                    .Append(Literal("Route value '" + parameter.Name + "' does not match the command body."))
                    .AppendLine(");");
                builder.AppendLine("        }");
                continue;
            }

            if (reconciledParameters.Length == 1)
            {
                builder.AppendLine();
                builder.Append("        if (!string.Equals(").Append(routeValue)
                    .AppendLine(", body.AggregateId, StringComparison.Ordinal))");
                builder.AppendLine("        {");
                builder.AppendLine("            return CreateProblem(StatusCodes.Status400BadRequest, \"Bad Request\", \"Route aggregate id does not match the command body.\");");
                builder.AppendLine("        }");
            }
        }
    }

    private static void AppendQueryPayload(StringBuilder builder, ImmutableArray<RestApiBindablePropertyDescriptor> queryParameters)
    {
        builder.AppendLine();
        builder.AppendLine("        JsonElement? __hexalithPayload = null;");
        if (queryParameters.Length == 0)
        {
            return;
        }

        builder.AppendLine("        var __hexalithPayloadValues = new Dictionary<string, object?>(StringComparer.Ordinal)");
        builder.AppendLine("        {");
        foreach (RestApiBindablePropertyDescriptor parameter in queryParameters)
        {
            string identifier = RestApiNameSanitizer.ToIdentifier(parameter.Name, parameter.Name, camelCase: true);
            builder.Append("            [").Append(Literal(parameter.JsonName)).Append("] = ").Append(identifier).AppendLine(",");
        }

        builder.AppendLine("        };");
        builder.AppendLine("        __hexalithPayload = JsonSerializer.SerializeToElement(__hexalithPayloadValues, JsonOptions);");
    }

    private static void AppendQueryRouteValues(
        StringBuilder builder,
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        bool usesRouteTenant)
    {
        string aggregateExpression;
        string entityExpression;
        if (message.QueryBinding.HasValue)
        {
            RestApiQueryBindingDescriptor binding = message.QueryBinding.Value;
            aggregateExpression = GetQueryBindingExpression(
                binding.AggregateSource,
                binding.AggregateValue,
                routeParameters,
                usesRouteTenant,
                Literal("index"));
            entityExpression = string.Equals(binding.EntitySource, "None", StringComparison.Ordinal)
                ? "null"
                : GetQueryBindingExpression(
                    binding.EntitySource,
                    binding.EntityValue ?? string.Empty,
                    routeParameters,
                    usesRouteTenant,
                    "null");
        }
        else
        {
            ImmutableArray<RestApiRouteParameterDescriptor> nonTenantParameters = GetNonTenantParameters(routeParameters);
            RestApiRouteParameterDescriptor? aggregateParameter = GetAggregateParameter(nonTenantParameters);
            RestApiRouteParameterDescriptor? entityParameter = GetEntityParameter(nonTenantParameters, aggregateParameter);
            aggregateExpression = aggregateParameter.HasValue
                ? ToStringExpression(aggregateParameter.Value.Identifier, Literal("index"))
                : Literal("index");
            entityExpression = entityParameter.HasValue
                ? ToStringExpression(entityParameter.Value.Identifier, "null")
                : "null";
        }

        builder.AppendLine();
        builder.Append("        string __hexalithAggregateId = ").Append(aggregateExpression).AppendLine(";");
        builder.Append("        string? __hexalithEntityId = ").Append(entityExpression).AppendLine(";");
    }

    private static void AppendHttpAttribute(StringBuilder builder, RestApiRouteDescriptor route)
    {
        if (!TryGetHttpAttributeName(route.Verb, out string httpAttributeName))
        {
            throw new InvalidOperationException("Unsupported REST verb '" + route.Verb + "'.");
        }

        builder.Append("    [").Append(httpAttributeName).Append('(')
            .Append(Literal(route.Template)).AppendLine(")]");
    }

    private static RestApiRouteDescriptor GetRoute(RestApiMessageDescriptor message)
    {
        if (message.Route.HasValue)
        {
            return message.Route.Value;
        }

        return new RestApiRouteDescriptor(message.IsCommand ? "Post" : "Get", string.Empty);
    }

    private static ImmutableArray<RestApiRouteParameterDescriptor> GetEffectiveRouteParameters(
        RestApiOptions options,
        RestApiRouteDescriptor route)
    {
        if (route.IsAbsolute)
        {
            return route.Parameters;
        }

        ImmutableArray<RestApiRouteParameterDescriptor> prefixParameters =
            RestApiRouteTemplateParser.ParseParameters(options.RoutePrefix);
        if (prefixParameters.Length == 0)
        {
            return route.Parameters;
        }

        if (route.Parameters.Length == 0)
        {
            return prefixParameters;
        }

        return prefixParameters.AddRange(route.Parameters);
    }

    private static bool TryFindRouteTemplateError(
        RestApiOptions options,
        RestApiRouteDescriptor route,
        out string template,
        out string reason)
    {
        if (route.TemplateError is not null)
        {
            template = route.Template;
            reason = route.TemplateError;
            return true;
        }

        string? prefixError = RestApiRouteTemplateParser.GetTemplateError(options.RoutePrefix);
        if (prefixError is not null)
        {
            template = options.RoutePrefix;
            reason = prefixError;
            return true;
        }

        template = string.Empty;
        reason = string.Empty;
        return false;
    }

    private static ImmutableArray<string> GetActionMethodNames(RestApiMessageDescriptor message)
    {
        var methodNames = ImmutableArray.CreateBuilder<string>(2);
        if (message.IsCommand)
        {
            methodNames.Add(GetCommandMethodName(message));
        }

        if (message.IsQuery)
        {
            methodNames.Add(GetQueryMethodName(message));
        }

        return methodNames.ToImmutable();
    }

    private static bool TryFindDuplicateActionMethodName(
        ImmutableArray<string> methodNames,
        HashSet<string> existingMethodNames,
        out string duplicateMethodName)
    {
        var candidateMethodNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (string methodName in methodNames)
        {
            if (!candidateMethodNames.Add(methodName) || existingMethodNames.Contains(methodName))
            {
                duplicateMethodName = methodName;
                return true;
            }
        }

        duplicateMethodName = string.Empty;
        return false;
    }

    private static ImmutableArray<string> GetActionRouteKeys(
        RestApiOptions options,
        RestApiMessageDescriptor message,
        RestApiRouteDescriptor route)
    {
        var routeKeys = ImmutableArray.CreateBuilder<string>(2);
        if (message.IsCommand)
        {
            routeKeys.Add(GetActionRouteKey(options, route));
        }

        if (message.IsQuery)
        {
            routeKeys.Add(GetActionRouteKey(options, route));
        }

        return routeKeys.ToImmutable();
    }

    private static bool TryFindDuplicateActionRoute(
        ImmutableArray<string> routeKeys,
        HashSet<string> existingRoutes,
        out string duplicateActionRoute)
    {
        var candidateRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string routeKey in routeKeys)
        {
            if (!candidateRoutes.Add(routeKey) || existingRoutes.Contains(routeKey))
            {
                duplicateActionRoute = routeKey;
                return true;
            }
        }

        duplicateActionRoute = string.Empty;
        return false;
    }

    private static string GetCommandMethodName(RestApiMessageDescriptor message)
        => RestApiNameSanitizer.ToIdentifier(message.SimpleTypeName + "Command", "Command", camelCase: false) + "Async";

    private static string GetQueryMethodName(RestApiMessageDescriptor message)
        => RestApiNameSanitizer.ToIdentifier(message.SimpleTypeName + "Query", "Query", camelCase: false) + "Async";

    private static string GetActionRouteKey(RestApiOptions options, RestApiRouteDescriptor route)
        => route.Verb + "|" + NormalizeRouteTemplateForKey(GetEffectiveRouteTemplate(options, route));

    private static string GetEffectiveRouteTemplate(RestApiOptions options, RestApiRouteDescriptor route)
    {
        if (route.IsAbsolute)
        {
            return route.Template;
        }

        string prefix = options.RoutePrefix.TrimEnd('/');
        string template = route.Template.TrimStart('/');
        if (prefix.Length == 0)
        {
            return template;
        }

        return template.Length == 0 ? prefix : prefix + "/" + template;
    }

    private static string NormalizeRouteTemplateForKey(string template)
    {
        string value = template.Trim();
        if (value.StartsWith("~/", StringComparison.Ordinal))
        {
            value = value.Substring(2);
        }

        value = value.Trim('/');
        if (value.Length == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        int index = 0;
        while (index < value.Length)
        {
            int open = value.IndexOf('{', index);
            if (open < 0)
            {
                builder.Append(value.Substring(index));
                break;
            }

            builder.Append(value.Substring(index, open - index));
            if (open + 1 < value.Length && value[open + 1] == '{')
            {
                builder.Append("{{");
                index = open + 2;
                continue;
            }

            int close = RestApiRouteTemplateParser.FindParameterClose(value, open);
            if (close < 0)
            {
                builder.Append(value.Substring(open));
                break;
            }

            builder.Append(NormalizeRouteParameterForKey(value.Substring(open + 1, close - open - 1)));
            index = close + 1;
        }

        return builder.ToString();
    }

    private static string NormalizeRouteParameterForKey(string parameter)
    {
        string value = parameter.Trim();
        bool catchAll = false;
        while (value.StartsWith("*", StringComparison.Ordinal))
        {
            catchAll = true;
            value = value.Substring(1);
        }

        int terminator = value.IndexOfAny(new[] { ':', '=', '?' });
        string suffix = terminator >= 0 ? value.Substring(terminator) : string.Empty;
        return catchAll ? "{*" + suffix + "}" : "{" + suffix + "}";
    }

    private static bool TryFindDuplicateParameterIdentifier(
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        out string duplicateParameter)
    {
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (string reserved in ReservedActionIdentifiers)
        {
            _ = identifiers.Add(reserved);
        }

        if (message.IsCommand)
        {
            _ = identifiers.Add("__hexalithStatusMessageId");
        }

        if (message.IsQuery)
        {
            _ = identifiers.Add("__hexalithIfNoneMatch");
        }

        foreach (RestApiRouteParameterDescriptor parameter in routeParameters)
        {
            if (!identifiers.Add(parameter.Identifier))
            {
                duplicateParameter = parameter.Identifier;
                return true;
            }
        }

        if (message.IsQuery)
        {
            foreach (RestApiBindablePropertyDescriptor property in GetQueryStringProperties(message, routeParameters))
            {
                string identifier = RestApiNameSanitizer.ToIdentifier(property.Name, property.Name, camelCase: true);
                if (!identifiers.Add(identifier))
                {
                    duplicateParameter = identifier;
                    return true;
                }
            }
        }

        duplicateParameter = string.Empty;
        return false;
    }

    private static bool TryFindUnsupportedQueryParameter(
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        out RestApiBindablePropertyDescriptor unsupportedProperty)
    {
        foreach (RestApiBindablePropertyDescriptor property in GetQueryStringProperties(message, routeParameters))
        {
            if (!property.CanBindFromQuery)
            {
                unsupportedProperty = property;
                return true;
            }
        }

        unsupportedProperty = default;
        return false;
    }

    private static bool TryFindDuplicateJsonName(RestApiMessageDescriptor message, out string duplicateJsonName)
    {
        var jsonNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (RestApiBindablePropertyDescriptor property in message.Properties)
        {
            if (!jsonNames.Add(property.JsonName))
            {
                duplicateJsonName = property.JsonName;
                return true;
            }
        }

        duplicateJsonName = string.Empty;
        return false;
    }

    private static bool TryFindAmbiguousRoutePropertyMatch(
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        out string routeParameterName)
    {
        foreach (RestApiRouteParameterDescriptor parameter in routeParameters)
        {
            int matchCount = message.Properties.Count(property =>
                RouteParameterMatchesProperty(parameter.Name, property));
            if (matchCount > 1)
            {
                routeParameterName = parameter.Name;
                return true;
            }
        }

        routeParameterName = string.Empty;
        return false;
    }

    private static bool TryFindInvalidQueryBinding(RestApiMessageDescriptor message, out string reason)
    {
        if (!message.QueryBinding.HasValue)
        {
            reason = string.Empty;
            return false;
        }

        RestApiQueryBindingDescriptor binding = message.QueryBinding.Value;
        if (!IsSupportedAggregateBindingSource(binding.AggregateSource))
        {
            reason = "aggregate source '" + binding.AggregateSource + "' is not supported.";
            return true;
        }

        if (BindingValueIsMissing(binding.AggregateSource, binding.AggregateValue))
        {
            reason = "aggregate value is required when aggregate source is '" + binding.AggregateSource + "'.";
            return true;
        }

        if (!IsSupportedEntityBindingSource(binding.EntitySource))
        {
            reason = "entity source '" + binding.EntitySource + "' is not supported.";
            return true;
        }

        if (string.Equals(binding.EntitySource, "None", StringComparison.Ordinal)
            && binding.EntityValue is not null)
        {
            reason = "entity value must be omitted when entity source is 'None'.";
            return true;
        }

        if (BindingValueIsMissing(binding.EntitySource, binding.EntityValue ?? string.Empty))
        {
            reason = "entity value is required when entity source is '" + binding.EntitySource + "'.";
            return true;
        }

        if (!string.Equals(binding.AggregateValue, binding.AggregateValue.Trim(), StringComparison.Ordinal)
            || (binding.EntityValue is not null && !string.Equals(binding.EntityValue, binding.EntityValue.Trim(), StringComparison.Ordinal)))
        {
            reason = "binding values must not contain leading or trailing whitespace.";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    private static bool IsSupportedAggregateBindingSource(string source)
        => string.Equals(source, "Constant", StringComparison.Ordinal)
            || string.Equals(source, "Route", StringComparison.Ordinal);

    private static bool IsSupportedEntityBindingSource(string source)
        => string.Equals(source, "None", StringComparison.Ordinal)
            || string.Equals(source, "Constant", StringComparison.Ordinal)
            || string.Equals(source, "Route", StringComparison.Ordinal);

    private static bool BindingValueIsMissing(string source, string value)
        => (string.Equals(source, "Constant", StringComparison.Ordinal)
                || string.Equals(source, "Route", StringComparison.Ordinal))
            && string.IsNullOrWhiteSpace(value);

    private static bool TryFindUnmappedQueryBindingRouteParameter(
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        out string routeParameterName)
    {
        if (!message.QueryBinding.HasValue)
        {
            routeParameterName = string.Empty;
            return false;
        }

        RestApiQueryBindingDescriptor binding = message.QueryBinding.Value;
        if (string.Equals(binding.AggregateSource, "Route", StringComparison.Ordinal)
            && FindRouteParameter(routeParameters, binding.AggregateValue) is null)
        {
            routeParameterName = binding.AggregateValue;
            return true;
        }

        if (string.Equals(binding.EntitySource, "Route", StringComparison.Ordinal)
            && FindRouteParameter(routeParameters, binding.EntityValue ?? string.Empty) is null)
        {
            routeParameterName = binding.EntityValue ?? string.Empty;
            return true;
        }

        routeParameterName = string.Empty;
        return false;
    }

    private static bool TryFindUnmappedCommandRouteParameter(
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> bodyRouteParameters,
        out RestApiRouteParameterDescriptor unmappedParameter)
    {
        foreach (RestApiRouteParameterDescriptor parameter in bodyRouteParameters)
        {
            if (string.Equals(parameter.Name, "aggregateId", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryFindProperty(message, parameter.Name, out RestApiBindablePropertyDescriptor property))
            {
                if (property.CanBindFromQuery)
                {
                    continue;
                }

                unmappedParameter = parameter;
                return true;
            }

            if (bodyRouteParameters.Length == 1)
            {
                continue;
            }

            unmappedParameter = parameter;
            return true;
        }

        unmappedParameter = default;
        return false;
    }

    private static string GetControllerName(RestApiOptions options)
    {
        string source = !string.IsNullOrWhiteSpace(options.Tag)
            ? options.Tag
            : options.RoutePrefix;
        return RestApiNameSanitizer.ToTypeName(source, "RestApi") + "RestController";
    }

    private static string GetTag(RestApiOptions options)
        => !string.IsNullOrWhiteSpace(options.Tag)
            ? options.Tag
            : RestApiNameSanitizer.ToTypeName(options.RoutePrefix, "RestApi");

    private static bool IsSupportedRestVerb(string verb)
        => TryGetHttpAttributeName(verb, out _);

    private static bool TryGetHttpAttributeName(string verb, out string httpAttributeName)
    {
        switch (verb)
        {
            case "Delete":
                httpAttributeName = "HttpDelete";
                return true;
            case "Get":
                httpAttributeName = "HttpGet";
                return true;
            case "Patch":
                httpAttributeName = "HttpPatch";
                return true;
            case "Put":
                httpAttributeName = "HttpPut";
                return true;
            case "Post":
                httpAttributeName = "HttpPost";
                return true;
            default:
                httpAttributeName = string.Empty;
                return false;
        }
    }

    private static ImmutableArray<RestApiRouteParameterDescriptor> GetNonTenantParameters(
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters)
        => routeParameters
            .Where(static parameter => !IsTenantParameter(parameter))
            .ToImmutableArray();

    private static ImmutableArray<RestApiRouteParameterDescriptor> GetCommandBodyRouteParameters(
        RestApiOptions options,
        RestApiRouteDescriptor route,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters)
        => RequiresRouteTenant(options, route) ? GetNonTenantParameters(routeParameters) : routeParameters;

    private static RestApiRouteParameterDescriptor? GetAggregateParameter(ImmutableArray<RestApiRouteParameterDescriptor> nonTenantParameters)
    {
        foreach (RestApiRouteParameterDescriptor parameter in nonTenantParameters)
        {
            if (string.Equals(parameter.Name, "aggregateId", StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        return nonTenantParameters.Length == 1 ? nonTenantParameters[0] : null;
    }

    private static RestApiRouteParameterDescriptor? GetEntityParameter(
        ImmutableArray<RestApiRouteParameterDescriptor> nonTenantParameters,
        RestApiRouteParameterDescriptor? aggregateParameter)
    {
        foreach (RestApiRouteParameterDescriptor parameter in nonTenantParameters)
        {
            if (string.Equals(parameter.Name, "entityId", StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        foreach (RestApiRouteParameterDescriptor parameter in nonTenantParameters)
        {
            if (!aggregateParameter.HasValue || !parameter.Equals(aggregateParameter.Value))
            {
                return parameter;
            }
        }

        return null;
    }

    private static bool IsAmbiguousQueryRoute(ImmutableArray<RestApiRouteParameterDescriptor> routeParameters)
    {
        ImmutableArray<RestApiRouteParameterDescriptor> nonTenantParameters = GetNonTenantParameters(routeParameters);
        if (nonTenantParameters.Length <= 1)
        {
            return false;
        }

        bool hasAggregateId = nonTenantParameters.Any(static parameter =>
            string.Equals(parameter.Name, "aggregateId", StringComparison.OrdinalIgnoreCase));
        bool hasEntityId = nonTenantParameters.Any(static parameter =>
            string.Equals(parameter.Name, "entityId", StringComparison.OrdinalIgnoreCase));
        if (!hasAggregateId)
        {
            return true;
        }

        int extraParameters = nonTenantParameters.Length - 1 - (hasEntityId ? 1 : 0);
        return hasEntityId ? extraParameters > 0 : extraParameters > 1;
    }

    private static ImmutableArray<RestApiBindablePropertyDescriptor> GetQueryStringProperties(
        RestApiMessageDescriptor message,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters)
        => message.Properties
            .Where(property => !routeParameters.Any(routeParameter =>
                RouteParameterMatchesProperty(routeParameter.Name, property)))
            .ToImmutableArray();

    private static bool TryFindProperty(
        RestApiMessageDescriptor message,
        string routeParameterName,
        out RestApiBindablePropertyDescriptor property)
    {
        foreach (RestApiBindablePropertyDescriptor candidate in message.Properties)
        {
            if (RouteParameterMatchesProperty(routeParameterName, candidate))
            {
                property = candidate;
                return true;
            }
        }

        property = default;
        return false;
    }

    private static bool RouteParameterMatchesProperty(string routeParameterName, RestApiBindablePropertyDescriptor property)
        => string.Equals(property.Name, routeParameterName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(property.JsonName, routeParameterName, StringComparison.OrdinalIgnoreCase);

    private static string? FindRouteParameterIdentifier(
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        string name)
        => FindRouteParameter(routeParameters, name)?.Identifier;

    private static RestApiRouteParameterDescriptor? FindRouteParameter(
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        string name)
    {
        foreach (RestApiRouteParameterDescriptor parameter in routeParameters)
        {
            if (string.Equals(parameter.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return parameter;
            }
        }

        return null;
    }

    private static bool HasTenantRouteParameter(ImmutableArray<RestApiRouteParameterDescriptor> routeParameters)
        => routeParameters.Any(static parameter => IsTenantParameter(parameter));

    private static bool IsTenantParameter(RestApiRouteParameterDescriptor parameter)
        => string.Equals(parameter.Name, "tenant", StringComparison.OrdinalIgnoreCase)
            || string.Equals(parameter.Name, "tenantId", StringComparison.OrdinalIgnoreCase);

    private static bool RequiresRouteTenant(RestApiOptions options, RestApiRouteDescriptor route)
        => string.Equals(GetTenantSource(options, route), "Route", StringComparison.Ordinal);

    private static string GetTenantSource(RestApiOptions options, RestApiRouteDescriptor route)
    {
        string source = string.Equals(route.TenantSource, "Inherit", StringComparison.Ordinal) ? options.TenantSource : route.TenantSource;
        return string.Equals(source, "Inherit", StringComparison.Ordinal) ? "Claims" : source;
    }

    private static string ToStringExpression(string identifier, string fallbackExpression)
        => "Convert.ToString(" + identifier + ", CultureInfo.InvariantCulture) ?? " + fallbackExpression;

    private static string GetQueryBindingExpression(
        string source,
        string value,
        ImmutableArray<RestApiRouteParameterDescriptor> routeParameters,
        bool usesRouteTenant,
        string fallbackExpression)
    {
        if (string.Equals(source, "Constant", StringComparison.Ordinal))
        {
            return Literal(value);
        }

        if (string.Equals(source, "Route", StringComparison.Ordinal)
            && FindRouteParameter(routeParameters, value) is { } routeParameter)
        {
            if (usesRouteTenant && IsTenantParameter(routeParameter))
            {
                return "__hexalithTenant";
            }

            return ToStringExpression(routeParameter.Identifier, fallbackExpression);
        }

        return fallbackExpression;
    }

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);
}
