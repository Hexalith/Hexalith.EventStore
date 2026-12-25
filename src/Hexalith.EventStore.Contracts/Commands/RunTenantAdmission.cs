using System.Text.Json;

using Hexalith.EventStore.Contracts.Routing;

namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>Reserved gateway metadata and the closed, direct staging lifecycle vocabulary.</summary>
public static class RunTenantAdmission
{
    /// <summary>Gateway-owned value identifying the originating client and surface.</summary>
    public const string Origin = "eventstore:run-tenant-origin";
    /// <summary>Admission generation rechecked at commit, never accepted from a request.</summary>
    public const string Grant = "eventstore:run-tenant-grant";
    /// <summary>Only the enrolled synthetic service surface may run the direct flow.</summary>
    public const string Client = "synthetic-service";

    /// <summary>Checks the raw target and immutable creation marker before model binding can discard duplicate or unknown fields.</summary>
    public static bool ValidPayload(JsonElement payload, string target, bool creation)
    {
        if (payload.ValueKind != JsonValueKind.Object) return false;
        var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in payload.EnumerateObject())
        {
            if (!fields.Add(item.Name)) return false;
            if (item.Name is "tenantId" or "TenantId" or "aggregateId" or "AggregateId")
            {
                if (item.Value.ValueKind != JsonValueKind.String || item.Value.GetString() != target) return false;
            }
            else if (!creation || item.Name is not ("isSynthetic" or "IsSynthetic") || item.Value.ValueKind != JsonValueKind.True)
                return false;
        }
        return fields.Contains("tenantId") && (!creation || fields.Contains("isSynthetic"));
    }

    /// <summary>Resolves exactly the two lifecycle commands, including catalog CLR aliases.</summary>
    public static string? Operation(string domain, string commandType)
        => domain != "tenants" ? null : CommandDiscriminatorCompatibility.LookupKey(commandType) switch
        {
            "create-run-tenant" or "CreateRunTenant" => "create-run-tenant",
            "disable-run-tenant" or "DisableRunTenant" => "disable-run-tenant",
            _ => null,
        };
}
