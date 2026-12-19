using Hexalith.EventStore.Contracts.Secrets;

namespace Hexalith.EventStore.Contracts.Tests.Secrets;

/// <summary>
/// Unit tests for <see cref="OpenBaoSecretContractValidator"/> covering the advisory-patched OpenBao floor,
/// contract invariants, least-privilege asymmetric/OIDC rules, and negative drift/secret-literal cases.
/// </summary>
public sealed class OpenBaoSecretContractValidatorTests
{
    [Theory]
    [InlineData("2.6.5", true)]
    [InlineData("2.6.6", true)]
    [InlineData("2.7.2", true)]
    [InlineData("2.7.3", true)]
    [InlineData("2.8.0", true)]
    [InlineData("3.0.0", true)]
    [InlineData("2.6.4", false)]
    [InlineData("2.6.2", false)]
    [InlineData("2.7.0", false)]
    [InlineData("2.7.1", false)]
    [InlineData("2.5.9", false)]
    public void MeetsOpenBaoSecurityFloor_EnforcesPatchedBranchFloor(string versionText, bool expected)
    {
        Version parsed = Version.Parse(versionText);
        OpenBaoSecretContractValidator.MeetsOpenBaoSecurityFloor(parsed).ShouldBe(expected);
    }

    [Fact]
    public void ValidateDeployment_ValidContractComponentScopesAndPolicies_Passes()
    {
        OpenBaoSecretContractDocument contract = CreateValidContract();
        OpenBaoComponentManifest component = CreateValidComponent();
        DependentComponentSecretBinding[] dependents = [CreateValidDependent()];
        DaprSecretScopeManifest[] scopes =
        [
            new("accesscontrol.yaml", "eventstore", "openbao", "deny",
                [
                    "eventstore/statestore-postgresql",
                    "eventstore/actor-context-signing-key",
                    "shared/actor-context-verification-keys",
                    "eventstore/oidc-workload-client",
                ]),
            new("accesscontrol.yaml", "eventstore", "kubernetes", "deny", []),
            new("accesscontrol.tenants.yaml", "tenants", "openbao", "deny",
                [
                    "shared/actor-context-verification-keys",
                ]),
            new("accesscontrol.tenants.yaml", "tenants", "kubernetes", "deny", []),
        ];
        OpenBaoPolicyManifest[] policies = CreateValidPolicies();

        SecretContractValidationResult result = OpenBaoSecretContractValidator.ValidateDeployment(
            contract,
            [component],
            dependents,
            scopes,
            policies);

        result.IsValid.ShouldBeTrue(string.Join("; ", result.Issues));
    }

    [Theory]
    [InlineData("duplicate-logical-name", "duplicate-logical-name")]
    [InlineData("retired-hmac-erasure", "retired-hmac-erasure-entry")]
    [InlineData("cache-exceeds-overlap", "cache-exceeds-overlap")]
    [InlineData("signing-key-shared", "signing-key-not-least-privilege")]
    [InlineData("oidc-shared", "oidc-credential-not-single-consumer")]
    [InlineData("floor-too-low", "openbao-floor-too-low")]
    [InlineData("auto-token-reload", "unsupported-automatic-token-reload")]
    [InlineData("secret-literal", "secret-like-literal-detected")]
    public void ValidateContract_RejectsViolations(string scenario, string expectedCode)
    {
        OpenBaoSecretContractDocument contract = CreateValidContract();
        contract = scenario switch
        {
            "duplicate-logical-name" => contract with { Secrets = [.. contract.Secrets, contract.Secrets[0]] },
            "retired-hmac-erasure" => contract with
            {
                Secrets =
                [
                    .. contract.Secrets,
                    new OpenBaoSecretContractEntry(
                        "eventstore/hmac-erasure-verifier",
                        ["eventstore"],
                        "host:eventstore/hmac-erasure",
                        "runtime-required",
                        "secret/data/dapr/eventstore/hmac-erasure-verifier",
                        "runtime-map-generation",
                        [
                            new("generation", "generation-marker", true, false),
                            new("key", "base64-key-32bytes", true, true),
                        ],
                        300,
                        900,
                        true),
                ],
            },
            "cache-exceeds-overlap" => contract with
            {
                Secrets =
                [
                    contract.Secrets[0],
                    contract.Secrets[1] with { CacheMaxAgeSeconds = 1800, RotationOverlapSeconds = 1800 },
                    contract.Secrets[2],
                    contract.Secrets[3],
                ],
            },
            "signing-key-shared" => contract with
            {
                Secrets =
                [
                    contract.Secrets[0],
                    contract.Secrets[1] with { ConsumerAppIds = ["eventstore", "tenants"] },
                    contract.Secrets[2],
                    contract.Secrets[3],
                ],
            },
            "oidc-shared" => contract with
            {
                Secrets =
                [
                    contract.Secrets[0],
                    contract.Secrets[1],
                    contract.Secrets[2],
                    contract.Secrets[3] with { ConsumerAppIds = ["eventstore", "tenants"] },
                ],
            },
            "floor-too-low" => contract with { MinimumSupported27Branch = "2.7.1" },
            "auto-token-reload" => contract with { AutomaticBootstrapTokenReloadSupported = true },
            "secret-literal" => contract with { RawText = "token: hvs." + new string('A', 24) },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
        };

        SecretContractValidationResult result = OpenBaoSecretContractValidator.ValidateContract(contract);
        result.IsValid.ShouldBeFalse();
        result.Issues.ShouldContain(i => i.Code == expectedCode);
    }

    [Theory]
    [InlineData("duplicate-openbao", "singleton-openbao-required")]
    [InlineData("inline-vault-token", "inline-vault-token-forbidden")]
    [InlineData("skip-verify-true", "tls-verification-required")]
    [InlineData("http-non-dev", "https-required-non-dev")]
    [InlineData("env-placeholder-dependent", "credential-placeholder-or-inline-forbidden")]
    [InlineData("missing-auth-secret-store", "missing-openbao-auth-secret-store")]
    [InlineData("k8s-allow-default", "default-deny-required")]
    [InlineData("scope-extra-secret", "secret-scope-drift")]
    [InlineData("missing-app-scope", "missing-app-secret-scope")]
    [InlineData("duplicate-openbao-scope", "duplicate-secret-scope")]
    [InlineData("policy-wildcard", "wildcard-policy-forbidden")]
    [InlineData("policy-write-cap", "non-read-only-policy")]
    public void ValidateDeployment_RejectsManifestAndPolicyViolations(string scenario, string expectedCode)
    {
        OpenBaoSecretContractDocument contract = CreateValidContract();
        List<OpenBaoComponentManifest> components = [CreateValidComponent()];
        List<DependentComponentSecretBinding> dependents = [CreateValidDependent()];
        List<DaprSecretScopeManifest> scopes =
        [
            new("accesscontrol.yaml", "eventstore", "openbao", "deny",
                [
                    "eventstore/statestore-postgresql",
                    "eventstore/actor-context-signing-key",
                    "shared/actor-context-verification-keys",
                    "eventstore/oidc-workload-client",
                ]),
            new("accesscontrol.yaml", "eventstore", "kubernetes", "deny", []),
            new("accesscontrol.tenants.yaml", "tenants", "openbao", "deny", ["shared/actor-context-verification-keys"]),
            new("accesscontrol.tenants.yaml", "tenants", "kubernetes", "deny", []),
        ];
        List<OpenBaoPolicyManifest> policies = [.. CreateValidPolicies()];

        switch (scenario)
        {
            case "duplicate-openbao":
                components.Add(CreateValidComponent() with { SourceFile = "secretstore-openbao-2.yaml" });
                break;
            case "inline-vault-token":
                components[0] = components[0] with
                {
                    Metadata = new Dictionary<string, string>(components[0].Metadata, StringComparer.Ordinal)
                    {
                        ["vaultToken"] = "inline-value",
                    },
                };
                break;
            case "skip-verify-true":
                components[0] = components[0] with
                {
                    Metadata = new Dictionary<string, string>(components[0].Metadata, StringComparer.Ordinal)
                    {
                        ["skipVerify"] = "true",
                    },
                };
                break;
            case "http-non-dev":
                components[0] = components[0] with
                {
                    Metadata = new Dictionary<string, string>(components[0].Metadata, StringComparer.Ordinal)
                    {
                        ["vaultAddr"] = "http://openbao.local:8200",
                    },
                };
                break;
            case "env-placeholder-dependent":
                dependents[0] = dependents[0] with
                {
                    MetadataValues = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["connectionString"] = "{env:POSTGRES_CONNECTION_STRING}",
                    },
                };
                break;
            case "missing-auth-secret-store":
                dependents[0] = dependents[0] with { AuthSecretStore = null };
                break;
            case "k8s-allow-default":
                scopes[1] = scopes[1] with { DefaultAccess = "allow" };
                break;
            case "scope-extra-secret":
            {
                string[] extraScopeEntries =
                [
                    "shared/actor-context-verification-keys",
                    "eventstore/actor-context-signing-key",
                ];
                scopes[2] = scopes[2] with
                {
                    AllowedSecrets = extraScopeEntries,
                };
                break;
            }
            case "missing-app-scope":
                _ = scopes.RemoveAll(static s => s.AppId == "tenants");
                break;
            case "duplicate-openbao-scope":
                scopes.Add(new("accesscontrol.tenants.yaml", "tenants", "openbao", "allow", []));
                break;
            case "policy-wildcard":
                policies[1] = policies[1] with
                {
                    PathCapabilities = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                    {
                        ["secret/data/dapr/shared/*"] = ["read"],
                    },
                };
                break;
            case "policy-write-cap":
                policies[1] = policies[1] with
                {
                    PathCapabilities = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                    {
                        ["secret/data/dapr/shared/actor-context-verification-keys"] = ["read", "update"],
                    },
                };
                break;
        }

        SecretContractValidationResult result = OpenBaoSecretContractValidator.ValidateDeployment(
            contract,
            components,
            dependents,
            scopes,
            policies);

        result.IsValid.ShouldBeFalse();
        result.Issues.ShouldContain(i => i.Code == expectedCode);
    }

    private static OpenBaoSecretContractDocument CreateValidContract()
        => new(
            SchemaVersion: 1,
            ComponentName: "openbao",
            ComponentType: "secretstores.hashicorp.vault",
            ComponentVersion: "v1",
            VaultValueType: "map",
            VaultKvUsePrefix: true,
            EnginePath: "secret",
            VaultKvPrefix: "dapr",
            MinimumSupported27Branch: "2.7.2",
            MinimumSupported26Branch: "2.6.5",
            OpenBaoDefaultAccess: "deny",
            KubernetesDefaultAccess: "deny",
            KubernetesAllowedSecrets: [],
            BootstrapExceptionCredentialName: "openbao-bootstrap-token",
            BootstrapExceptionConsumer: "daprd",
            BootstrapExceptionReason: "No projected workload identity mount",
            BootstrapExceptionCustody: "Controlled rollout",
            BootstrapExceptionRemovalTrigger: "Adopt projected OIDC/SPIFFE mount",
            AutomaticBootstrapTokenReloadSupported: false,
            Secrets:
            [
                new OpenBaoSecretContractEntry(
                    "eventstore/statestore-postgresql",
                    ["eventstore"],
                    "component:statestore",
                    "startup-only",
                    "secret/data/dapr/eventstore/statestore-postgresql",
                    "sidecar-rollout",
                    [
                        new("connectionString", "connection-string", true, true),
                        new("generation", "generation-marker", true, false),
                    ]),
                new OpenBaoSecretContractEntry(
                    "eventstore/actor-context-signing-key",
                    ["eventstore"],
                    "host:eventstore/actor-execution-context-issuer",
                    "runtime-required",
                    "secret/data/dapr/eventstore/actor-context-signing-key",
                    "runtime-map-generation",
                    [
                        new("generation", "generation-marker", true, false),
                        new("keyId", "non-secret-text", true, false),
                        new("privateKeyPem", "pem-private-key", true, true),
                    ],
                    300,
                    1800,
                    true),
                new OpenBaoSecretContractEntry(
                    "shared/actor-context-verification-keys",
                    ["eventstore", "tenants"],
                    "host:actor-execution-context-verifiers",
                    "runtime-required",
                    "secret/data/dapr/shared/actor-context-verification-keys",
                    "runtime-map-generation",
                    [
                        new("generation", "generation-marker", true, false),
                        new("keyId", "non-secret-text", true, false),
                        new("publicKeyPem", "pem-public-key", true, false),
                    ],
                    300,
                    1800,
                    true),
                new OpenBaoSecretContractEntry(
                    "eventstore/oidc-workload-client",
                    ["eventstore"],
                    "host:eventstore/oidc-workload-issuer",
                    "runtime-required",
                    "secret/data/dapr/eventstore/oidc-workload-client",
                    "runtime-map-generation",
                    [
                        new("generation", "generation-marker", true, false),
                        new("clientId", "non-secret-text", true, false),
                        new("clientSecret", "opaque-secret", true, true),
                    ],
                    300,
                    1800,
                    true),
            ]);

    private static OpenBaoComponentManifest CreateValidComponent()
        => new(
            "secretstore-openbao.yaml",
            "openbao",
            "secretstores.hashicorp.vault",
            "v1",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["vaultAddr"] = "https://openbao.hexalith-secrets.svc.cluster.local:8200",
                ["vaultTokenMountPath"] = "/var/run/secrets/openbao/token",
                ["skipVerify"] = "false",
                ["enginePath"] = "secret",
                ["vaultKVPrefix"] = "dapr",
                ["vaultKVUsePrefix"] = "true",
                ["vaultValueType"] = "map",
            },
            ["eventstore", "tenants"]);

    private static OpenBaoPolicyManifest[] CreateValidPolicies()
    {
        var eventStorePaths = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        eventStorePaths.Add("secret/data/dapr/eventstore/statestore-postgresql", ["read"]);
        eventStorePaths.Add("secret/data/dapr/eventstore/actor-context-signing-key", ["read"]);
        eventStorePaths.Add("secret/data/dapr/shared/actor-context-verification-keys", ["read"]);
        eventStorePaths.Add("secret/data/dapr/eventstore/oidc-workload-client", ["read"]);

        var tenantsPaths = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        tenantsPaths.Add("secret/data/dapr/shared/actor-context-verification-keys", ["read"]);

        return
        [
            new("eventstore.hcl", "eventstore", eventStorePaths),
            new("tenants.hcl", "tenants", tenantsPaths),
        ];
    }

    private static DependentComponentSecretBinding CreateValidDependent()
    {
        var refs = new Dictionary<string, (string SecretName, string Key)>(StringComparer.Ordinal);
        refs.Add("connectionString", ("eventstore/statestore-postgresql", "connectionString"));
        return new(
            "statestore-postgresql.yaml",
            "statestore",
            "openbao",
            ["eventstore"],
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["actorStateStore"] = "true",
            },
            refs);
    }
}
