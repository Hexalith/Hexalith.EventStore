namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Classifies the authorization and isolation scope of an audited Admin operation.
/// </summary>
public enum AdminAuditScopeKind {
    /// <summary>Scoped to one explicit canonical tenant identifier.</summary>
    Tenant = 0,

    /// <summary>Global administrator operation without a single tenant partition.</summary>
    Global = 1,

    /// <summary>Explicitly selected platform-wide scope (<c>platform:eventstore-admin</c>).</summary>
    Platform = 2,

    /// <summary>Unscoped or unauthenticated denial where no tenant or target scope may be disclosed.</summary>
    Unscoped = 3,
}
