using System.Text.Json.Serialization;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents a single normalized workload/resource and its sidecar, health, binding, and identity posture.
/// </summary>
/// <param name="ResourceName">The logical orchestration or manifest resource name.</param>
/// <param name="AppId">The Dapr sidecar application identifier.</param>
/// <param name="ReceivingSidecarConfigName">The Dapr Configuration <c>metadata.name</c> bound to this receiving sidecar, if any.</param>
/// <param name="ReceivingSidecarConfigFile">The file name of the bound Dapr Configuration YAML, if any.</param>
/// <param name="AclDefaultAction">The sidecar-level <c>spec.accessControl.defaultAction</c>, if an ACL configuration is bound.</param>
/// <param name="AclTrustDomain">The sidecar-level <c>spec.accessControl.trustDomain</c>, if an ACL configuration is bound.</param>
/// <param name="AppHealthEnabled">Whether Dapr application health probing is enabled for this sidecar.</param>
/// <param name="AppHealthPath">The configured Dapr app health check path (for example <c>/alive</c>), if enabled.</param>
/// <param name="DaprHttpPort">The explicit Dapr HTTP port if pinned, or <see langword="null"/> when dynamic.</param>
/// <param name="PlacementHostAddress">The configured Dapr placement host address, if set.</param>
/// <param name="SchedulerHostAddress">The configured Dapr scheduler host address, if set.</param>
/// <param name="ReferencedComponents">The sorted Dapr component names referenced or mounted by this workload.</param>
/// <param name="MountedResourceFiles">The sorted YAML file names mounted into the sidecar via <c>--resources-path</c>.</param>
/// <param name="MountsIsolatedEmptyResourcesDirectory">Whether an invocation-only sidecar mounts an explicit isolated empty directory.</param>
/// <param name="ReaderAndStoreBindings">Exact configuration-key-to-component-name bindings for state, checkpoint, read-model, and pub/sub readers/writers.</param>
/// <param name="ComponentPathKeys">The sorted configuration keys used to resolve component or resiliency file paths.</param>
/// <param name="PrincipalReferences">Value-free principal, workload identity, or secret reference names.</param>
/// <param name="AdminProfile">Explicit Admin profile selection.</param>
/// <param name="HasOwnerEndpoint">Presence of an owner endpoint binding without retaining its value.</param>
/// <param name="ReceivingPolicySha256">Digest of the policy selected for a live sidecar, when measured.</param>
/// <param name="ResiliencyPolicySha256">Digest of the resiliency file mounted into a live sidecar, when measured.</param>
/// <param name="ReceivingSidecarConfigRelativePath">Repository-relative path of the selected receiving policy YAML, when known.</param>
/// <param name="ResiliencyConfigRelativePath">Repository-relative path of the selected resiliency YAML, when known.</param>
public sealed record WorkloadTopologyEntry(
    string ResourceName,
    string AppId,
    string? ReceivingSidecarConfigName,
    string? ReceivingSidecarConfigFile,
    string? AclDefaultAction,
    string? AclTrustDomain,
    bool AppHealthEnabled,
    string? AppHealthPath,
    int? DaprHttpPort,
    string? PlacementHostAddress,
    string? SchedulerHostAddress,
    IReadOnlyList<string> ReferencedComponents,
    IReadOnlyList<string> MountedResourceFiles,
    bool MountsIsolatedEmptyResourcesDirectory,
    IReadOnlyDictionary<string, string> ReaderAndStoreBindings,
    IReadOnlyList<string> ComponentPathKeys,
    IReadOnlyList<string> PrincipalReferences,
    string? AdminProfile = null,
    bool HasOwnerEndpoint = false,
    string? ReceivingPolicySha256 = null,
    string? ResiliencyPolicySha256 = null,
    [property: JsonIgnore] string? ReceivingSidecarConfigRelativePath = null,
    [property: JsonIgnore] string? ResiliencyConfigRelativePath = null);
