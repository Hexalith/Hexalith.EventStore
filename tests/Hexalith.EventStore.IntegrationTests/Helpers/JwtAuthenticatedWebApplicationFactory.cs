extern alias eventstore;

using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Testing.Fakes;

using MediatR;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

using EventStoreProgram = eventstore::Program;

namespace Hexalith.EventStore.IntegrationTests.Helpers;
/// <summary>
/// WebApplicationFactory configured with test JWT symmetric key authentication.
/// Used by all integration tests that need authenticated requests.
/// Overrides Dapr store registrations with InMemory implementations for tests.
/// </summary>
public class JwtAuthenticatedWebApplicationFactory : WebApplicationFactory<EventStoreProgram> {
    /// <summary>Gets the shared InMemoryCommandStatusStore instance used across all tests.</summary>
    public InMemoryCommandStatusStore StatusStore { get; } = new();

    /// <summary>Gets the shared InMemoryCommandArchiveStore instance used across all tests.</summary>
    public InMemoryCommandArchiveStore ArchiveStore { get; } = new();

    /// <summary>Gets the shared tenant-scoped in-memory correlation index.</summary>
    public InMemoryCommandCorrelationIndex CorrelationIndex { get; } = new();

    /// <summary>Gets the shared FakeCommandRouter instance used across all tests.</summary>
    public FakeCommandRouter Router { get; } = new() { FakeActor = new FakeAggregateActor() };

    internal static async Task<HttpResponseMessage> SendForTenantAsync(
        HttpClient client, HttpMethod method, string path, string tenant)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-Hexalith-Tenant", tenant);
        return await client.SendAsync(request).ConfigureAwait(false);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) {
        ArgumentNullException.ThrowIfNull(builder);
        _ = builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?> {
            ["Authentication:JwtBearer:Issuer"] = TestJwtTokenGenerator.Issuer,
            ["Authentication:JwtBearer:Audience"] = TestJwtTokenGenerator.Audience,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:SigningKey"] = TestJwtTokenGenerator.SigningKey,
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
            // H16: High rate limit to prevent existing tests from hitting rate limits
            ["EventStore:RateLimiting:PermitLimit"] = "10000",
        }));

        _ = builder.ConfigureServices(services => {
            // Remove the DaprCommandStatusStore registration and replace with InMemory
            ServiceDescriptor? statusDescriptor = services.FirstOrDefault(
                d => d.ServiceType == typeof(ICommandStatusStore));
            if (statusDescriptor is not null) {
                _ = services.Remove(statusDescriptor);
            }

            _ = services.AddSingleton<ICommandStatusStore>(StatusStore);

            // Remove the DaprCommandArchiveStore registration and replace with InMemory
            ServiceDescriptor? archiveDescriptor = services.FirstOrDefault(
                d => d.ServiceType == typeof(ICommandArchiveStore));
            if (archiveDescriptor is not null) {
                _ = services.Remove(archiveDescriptor);
            }

            _ = services.AddSingleton<ICommandArchiveStore>(ArchiveStore);

            ServiceDescriptor? indexDescriptor = services.FirstOrDefault(
                descriptor => descriptor.ServiceType == typeof(ICommandCorrelationIndex));
            if (indexDescriptor is not null) {
                _ = services.Remove(indexDescriptor);
            }

            _ = services.AddSingleton<ICommandCorrelationIndex>(CorrelationIndex);

            // Replace CommandRouter with fake (no DAPR actor infrastructure needed)
            TestServiceOverrides.ReplaceCommandRouter(services, Router);

            // The fake router tests exercise command handling after catalog admission.
            // Preserve the gateway eligibility check in the same pipeline position for queries.
            for (int index = 0; index < services.Count; index++) {
                ServiceDescriptor descriptor = services[index];
                if (descriptor.ImplementationType == typeof(RouteCatalogEligibilityBehavior<,>)) {
                    services[index] = ServiceDescriptor.Describe(
                        typeof(IPipelineBehavior<SubmitQuery, SubmitQueryResult>),
                        typeof(RouteCatalogEligibilityBehavior<SubmitQuery, SubmitQueryResult>),
                        descriptor.Lifetime);
                }
            }

            _ = services.Replace(ServiceDescriptor.Transient<SubmitCommandHandler>(provider => new SubmitCommandHandler(
                provider.GetRequiredService<ICommandStatusStore>(),
                provider.GetRequiredService<ICommandArchiveStore>(),
                provider.GetRequiredService<ICommandRouter>(),
                provider.GetService<ICommandActivityTracker>(),
                provider.GetService<IStreamActivityTracker>(),
                provider.GetRequiredService<IProjectionUpdateOrchestrator>(),
                provider.GetRequiredService<ILogger<SubmitCommandHandler>>(),
                provider.GetService<ICommandCorrelationIndex>(),
                provider.GetService<IProjectionActivationOutbox>(),
                provider.GetService<IIdempotencyAdmissionCoordinator>(),
                provider.GetService<IConfiguration>(),
                projectionActivationWorker: provider.GetService<ProjectionActivationWorkerCapability>(),
                commandPreAdmissionAuthorizer: provider.GetService<ICommandPreAdmissionAuthorizer>())));

            // Remove Dapr health checks that require a running sidecar
            TestServiceOverrides.RemoveDaprHealthChecks(services);
        });
    }
}
