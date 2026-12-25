using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;

using Shouldly;

namespace Hexalith.EventStore.Contracts.Tests.Identity;

/// <summary>Checks provisioning against the public tenant grammar and the retained platform operations.</summary>
public sealed class TenantProvisioningGuardTests
{
    /// <summary>Every ASCII case permutation receives the same refusal and no routable target.</summary>
    [Fact]
    public void ReservedCasePermutationsHaveNoCanonicalOutput()
    {
        for (int mask = 0; mask < 64; mask++)
        {
            string value = new("system".Select((c, i) => (mask & (1 << i)) == 0 ? c : char.ToUpperInvariant(c)).ToArray());
            TenantProvisioningGuard.Validate(value, out string canonical).ShouldBe("tenant-id-reserved");
            canonical.ShouldBeEmpty();
        }
    }

    /// <summary>Preserves the distinction between malformed identifiers and valid near matches.</summary>
    [Theory]
    [InlineData(null, "")]
    [InlineData("ſystem", "")]
    [InlineData("system\u200b", "")]
    [InlineData("system\0", "")]
    [InlineData("system\r\n", "")]
    [InlineData(" system", "")]
    [InlineData("SYSTEM-1", "system-1")]
    [InlineData("systemic", "systemic")]
    [InlineData("system--1", "system--1")]
    public void SyntaxPrecedesReservation(string? input, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        TenantProvisioningGuard.Validate(input, out string canonical).ShouldBe(expected.Length == 0 ? "invalid-request" : null);
        canonical.ShouldBe(expected);
    }

    /// <summary>Preserves the owner aggregate grammar and rejects ambiguous or undecodable payloads.</summary>
    [Theory]
    [InlineData("CreateTenant", "team.blue", """{"tenantId":"team.blue"}""", null)]
    [InlineData("CreateTenant", "sales_eu", """{"TenantId":"sales_eu"}""", null)]
    [InlineData("CreateTenant", "Acme", """{"tenantId":"acme"}""", "invalid-request")]
    [InlineData("CreateTenant", "acme", """{"tenantId":"\ud800"}""", "invalid-request")]
    [InlineData("CreateTenant", "acme", """{"\ud800":"a","tenantId":"acme"}""", "invalid-request")]
    [InlineData("create-synthetic-tenant", "system", """{"tenantId":"system"}""", "tenant-id-reserved")]
    [InlineData("CreateSyntheticTenant", "SYSTEM", """{"TenantId":"SYSTEM"}""", "tenant-id-reserved")]
    [InlineData("Hexalith.Tenants.Contracts.Commands.CreateSyntheticTenant, Hexalith.Tenants.Contracts", "SyStEm", """{"tenantId":"SyStEm"}""", "tenant-id-reserved")]
    [InlineData("create-synthetic-tenant", "system-1", """{"tenantId":"system-1"}""", null)]
    [InlineData("CreateSyntheticTenant", "systemic", """{"tenantId":"systemic"}""", null)]
    public void ManagedAddressMustMatchExactPayload(string commandType, string address, string body, string? code)
    {
        var request = new SubmitCommandRequest("example", "platform:tenants", "tenants", address, commandType,
            JsonSerializer.Deserialize<JsonElement>(body));
        TenantProvisioningGuard.ValidateCommand(request).ShouldBe(code);
    }

    /// <summary>Internal platform identities and unrelated aggregates remain outside the creation rule.</summary>
    [Theory]
    [InlineData("global-administrators", "BootstrapGlobalAdmin")]
    [InlineData("global-administrators", "set-global-administrator")]
    [InlineData("inventory", "CreateTenant")]
    [InlineData("tenants", "UpdateTenant")]
    public void OtherOperationsRetainTheirStorageContracts(string domain, string command)
    {
        var request = new SubmitCommandRequest("example", "system", domain, "system", command,
            JsonSerializer.SerializeToElement(new { tenantId = "system" }));
        TenantProvisioningGuard.ValidateCommand(request).ShouldBeNull();
    }
}
