using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.Tests.Shared;

internal static class HumanClaimsFixtures
{
    internal const string MixedShapes = """
        {"sub":"operator-1","tenants":"[\"TENANT-A\",\"tenant-b\"]","tenants":"tenant-c  tenant-b",
        "eventstore:tenant":["Tenant-A"],"tenant_id":"tenant-d","tid":"tenant-d",
        "domains":"Orders Inventory","eventstore:domain":"orders","domains":"shipping",
        "permissions":["admin:read","command:replay"],"eventstore:permission":"admin:read","permissions":"query:read",
        "eventstore:admin-role":"Admin"}
        """;

    internal static readonly string[] InvalidShapes =
    [
        """{"sub":"known-user","tenants":"[bad-claim"}""",
        """{"sub":"known-user","tenants":"[\"\\ud800\"]"}""",
        """{"sub":"known-user","tenants":[null]}""",
        """{"sub":"known-user","tenants":[false]}""",
        """{"sub":"known-user","tenants":[""]}""",
        """{"sub":"known-user","tenants":["tenant\tinvalid"]}""",
        """{"sub":"known-user","tenants":["ténant"]}""",
        """{"sub":"known-user","tenants":["system"]}""",
        """{"sub":"known-user","eventstore:tenant":["tenant-a","TENANT-A"]}""",
        """{"sub":"known-user","EventStore:Tenant":"tenant-a","permissions":"admin:read"}""",
        """{"sub":"known-user","eventstore:DOMAIN":"other-domain"}""",
        """{"sub":"known-user","eventstore:Permission":"other:operation"}""",
        """{"sub":"known-user","domains":["invalid:domain"]}""",
        """{"sub":"known-user","permissions":["query:read,admin:read"]}""",
        """{"sub":"known-user","global_admin":"true"}""",
        """{"sub":"known-user","global_admin":true,"global_admin":true}""",
        """{"sub":"known-user","global_admin":[true]}""",
        """{"sub":"known-user","global_admin":null}""",
        """{"sub":"known-user","global_admin":true,"eventstore:operation":"workload-assertion"}""",
        JsonSerializer.Serialize(new { sub = "known-user", tenants = Enumerable.Repeat("tenant-a", 65) }),
        JsonSerializer.Serialize(new { sub = "known-user", tenants = new string('a', 65) }),
        JsonSerializer.Serialize(new { sub = "known-user", permissions = new string('a', 513) }),
        JsonSerializer.Serialize(new { sub = "known-user", roles = new string('a', 513) }),
    ];

    internal static async Task<TokenValidatedContext> ValidateShapeAsync(string json, bool forwarded = false)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([], "test-authenticated-identity"));
        var context = new TokenValidatedContext(
            new DefaultHttpContext(), new AuthenticationScheme("Bearer", "Bearer", typeof(JwtBearerHandler)), new JwtBearerOptions())
        {
            Principal = principal,
            SecurityToken = new JsonWebToken($"{Base64UrlEncoder.Encode("""{"alg":"none"}""")}.{Base64UrlEncoder.Encode(json)}."),
        };
        if (forwarded)
        {
            await HumanClaimsNormalization.OnForwardedTokenValidatedAsync(context);
        }
        else
        {
            await HumanClaimsNormalization.OnHumanTokenValidatedAsync(context);
        }

        return context;
    }

    internal static string[] Snapshot(ClaimsIdentity identity) => identity.Claims
        .Where(static claim => claim.Type is "eventstore:tenant" or "eventstore:domain" or "eventstore:permission" or ClaimTypes.NameIdentifier)
        .Select(static claim => $"{claim.Type}={claim.Value}").Order(StringComparer.Ordinal).ToArray();

    internal static string[] ExpectedSnapshot() =>
    [
        "eventstore:domain=inventory", "eventstore:domain=orders", "eventstore:domain=shipping",
        "eventstore:permission=admin:read", "eventstore:permission=command:replay", "eventstore:permission=query:read",
        "eventstore:tenant=tenant-a", "eventstore:tenant=tenant-b", "eventstore:tenant=tenant-c", "eventstore:tenant=tenant-d",
        $"{ClaimTypes.NameIdentifier}=operator-1",
    ];
}
