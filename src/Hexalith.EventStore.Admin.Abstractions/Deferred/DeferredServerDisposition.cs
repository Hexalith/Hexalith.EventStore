namespace Hexalith.EventStore.Admin.Abstractions.Deferred;

/// <summary>
/// Describes how <c>Hexalith.EventStore.Admin.Server</c> handles a cataloged capability.
/// </summary>
public enum DeferredServerDisposition {
    /// <summary>
    /// Retained authenticated route that returns typed HTTP 501 Not Implemented after auth,
    /// canonical tenant, and bounded input validation, performing zero downstream work.
    /// </summary>
    NotImplemented501 = 0,

    /// <summary>
    /// Route that returns typed HTTP 501 Not Implemented when its feature gate is disabled,
    /// after auth and bounded input validation, performing zero downstream work.
    /// </summary>
    ConditionalNotImplemented501 = 1,

    /// <summary>
    /// Preserved Story 22.7c admission route that returns HTTP 503 with <c>DeferredValidation</c>.
    /// </summary>
    DeferredValidation503 = 2,

    /// <summary>
    /// Implemented server route backed by active EventStore execution.
    /// </summary>
    Implemented = 3,

    /// <summary>
    /// Capability has no dedicated Admin.Server HTTP route in this release.
    /// </summary>
    NoServerRoute = 4,
}
