using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;

/// <summary>
/// Creates a test server with admin controllers, authorization pipeline, real durable audit state store,
/// and mock domain command/query services.
/// Mock services are registered as singletons so tests can fetch them via
/// <see cref="GetService{T}"/> and assert/configure behavior across the HTTP boundary.
/// </summary>
public sealed class AdminTestHost : IDisposable {
    private readonly WebApplication _app;

    /// <summary>Gets the in-memory DAPR state store backing durable Admin audit persistence and readback.</summary>
    public InMemoryDaprStateClient AuditStateClient { get; }

    /// <summary>Gets the time provider used by durable audit store, coordinator, query service, and reconciler.</summary>
    public TimeProvider TimeProvider { get; }

    public AdminTestHost(TimeProvider? timeProvider = null, Action<AdminServerOptions>? configureOptions = null, InMemoryDaprStateClient? state = null) {
        AuditStateClient = state ?? new();
        TimeProvider = timeProvider ?? TimeProvider.System;
        WebApplicationBuilder builder = WebApplication.CreateBuilder();

        _ = builder.Services.AddAdminApi(builder.Configuration);
        _ = builder.Services.PostConfigure<AdminServerOptions>(opts => opts.AuditReconciliationEnabled = false);
        if (configureOptions is not null) {
            _ = builder.Services.PostConfigure(configureOptions);
        }

        _ = builder.Services.AddAuthentication(AdminTestBearer.Scheme).AddJwtBearer(AdminTestBearer.Configure);
        _ = builder.Services.AddAuthorization(options => options.AddPolicy("EventStoreHuman", policy =>
            policy.AddAuthenticationSchemes(AdminTestBearer.Scheme).RequireAuthenticatedUser()));
        _ = builder.Services.AddControllers()
            .AddApplicationPart(typeof(AdminStreamsController).Assembly);

        // Override DAPR-backed services with NSubstitute mocks (singleton so the same instance is
        // visible to both the request pipeline and the test code that asserts Received(...)).
        _ = builder.Services.AddSingleton(_ => Substitute.For<DaprClient>());
        _ = builder.Services.AddSingleton<IAdminAuditStore>(sp => new DaprAdminAuditStore(
            AuditStateClient,
            sp.GetRequiredService<IOptions<AdminServerOptions>>(),
            sp.GetRequiredService<ILogger<DaprAdminAuditStore>>(),
            TimeProvider));
        _ = builder.Services.AddSingleton<IAdminAuditEvidenceResolver>(sp => new DaprAdminAuditEvidenceResolver(
            AuditStateClient,
            sp.GetRequiredService<IOptions<AdminServerOptions>>(),
            sp.GetRequiredService<ILogger<DaprAdminAuditEvidenceResolver>>(),
            TimeProvider));
        _ = builder.Services.AddScoped(sp => new AdminMutationAuditCoordinator(
            sp.GetRequiredService<IAdminAuditStore>(),
            sp.GetRequiredService<IAdminAuditEvidenceResolver>(),
            sp.GetRequiredService<IOptions<AdminServerOptions>>(),
            sp.GetRequiredService<ILogger<AdminMutationAuditCoordinator>>(),
            TimeProvider));
        _ = builder.Services.AddScoped<IAdminMutationAuditCoordinator>(sp => sp.GetRequiredService<AdminMutationAuditCoordinator>());
        _ = builder.Services.AddScoped<IAdminMutationAuditExecutor>(sp => sp.GetRequiredService<AdminMutationAuditCoordinator>());
        _ = builder.Services.AddScoped<IAdminAuditQueryService>(sp => new DaprAdminAuditQueryService(
            sp.GetRequiredService<IAdminAuditStore>(),
            sp.GetRequiredService<AdminAuditCursorCodec>(),
            sp.GetRequiredService<IOptions<AdminServerOptions>>(),
            TimeProvider));
        _ = builder.Services.AddSingleton(sp => new AdminAuditReconciliationService(
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<IOptions<AdminServerOptions>>(),
            sp.GetRequiredService<ILogger<AdminAuditReconciliationService>>(),
            TimeProvider));
        _ = builder.Services.AddSingleton(_ => Substitute.For<IHttpClientFactory>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IDaprInfrastructureQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IStreamQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IProjectionQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IProjectionCommandService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<ITypeCatalogService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IHealthQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IStorageQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IStorageCommandService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IDeadLetterQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IDeadLetterCommandService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<ITenantQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<ITenantCommandService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IBackupQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IBackupCommandService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IConsistencyQueryService>());
        _ = builder.Services.AddSingleton(_ => Substitute.For<IConsistencyCommandService>());

        _ = builder.WebHost.UseTestServer();

        _app = builder.Build();
        _ = _app.UseAuthentication();
        _ = _app.UseAuthorization();
        _ = _app.MapControllers();
        _app.StartAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Creates an HTTP client for the test server.
    /// </summary>
    public HttpClient CreateClient() => _app.GetTestClient();

    /// <summary>
    /// Resolves a service from the underlying host (singleton lifetime preferred for mocks).
    /// </summary>
    public T GetService<T>()
        where T : notnull => _app.Services.GetRequiredService<T>();

    /// <inheritdoc/>
    public void Dispose() {
        _app.StopAsync().GetAwaiter().GetResult();
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
