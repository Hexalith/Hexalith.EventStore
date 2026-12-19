using System.Text.RegularExpressions;

using Hexalith.EventStore.Contracts.Secrets;

using Shouldly;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>
/// Structured YAML, HCL policy, secret-scope, and secret-contract validation tests against the real
/// production manifests under <c>deploy/dapr/</c> (AD-24, FR34, NFR4, NFR17, Story 7.6).
/// </summary>
public sealed partial class OpenBaoSecretContractDeploymentTests
{
    private static readonly string RepoRoot = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static readonly string DeployDaprDir = Path.Combine(RepoRoot, "deploy", "dapr");

    [Fact]
    public void ProductionOpenBaoDeployment_PassesFullContractComponentScopeAndPolicyValidation()
    {
        OpenBaoSecretContractDocument contract = LoadContract(Path.Combine(DeployDaprDir, "openbao-secret-contract.yaml"));
        OpenBaoComponentManifest[] openBaoComponents = LoadOpenBaoComponents(DeployDaprDir);
        DependentComponentSecretBinding[] dependentComponents = LoadDependentComponents(DeployDaprDir);
        DaprSecretScopeManifest[] secretScopes = LoadSecretScopes(DeployDaprDir);
        OpenBaoPolicyManifest[] policies = LoadPolicies(Path.Combine(DeployDaprDir, "openbao", "policies"));

        SecretContractValidationResult result = OpenBaoSecretContractValidator.ValidateDeployment(
            contract,
            openBaoComponents,
            dependentComponents,
            secretScopes,
            policies);

        result.IsValid.ShouldBeTrue(string.Join(Environment.NewLine, result.Issues.Select(static i => $"{i.Path} [{i.Code}]: {i.Message}")));

        // Verify explicit AD-28/AD-24 least-privilege asymmetric separation.
        OpenBaoPolicyManifest eventStorePolicy = policies.Single(p => p.AppId == "eventstore");
        OpenBaoPolicyManifest tenantsPolicy = policies.Single(p => p.AppId == "tenants");
        OpenBaoPolicyManifest samplePolicy = policies.Single(p => p.AppId == "sample");
        OpenBaoPolicyManifest adminPolicy = policies.Single(p => p.AppId == "eventstore-admin");
        OpenBaoPolicyManifest adminUiPolicy = policies.Single(p => p.AppId == "eventstore-admin-ui");

        eventStorePolicy.PathCapabilities.ShouldContainKey("secret/data/dapr/eventstore/actor-context-signing-key");
        eventStorePolicy.PathCapabilities.ShouldContainKey("secret/data/dapr/eventstore/gateway-proof-signing-key");
        tenantsPolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/actor-context-signing-key");
        tenantsPolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/gateway-proof-signing-key");
        samplePolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/actor-context-signing-key");
        samplePolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/gateway-proof-signing-key");
        adminPolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/actor-context-signing-key");
        adminUiPolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/actor-context-signing-key");

        tenantsPolicy.PathCapabilities.ShouldContainKey("secret/data/dapr/shared/actor-context-verification-keys");
        samplePolicy.PathCapabilities.ShouldContainKey("secret/data/dapr/shared/actor-context-verification-keys");

        // Verify OIDC workload/bootstrap credentials are strictly single-consumer.
        tenantsPolicy.PathCapabilities.ShouldContainKey("secret/data/dapr/tenants/oidc-bootstrap-credential");
        tenantsPolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/eventstore/oidc-workload-client");
        eventStorePolicy.PathCapabilities.ShouldNotContainKey("secret/data/dapr/tenants/oidc-bootstrap-credential");
        adminUiPolicy.PathCapabilities.Keys.ShouldBe(["secret/data/dapr/eventstore-admin-ui/oidc-client"]);

        // Verify zero Story 4.16 in-daprd HMAC erasure verifier entries exist.
        contract.Secrets.ShouldNotContain(s =>
            s.LogicalName.Contains("erasure-verifier", StringComparison.OrdinalIgnoreCase)
            || s.LogicalName.Contains("hmac-erasure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ProductionDaprFiles_ContainZeroSecretLikeLiteralsOrInlineVaultTokens()
    {
        IEnumerable<string> files = Directory.EnumerateFiles(DeployDaprDir, "*.yaml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(DeployDaprDir, "openbao"), "*.hcl", SearchOption.AllDirectories));

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            OpenBaoSecretContractValidator.ContainsSecretLikeLiteral(text)
                .ShouldBeFalse($"File '{Path.GetRelativePath(RepoRoot, file)}' must not contain secret-like literals.");
            text.ShouldNotContain("name: vaultToken\n", customMessage: $"File '{Path.GetRelativePath(RepoRoot, file)}' must not declare inline vaultToken.");
            text.ShouldNotContain("name: vaultToken\r\n", customMessage: $"File '{Path.GetRelativePath(RepoRoot, file)}' must not declare inline vaultToken.");
        }
    }

    [Fact]
    public void LocalAppHostOpenBaoComponent_UsesVaultTokenMountPathAndIsLabeledNonProduction()
    {
        string localPath = Path.Combine(RepoRoot, "src", "Hexalith.EventStore.AppHost", "DaprComponents", "secretstore-openbao.yaml");
        File.Exists(localPath).ShouldBeTrue();
        string raw = File.ReadAllText(localPath);
        raw.ShouldContain("NON-PRODUCTION");
        raw.ShouldContain("vaultTokenMountPath");
        raw.ShouldNotContain("name: vaultToken\n");
        raw.ShouldNotContain("name: vaultToken\r\n");
        OpenBaoSecretContractValidator.ContainsSecretLikeLiteral(raw).ShouldBeFalse();
    }

    private static OpenBaoSecretContractDocument LoadContract(string filePath)
    {
        string raw = File.ReadAllText(filePath);
        YamlMappingNode root = LoadSingleMapping(raw);
        YamlMappingNode component = GetMapping(root, "component");
        YamlMappingNode rotation = GetMapping(component, "bootstrapTokenRotation");
        YamlMappingNode floor = GetMapping(root, "openBaoSecurityFloor");
        YamlMappingNode scopePolicy = GetMapping(root, "secretScopesPolicy");
        YamlMappingNode bootstrap = GetMapping(root, "kubernetesBootstrapException");

        var entries = new List<OpenBaoSecretContractEntry>();
        foreach (YamlNode node in GetSequence(root, "secrets").Children)
        {
            var map = (YamlMappingNode)node;
            var keyDefs = new List<OpenBaoSecretContractKeyDefinition>();
            foreach (YamlNode keyNode in GetSequence(map, "mapKeys").Children)
            {
                var keyMap = (YamlMappingNode)keyNode;
                keyDefs.Add(new OpenBaoSecretContractKeyDefinition(
                    GetScalar(keyMap, "name"),
                    GetScalar(keyMap, "valueShape"),
                    bool.Parse(GetScalar(keyMap, "required")),
                    bool.Parse(GetScalar(keyMap, "sensitive"))));
            }

            string? maxAgeRaw = GetOptionalScalar(map, "cacheMaxAgeSeconds");
            string? overlapRaw = GetOptionalScalar(map, "rotationOverlapSeconds");
            string? ackRaw = GetOptionalScalar(map, "acknowledgementRequired");

            entries.Add(new OpenBaoSecretContractEntry(
                GetScalar(map, "logicalName"),
                GetScalarList(map, "consumerAppIds"),
                GetScalar(map, "dependentTarget"),
                GetScalar(map, "lifecycle"),
                GetScalar(map, "policyPath"),
                GetScalar(map, "rotationUnit"),
                keyDefs,
                maxAgeRaw is null ? null : int.Parse(maxAgeRaw, System.Globalization.CultureInfo.InvariantCulture),
                overlapRaw is null ? null : int.Parse(overlapRaw, System.Globalization.CultureInfo.InvariantCulture),
                ackRaw is not null && bool.Parse(ackRaw)));
        }

        return new OpenBaoSecretContractDocument(
            int.Parse(GetScalar(root, "schemaVersion"), System.Globalization.CultureInfo.InvariantCulture),
            GetScalar(component, "name"),
            GetScalar(component, "type"),
            GetScalar(component, "version"),
            GetScalar(component, "vaultValueType"),
            bool.Parse(GetScalar(component, "vaultKVUsePrefix")),
            GetScalar(component, "enginePath"),
            GetScalar(component, "vaultKVPrefix"),
            GetScalar(floor, "minimumSupported27Branch"),
            GetScalar(floor, "minimumSupported26Branch"),
            GetScalar(scopePolicy, "openbaoDefaultAccess"),
            GetScalar(scopePolicy, "kubernetesDefaultAccess"),
            GetScalarList(scopePolicy, "kubernetesAllowedSecrets"),
            GetScalar(bootstrap, "credentialName"),
            GetScalar(bootstrap, "consumer"),
            GetScalar(bootstrap, "reason"),
            GetScalar(bootstrap, "custodyAndRotation"),
            GetScalar(bootstrap, "removalTrigger"),
            bool.Parse(GetScalar(rotation, "automaticReloadSupported")),
            entries,
            raw);
    }

    private static OpenBaoComponentManifest[] LoadOpenBaoComponents(string directory)
    {
        var results = new List<OpenBaoComponentManifest>();
        foreach (string file in Directory.EnumerateFiles(directory, "*.yaml", SearchOption.TopDirectoryOnly))
        {
            YamlMappingNode root = LoadSingleMapping(File.ReadAllText(file));
            if (GetOptionalScalar(root, "kind") != "Component")
            {
                continue;
            }

            YamlMappingNode spec = GetMapping(root, "spec");
            string type = GetScalar(spec, "type");
            if (!type.StartsWith("secretstores.", StringComparison.Ordinal))
            {
                continue;
            }

            var meta = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (YamlNode item in GetSequence(spec, "metadata").Children)
            {
                var itemMap = (YamlMappingNode)item;
                meta[GetScalar(itemMap, "name")] = GetOptionalScalar(itemMap, "value") ?? string.Empty;
            }

            results.Add(new OpenBaoComponentManifest(
                Path.GetFileName(file),
                GetScalar(GetMapping(root, "metadata"), "name"),
                type,
                GetScalar(spec, "version"),
                meta,
                GetScalarList(root, "scopes"),
                IsDevelopment: false));
        }

        return [.. results];
    }

    private static DependentComponentSecretBinding[] LoadDependentComponents(string directory)
    {
        string[] files =
        [
            "statestore-postgresql.yaml",
            "statestore-cosmosdb.yaml",
            "pubsub-kafka.yaml",
            "pubsub-rabbitmq.yaml",
            "pubsub-servicebus.yaml",
        ];

        var results = new List<DependentComponentSecretBinding>();
        foreach (string fileName in files)
        {
            YamlMappingNode root = LoadSingleMapping(File.ReadAllText(Path.Combine(directory, fileName)));
            YamlMappingNode spec = GetMapping(root, "spec");
            string? authSecretStore = root.Children.TryGetValue(new YamlScalarNode("auth"), out YamlNode? authNode)
                && authNode is YamlMappingNode authMap
                ? GetOptionalScalar(authMap, "secretStore")
                : null;

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            var refs = new Dictionary<string, (string SecretName, string Key)>(StringComparer.Ordinal);
            foreach (YamlNode item in GetSequence(spec, "metadata").Children)
            {
                var itemMap = (YamlMappingNode)item;
                string name = GetScalar(itemMap, "name");
                if (itemMap.Children.TryGetValue(new YamlScalarNode("secretKeyRef"), out YamlNode? refNode)
                    && refNode is YamlMappingNode refMap)
                {
                    refs[name] = (GetScalar(refMap, "name"), GetScalar(refMap, "key"));
                }
                else
                {
                    values[name] = GetOptionalScalar(itemMap, "value") ?? string.Empty;
                }
            }

            results.Add(new DependentComponentSecretBinding(
                fileName,
                GetScalar(GetMapping(root, "metadata"), "name"),
                authSecretStore,
                GetScalarList(root, "scopes"),
                values,
                refs));
        }

        return [.. results];
    }

    private static DaprSecretScopeManifest[] LoadSecretScopes(string directory)
    {
        (string FileName, string AppId)[] configs =
        [
            ("accesscontrol.yaml", "eventstore"),
            ("accesscontrol.eventstore-admin.yaml", "eventstore-admin"),
            ("accesscontrol.eventstore-admin-ui.yaml", "eventstore-admin-ui"),
            ("accesscontrol.tenants.yaml", "tenants"),
            ("accesscontrol.sample.yaml", "sample"),
        ];

        var results = new List<DaprSecretScopeManifest>();
        foreach ((string fileName, string appId) in configs)
        {
            YamlMappingNode root = LoadSingleMapping(File.ReadAllText(Path.Combine(directory, fileName)));
            YamlMappingNode spec = GetMapping(root, "spec");
            YamlMappingNode secrets = GetMapping(spec, "secrets");
            foreach (YamlNode scopeNode in GetSequence(secrets, "scopes").Children)
            {
                var scopeMap = (YamlMappingNode)scopeNode;
                results.Add(new DaprSecretScopeManifest(
                    fileName,
                    appId,
                    GetScalar(scopeMap, "storeName"),
                    GetScalar(scopeMap, "defaultAccess"),
                    GetScalarList(scopeMap, "allowedSecrets")));
            }
        }

        return [.. results];
    }

    private static OpenBaoPolicyManifest[] LoadPolicies(string policyDirectory)
    {
        var results = new List<OpenBaoPolicyManifest>();
        foreach (string file in Directory.EnumerateFiles(policyDirectory, "*.hcl", SearchOption.TopDirectoryOnly))
        {
            string appId = Path.GetFileNameWithoutExtension(file);
            string text = File.ReadAllText(file);
            var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach (Match match in HclPathBlockRegex().Matches(text))
            {
                string path = match.Groups["path"].Value;
                string capsRaw = match.Groups["caps"].Value;
                string[] caps = HclQuotedStringRegex().Matches(capsRaw)
                    .Select(static m => m.Groups["val"].Value)
                    .ToArray();
                map.Add(path, caps);
            }

            results.Add(new OpenBaoPolicyManifest(Path.GetFileName(file), appId, map));
        }

        return [.. results];
    }

    private static YamlMappingNode LoadSingleMapping(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return (YamlMappingNode)stream.Documents[0].RootNode;
    }

    private static YamlMappingNode GetMapping(YamlMappingNode parent, string key)
        => (YamlMappingNode)parent.Children[new YamlScalarNode(key)];

    private static YamlSequenceNode GetSequence(YamlMappingNode parent, string key)
        => (YamlSequenceNode)parent.Children[new YamlScalarNode(key)];

    private static string GetScalar(YamlMappingNode parent, string key)
        => ((YamlScalarNode)parent.Children[new YamlScalarNode(key)]).Value!;

    private static string? GetOptionalScalar(YamlMappingNode parent, string key)
        => parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) && node is YamlScalarNode scalar
            ? scalar.Value
            : null;

    private static List<string> GetScalarList(YamlMappingNode parent, string key)
        => parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) && node is YamlSequenceNode seq
            ? seq.Children.Cast<YamlScalarNode>().Select(static s => s.Value!).ToList()
            : [];

    [GeneratedRegex(@"path\s+""(?<path>[^""]+)""\s*\{\s*capabilities\s*=\s*\[(?<caps>[^\]]*)\]\s*\}", RegexOptions.CultureInvariant)]
    private static partial Regex HclPathBlockRegex();

    [GeneratedRegex(@"""(?<val>[^""]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex HclQuotedStringRegex();
}
