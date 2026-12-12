using Dapr;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Matches endpoint route patterns and effective request paths against canonical domain-service routes and
/// sidecar-originated paths using ASP.NET Core's built-in template and constraint semantics.
/// </summary>
internal static class EventStoreDomainServiceRouteMatcher
{
    private static readonly IServiceProvider _frameworkRoutingServices = new ServiceCollection()
        .AddRouting()
        .BuildServiceProvider();

    private static readonly IInlineConstraintResolver _frameworkConstraintResolver =
        _frameworkRoutingServices.GetRequiredService<IInlineConstraintResolver>();

    private static readonly IDictionary<string, Type> _frameworkConstraintMap =
        _frameworkRoutingServices.GetRequiredService<IOptions<RouteOptions>>().Value.ConstraintMap;

    /// <summary>
    /// Gets whether the endpoint accepts HTTP POST requests (including endpoints without explicit method restrictions).
    /// </summary>
    /// <param name="endpoint">The endpoint to inspect.</param>
    /// <returns><see langword="true"/> when POST requests may reach the endpoint.</returns>
    internal static bool AllowsPost(Endpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is not { } methods
            || methods.HttpMethods.Count == 0
            || methods.HttpMethods.Contains(HttpMethods.Post, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns a display route string for a <see cref="RoutePattern"/>, reconstructing segments when
    /// <see cref="RoutePattern.RawText"/> is absent.
    /// </summary>
    /// <param name="pattern">The route pattern.</param>
    /// <returns>The raw or reconstructed route pattern string.</returns>
    internal static string GetDisplayRoute(RoutePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (!string.IsNullOrWhiteSpace(pattern.RawText))
        {
            return pattern.RawText;
        }

        if (pattern.PathSegments.Count == 0)
        {
            return "/";
        }

        return "/" + string.Join(
            "/",
            pattern.PathSegments.Select(static segment => string.Concat(segment.Parts.Select(FormatPart))));
    }

    /// <summary>
    /// Returns a display route string for the effective selected request and endpoint.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="endpoint">The selected endpoint.</param>
    /// <returns>A normalized route label suitable for inventory diagnostics.</returns>
    internal static string GetEffectiveDisplayRoute(HttpContext context, Endpoint endpoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);

        string requestPath = EventStoreDomainServiceRoutes.Normalize(context.Request.Path.Value);
        if (!string.IsNullOrEmpty(requestPath))
        {
            return requestPath;
        }

        return endpoint is RouteEndpoint routeEndpoint
            ? EventStoreDomainServiceRoutes.Normalize(GetDisplayRoute(routeEndpoint.RoutePattern))
            : endpoint.DisplayName ?? "/";
    }

    /// <summary>
    /// Returns every canonical operational route that <paramref name="endpoint"/>'s route pattern can match.
    /// </summary>
    /// <param name="endpoint">The route endpoint.</param>
    /// <param name="hostRouteOptions">Optional host route options used to verify built-in constraints were not replaced.</param>
    /// <returns>The matched canonical operational routes in catalog order.</returns>
    internal static IReadOnlyList<EventStoreDomainServiceRoute> GetMatchedCanonicalRoutes(
        RouteEndpoint endpoint,
        RouteOptions? hostRouteOptions = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        RoutePattern pattern = endpoint.RoutePattern;
        string rawTemplate = GetDisplayRoute(pattern);
        if (IsLiteralPattern(pattern, rawTemplate))
        {
            return EventStoreDomainServiceRoutes.TryGet(rawTemplate, out EventStoreDomainServiceRoute? exact)
                ? [exact!]
                : [];
        }

        string normalizedTemplate = rawTemplate.Trim().Trim('/');
        if (normalizedTemplate.Length == 0)
        {
            return [];
        }

        if (!TryCreateMatcher(pattern, normalizedTemplate, out TemplateMatcher? matcher))
        {
            // Fail closed when a parameterized route pattern cannot be parsed by TemplateParser.
            return EventStoreDomainServiceRoutes.Operational;
        }

        var matched = new List<EventStoreDomainServiceRoute>();
        DefaultHttpContext? constraintContext = null;
        foreach (EventStoreDomainServiceRoute candidate in EventStoreDomainServiceRoutes.Operational)
        {
            if (MatchesCandidate(pattern, matcher!, candidate.Route, hostRouteOptions, ref constraintContext))
            {
                matched.Add(candidate);
            }
        }

        return matched;
    }

    /// <summary>
    /// Returns every canonical operational route applicable to the selected request path and endpoint.
    /// </summary>
    /// <param name="context">The HTTP context for the selected request.</param>
    /// <param name="endpoint">The selected endpoint.</param>
    /// <param name="hostRouteOptions">Optional host route options used to verify built-in constraints were not replaced.</param>
    /// <returns>The applicable canonical operational routes without duplicates.</returns>
    internal static IReadOnlyList<EventStoreDomainServiceRoute> GetEffectiveCanonicalRoutes(
        HttpContext context,
        Endpoint endpoint,
        RouteOptions? hostRouteOptions = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);

        List<EventStoreDomainServiceRoute>? matched = null;

        if (EventStoreDomainServiceRoutes.TryGet(context.Request.Path.Value, out EventStoreDomainServiceRoute? requestRoute))
        {
            matched = [requestRoute!];
        }

        if (context.Request.PathBase.HasValue)
        {
            PathString fullPath = context.Request.PathBase.Add(context.Request.Path);
            if (EventStoreDomainServiceRoutes.TryGet(fullPath.Value, out EventStoreDomainServiceRoute? fullPathRoute)
                && (matched is null || !matched.Contains(fullPathRoute!)))
            {
                matched ??= [];
                matched.Add(fullPathRoute!);
            }
        }

        if (endpoint is RouteEndpoint routeEndpoint)
        {
            IReadOnlyList<EventStoreDomainServiceRoute> patternMatches = GetMatchedCanonicalRoutes(routeEndpoint, hostRouteOptions);
            for (int i = 0; i < patternMatches.Count; i++)
            {
                EventStoreDomainServiceRoute patternRoute = patternMatches[i];
                if (matched is null)
                {
                    matched = [patternRoute];
                }
                else if (!matched.Contains(patternRoute))
                {
                    matched.Add(patternRoute);
                }
            }
        }

        return matched is null ? [] : matched;
    }

    /// <summary>
    /// Gets whether <paramref name="endpoint"/>'s route pattern can match any exact sidecar-originated route.
    /// </summary>
    /// <param name="endpoint">The route endpoint.</param>
    /// <param name="sidecarExactRoutes">The exact sidecar routes (leading slash).</param>
    /// <param name="hostRouteOptions">Optional host route options used to verify built-in constraints were not replaced.</param>
    /// <returns><see langword="true"/> when the endpoint pattern can match a sidecar exact route.</returns>
    internal static bool MatchesSidecarExactRoute(
        RouteEndpoint endpoint,
        IReadOnlyList<string> sidecarExactRoutes,
        RouteOptions? hostRouteOptions = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(sidecarExactRoutes);

        RoutePattern pattern = endpoint.RoutePattern;
        string rawTemplate = GetDisplayRoute(pattern);
        if (IsLiteralPattern(pattern, rawTemplate))
        {
            string normalized = EventStoreDomainServiceRoutes.Normalize(rawTemplate);
            return sidecarExactRoutes.Contains(normalized, StringComparer.OrdinalIgnoreCase);
        }

        string normalizedTemplate = rawTemplate.Trim().Trim('/');
        if (normalizedTemplate.Length == 0)
        {
            return false;
        }

        if (!TryCreateMatcher(pattern, normalizedTemplate, out TemplateMatcher? matcher))
        {
            return true;
        }

        DefaultHttpContext? constraintContext = null;
        for (int i = 0; i < sidecarExactRoutes.Count; i++)
        {
            if (MatchesCandidate(pattern, matcher!, sidecarExactRoutes[i], hostRouteOptions, ref constraintContext))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether the effective selected request path or endpoint metadata is sidecar-originated.
    /// </summary>
    /// <param name="context">The HTTP context.</param>
    /// <param name="endpoint">The selected endpoint.</param>
    /// <param name="sidecarExactRoutes">The exact sidecar routes (leading slash).</param>
    /// <returns><see langword="true"/> when the effective request is sidecar-originated.</returns>
    internal static bool IsEffectiveSidecarPath(
        HttpContext context,
        Endpoint endpoint,
        IReadOnlyList<string> sidecarExactRoutes)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(sidecarExactRoutes);

        if (endpoint.Metadata.GetMetadata<ITopicMetadata>() is not null)
        {
            return true;
        }

        string requestPath = EventStoreDomainServiceRoutes.Normalize(context.Request.Path.Value);
        if (IsSidecarNormalizedPath(requestPath, sidecarExactRoutes))
        {
            return true;
        }

        if (context.Request.PathBase.HasValue)
        {
            string fullPath = EventStoreDomainServiceRoutes.Normalize(context.Request.PathBase.Add(context.Request.Path).Value);
            if (IsSidecarNormalizedPath(fullPath, sidecarExactRoutes))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSidecarNormalizedPath(string normalizedPath, IReadOnlyList<string> sidecarExactRoutes)
        => sidecarExactRoutes.Contains(normalizedPath, StringComparer.OrdinalIgnoreCase)
            || normalizedPath.StartsWith("/actors/", StringComparison.OrdinalIgnoreCase);

    private static bool IsLiteralPattern(RoutePattern pattern, string rawTemplate)
        => pattern.Parameters.Count == 0
            && pattern.ParameterPolicies.Count == 0
            && rawTemplate.IndexOfAny(['{', '}', '*', '?']) < 0;

    private static bool TryCreateMatcher(RoutePattern pattern, string normalizedTemplate, out TemplateMatcher? matcher)
    {
        try
        {
            RouteTemplate template = TemplateParser.Parse(normalizedTemplate);
            var defaults = new RouteValueDictionary();
            foreach (KeyValuePair<string, object?> entry in pattern.Defaults)
            {
                defaults[entry.Key] = entry.Value;
            }

            matcher = new TemplateMatcher(template, defaults);
            return true;
        }
        catch (ArgumentException)
        {
            matcher = null;
            return false;
        }
    }

    private static bool MatchesCandidate(
        RoutePattern pattern,
        TemplateMatcher matcher,
        string candidatePath,
        RouteOptions? hostRouteOptions,
        ref DefaultHttpContext? constraintContext)
    {
        if (!FirstLiteralSegmentCompatible(pattern, candidatePath))
        {
            return false;
        }

        var values = new RouteValueDictionary();
        if (!matcher.TryMatch(new PathString(candidatePath), values))
        {
            return false;
        }

        if (pattern.ParameterPolicies.Count == 0)
        {
            return true;
        }

        constraintContext ??= new DefaultHttpContext();
        return EvaluateConstraints(pattern, values, hostRouteOptions, constraintContext);
    }

    private static bool FirstLiteralSegmentCompatible(RoutePattern pattern, string candidatePath)
    {
        if (pattern.PathSegments.Count == 0
            || !pattern.PathSegments[0].IsSimple
            || pattern.PathSegments[0].Parts[0] is not RoutePatternLiteralPart literal)
        {
            return true;
        }

        ReadOnlySpan<char> pathSpan = candidatePath.AsSpan().TrimStart('/');
        int slashIndex = pathSpan.IndexOf('/');
        ReadOnlySpan<char> firstSegment = slashIndex >= 0 ? pathSpan[..slashIndex] : pathSpan;
        return firstSegment.Equals(literal.Content.AsSpan(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool EvaluateConstraints(
        RoutePattern pattern,
        RouteValueDictionary values,
        RouteOptions? hostRouteOptions,
        HttpContext constraintContext)
    {
        foreach (KeyValuePair<string, IReadOnlyList<RoutePatternParameterPolicyReference>> entry in pattern.ParameterPolicies)
        {
            string parameterName = entry.Key;
            RoutePatternParameterPart? parameter = pattern.GetParameter(parameterName);
            bool hasValue = values.TryGetValue(parameterName, out object? rawValue) && rawValue is not null;
            if (!hasValue)
            {
                // Optional and catch-all parameters with no bound value skip inline constraints in ASP.NET Core routing.
                continue;
            }

            if (parameter is { IsCatchAll: true } && rawValue is string catchAllValue && catchAllValue.Length == 0)
            {
                continue;
            }

            foreach (RoutePatternParameterPolicyReference reference in entry.Value)
            {
                if (reference.ParameterPolicy is not null || string.IsNullOrWhiteSpace(reference.Content))
                {
                    // Custom programmatic constraints may depend on request state; fail closed.
                    continue;
                }

                string constraintName = reference.Content.Split('(', 2)[0].Trim();
                if (!_frameworkConstraintMap.TryGetValue(constraintName, out Type? expectedType))
                {
                    // Unknown/custom inline constraint; fail closed.
                    continue;
                }

                if (hostRouteOptions is { ConstraintMap.Count: > 0 }
                    && (!hostRouteOptions.ConstraintMap.TryGetValue(constraintName, out Type? installedType)
                        || installedType != expectedType))
                {
                    // Built-in constraint was replaced or removed in the host; fail closed.
                    continue;
                }

                try
                {
                    IParameterPolicy? resolved = _frameworkConstraintResolver.ResolveConstraint(reference.Content);
                    if (resolved is IRouteConstraint routeConstraint
                        && resolved.GetType() == expectedType
                        && !routeConstraint.Match(
                            constraintContext,
                            route: null,
                            parameterName,
                            values,
                            RouteDirection.IncomingRequest))
                    {
                        return false;
                    }
                }
                catch (Exception)
                {
                    // Any constraint evaluation failure fails closed (treats the candidate as potentially matched).
                }
            }
        }

        return true;
    }

    private static string FormatPart(RoutePatternPart part)
        => part switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternSeparatorPart separator => separator.Content,
            RoutePatternParameterPart parameter =>
                "{"
                + (parameter.IsCatchAll ? "*" : string.Empty)
                + parameter.Name
                + (parameter.IsOptional ? "?" : string.Empty)
                + "}",
            _ => string.Empty,
        };
}
