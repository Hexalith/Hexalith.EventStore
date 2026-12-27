using Hexalith.EventStore.Admin.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Cryptography;

namespace Hexalith.EventStore.Admin.UI.E2E;

/// <summary>Supplies disposable development credentials for the standalone UI hosts.</summary>
internal static class E2EAuthenticationSettings
{
    /// <summary>Issues a human bearer confined to this fixture's disposable host.</summary>
    internal static async Task<string> AuthorizationAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        return "Bearer " + await scope.ServiceProvider.GetRequiredService<AdminApiAccessTokenProvider>()
            .GetAccessTokenAsync().ConfigureAwait(false);
    }

    public static Dictionary<string, string?> Create()
        => new()
        {
            ["EventStore:Authentication:Issuer"] = "hexalith-e2e",
            ["EventStore:Authentication:Audience"] = "hexalith-eventstore",
            ["EventStore:Authentication:AllowedAlgorithms:0"] = "HS256",
            ["EventStore:Authentication:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["EventStore:Authentication:Subject"] = "e2e-user",
            ["EventStore:Authentication:GlobalAdmin"] = "true",
            ["EventStore:Authentication:Tenants:0"] = "tenant-a",
            ["EventStore:Authentication:Domains:0"] = "counter",
            ["EventStore:Authentication:Permissions:0"] = "admin:read",
            ["EventStore:Authentication:Permissions:1"] = "admin:write",
            ["DAPR_HTTP_ENDPOINT"] = E2EAdminApiHandler.Endpoint,
            ["DAPR_API_TOKEN"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            ["EventStore:AdminServer:AppId"] = E2EAdminApiHandler.AppId,
        };
}
