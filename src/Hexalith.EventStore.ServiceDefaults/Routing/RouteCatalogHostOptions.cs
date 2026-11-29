using Hexalith.EventStore.Contracts.Routing;

namespace Hexalith.EventStore.ServiceDefaults.Routing;

/// <summary>Explicit local composition facts. Absence is a readiness and dispatch failure.</summary>
public sealed class RouteCatalogHostOptions
{
    /// <summary>Gets or sets the independently observed local host identity.</summary>
    public RouteCatalogHostIdentity? Identity { get; set; }

    /// <summary>Gets or sets the exact profile. Development fixtures never authorize production.</summary>
    public string Profile { get; set; } = string.Empty;

    /// <summary>Gets or sets whether an explicitly separate Development fixture is enabled.</summary>
    public bool DevelopmentFixture { get; set; }

    /// <summary>Gets or sets the independently configured exact Dapr recipients of catalog control calls.</summary>
    public IReadOnlyList<string> ControlPlaneAppIds { get; set; } = [];

    /// <summary>Gets or sets explicit v2 invocation intent and owned-coordinate enforcement for technical cohorts.</summary>
    public bool RequireTechnicalHttpBinding { get; set; }

    /// <summary>Gets or sets whether scoped exact-input computation reuse and short local admission phases are enabled.</summary>
    /// <remarks>Default true; fresh catalog, host, trust, native-read and full image/loaded-MVID observations remain required.</remarks>
    public bool ScopedDecodeReuse { get; set; } = true;

    /// <summary>Gets or sets the retained selector for coordinating local lease completion with admission.</summary>
    /// <remarks>Local lease completion now always shares the admission gate; this binding is kept for configuration
    /// compatibility and diagnostics. No lifecycle, remote enrollment, durable fence or fresh validation semantics change.</remarks>
    public bool SerializeLocalLeaseRelease { get; set; }

    /// <summary>Gets or sets whether bounded deterministic catalog, binding and exact image inputs are retained on this host.</summary>
    /// <remarks>Default true; reuse requires current complete input equality. No state, ETag, host admission, trust, permission or dispatch result is retained.</remarks>
    public bool RetainValidatedCatalogBytes { get; set; } = true;

    /// <summary>Maximum allowed bounded freshness window for reusing a verified local host observation.</summary>
    internal static readonly TimeSpan MaximumHostObservationReuseWindow = TimeSpan.FromSeconds(10);

    /// <summary>Gets or sets the bounded freshness window for reusing a verified local host observation within an unchanged committed generation on hot-path read-only and active-generation admissions.</summary>
    /// <remarks>Default 2 seconds (bounded to 0..10 seconds) when <see cref="ScopedDecodeReuse"/> and <see cref="RetainValidatedCatalogBytes"/> are enabled; set to <see cref="TimeSpan.Zero"/> to require a full host capture on every admission. Standalone acquisitions (<c>AcquireAsync</c>), CAS retries, lifecycle transitions, readback, configuration reloads, endpoint-source changes, and identity/profile/coordinate/generation drift always force a fresh host capture.</remarks>
    public TimeSpan HostObservationReuseWindow { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Gets or sets whether overlapping technical HTTP dispatches share a single active-generation durable fence.</summary>
    /// <remarks>Default true to preserve co-sourced SM4 performance. Set to false during mixed-version rolling upgrades
    /// with pre-Axis 3B authority writers so this host emits only standalone fences without <c>SharedAdmissionSealed</c>.</remarks>
    public bool ShareActiveGenerationFences { get; set; } = true;

    /// <summary>Gets or sets explicit private Debug/Development reuse of this authority's live receiver scope for nested metadata transport.</summary>
    /// <remarks>Default false; independent receivers still acquire fresh authority, and the parent's actual fence and remote enrollment remain owned by its receiver.</remarks>
    public bool ReuseHeldMetadataDispatch { get; set; }

    /// <summary>Gets or sets the owner factory for a separate redirect-disabled invocation primary transport.
    /// Custom transports require this factory; it must preserve their effective security/connection settings,
    /// return a separately owned handler and contain no application delegating handlers.</summary>
    public Func<HttpMessageHandler, HttpMessageHandler>? InvocationTransportFactory { get; set; }

    /// <summary>Gets or sets explicit private Development owner-sidecar read coordinates and owner-specific API credentials.</summary>
    public IReadOnlyList<DevelopmentActorStateOwner> DevelopmentActorStateOwners { get; set; } = [];

    internal DevelopmentActorStateOwnerBoundary? ActorStateOwnerBoundary { get; set; }

    /// <summary>Gets or sets the shared Dapr authority component. Dedicated authorities use keyPrefix name;
    /// legacy none components require an independently isolated backend when callers lack business-store access.</summary>
    public string StateStore { get; set; } = "route-catalog";

    /// <summary>Gets or sets the shared profile-specific state key.</summary>
    public string StateKey { get; set; } = "route-catalog-authority-v1";
}
