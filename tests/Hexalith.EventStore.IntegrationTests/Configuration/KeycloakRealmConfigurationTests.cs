using System.Text.Json;

using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.Configuration;

/// <summary>
/// Validates the Keycloak realm JSON structure to prevent configuration regressions.
/// These tests parse the static realm file — no Keycloak/Aspire infrastructure needed.
/// </summary>
[Trait("Category", "Configuration")]
public class KeycloakRealmConfigurationTests {
    private static readonly Lazy<JsonElement> _realmRoot = new(LoadRealmJson);

    [Fact]
    public void AllUsers_HaveDeterministicIds() {
        JsonElement users = _realmRoot.Value.GetProperty("users");
        foreach (JsonElement user in users.EnumerateArray()) {
            string username = user.GetProperty("username").GetString()!;
            user.TryGetProperty("id", out JsonElement idElement)
                .ShouldBeTrue($"User '{username}' is missing a fixed 'id' field. " +
                    "Without it, Keycloak generates a random UUID for the 'sub' claim on each container rebuild, " +
                    "breaking bootstrap userId matching.");

            string id = idElement.GetString()!;
            id.ShouldNotBeNullOrWhiteSpace($"User '{username}' has an empty 'id' field.");
        }
    }

    [Fact]
    public void AdminUser_HasGlobalAdminAttribute() {
        JsonElement adminUser = FindUser("__HEXALITH_ADMIN_USERNAME__");
        JsonElement attributes = adminUser.GetProperty("attributes");
        attributes.TryGetProperty("global_admin", out JsonElement globalAdmin).ShouldBeTrue(
            "admin-user must have 'global_admin' attribute for RBAC bypass.");

        globalAdmin.EnumerateArray().ShouldContain(
            v => v.GetString() == "true",
            "admin-user global_admin attribute must contain 'true'.");
    }

    [Fact]
    public void PublicIssuerTenantGrantsExcludeReservedSystem()
    {
        foreach (JsonElement user in _realmRoot.Value.GetProperty("users").EnumerateArray())
        {
            if (user.GetProperty("attributes").TryGetProperty("tenants", out JsonElement tenants))
            {
                tenants.EnumerateArray().ShouldNotContain(v => string.Equals(v.GetString(), "system", StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    [Fact]
    public void BothLocalGlobalAdminMappersEmitOneNativeBooleanInTheAccessToken()
    {
        var mappers = _realmRoot.Value.GetProperty("clients").EnumerateArray()
            .Where(client => client.TryGetProperty("protocolMappers", out _))
            .SelectMany(client => client.GetProperty("protocolMappers").EnumerateArray())
            .Select(mapper => mapper.GetProperty("config"))
            .Where(config => config.TryGetProperty("claim.name", out JsonElement claim) && claim.GetString() == "global_admin")
            .ToArray();

        mappers.Length.ShouldBe(2);
        foreach (JsonElement mapper in mappers)
        {
            mapper.GetProperty("jsonType.label").GetString().ShouldBe("boolean");
            mapper.GetProperty("multivalued").GetString().ShouldBe("false");
            mapper.GetProperty("access.token.claim").GetString().ShouldBe("true");
        }
    }

    [Fact]
    public void LocalReadOnlyUserHasExplicitAdminReadPermission()
    {
        JsonElement reader = FindUser("readonly-user");
        reader.GetProperty("attributes").GetProperty("permissions").EnumerateArray()
            .ShouldContain(value => value.GetString() == "admin:read");
    }

    private static JsonElement FindUser(string username) {
        JsonElement users = _realmRoot.Value.GetProperty("users");
        foreach (JsonElement user in users.EnumerateArray()) {
            if (user.GetProperty("username").GetString() == username) {
                return user;
            }
        }

        throw new InvalidOperationException($"User '{username}' not found in realm JSON.");
    }

    private static JsonElement LoadRealmJson() {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null) {
            string candidate = Path.Combine(directory, "src", "Hexalith.EventStore.AppHost", "KeycloakRealms", "hexalith-realm.json");
            if (File.Exists(candidate)) {
                string json = File.ReadAllText(candidate);
                return JsonDocument.Parse(json).RootElement;
            }

            directory = Path.GetDirectoryName(directory);
        }

        throw new FileNotFoundException(
            "Could not find hexalith-realm.json. Searched from " + AppContext.BaseDirectory + " upwards.");
    }
}
