namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// One entry in the closed Story 7.3 Admin mutation coverage classification inventory.
/// </summary>
/// <param name="ActionName">Canonical kebab-case action name.</param>
/// <param name="OperationKind">Classification (state-mutating, read-only, deferred 501, background, or deferred no-route).</param>
/// <param name="ControllerType">Simple controller class name, or <see langword="null"/> for non-HTTP entries.</param>
/// <param name="ControllerAction">Controller method name, or <see langword="null"/> for non-HTTP entries.</param>
/// <param name="HttpMethod">HTTP verb, or <see langword="null"/> for non-HTTP entries.</param>
/// <param name="RouteTemplate">Canonical HTTP route template, or <see langword="null"/> for non-HTTP entries.</param>
/// <param name="ScopeKind">Authorization scope kind.</param>
/// <param name="SafeTargetIdentityFormat">Bounded safe target identity pattern (never secrets or raw payloads).</param>
/// <param name="RequiredPermission">Required Admin authorization policy and permission context.</param>
/// <param name="MutationOwner">Owning service/subsystem executing the mutation, or <c>None</c>.</param>
/// <param name="EvidenceSource">Authoritative business evidence source used for confirmation and reconciliation.</param>
/// <param name="AuditIntegrationPoint">Shared audit integration seam or explicit non-audit reason.</param>
public sealed record AdminMutationAuditCatalogEntry(
    string ActionName,
    AdminAuditOperationKind OperationKind,
    string? ControllerType,
    string? ControllerAction,
    string? HttpMethod,
    string? RouteTemplate,
    AdminAuditScopeKind ScopeKind,
    string SafeTargetIdentityFormat,
    string RequiredPermission,
    string MutationOwner,
    string EvidenceSource,
    string AuditIntegrationPoint);
