using System.Text.RegularExpressions;

namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Validates the canonical OpenBao secret contract, singleton DAPR component, dependent component
/// <c>secretKeyRef</c> bindings, default-deny DAPR secret scopes, and least-privilege OpenBao HCL policies.
/// </summary>
public static partial class OpenBaoSecretContractValidator
{
    private static readonly HashSet<string> ValidShapes = new(StringComparer.Ordinal)
    {
        "opaque-secret",
        "connection-string",
        "base64-key-32bytes",
        "pem-private-key",
        "pem-public-key",
        "non-secret-text",
        "generation-marker",
    };

    private static readonly HashSet<string> CredentialMetadataKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "connectionString",
        "masterKey",
        "accountKey",
        "sharedAccessKey",
        "saslUsername",
        "saslPassword",
        "password",
        "secret",
        "clientSecret",
        "apiKey",
        "privateKey",
        "vaultToken",
    };

    /// <summary>
    /// Checks whether an OpenBao server version satisfies the advisory-patched security floor
    /// (<c>&gt;= 2.7.2</c> or <c>2.6.x &gt;= 2.6.5</c>).
    /// </summary>
    /// <param name="version">The parsed three-part OpenBao server version.</param>
    /// <returns><see langword="true"/> when the version meets or exceeds the security floor.</returns>
    public static bool MeetsOpenBaoSecurityFloor(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return version >= new Version(2, 7, 2)
            || (version.Major == 2 && version.Minor == 6 && version >= new Version(2, 6, 5));
    }

    /// <summary>
    /// Checks whether raw text contains secret-like literals prohibited in tracked contracts and manifests.
    /// </summary>
    /// <param name="text">The text to inspect.</param>
    /// <returns><see langword="true"/> if a secret-like literal is detected.</returns>
    public static bool ContainsSecretLikeLiteral(string? text)
        => !string.IsNullOrEmpty(text) && SecretLikeLiteralRegex().IsMatch(text);

    /// <summary>
    /// Validates the canonical value-free secret contract document on its own.
    /// </summary>
    /// <param name="document">The parsed contract document.</param>
    /// <returns>A deterministic, value-free validation result.</returns>
    public static SecretContractValidationResult ValidateContract(OpenBaoSecretContractDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var issues = new List<SecretContractValidationIssue>();

        if (document.SchemaVersion != 1)
        {
            issues.Add(new("$.schemaVersion", "unsupported-schema-version", "Contract schemaVersion must be 1."));
        }

        if (!string.Equals(document.ComponentName, SecretMapDescriptor.CanonicalOpenBaoStoreName, StringComparison.Ordinal))
        {
            issues.Add(new("$.component.name", "invalid-component-name", "Singleton secret store component name must be 'openbao'."));
        }

        if (!string.Equals(document.ComponentType, "secretstores.hashicorp.vault", StringComparison.Ordinal))
        {
            issues.Add(new("$.component.type", "invalid-component-type", "OpenBao component type must be 'secretstores.hashicorp.vault'."));
        }

        if (!string.Equals(document.ComponentVersion, "v1", StringComparison.Ordinal))
        {
            issues.Add(new("$.component.version", "invalid-component-version", "OpenBao component version must be 'v1'."));
        }

        if (!string.Equals(document.VaultValueType, "map", StringComparison.Ordinal))
        {
            issues.Add(new("$.component.vaultValueType", "invalid-vault-value-type", "OpenBao component must set vaultValueType to 'map'."));
        }

        if (!document.VaultKvUsePrefix)
        {
            issues.Add(new("$.component.vaultKVUsePrefix", "invalid-kv-prefix-flag", "OpenBao component must set vaultKVUsePrefix to true."));
        }

        if (string.IsNullOrWhiteSpace(document.EnginePath))
        {
            issues.Add(new("$.component.enginePath", "missing-engine-path", "OpenBao enginePath must be declared."));
        }

        if (string.IsNullOrWhiteSpace(document.VaultKvPrefix))
        {
            issues.Add(new("$.component.vaultKVPrefix", "missing-kv-prefix", "OpenBao vaultKVPrefix must be declared."));
        }

        if (document.AutomaticBootstrapTokenReloadSupported)
        {
            issues.Add(new("$.component.bootstrapTokenRotation.automaticReloadSupported", "unsupported-automatic-token-reload", "secretstores.hashicorp.vault/v1 does not support automatic Vault token reload."));
        }

        if (!Version.TryParse(document.MinimumSupported27Branch, out Version? v27)
            || !ThreePartVersionRegex().IsMatch(document.MinimumSupported27Branch)
            || !MeetsOpenBaoSecurityFloor(v27)
            || v27 < new Version(2, 7, 2))
        {
            issues.Add(new("$.openBaoSecurityFloor.minimumSupported27Branch", "openbao-floor-too-low", "2.7.x OpenBao floor must be at least 2.7.2."));
        }

        if (!Version.TryParse(document.MinimumSupported26Branch, out Version? v26)
            || !ThreePartVersionRegex().IsMatch(document.MinimumSupported26Branch)
            || !MeetsOpenBaoSecurityFloor(v26)
            || v26.Major != 2 || v26.Minor != 6 || v26.Build < 5)
        {
            issues.Add(new("$.openBaoSecurityFloor.minimumSupported26Branch", "openbao-floor-too-low", "2.6.x OpenBao floor must be at least 2.6.5."));
        }

        if (!string.Equals(document.OpenBaoDefaultAccess, "deny", StringComparison.Ordinal))
        {
            issues.Add(new("$.secretScopesPolicy.openbaoDefaultAccess", "default-deny-required", "OpenBao secret scopes must enforce defaultAccess: deny."));
        }

        if (!string.Equals(document.KubernetesDefaultAccess, "deny", StringComparison.Ordinal))
        {
            issues.Add(new("$.secretScopesPolicy.kubernetesDefaultAccess", "default-deny-required", "Kubernetes secret scopes must enforce defaultAccess: deny."));
        }

        if (string.IsNullOrWhiteSpace(document.BootstrapExceptionCredentialName)
            || string.IsNullOrWhiteSpace(document.BootstrapExceptionConsumer)
            || string.IsNullOrWhiteSpace(document.BootstrapExceptionReason)
            || string.IsNullOrWhiteSpace(document.BootstrapExceptionCustody)
            || string.IsNullOrWhiteSpace(document.BootstrapExceptionRemovalTrigger))
        {
            issues.Add(new("$.kubernetesBootstrapException", "incomplete-bootstrap-exception", "Kubernetes bootstrap exception must document credential, consumer, reason, custody/rotation, and removal trigger."));
        }

        if (ContainsSecretLikeLiteral(document.RawText))
        {
            issues.Add(new("$", "secret-like-literal-detected", "Secret contract contains a secret-like literal."));
        }

        if (document.Secrets.Count == 0)
        {
            issues.Add(new("$.secrets", "missing-secrets", "Contract must declare at least one logical secret."));
        }

        var seenLogicalNames = new HashSet<string>(StringComparer.Ordinal);
        string expectedPathPrefix = $"{document.EnginePath}/data/{document.VaultKvPrefix}/";
        for (int i = 0; i < document.Secrets.Count; i++)
        {
            OpenBaoSecretContractEntry entry = document.Secrets[i];
            string entryPath = $"$.secrets[{i}]";

            if (string.IsNullOrWhiteSpace(entry.LogicalName) || !LogicalNameRegex().IsMatch(entry.LogicalName))
            {
                issues.Add(new(entryPath + ".logicalName", "invalid-logical-name", "Logical secret name is missing or invalid."));
            }
            else if (!seenLogicalNames.Add(entry.LogicalName))
            {
                issues.Add(new(entryPath + ".logicalName", "duplicate-logical-name", $"Duplicate logical secret name '{entry.LogicalName}'."));
            }

            if (entry.LogicalName.Contains("erasure-verifier", StringComparison.OrdinalIgnoreCase)
                || entry.LogicalName.Contains("hmac-erasure", StringComparison.OrdinalIgnoreCase)
                || entry.DependentTarget.Contains("hmac-erasure", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new(entryPath, "retired-hmac-erasure-entry", "Retired Story 4.16 in-daprd HMAC erasure verifier must have zero key distribution entries."));
            }

            if (entry.ConsumerAppIds.Count == 0 || entry.ConsumerAppIds.Any(string.IsNullOrWhiteSpace))
            {
                issues.Add(new(entryPath + ".consumerAppIds", "missing-consumers", "Secret entry must declare at least one consumer app ID."));
            }
            else if (entry.ConsumerAppIds.Distinct(StringComparer.Ordinal).Count() != entry.ConsumerAppIds.Count)
            {
                issues.Add(new(entryPath + ".consumerAppIds", "duplicate-consumer", "Secret entry contains duplicate consumer app IDs."));
            }

            if (string.IsNullOrWhiteSpace(entry.DependentTarget))
            {
                issues.Add(new(entryPath + ".dependentTarget", "missing-dependent-target", "Secret entry must declare a dependent component or host."));
            }

            if (string.IsNullOrWhiteSpace(entry.RotationUnit))
            {
                issues.Add(new(entryPath + ".rotationUnit", "missing-rotation-unit", "Secret entry must declare a rotation unit."));
            }

            string expectedPolicyPath = expectedPathPrefix + entry.LogicalName;
            if (!string.Equals(entry.PolicyPath, expectedPolicyPath, StringComparison.Ordinal))
            {
                issues.Add(new(entryPath + ".policyPath", "policy-path-mismatch", $"Policy path must equal '{expectedPolicyPath}'."));
            }

            bool isRuntime = string.Equals(entry.Lifecycle, "runtime-required", StringComparison.Ordinal);
            bool isStartup = string.Equals(entry.Lifecycle, "startup-only", StringComparison.Ordinal);
            if (!isRuntime && !isStartup)
            {
                issues.Add(new(entryPath + ".lifecycle", "invalid-lifecycle", "Lifecycle must be 'startup-only' or 'runtime-required'."));
            }

            if (isRuntime)
            {
                if (entry.CacheMaxAgeSeconds is null or <= 0)
                {
                    issues.Add(new(entryPath + ".cacheMaxAgeSeconds", "unbounded-cache", "Runtime-required secret must define positive cacheMaxAgeSeconds."));
                }

                if (entry.RotationOverlapSeconds is null or <= 0)
                {
                    issues.Add(new(entryPath + ".rotationOverlapSeconds", "unbounded-overlap", "Runtime-required secret must define positive rotationOverlapSeconds."));
                }

                if (entry.CacheMaxAgeSeconds is > 0 && entry.RotationOverlapSeconds is > 0
                    && entry.CacheMaxAgeSeconds >= entry.RotationOverlapSeconds)
                {
                    issues.Add(new(entryPath + ".cacheMaxAgeSeconds", "cache-exceeds-overlap", "cacheMaxAgeSeconds must be strictly shorter than rotationOverlapSeconds."));
                }

                if (!entry.AcknowledgementRequired)
                {
                    issues.Add(new(entryPath + ".acknowledgementRequired", "acknowledgement-required", "Runtime-required secret must require rotation acknowledgement."));
                }
            }

            if (entry.MapKeys.Count == 0)
            {
                issues.Add(new(entryPath + ".mapKeys", "missing-map-keys", "Secret entry must declare exact map keys."));
            }

            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            bool hasGeneration = false;
            bool hasPrivateKey = false;
            bool hasPublicKey = false;
            for (int k = 0; k < entry.MapKeys.Count; k++)
            {
                OpenBaoSecretContractKeyDefinition key = entry.MapKeys[k];
                string keyPath = $"{entryPath}.mapKeys[{k}]";
                if (string.IsNullOrWhiteSpace(key.Name))
                {
                    issues.Add(new(keyPath + ".name", "missing-key-name", "Map key name must be non-empty."));
                }
                else if (!seenKeys.Add(key.Name))
                {
                    issues.Add(new(keyPath + ".name", "duplicate-key-name", $"Duplicate map key '{key.Name}'."));
                }

                if (!ValidShapes.Contains(key.ValueShape))
                {
                    issues.Add(new(keyPath + ".valueShape", "invalid-value-shape", $"Unsupported valueShape '{key.ValueShape}'."));
                }

                if (string.Equals(key.Name, SecretMapDescriptor.GenerationKeyName, StringComparison.Ordinal))
                {
                    hasGeneration = true;
                    if (key.Sensitive || !key.Required || !string.Equals(key.ValueShape, "generation-marker", StringComparison.Ordinal))
                    {
                        issues.Add(new(keyPath, "invalid-generation-key", "The 'generation' key must be required, non-sensitive, and shape 'generation-marker'."));
                    }
                }

                if (string.Equals(key.ValueShape, "pem-private-key", StringComparison.Ordinal))
                {
                    hasPrivateKey = true;
                    if (!key.Sensitive)
                    {
                        issues.Add(new(keyPath, "private-key-must-be-sensitive", "Asymmetric private signing keys must be marked sensitive."));
                    }
                }

                if (string.Equals(key.ValueShape, "pem-public-key", StringComparison.Ordinal))
                {
                    hasPublicKey = true;
                }
            }

            if (!hasGeneration)
            {
                issues.Add(new(entryPath + ".mapKeys", "missing-generation-key", "Secret map must declare the non-secret 'generation' key."));
            }

            if (hasPrivateKey && hasPublicKey)
            {
                issues.Add(new(entryPath + ".mapKeys", "mixed-private-and-public-keys", "Signing private keys and verification public keys must live in separate secret maps for least privilege."));
            }

            if (hasPrivateKey && entry.ConsumerAppIds.Count != 1)
            {
                issues.Add(new(entryPath + ".consumerAppIds", "signing-key-not-least-privilege", "Asymmetric signing private key must be scoped to exactly one issuer app ID."));
            }

            if ((entry.LogicalName.Contains("oidc-", StringComparison.OrdinalIgnoreCase)
                 || entry.LogicalName.Contains("bootstrap-credential", StringComparison.OrdinalIgnoreCase))
                && entry.ConsumerAppIds.Count != 1)
            {
                issues.Add(new(entryPath + ".consumerAppIds", "oidc-credential-not-single-consumer", "OIDC workload client and bootstrap credentials must be scoped strictly to a single consuming app ID."));
            }
        }

        return Finalize(issues);
    }

    /// <summary>
    /// Validates the full production deployment set: contract, singleton OpenBao component(s),
    /// dependent component <c>secretKeyRef</c> bindings, per-app DAPR secret scopes, and OpenBao HCL policies.
    /// </summary>
    /// <param name="contract">The canonical secret contract.</param>
    /// <param name="openBaoComponents">All OpenBao secret-store component manifests discovered in the deployment overlay.</param>
    /// <param name="dependentComponents">All dependent DAPR state-store and pub/sub component manifests.</param>
    /// <param name="secretScopes">All per-app DAPR Configuration secret scope entries.</param>
    /// <param name="policies">All per-app OpenBao HCL policy manifests.</param>
    /// <returns>A deterministic, value-free validation result.</returns>
    public static SecretContractValidationResult ValidateDeployment(
        OpenBaoSecretContractDocument contract,
        IReadOnlyList<OpenBaoComponentManifest> openBaoComponents,
        IReadOnlyList<DependentComponentSecretBinding> dependentComponents,
        IReadOnlyList<DaprSecretScopeManifest> secretScopes,
        IReadOnlyList<OpenBaoPolicyManifest> policies)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(openBaoComponents);
        ArgumentNullException.ThrowIfNull(dependentComponents);
        ArgumentNullException.ThrowIfNull(secretScopes);
        ArgumentNullException.ThrowIfNull(policies);

        var issues = new List<SecretContractValidationIssue>(ValidateContract(contract).Issues);
        Dictionary<string, OpenBaoSecretContractEntry> entriesByName = contract.Secrets
            .GroupBy(static s => s.LogicalName, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.First(), StringComparer.Ordinal);
        HashSet<string> contractConsumers = contract.Secrets
            .SelectMany(static s => s.ConsumerAppIds)
            .ToHashSet(StringComparer.Ordinal);

        ValidateOpenBaoComponents(contract, openBaoComponents, contractConsumers, issues);
        ValidateDependentComponents(entriesByName, dependentComponents, issues);
        ValidateSecretScopes(contract, secretScopes, contractConsumers, issues);
        ValidatePolicies(contract, policies, contractConsumers, issues);

        return Finalize(issues);
    }

    private static void ValidateOpenBaoComponents(
        OpenBaoSecretContractDocument contract,
        IReadOnlyList<OpenBaoComponentManifest> openBaoComponents,
        HashSet<string> contractConsumers,
        List<SecretContractValidationIssue> issues)
    {
        if (openBaoComponents.Count != 1)
        {
            issues.Add(new("$.openBaoComponents", "singleton-openbao-required", $"Exactly one singleton 'openbao' component is required (found {openBaoComponents.Count})."));
            return;
        }

        OpenBaoComponentManifest comp = openBaoComponents[0];
        string path = comp.SourceFile;
        if (!string.Equals(comp.Name, SecretMapDescriptor.CanonicalOpenBaoStoreName, StringComparison.Ordinal))
        {
            issues.Add(new(path + ".metadata.name", "invalid-component-name", "Secret store component name must be 'openbao'."));
        }

        if (!string.Equals(comp.Type, "secretstores.hashicorp.vault", StringComparison.Ordinal))
        {
            issues.Add(new(path + ".spec.type", "invalid-component-type", "OpenBao component type must be 'secretstores.hashicorp.vault'."));
        }

        if (!string.Equals(comp.Version, "v1", StringComparison.Ordinal))
        {
            issues.Add(new(path + ".spec.version", "invalid-component-version", "OpenBao component version must be 'v1'."));
        }

        if (!comp.Metadata.TryGetValue("vaultValueType", out string? valueType) || !string.Equals(valueType, "map", StringComparison.Ordinal))
        {
            issues.Add(new(path + ".spec.metadata.vaultValueType", "invalid-vault-value-type", "OpenBao component must set vaultValueType to 'map'."));
        }

        if (!comp.Metadata.TryGetValue("vaultKVUsePrefix", out string? usePrefix) || !string.Equals(usePrefix, "true", StringComparison.Ordinal))
        {
            issues.Add(new(path + ".spec.metadata.vaultKVUsePrefix", "invalid-kv-prefix-flag", "OpenBao component must set vaultKVUsePrefix to 'true'."));
        }

        if (!comp.Metadata.TryGetValue("enginePath", out string? enginePath) || !string.Equals(enginePath, contract.EnginePath, StringComparison.Ordinal))
        {
            issues.Add(new(path + ".spec.metadata.enginePath", "engine-path-mismatch", "OpenBao component enginePath must match contract."));
        }

        if (!comp.Metadata.TryGetValue("vaultKVPrefix", out string? kvPrefix) || !string.Equals(kvPrefix, contract.VaultKvPrefix, StringComparison.Ordinal))
        {
            issues.Add(new(path + ".spec.metadata.vaultKVPrefix", "kv-prefix-mismatch", "OpenBao component vaultKVPrefix must match contract."));
        }

        if (comp.Metadata.ContainsKey("vaultToken"))
        {
            issues.Add(new(path + ".spec.metadata.vaultToken", "inline-vault-token-forbidden", "Inline vaultToken is forbidden; use vaultTokenMountPath."));
        }

        if (!comp.Metadata.TryGetValue("vaultTokenMountPath", out string? mountPath) || string.IsNullOrWhiteSpace(mountPath))
        {
            issues.Add(new(path + ".spec.metadata.vaultTokenMountPath", "missing-vault-token-mount-path", "OpenBao component must configure vaultTokenMountPath."));
        }

        if (!comp.Metadata.TryGetValue("vaultAddr", out string? vaultAddr) || !Uri.TryCreate(vaultAddr, UriKind.Absolute, out Uri? addrUri))
        {
            issues.Add(new(path + ".spec.metadata.vaultAddr", "invalid-vault-addr", "OpenBao component must configure a valid absolute vaultAddr."));
        }
        else if (!comp.IsDevelopment && !string.Equals(addrUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new(path + ".spec.metadata.vaultAddr", "https-required-non-dev", "Non-development OpenBao component must use HTTPS vaultAddr."));
        }

        if (!comp.IsDevelopment
            && (!comp.Metadata.TryGetValue("skipVerify", out string? skipVerify) || !string.Equals(skipVerify, "false", StringComparison.OrdinalIgnoreCase)))
        {
            issues.Add(new(path + ".spec.metadata.skipVerify", "tls-verification-required", "Non-development OpenBao component must set skipVerify to 'false'."));
        }

        var componentScopes = new HashSet<string>(comp.Scopes, StringComparer.Ordinal);
        if (!componentScopes.SetEquals(contractConsumers))
        {
            issues.Add(new(path + ".scopes", "component-scopes-drift", "OpenBao component scopes must match the exact set of contract consumer app IDs."));
        }
    }

    private static void ValidateDependentComponents(
        Dictionary<string, OpenBaoSecretContractEntry> entriesByName,
        IReadOnlyList<DependentComponentSecretBinding> dependentComponents,
        List<SecretContractValidationIssue> issues)
    {
        foreach (DependentComponentSecretBinding component in dependentComponents)
        {
            if (!string.Equals(component.AuthSecretStore, SecretMapDescriptor.CanonicalOpenBaoStoreName, StringComparison.Ordinal))
            {
                issues.Add(new(component.SourceFile + ".auth.secretStore", "missing-openbao-auth-secret-store", "Production component must declare auth.secretStore: openbao."));
            }

            foreach ((string metaKey, string metaValue) in component.MetadataValues)
            {
                if (CredentialMetadataKeys.Contains(metaKey))
                {
                    issues.Add(new($"{component.SourceFile}.spec.metadata.{metaKey}", "credential-placeholder-or-inline-forbidden", $"Credential metadata '{metaKey}' must use secretKeyRef instead of inline or env placeholder values."));
                }

                if (ContainsSecretLikeLiteral(metaValue))
                {
                    issues.Add(new($"{component.SourceFile}.spec.metadata.{metaKey}", "secret-like-literal-detected", $"Metadata '{metaKey}' contains a secret-like literal."));
                }
            }

            if (component.SecretKeyRefs.Count == 0)
            {
                issues.Add(new(component.SourceFile + ".spec.metadata", "missing-secret-key-ref", "Dependent production component must reference credentials via secretKeyRef."));
            }

            foreach ((string metaKey, (string secretName, string secretKey)) in component.SecretKeyRefs)
            {
                if (!entriesByName.TryGetValue(secretName, out OpenBaoSecretContractEntry? entry))
                {
                    issues.Add(new($"{component.SourceFile}.spec.metadata.{metaKey}", "uncontracted-secret-ref", $"secretKeyRef '{secretName}' is not declared in openbao-secret-contract.yaml."));
                    continue;
                }

                if (!entry.MapKeys.Any(k => string.Equals(k.Name, secretKey, StringComparison.Ordinal)))
                {
                    issues.Add(new($"{component.SourceFile}.spec.metadata.{metaKey}", "uncontracted-secret-key", $"secretKeyRef key '{secretKey}' is not declared for logical secret '{secretName}'."));
                }

                foreach (string scopeApp in component.Scopes)
                {
                    if (scopeApp.StartsWith("{env:", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!entry.ConsumerAppIds.Contains(scopeApp, StringComparer.Ordinal))
                    {
                        issues.Add(new($"{component.SourceFile}.scopes.{scopeApp}", "component-consumer-not-authorized", $"Component scope '{scopeApp}' is not an authorized consumer of '{secretName}'."));
                    }
                }
            }
        }
    }

    private static void ValidateSecretScopes(
        OpenBaoSecretContractDocument contract,
        IReadOnlyList<DaprSecretScopeManifest> secretScopes,
        HashSet<string> contractConsumers,
        List<SecretContractValidationIssue> issues)
    {
        Dictionary<string, List<DaprSecretScopeManifest>> byApp = secretScopes
            .GroupBy(static s => s.AppId, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.ToList(), StringComparer.Ordinal);

        foreach (string consumerApp in contractConsumers)
        {
            if (!byApp.ContainsKey(consumerApp))
            {
                issues.Add(new($"scopes.{consumerApp}", "missing-app-secret-scope", $"Consumer app '{consumerApp}' must declare DAPR secret scopes."));
            }
        }

        foreach ((string appId, List<DaprSecretScopeManifest> appScopes) in byApp)
        {
            DaprSecretScopeManifest[] openBaoScopes = appScopes
                .Where(static s => string.Equals(s.StoreName, SecretMapDescriptor.CanonicalOpenBaoStoreName, StringComparison.Ordinal))
                .ToArray();
            DaprSecretScopeManifest[] k8sScopes = appScopes
                .Where(static s => string.Equals(s.StoreName, "kubernetes", StringComparison.Ordinal))
                .ToArray();

            if (openBaoScopes.Length > 1)
            {
                issues.Add(new($"scopes.{appId}.openbao", "duplicate-secret-scope", $"App '{appId}' declares duplicate 'openbao' secret scopes."));
            }

            if (k8sScopes.Length > 1)
            {
                issues.Add(new($"scopes.{appId}.kubernetes", "duplicate-secret-scope", $"App '{appId}' declares duplicate 'kubernetes' secret scopes."));
            }

            foreach (DaprSecretScopeManifest extraStore in appScopes.Where(static s =>
                !string.Equals(s.StoreName, SecretMapDescriptor.CanonicalOpenBaoStoreName, StringComparison.Ordinal)
                && !string.Equals(s.StoreName, "kubernetes", StringComparison.Ordinal)))
            {
                if (!string.Equals(extraStore.DefaultAccess, "deny", StringComparison.Ordinal)
                    || extraStore.AllowedSecrets.Count > 0)
                {
                    issues.Add(new($"{extraStore.SourceFile}.secrets.scopes.{extraStore.StoreName}", "unexpected-secret-scope-grant", $"App '{appId}' grants access to unapproved secret store '{extraStore.StoreName}'."));
                }
            }

            DaprSecretScopeManifest? openBaoScope = openBaoScopes.FirstOrDefault();
            DaprSecretScopeManifest? k8sScope = k8sScopes.FirstOrDefault();

            if (openBaoScope is null)
            {
                issues.Add(new($"scopes.{appId}.openbao", "missing-openbao-secret-scope", $"App '{appId}' must declare an 'openbao' secret scope."));
            }
            else
            {
                if (!string.Equals(openBaoScope.DefaultAccess, "deny", StringComparison.Ordinal))
                {
                    issues.Add(new($"{openBaoScope.SourceFile}.secrets.scopes.openbao.defaultAccess", "default-deny-required", $"App '{appId}' openbao secret scope must use defaultAccess: deny."));
                }

                var expectedAllowed = contract.Secrets
                    .Where(s => s.ConsumerAppIds.Contains(appId, StringComparer.Ordinal))
                    .Select(static s => s.LogicalName)
                    .ToHashSet(StringComparer.Ordinal);
                var actualAllowed = new HashSet<string>(openBaoScope.AllowedSecrets, StringComparer.Ordinal);
                if (actualAllowed.Count != openBaoScope.AllowedSecrets.Count)
                {
                    issues.Add(new($"{openBaoScope.SourceFile}.secrets.scopes.openbao.allowedSecrets", "duplicate-allowed-secret", $"App '{appId}' openbao allowedSecrets contains duplicates."));
                }

                if (!actualAllowed.SetEquals(expectedAllowed))
                {
                    issues.Add(new($"{openBaoScope.SourceFile}.secrets.scopes.openbao.allowedSecrets", "secret-scope-drift", $"App '{appId}' openbao allowedSecrets must match exact contract consumers."));
                }
            }

            if (k8sScope is null)
            {
                issues.Add(new($"scopes.{appId}.kubernetes", "missing-kubernetes-secret-scope", $"App '{appId}' must declare a default-deny 'kubernetes' secret scope."));
            }
            else
            {
                if (!string.Equals(k8sScope.DefaultAccess, "deny", StringComparison.Ordinal))
                {
                    issues.Add(new($"{k8sScope.SourceFile}.secrets.scopes.kubernetes.defaultAccess", "default-deny-required", $"App '{appId}' kubernetes secret scope must use defaultAccess: deny."));
                }

                var allowedK8s = new HashSet<string>(contract.KubernetesAllowedSecrets, StringComparer.Ordinal);
                if (!new HashSet<string>(k8sScope.AllowedSecrets, StringComparer.Ordinal).SetEquals(allowedK8s))
                {
                    issues.Add(new($"{k8sScope.SourceFile}.secrets.scopes.kubernetes.allowedSecrets", "kubernetes-secret-scope-drift", $"App '{appId}' kubernetes allowedSecrets exceeds documented bootstrap exception."));
                }
            }
        }
    }

    private static void ValidatePolicies(
        OpenBaoSecretContractDocument contract,
        IReadOnlyList<OpenBaoPolicyManifest> policies,
        HashSet<string> contractConsumers,
        List<SecretContractValidationIssue> issues)
    {
        var policiesByApp = new Dictionary<string, OpenBaoPolicyManifest>(StringComparer.Ordinal);
        foreach (OpenBaoPolicyManifest policy in policies)
        {
            if (!policiesByApp.TryAdd(policy.AppId, policy))
            {
                issues.Add(new(policy.SourceFile, "duplicate-policy-app", $"Duplicate OpenBao policy for app '{policy.AppId}'."));
            }
        }

        foreach (string appId in contractConsumers)
        {
            if (!policiesByApp.TryGetValue(appId, out OpenBaoPolicyManifest? policy))
            {
                issues.Add(new($"policies.{appId}", "missing-app-policy", $"Missing OpenBao HCL policy for consumer app '{appId}'."));
                continue;
            }

            var expectedPaths = contract.Secrets
                .Where(s => s.ConsumerAppIds.Contains(appId, StringComparer.Ordinal))
                .Select(static s => s.PolicyPath)
                .ToHashSet(StringComparer.Ordinal);
            var actualPaths = new HashSet<string>(policy.PathCapabilities.Keys, StringComparer.Ordinal);

            if (!actualPaths.SetEquals(expectedPaths))
            {
                issues.Add(new(policy.SourceFile, "policy-paths-drift", $"OpenBao policy for '{appId}' must grant exact contract paths with no missing or extra paths."));
            }

            foreach ((string policyPath, IReadOnlyList<string> capabilities) in policy.PathCapabilities)
            {
                if (policyPath.Contains('*', StringComparison.Ordinal) || policyPath.Contains('+', StringComparison.Ordinal))
                {
                    issues.Add(new($"{policy.SourceFile}.{policyPath}", "wildcard-policy-forbidden", "OpenBao policies must not contain wildcard paths."));
                }

                if (capabilities.Count != 1 || !string.Equals(capabilities[0], "read", StringComparison.Ordinal))
                {
                    issues.Add(new($"{policy.SourceFile}.{policyPath}", "non-read-only-policy", "OpenBao application policies must grant read-only capability."));
                }
            }
        }

        foreach (string extraApp in policiesByApp.Keys)
        {
            if (!contractConsumers.Contains(extraApp))
            {
                issues.Add(new(policiesByApp[extraApp].SourceFile, "extra-policy-app", $"OpenBao policy exists for non-consumer app '{extraApp}'."));
            }
        }
    }

    private static SecretContractValidationResult Finalize(List<SecretContractValidationIssue> issues)
    {
        SecretContractValidationIssue[] ordered = issues
            .Distinct()
            .OrderBy(static i => i.Path, StringComparer.Ordinal)
            .ThenBy(static i => i.Code, StringComparer.Ordinal)
            .ToArray();
        return new SecretContractValidationResult(ordered.Length == 0, ordered);
    }

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._/-]{0,127}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LogicalNameRegex();

    [GeneratedRegex(@"\A[0-9]+\.[0-9]+\.[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex ThreePartVersionRegex();

    [GeneratedRegex(@"(?:\bhv[sbr]\.[A-Za-z0-9_-]{10,}\b|\beyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b|-----BEGIN\s+(?:[A-Z0-9 ]+\s+)?PRIVATE KEY-----|(?:Account|SharedAccess)Key\s*\x3d[A-Za-z0-9+/=]{16,}|(?:postgres(?:ql)?|amqps?|rediss?)://[^/\s:@]+:[^/\s@]+@)", RegexOptions.CultureInvariant)]
    private static partial Regex SecretLikeLiteralRegex();
}
