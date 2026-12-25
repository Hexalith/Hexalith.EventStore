using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Routing;

namespace Hexalith.EventStore.Contracts.Identity;

/// <summary>Validates the managed tenant being created, independently of the platform storage scope.</summary>
public static class TenantProvisioningGuard
{
    /// <summary>The public field in a provisioning error.</summary>
    public const string Field = "tenantId";

    /// <summary>The stable refusal for a well-formed but reserved identifier.</summary>
    public const string ReservedCode = "tenant-id-reserved";

    /// <summary>The existing classification for malformed input.</summary>
    public const string InvalidCode = "invalid-request";

    /// <summary>A bounded explanation that discloses no resource information.</summary>
    public const string Message = "This tenant ID cannot be used.";

    /// <summary>Returns a validation code on failure or a canonical managed identifier on success.</summary>
    public static string? Validate(string? value, out string canonical)
        => TenantCanonicalizer.TryCanonicalize(value, out canonical, out bool reserved)
            ? null : reserved ? ReservedCode : InvalidCode;

    /// <summary>Recognizes the Tenants creation contracts and their cataloged CLR discriminator aliases.</summary>
    private static bool IsCreation(string? domain, string? commandType)
        => domain == "tenants" && commandType is not null
            && CommandDiscriminatorCompatibility.LookupKey(commandType)
                is "create-tenant" or "CreateTenant" or "create-synthetic-tenant" or "CreateSyntheticTenant"
                    or "create-run-tenant" or "CreateRunTenant";

    /// <summary>Checks both the authoritative aggregate address and the serialized managed identifier.</summary>
    public static string? ValidateCommand(SubmitCommandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return IsCreation(request.Domain, request.CommandType) ? ValidatePayload(request.AggregateId, request.Payload) : null;
    }

    /// <summary>Validates an archived creation before replay constructs another command.</summary>
    public static string? ValidateReplay(ArchivedCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!IsCreation(command.Domain, command.CommandType))
        {
            return null;
        }

        try
        {
            using var payload = JsonDocument.Parse(command.Payload);
            return ValidatePayload(command.AggregateId, payload.RootElement);
        }
        catch (JsonException)
        {
            return InvalidCode;
        }
    }

    /// <summary>Checks an exact Tenants aggregate address without changing its case-sensitive owner contract.</summary>
    public static string? ValidateAddress(string? address, string? tenantId)
    {
        if (Validate(address, out _) == ReservedCode || Validate(tenantId, out _) == ReservedCode)
        {
            return ReservedCode;
        }

        return address == tenantId && AggregateIdentity.IsValidAggregateId(address) ? null : InvalidCode;
    }

    private static string? ValidatePayload(string? address, JsonElement payload)
    {
        if (Validate(address, out _) == ReservedCode)
        {
            return ReservedCode;
        }

        if (payload.ValueKind != JsonValueKind.Object)
        {
            return InvalidCode;
        }

        try
        {
            JsonElement id = default;
            foreach (JsonProperty property in payload.EnumerateObject())
            {
                if (string.Equals(property.Name, Field, StringComparison.OrdinalIgnoreCase))
                {
                    if (id.ValueKind != JsonValueKind.Undefined)
                    {
                        return InvalidCode;
                    }

                    id = property.Value;
                }
            }

            return id.ValueKind == JsonValueKind.String ? ValidateAddress(address, id.GetString()) : InvalidCode;
        }
        catch (InvalidOperationException)
        {
            // JsonElement defers decoding escaped property names and string values until accessed.
            return InvalidCode;
        }
    }
}
