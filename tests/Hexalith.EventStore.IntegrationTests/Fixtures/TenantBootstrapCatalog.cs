using System.Security.Cryptography;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Testing;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.DomainService;
using Hexalith.Tenants.Contracts.Routing;
using Hexalith.Tenants.Server.Routing;

namespace Hexalith.EventStore.IntegrationTests.Fixtures;

/// <summary>Enrols the Tenants owner's bound bootstrap and read routes for this disposable Development application.</summary>
internal static class TenantBootstrapCatalog
{
    internal static DevelopmentRouteCatalogComposition Compose(IDistributedApplicationTestingBuilder builder,
        string stateStorePath, DevelopmentRouteCatalogCompositionOptions options)
    {
        var gateway = builder.CreateResourceBuilder<ProjectResource>("eventstore");
        var tenants = builder.CreateResourceBuilder<ProjectResource>("tenants");
        var api = builder.CreateResourceBuilder<ProjectResource>("tenants-api");
        var signingKey = builder.CreateResourceBuilder<ParameterResource>("local-auth-signing-key");
        api.WithEnvironment("EventStore__Authentication__SigningKey", signingKey)
            .WithEnvironment("EventStore__DomainService__AppId", "tenants-api");

        // Match the owner AppHost. Only Tenants gets the per-run signing key for the delegated command.
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        var proofKey = builder.AddParameter("tenants-proof-key", () => privateKey, secret: true);
        tenants.WithEnvironment("Tenants__BootstrapBoundWorkloadEnabled", "true")
            .WithEnvironment("Authentication__WorkloadIssuer__Workload", "tenants")
            .WithEnvironment("Authentication__BoundStreamRead__PrivateKey", proofKey);
        gateway.WithEnvironment("Authentication__BoundStreamRead__PublicKeys__tenants", Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()))
            .WithEnvironment("Authentication__BoundStreamRead__AllowedDomains__tenants", "tenants,global-administrators")
            .WithEnvironment("Authentication__BoundCommand__AllowedDomains__tenants", "global-administrators")
            .WithEnvironment("Authentication__DaprInternal__AllowedCallers__0", "tenants");

        DevelopmentRouteCatalogInvocation[] calls = EventStoreDomainServiceRoutes.Operational
            .Select(route => new DevelopmentRouteCatalogInvocation(gateway, route.Route, ["POST"])).ToArray();
        return builder.AddEventStoreDevelopmentRouteCatalog(gateway,
            [new(tenants, typeof(TenantCatalogDeclarations).Assembly, typeof(TenantIntentAdapters).Assembly)],
            [new(gateway, [new(tenants, "/api/v1/commands/bound/workload", ["POST"]),
                new(tenants, "/api/v1/streams/read/workload", ["POST"]),
                new(api, "/api/v1/commands", ["POST"]), new(api, "/api/v1/queries", ["POST"]),
                new(api, "/ready", ["GET"])]) { TechnicalHttp = true },
                new(tenants, calls), new(api, [])],
            stateStorePath, options);
    }
}
