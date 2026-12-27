using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Tenants operations.</summary>
public sealed class AdminTenantsClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminTenantsClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Tenants.ListTenants through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<TenantSummary>>> ListTenantsAsync(CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<TenantSummary>>("tenants.list", ct);

    /// <summary>Calls Tenants.GetTenantDetail through the shared Admin transport.</summary>
    public Task<AdminResult<TenantDetail>> GetTenantDetailAsync(string tenantId, CancellationToken ct = default)
        => _transport.SendAsync<TenantDetail>("tenants.detail.read", ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Tenants.GetTenantUsers through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<TenantUser>>> GetTenantUsersAsync(string tenantId, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<TenantUser>>("tenants.users.read", ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Tenants.CreateTenant through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.TenantsCreate, ct,
            body: request is not null && request.ValidateTenantId(out string tenant) is null ? request with { TenantId = tenant } : null,
            valid: request is not null && request.ValidateTenantId(out _) is null && AdminInput.Text(request.Name) && request.Description?.Length is not > 1024);

    /// <summary>Calls Tenants.DisableTenant through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> DisableTenantAsync(string tenantId, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.TenantsDisable, ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Tenants.EnableTenant through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> EnableTenantAsync(string tenantId, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.TenantsEnable, ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Tenants.AddUserToTenant through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> AddUserToTenantAsync(string tenantId, string userId, string role, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.TenantsUserAdd, ct,
            [("tenantId", tenantId)],
            body: new AddTenantUserRequest(userId, role),
            valid: AdminInput.Text(userId) && IsRole(role));

    /// <summary>Calls Tenants.RemoveUserFromTenant through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> RemoveUserFromTenantAsync(string tenantId, string userId, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.TenantsUserRemove, ct,
            [("tenantId", tenantId)],
            body: new RemoveTenantUserRequest(userId),
            valid: AdminInput.Text(userId));

    /// <summary>Calls Tenants.ChangeUserRole through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ChangeUserRoleAsync(string tenantId, string userId, string newRole, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.TenantsUserChangeRole, ct,
            [("tenantId", tenantId)],
            body: new ChangeTenantUserRoleRequest(userId, newRole),
            valid: AdminInput.Text(userId) && IsRole(newRole));

    private static bool IsRole(string? role)
        => role is not null && AdminInput.Text(role) && role.Trim().ToLowerInvariant() is "tenantowner" or "tenantcontributor" or "tenantreader";
}
