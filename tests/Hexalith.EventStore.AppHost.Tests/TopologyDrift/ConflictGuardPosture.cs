namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Captures conflict-guard mode, guarded-init/restore posture, and qualified runtime/SDK/component versions.
/// </summary>
/// <param name="ConflictGuardMode">The write-once/conflict-guard enforcement mode for actor event state.</param>
/// <param name="GuardedInitRestorePosture">The normalized guarded initialization, recovery, and replay posture.</param>
/// <param name="DaprRuntimeVersion">The bound Dapr sidecar runtime version.</param>
/// <param name="DaprSdkVersion">The bound Dapr .NET SDK version.</param>
/// <param name="AspireAppHostSdkVersion">The bound Aspire AppHost SDK version.</param>
/// <param name="AspireHostingDaprVersion">The bound Aspire Dapr hosting integration version.</param>
/// <param name="QualifiedComponentVersions">Exact mapping of Dapr component types to their qualified versions.</param>
public sealed record ConflictGuardPosture(
    string ConflictGuardMode,
    string GuardedInitRestorePosture,
    string DaprRuntimeVersion,
    string DaprSdkVersion,
    string AspireAppHostSdkVersion,
    string AspireHostingDaprVersion,
    IReadOnlyDictionary<string, string> QualifiedComponentVersions);
