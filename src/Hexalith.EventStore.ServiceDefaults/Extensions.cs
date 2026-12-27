using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Hexalith.EventStore.ServiceDefaults.Routing;

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Hexalith.EventStore.ServiceDefaults;

// Adds common Aspire services: service discovery, resilience, health checks, and OpenTelemetry.
// This project should be referenced by each service project in your solution.
// To learn more about using this project, see https://aka.ms/dotnet/aspire/service-defaults
public static class Extensions {
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";
    private const string ReadinessEndpointPath = "/ready";
    private const string LivenessTag = "live";
    private const string ReadinessTag = "ready";

    private static readonly string[] ActivitySourceNames = [
        "Hexalith.EventStore",
        "Microsoft.AspNetCore.SignalR.Server",
        "Microsoft.AspNetCore.SignalR.Client",
    ];

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.ConfigureOpenTelemetry();
        _ = builder.AddDefaultHealthChecks();
        _ = builder.Services.AddServiceDiscovery();
        _ = builder.Services.ConfigureHttpClientDefaults(static http => {
            _ = http.AddStandardResilienceHandler(BoundedInvocationResilienceExtensions.PreserveGovernedSingleAttempt)
                .SelectPipelineBy(static _ => GetResiliencePipelineKey);
            _ = http.AddServiceDiscovery();
        });

        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Logging.AddOpenTelemetry(static logging => {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });
        _ = builder.Logging.AddJsonConsole(static console => console.UseUtcTimestamp = true);

        // Hosting request-start/finish Information records include the raw query string.
        // Enforce the floor after all post-configuration so Console/OTel
        // overrides cannot accidentally export capability tokens or other query values.
        builder.Services.AddEventStoreReadDiagnosticsPrivacy();

        IOpenTelemetryBuilder telemetry = builder.Services.AddOpenTelemetry();
        _ = telemetry
            .WithMetrics(static metrics => {
                _ = metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();

                foreach (string sourceName in ActivitySourceNames) {
                    _ = metrics.AddMeter(sourceName);
                }
            })
            .WithTracing(static tracing => {
                foreach (string sourceName in ActivitySourceNames) {
                    _ = tracing.AddSource(sourceName);
                }

                _ = tracing
                    .AddAspNetCoreInstrumentation(static aspNetCore => aspNetCore.Filter = ShouldTraceHttpRequest)
                    .AddHttpClientInstrumentation();
            });

        if (IsOtlpConfigured(builder.Configuration)) {
            _ = telemetry.UseOtlpExporter();

            // Registered only alongside the exporter, because only the exporter can block disposal. Without it an
            // unreachable OTLP collector parks the exporter thread in its retry sleep and provider disposal joins
            // that thread with no timeout, so IHost.DisposeAsync never returns and the process cannot be stopped.
            builder.Services.AddHostedService<BoundedTelemetryShutdownService>();
        }

        return builder;
    }

    /// <summary>Applies the request diagnostic floor after caller configuration and before options validation.</summary>
    /// <param name="options">The fully configured filter rules.</param>
    internal static void GuardRequestDiagnostics(LoggerFilterOptions options, IHttpContextAccessor accessor)
    {
        for (int index = 0; index < options.Rules.Count; index++) {
            LoggerFilterRule rule = options.Rules[index];
            options.Rules[index] = new LoggerFilterRule(rule.ProviderName, rule.CategoryName, rule.LogLevel,
                (provider, category, level) =>
                    AllowsRequestDiagnostic(category, level, accessor)
                    && (rule.Filter?.Invoke(provider, category, level) ?? true));
        }
        // Lowest precedence preserves stricter thresholds and existing global predicates.
        options.Rules.Insert(0, new LoggerFilterRule(null, null, options.MinLevel,
            (_, category, level) => AllowsRequestDiagnostic(category, level, accessor)));
    }

    private static bool AllowsRequestDiagnostic(string? category, LogLevel level, IHttpContextAccessor accessor)
        => !ReadDiagnosticsPrivacyScope.IsActive
            && (accessor.HttpContext is not { } context || !ReadDiagnosticsPrivacy.IsProtectedExecution(context))
            && (level >= LogLevel.Warning
                || (category?.StartsWith("Microsoft.AspNetCore.Hosting.Diagnostics", StringComparison.OrdinalIgnoreCase) != true
                    // Connection acceptance precedes HttpContext creation; verbose records disclose private subrequest topology.
                    && category?.StartsWith("Microsoft.AspNetCore.Server.Kestrel.Connections", StringComparison.OrdinalIgnoreCase) != true
                    && category?.StartsWith("Microsoft.AspNetCore.Server.Kestrel.Transport", StringComparison.OrdinalIgnoreCase) != true));

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services
            .AddHealthChecks()
            .AddCheck("self", static () => HealthCheckResult.Healthy(), [LivenessTag]);

        return builder;
    }

    /// <summary>
    /// Writes bounded health state without provider data, descriptions or exception details.
    /// </summary>
    public static async Task WriteHealthCheckJsonResponse(HttpContext httpContext, HealthReport healthReport) {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(healthReport);

        httpContext.Response.ContentType = "application/json; charset=utf-8";

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true })) {
            writer.WriteStartObject();
            writer.WriteString("status", healthReport.Status.ToString());
            writer.WriteStartObject("results");

            foreach ((string name, HealthReportEntry entry) in PublicEntries(healthReport))
            {
                writer.WriteStartObject(name);
                writer.WriteString("status", entry.Status.ToString());
                writer.WriteString("duration", entry.Duration.ToString("c", System.Globalization.CultureInfo.InvariantCulture));
                writer.WriteString("reason", entry.Status switch
                {
                    HealthStatus.Healthy => "ok",
                    HealthStatus.Degraded => "degraded",
                    _ => "unavailable",
                });
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        stream.Position = 0;
        await stream.CopyToAsync(httpContext.Response.Body, httpContext.RequestAborted).ConfigureAwait(false);
    }

    // A registration can contain a dynamic provider or tenant identifier. Only platform names are public.
    private static Dictionary<string, HealthReportEntry> PublicEntries(HealthReport report)
    {
        Dictionary<string, HealthReportEntry> entries = new(StringComparer.Ordinal);
        int unknown = 0;
        foreach ((string name, HealthReportEntry entry) in report.Entries.OrderBy(static pair => pair.Value.Status).Take(64))
        {
            string label = name switch
            {
                "self" or "dapr-sidecar" or "dapr-actor-placement" or "dapr-statestore" or "dapr-actor-store"
                or "dapr-pubsub" or "dapr-configstore" or "dapr-secretstore" or "dapr-app-channel-token"
                or "jwt-contract" or "route-catalog" or "eventstore-owner" or "dapr-downstream"
                or "eventstore-admin" or "eventstore-extensions" or "eventstore-processes-unresolved"
                or "eventstore-reminders-unresolved" or "projection-delivery-writer-protocol"
                or "projection-delivery-unresolved-conflict" => name,
                _ => $"dependency-{++unknown}",
            };
            entries.Add(label, new HealthReportEntry(entry.Status, null, entry.Duration, null, null));
        }
        return entries;
    }

    public static bool ShouldTraceHttpRequest(HttpContext httpContext) {
        ArgumentNullException.ThrowIfNull(httpContext);

        return !httpContext.Request.Path.StartsWithSegments(HealthEndpointPath)
            && !httpContext.Request.Path.StartsWithSegments(AlivenessEndpointPath)
            && !httpContext.Request.Path.StartsWithSegments(ReadinessEndpointPath);
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app) {
        ArgumentNullException.ThrowIfNull(app);

        var checks = app.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        if (!checks.Any(static check => check.Tags.Contains(ReadinessTag) && !check.Tags.Contains(LivenessTag)))
        {
            throw new InvalidOperationException("MapDefaultEndpoints requires a dependency tagged 'ready'.");
        }

        EventStoreServiceDefaultsOptions options = app.Services.GetService<IOptions<EventStoreServiceDefaultsOptions>>()?.Value
            ?? new EventStoreServiceDefaultsOptions();
        IDictionary<HealthStatus, int> statusCodes = new Dictionary<HealthStatus, int> {
            [HealthStatus.Healthy] = StatusCodes.Status200OK,
            [HealthStatus.Degraded] = StatusCodes.Status200OK,
            [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
        };

        HealthCheckOptions healthOptions = new() {
            ResultStatusCodes = statusCodes,
        };
        HealthCheckOptions livenessOptions = new() {
            Predicate = static registration => registration.Name == "self" && registration.Tags.Contains(LivenessTag),
            ResultStatusCodes = statusCodes,
        };
        HealthCheckOptions readinessOptions = new() {
            Predicate = static registration => registration.Tags.Contains(ReadinessTag) && !registration.Tags.Contains(LivenessTag),
            ResultStatusCodes = statusCodes,
        };

        if (app.Environment.IsDevelopment() && options.DevelopmentHealthResponseWriter is not null) {
            var writer = options.DevelopmentHealthResponseWriter;
            healthOptions.ResponseWriter = writer == WriteHealthCheckJsonResponse ? writer
                : (context, report) => writer(context, new HealthReport(PublicEntries(report), report.Status, report.TotalDuration));
            readinessOptions.ResponseWriter = healthOptions.ResponseWriter;
        }

        if (app.Services.GetService<OwnerReadinessObservation>() is { } observation)
        {
            Func<HttpContext, HealthReport, Task> writer = readinessOptions.ResponseWriter;
            readinessOptions.ResponseWriter = (context, report) =>
            {
                observation.Capture(report);
                return writer(context, report);
            };
        }

        _ = app.MapHealthChecks(HealthEndpointPath, healthOptions).AllowAnonymous();
        _ = app.MapHealthChecks(AlivenessEndpointPath, livenessOptions).AllowAnonymous();
        _ = app.MapHealthChecks(ReadinessEndpointPath, readinessOptions).AllowAnonymous();
        // Route-catalog lifecycle endpoints exist only on hosts that explicitly opted in to AddEventStoreRouteCatalog.
        if (app.Services.GetService<RouteCatalogRegistration>() is not null) {
            _ = app.MapEventStoreRouteCatalog();
        }
        return app;
    }

    /// <summary>Separates Dapr target circuits even when requests share one sidecar authority.</summary>
    internal static string GetResiliencePipelineKey(HttpRequestMessage request) {
        Uri? address = request.RequestUri;
        if (address is null || !address.IsAbsoluteUri) {
            return string.Empty;
        }

        string authority = $"{address.Scheme}://{address.Authority}";
        const string invocationPrefix = "/v1.0/invoke/";
        string path = address.AbsolutePath;
        if (path.StartsWith(invocationPrefix, StringComparison.Ordinal)) {
            int targetEnd = path.IndexOf("/method/", invocationPrefix.Length, StringComparison.Ordinal);
            if (targetEnd > invocationPrefix.Length) {
                // The target comes from the configured Dapr invocation address, never tenant or payload data.
                return $"{authority}{path[..targetEnd]}";
            }
        }

        return authority;
    }

    private static bool IsOtlpConfigured(IConfiguration configuration)
        => !string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
}
