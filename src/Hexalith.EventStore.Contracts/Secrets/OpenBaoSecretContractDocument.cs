namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents the parsed structure of <c>deploy/dapr/openbao-secret-contract.yaml</c>.
/// </summary>
/// <param name="SchemaVersion">The contract schema version.</param>
/// <param name="ComponentName">The singleton secret-store component name (must be <c>openbao</c>).</param>
/// <param name="ComponentType">The DAPR component type (must be <c>secretstores.hashicorp.vault</c>).</param>
/// <param name="ComponentVersion">The DAPR component version (must be <c>v1</c>).</param>
/// <param name="VaultValueType">The Vault value mode (must be <c>map</c>).</param>
/// <param name="VaultKvUsePrefix">Whether KV prefixing is enabled (must be <see langword="true"/>).</param>
/// <param name="EnginePath">The OpenBao KV v2 mount path.</param>
/// <param name="VaultKvPrefix">The OpenBao KV v2 prefix.</param>
/// <param name="MinimumSupported27Branch">Minimum patched 2.7.x OpenBao server version.</param>
/// <param name="MinimumSupported26Branch">Minimum patched 2.6.x OpenBao server version.</param>
/// <param name="OpenBaoDefaultAccess">Required default secret scope access for <c>openbao</c> (must be <c>deny</c>).</param>
/// <param name="KubernetesDefaultAccess">Required default secret scope access for <c>kubernetes</c> (must be <c>deny</c>).</param>
/// <param name="KubernetesAllowedSecrets">Allowed keys for automatic <c>kubernetes</c> secret store.</param>
/// <param name="BootstrapExceptionCredentialName">Exact credential name for the documented Kubernetes bootstrap exception.</param>
/// <param name="BootstrapExceptionConsumer">Consumer of the bootstrap exception.</param>
/// <param name="BootstrapExceptionReason">Reason for the bootstrap exception.</param>
/// <param name="BootstrapExceptionCustody">Custody and rotation procedure for the bootstrap exception.</param>
/// <param name="BootstrapExceptionRemovalTrigger">Removal trigger for the bootstrap exception.</param>
/// <param name="AutomaticBootstrapTokenReloadSupported">Whether automatic Vault token reload is claimed (must be <see langword="false"/>).</param>
/// <param name="Secrets">The inventoried logical secret entries.</param>
/// <param name="RawText">Optional raw YAML text for value-free secret-literal scanning.</param>
public sealed record OpenBaoSecretContractDocument(
    int SchemaVersion,
    string ComponentName,
    string ComponentType,
    string ComponentVersion,
    string VaultValueType,
    bool VaultKvUsePrefix,
    string EnginePath,
    string VaultKvPrefix,
    string MinimumSupported27Branch,
    string MinimumSupported26Branch,
    string OpenBaoDefaultAccess,
    string KubernetesDefaultAccess,
    IReadOnlyList<string> KubernetesAllowedSecrets,
    string BootstrapExceptionCredentialName,
    string BootstrapExceptionConsumer,
    string BootstrapExceptionReason,
    string BootstrapExceptionCustody,
    string BootstrapExceptionRemovalTrigger,
    bool AutomaticBootstrapTokenReloadSupported,
    IReadOnlyList<OpenBaoSecretContractEntry> Secrets,
    string? RawText = null);
