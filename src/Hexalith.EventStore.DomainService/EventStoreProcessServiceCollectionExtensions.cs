using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Client.Registration;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using OpenTelemetry.Metrics;

namespace Hexalith.EventStore.DomainService;

/// <summary>Registers the published checkpointed process and recovery runtime.</summary>
public static class EventStoreProcessServiceCollectionExtensions
{
    /// <summary>Registers domain supplied source discovery and pure translation with the hosted process runtime.</summary>
    /// <remarks>The host also supplies IProcessDelegationProvider, IProcessDispositionAuthorizer, IProcessDispositionAuditSink, ITrustedEffectSubmitter, and IEventStoreGatewayClient.</remarks>
    public static IServiceCollection AddEventStoreProcesses<TCatalog, TTranslator>(
        this IServiceCollection services,
        Action<EventStoreProcessOptions>? configure = null)
        where TCatalog : class, IProcessSourceCatalog
        where TTranslator : class, IProcessTranslator
    {
        ArgumentNullException.ThrowIfNull(services);
        ValidateAdapterRegistration<IProcessSourceCatalog, TCatalog>(services);
        ValidateAdapterRegistration<IProcessTranslator, TTranslator>(services);
        ProcessRegistration? registration = services.FirstOrDefault(static service => service.ServiceType == typeof(ProcessRegistration))?.ImplementationInstance as ProcessRegistration;
        if (registration is not null)
        {
            if (registration.CatalogType != typeof(TCatalog) || registration.TranslatorType != typeof(TTranslator))
                throw new InvalidOperationException("Conflicting EventStore process adapter registration.");
            if (configure is not null) _ = services.Configure(configure);
            return services;
        }

        services.AddSingleton(new ProcessRegistration(typeof(TCatalog), typeof(TTranslator)));
        var options = services.AddOptions<EventStoreProcessOptions>();
        _ = options.BindConfiguration(EventStoreProcessOptions.SectionName);
        if (configure is not null) _ = options.Configure(configure);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EventStoreProcessOptions>, EventStoreProcessOptionsValidator>());
        _ = options.ValidateOnStart();
        _ = services.AddEventStoreReadModelStore();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IProcessSourceCatalog, TCatalog>();
        services.TryAddScoped<IProcessTranslator, TTranslator>();
        services.TryAddSingleton<ProcessCheckpointStore>();
        services.TryAddSingleton<ProcessSweepStore>();
        services.TryAddScoped<CheckpointedProcessRunner>();
        services.TryAddScoped<ProcessDispositionService>();
        services.TryAddSingleton(static provider => new ProcessRecoveryDiagnostics(
            provider.GetService<ILogger<ProcessRecoveryDiagnostics>>() ?? NullLogger<ProcessRecoveryDiagnostics>.Instance));
        _ = services.ConfigureOpenTelemetryMeterProvider(static metrics => metrics.AddMeter(ProcessRecoveryDiagnostics.MeterName));
        services.TryAddSingleton(static provider => new ProcessReconciler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<ProcessSweepStore>(),
            provider.GetRequiredService<ProcessCheckpointStore>(),
            provider.GetRequiredService<IOptions<EventStoreProcessOptions>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ProcessRecoveryDiagnostics>()));
        _ = services.AddHostedService(static provider => provider.GetRequiredService<ProcessReconciler>());
        _ = services.AddHealthChecks().Add(new HealthCheckRegistration(
            "eventstore-processes-unresolved",
            static provider => new ProcessReadinessHealthCheck(
                provider.GetRequiredService<ProcessSweepStore>(),
                provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<EventStoreProcessOptions>>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ProcessReconciler>(),
                provider.GetRequiredService<ProcessRecoveryDiagnostics>()),
            HealthStatus.Degraded,
            ["ready"]));
        return services;
    }

    private static void ValidateAdapterRegistration<TService, TAdapter>(IServiceCollection services)
        where TService : class
        where TAdapter : class, TService
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(TService)
            && descriptor.ImplementationType != typeof(TAdapter)
            && descriptor.ImplementationInstance is not TAdapter))
        {
            throw new InvalidOperationException("Conflicting EventStore process adapter registration.");
        }
    }
}
