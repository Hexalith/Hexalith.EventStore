namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents a parsed per-app OpenBao HCL policy file.
/// </summary>
/// <param name="SourceFile">The policy HCL file name.</param>
/// <param name="AppId">The owning DAPR app ID.</param>
/// <param name="PathCapabilities">Map of policy path to granted capability tokens.</param>
public sealed record OpenBaoPolicyManifest(
    string SourceFile,
    string AppId,
    IReadOnlyDictionary<string, IReadOnlyList<string>> PathCapabilities);
