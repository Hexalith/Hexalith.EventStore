namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents one per-app DAPR <c>Configuration</c> secret scope entry under <c>spec.secrets.scopes</c>.
/// </summary>
/// <param name="SourceFile">The configuration YAML file name.</param>
/// <param name="AppId">The owning DAPR app ID.</param>
/// <param name="StoreName">The secret store name (for example <c>openbao</c> or <c>kubernetes</c>).</param>
/// <param name="DefaultAccess">The configured <c>defaultAccess</c> policy.</param>
/// <param name="AllowedSecrets">The explicitly allowed logical secret names.</param>
public sealed record DaprSecretScopeManifest(
    string SourceFile,
    string AppId,
    string StoreName,
    string DefaultAccess,
    IReadOnlyList<string> AllowedSecrets);
