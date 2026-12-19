namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents a parsed DAPR OpenBao secret-store <c>Component</c> manifest for contract validation.
/// </summary>
/// <param name="SourceFile">The manifest file path or name.</param>
/// <param name="Name">The component <c>metadata.name</c>.</param>
/// <param name="Type">The component <c>spec.type</c>.</param>
/// <param name="Version">The component <c>spec.version</c>.</param>
/// <param name="Metadata">The component <c>spec.metadata</c> name/value pairs.</param>
/// <param name="Scopes">The component <c>scopes</c> app IDs.</param>
/// <param name="IsDevelopment">Whether this manifest is a labeled local-development fixture.</param>
public sealed record OpenBaoComponentManifest(
    string SourceFile,
    string Name,
    string Type,
    string Version,
    IReadOnlyDictionary<string, string> Metadata,
    IReadOnlyList<string> Scopes,
    bool IsDevelopment = false);
