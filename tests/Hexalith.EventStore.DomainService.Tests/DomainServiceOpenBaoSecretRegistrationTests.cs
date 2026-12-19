using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Verifies that <see cref="EventStoreDomainServiceExtensions.AddEventStoreDomainService"/> registers
/// <see cref="IApplicationSecretProvider"/> and the <c>dapr-secretstore</c> readiness health check for
/// domain-service OpenBao OIDC workload credentials (AD-24, AD-36, Story 7.6).
/// </summary>
public sealed class DomainServiceOpenBaoSecretRegistrationTests
{
    [Fact]
    public async Task AddEventStoreDomainService_RegistersDaprSecretProviderAndReadinessHealthCheck()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:WorkloadIssuer:ClientSecretStoreName"] = "openbao",
            ["Authentication:WorkloadIssuer:ClientSecretName"] = "sample/oidc-workload-client",
            ["Authentication:WorkloadIssuer:ClientSecretGeneration"] = "gen-1",
        });

        _ = builder.AddEventStoreDomainService();

        // Replace provider with a deterministic substitute to verify readiness check wiring.
        IApplicationSecretProvider secretProvider = Substitute.For<IApplicationSecretProvider>();
        _ = secretProvider.ValidateReadinessAsync(Arg.Any<SecretMapDescriptor>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult(new SecretReadinessSnapshot(
                "sample/oidc-workload-client",
                IsReady: true,
                AcknowledgedGeneration: "gen-1",
                LastSuccessfulRefreshUtc: DateTimeOffset.UtcNow,
                CacheExpiresAtUtc: DateTimeOffset.UtcNow.AddMinutes(5),
                FailureCategory: null)));

        // Verify the real registration exists before overriding with the test substitute.
        builder.Services.ShouldContain(static sd => sd.ServiceType == typeof(IApplicationSecretProvider));

        _ = builder.Services.AddSingleton(secretProvider);
        using WebApplication app = builder.Build();

        HealthCheckServiceOptions healthOptions = app.Services
            .GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value;

        HealthCheckRegistration registration = healthOptions.Registrations
            .Single(static r => r.Name == "dapr-secretstore");
        registration.FailureStatus.ShouldBe(HealthStatus.Unhealthy);
        registration.Tags.ShouldContain("ready");

        IHealthCheck check = registration.Factory(app.Services);
        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext());
        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Data["secret:sample/oidc-workload-client:ready"].ShouldBe(true);
        result.Data["secret:sample/oidc-workload-client:generation"].ShouldBe("gen-1");
    }
}
