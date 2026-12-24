using System.ComponentModel.DataAnnotations;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Models.Tenants;

/// <summary>
/// Request to create a new tenant.
/// </summary>
/// <param name="TenantId">The tenant identifier, canonicalized at the request boundary.</param>
/// <param name="Name">The tenant name.</param>
/// <param name="Description">Optional tenant description.</param>
public record CreateTenantRequest(
    [Required][RegularExpression(@"^[A-Za-z0-9]([A-Za-z0-9-]{0,62}[A-Za-z0-9])?$")] string TenantId,
    [Required] string Name,
    string? Description)
{
    /// <summary>Validates the managed target before a client or service constructs a command.</summary>
    public AdminOperationResult? ValidateTenantId(out string canonical)
        => TenantProvisioningGuard.Validate(TenantId, out canonical) is string code
            ? new(false, "error-no-operation", TenantProvisioningGuard.Message, code)
            : null;
}
