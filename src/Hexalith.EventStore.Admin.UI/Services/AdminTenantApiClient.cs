using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminTenantApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminTenantApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<IReadOnlyList<TenantSummary>> ListTenantsAsync(CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Tenants.ListTenantsAsync(ct), ct);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<TenantDetail?> GetTenantDetailAsync(string tenantId, CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Tenants.GetTenantDetailAsync(tenantId, ct), ct, optional: true, tenantCommand: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<IReadOnlyList<TenantUser>> GetTenantUsersAsync(string tenantId, CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Tenants.GetTenantUsersAsync(tenantId, ct), ct);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<AdminOperationResult?> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default)
        => (request ?? throw new ArgumentNullException(nameof(request))).ValidateTenantId(out _) is { } failure
            ? Task.FromResult<AdminOperationResult?>(failure)
            : AdminUiAdapter.OptionalAsync(_api.Client.Tenants.CreateTenantAsync(request, ct), ct, tenantCommand: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<AdminOperationResult?> DisableTenantAsync(string tenantId, CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Tenants.DisableTenantAsync(tenantId, ct), ct, tenantCommand: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<AdminOperationResult?> EnableTenantAsync(string tenantId, CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Tenants.EnableTenantAsync(tenantId, ct), ct, tenantCommand: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<AdminOperationResult?> AddUserToTenantAsync(string tenantId, string userId, string role, CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Tenants.AddUserToTenantAsync(tenantId, userId, role, ct), ct, tenantCommand: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<AdminOperationResult?> RemoveUserFromTenantAsync(string tenantId, string userId, CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Tenants.RemoveUserFromTenantAsync(tenantId, userId, ct), ct, tenantCommand: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<AdminOperationResult?> ChangeUserRoleAsync(string tenantId, string userId, string newRole, CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Tenants.ChangeUserRoleAsync(tenantId, userId, newRole, ct), ct, tenantCommand: true);
}
