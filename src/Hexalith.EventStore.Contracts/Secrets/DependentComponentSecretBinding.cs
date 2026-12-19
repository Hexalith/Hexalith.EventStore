namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents one credential binding inside a production DAPR state-store or pub/sub component manifest.
/// </summary>
/// <param name="SourceFile">The component YAML file name.</param>
/// <param name="ComponentName">The component <c>metadata.name</c>.</param>
/// <param name="AuthSecretStore">The declared <c>auth.secretStore</c> value, if present.</param>
/// <param name="Scopes">The component <c>scopes</c> app IDs.</param>
/// <param name="MetadataValues">Plaintext or placeholder <c>spec.metadata</c> scalar values keyed by metadata name.</param>
/// <param name="SecretKeyRefs">Structured <c>secretKeyRef</c> bindings mapping metadata name to <c>(SecretName, Key)</c>.</param>
public sealed record DependentComponentSecretBinding(
    string SourceFile,
    string ComponentName,
    string? AuthSecretStore,
    IReadOnlyList<string> Scopes,
    IReadOnlyDictionary<string, string> MetadataValues,
    IReadOnlyDictionary<string, (string SecretName, string Key)> SecretKeyRefs);
