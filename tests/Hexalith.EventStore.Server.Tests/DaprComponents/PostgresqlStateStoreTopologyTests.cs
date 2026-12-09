using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Shouldly;

using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

using static Hexalith.EventStore.Server.Tests.DaprComponents.DaprYamlTestHelper;

namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>
/// Verifies the non-deployable PostgreSQL state-store declaration against the gateway manifest
/// and the logical contract accepted in Story 5.6.
/// </summary>
public class PostgresqlStateStoreTopologyTests
{
    private const string GatewayApp = "eventstore";
    private const string GatewayServer = "gateway";
    private const string AdminApp = "eventstore-admin";
    private const string TenantsApp = "tenants";
    private const string ActorStore = "statestore";
    private const string OperationalStore = "operational-statestore";
    private const string TenantsStore = "tenants-statestore";
    private const string ResiliencyPathKey = "EventStore:ResiliencyConfigPath";

    private static readonly string _inputDirectory = Path.Combine(AppContext.BaseDirectory, "DaprComponents", "PostgresqlStateStoreInputs");
    private static readonly string _manifestPath = Path.Combine(_inputDirectory, "hexalith.module-manifest.v2.json");

    private static readonly string[] _approvedGatewayStateKeys = [
        "EventStore:CommandStatus:StateStoreName",
        "EventStore:Projections:CheckpointStateStoreName",
        "EventStore:Projections:ReadModelStateStoreName",
    ];

    // The logical split stays exact even if an AppHost input is changed. Story 5.6's
    // AppHostSidecarArgumentParityTests separately guard its effective sidecar and app settings.
    private static readonly (string Name, string AppHostFile, string ActorFlag, string PathKey, string[] Scopes)[] _stores = [
        (ActorStore, "statestore.yaml", "true", "EventStore:StateStoreComponentPath", [GatewayApp]),
        (OperationalStore, "operational-statestore.yaml", "false", "EventStore:OperationalStateStoreComponentPath", [GatewayApp, AdminApp]),
        (TenantsStore, "statestore-tenants.yaml", "false", "Tenants:StateStoreComponentPath", [TenantsApp]),
    ];

    private static readonly (string Field, string Reference, string PolicyGroup)[] _statePolicies = [
        ("retry", "defaultRetry", "retries"),
        ("timeout", "daprSidecar", "timeouts"),
        ("circuitBreaker", "defaultBreaker", "circuitBreakers"),
    ];

    /// <summary>
    /// Accepts the checked-in candidate and verifies that the accepted AppHost inputs
    /// substantiate the shared logical rules.
    /// </summary>
    [Fact]
    public void RepositoryDeclarationMatchesManifestAndAppHostStateContract()
    {
        ValidateCandidate(Path.Combine(_inputDirectory, "eventstore-postgresql-state-stores.yaml"));

        string appHostDirectory = Path.Combine(_inputDirectory, "AppHost");
        foreach ((string name, string file, string actorFlag, _, string[] scopes) in _stores)
        {
            string resource = $"AppHost {name}";
            YamlNode component = LoadStrictYaml(Path.Combine(appHostDirectory, file), resource);
            ExpectValue(Property(Property(component, resource, "metadata"), resource, "name"), name, resource, "name");
            ValidateScopes(component, resource, scopes);

            YamlNode spec = Property(component, resource, "spec");
            ValidateAppHostMetadata(spec, resource, "actorStateStore", actorFlag);
            ValidateAppHostMetadata(spec, resource, "keyPrefix", "none");
        }

        const string resiliencyResource = "AppHost resiliency";
        YamlNode resiliency = LoadStrictYaml(Path.Combine(appHostDirectory, "resiliency.yaml"), resiliencyResource);
        YamlNode resiliencySpec = Property(resiliency, resiliencyResource, "spec");
        YamlNode policies = Property(resiliencySpec, resiliencyResource, "policies");
        foreach ((_, string reference, string policyGroup) in _statePolicies)
        {
            _ = Property(Property(policies, resiliencyResource, policyGroup), resiliencyResource, reference);
        }

        YamlNode targets = Property(Property(resiliencySpec, resiliencyResource, "targets"), resiliencyResource, "components");
        // Tenants is a candidate target, not a local resiliency observation.
        foreach (string name in new[] { ActorStore, OperationalStore })
        {
            string resource = $"AppHost {name} target";
            ValidatePolicies(Property(targets, resource, name), resource);
        }
    }

    /// <summary>
    /// Requires the effective state consumer to be the gateway, even when the manifest omits the server list.
    /// </summary>
    /// <param name="explicitServers">Whether the binding explicitly lists its consumers.</param>
    /// <param name="additionalServer">Whether a second enabled server is included.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ManifestStateBindingRequiresGatewayAsOnlyConsumer(bool explicitServers, bool additionalServer)
    {
        using FileStream source = File.OpenRead(_manifestPath);
        JsonNode manifest = JsonNode.Parse(source)!;
        JsonNode module = manifest["modules"]!.AsArray()
            .Single(item => item!["identity"]!["moduleId"]!.GetValue<string>() == GatewayApp)!;
        JsonObject binding = module["runtime"]!["dapr"]!.AsArray()
            .Single(row => row!["configurationKey"]!.GetValue<string>() == _approvedGatewayStateKeys[0])!.AsObject();
        JsonArray servers = module["identity"]!["servers"]!.AsArray();
        JsonNode gateway = servers.Single(server => server!["id"]!.GetValue<string>() == GatewayServer)!.DeepClone();
        servers.Clear();
        servers.Add(gateway);
        if (additionalServer)
        {
            servers.Add(new JsonObject
            {
                ["id"] = "auxiliary",
                ["appId"] = "eventstore-auxiliary",
                ["resourceId"] = "eventstore-auxiliary",
                ["enabled"] = true,
                ["required"] = false,
            });
        }

        if (explicitServers)
        {
            binding["servers"]!.AsArray().Add("auxiliary");
        }
        else
        {
            binding.Remove("servers");
        }

        using MemoryStream input = new(JsonSerializer.SerializeToUtf8Bytes(manifest));
        if (additionalServer)
        {
            InvalidDataException error = Assert.Throws<InvalidDataException>(() => ReadGatewayStateBindings(input));
            error.Message.ShouldBe("gateway manifest.runtime.dapr.servers: expected the gateway as the only state consumer.");
        }
        else
        {
            ReadGatewayStateBindings(input).ShouldBe(_approvedGatewayStateKeys, ignoreOrder: true);
        }
    }

    /// <summary>
    /// Rejects independently authored invalid declarations with bounded diagnostics.
    /// </summary>
    /// <param name="fixture">The test fixture file name, without its extension.</param>
    /// <param name="diagnostic">The complete expected diagnostic, or null for a YAML location.</param>
    [Theory]
    [InlineData("actor-admin-scope", "statestore.scopes: expected each approved scope exactly once.")]
    [InlineData("invocation-only-scope", "operational-statestore.scopes: expected each approved scope exactly once.")]
    [InlineData("development-scope", "tenants-statestore.scopes: expected each approved scope exactly once.")]
    [InlineData("missing-scope", "operational-statestore.scopes: missing an approved scope.")]
    [InlineData("duplicate-scope", "operational-statestore.scopes: expected each approved scope exactly once.")]
    [InlineData("wrong-store", "stores[0].name: unknown store.")]
    [InlineData("duplicate-store", "statestore.name: duplicate store.")]
    [InlineData("missing-store", "tenants-statestore.name: missing store.")]
    [InlineData("wrong-component-type", "statestore.type: does not match the approved value.")]
    [InlineData("wrong-component-version", "statestore.version: does not match the approved value.")]
    [InlineData("wrong-actor-flag", "operational-statestore.actorStateStore: does not match the approved value.")]
    [InlineData("quoted-actor-flag", "statestore.actorStateStore: expected a plain boolean.")]
    [InlineData("missing-prefix", "tenants-statestore.keyPrefix: missing field.")]
    [InlineData("wrong-prefix", "operational-statestore.keyPrefix: does not match the approved value.")]
    [InlineData("wrong-component-path-key", "statestore.componentPathKey: does not match the approved value.")]
    [InlineData("missing-binding", "operational-statestore.bindings: missing an approved binding.")]
    [InlineData("duplicate-binding", "operational-statestore.bindings[4].configurationKey: unexpected or duplicate binding.")]
    [InlineData("wrong-binding-app", "tenants-statestore.bindings[0].appId: unexpected binding app.")]
    [InlineData("wrong-binding-key", "operational-statestore.bindings[0].configurationKey: unexpected or duplicate binding.")]
    [InlineData("wrong-binding-store", "statestore.bindings: actor store does not accept application bindings.")]
    [InlineData("missing-target", "tenants-statestore target.store: missing target.")]
    [InlineData("duplicate-target", "statestore target.store: duplicate target.")]
    [InlineData("orphaned-target", "resiliency.targets[2].store: unknown store.")]
    [InlineData("wrong-retry", "statestore target.retry: does not match the approved value.")]
    [InlineData("wrong-timeout", "operational-statestore target.timeout: does not match the approved value.")]
    [InlineData("missing-breaker", "tenants-statestore target.circuitBreaker: missing field.")]
    [InlineData("wrong-resiliency-key", "resiliency.configurationKey: does not match the approved value.")]
    [InlineData("unsupported-field", "statestore.fields: unexpected field at line 4, column 5.")]
    [InlineData("wrong-shape", "tenants-statestore.bindings: expected a sequence.")]
    [InlineData("multiple-documents", "candidate.yaml: expected exactly one document.")]
    [InlineData("duplicate-yaml-key", null)]
    [InlineData("invalid-yaml", null)]
    public void InvalidFixtureIsRejectedWithSafeResourceAndField(string fixture, string? diagnostic)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "DaprComponents", "Fixtures", "PostgresqlStateStores", $"{fixture}.yaml");

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => ValidateCandidate(path));

        error.InnerException.ShouldBeNull();
        if (diagnostic is null)
        {
            error.Message.ShouldMatch(@"\Acandidate\.yaml: invalid YAML at line [0-9]+, column [0-9]+\.\z");
        }
        else
        {
            error.Message.ShouldBe(diagnostic);
        }
    }

    private static void ValidateCandidate(string path)
    {
        YamlNode candidate = LoadStrictYaml(path, "candidate");
        RequireFields(candidate, "candidate", "schema", "stores", "resiliency");
        ExpectValue(Property(candidate, "candidate", "schema"), "hexalith.eventstore.postgresql-state-stores.v1", "candidate", "schema");

        using FileStream manifest = File.OpenRead(_manifestPath);
        string[] gatewayKeys = ReadGatewayStateBindings(manifest);
        ValidateStores(candidate, gatewayKeys);

        YamlNode resiliency = Property(candidate, "candidate", "resiliency");
        RequireFields(resiliency, "resiliency", "configurationKey", "targets");
        ExpectValue(Property(resiliency, "resiliency", "configurationKey"), ResiliencyPathKey, "resiliency", "configurationKey");
        YamlSequenceNode targets = Sequence(Property(resiliency, "resiliency", "targets"), "resiliency", "targets");

        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < targets.Children.Count; i++)
        {
            YamlNode target = targets.Children[i];
            string position = Indexed("resiliency.targets", i);
            string name = Value(Property(target, position, "store"), position, "store");
            if (!_stores.Any(store => store.Name == name))
            {
                throw Reject(position, "store", "unknown store");
            }

            string resource = $"{name} target";
            if (!seen.Add(name))
            {
                throw Reject(resource, "store", "duplicate target");
            }

            RequireFields(target, resource, "store", "retry", "timeout", "circuitBreaker");
            ValidatePolicies(target, resource);
        }

        foreach (string name in _stores.Select(store => store.Name))
        {
            if (!seen.Contains(name))
            {
                throw Reject($"{name} target", "store", "missing target");
            }
        }
    }

    private static void ValidateStores(YamlNode candidate, string[] gatewayKeys)
    {
        YamlSequenceNode stores = Sequence(Property(candidate, "candidate", "stores"), "candidate", "stores");
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < stores.Children.Count; i++)
        {
            YamlNode store = stores.Children[i];
            string position = Indexed("stores", i);
            string name = Value(Property(store, position, "name"), position, "name");
            var expected = Array.Find(_stores, item => item.Name == name);
            if (expected.Name is null)
            {
                throw Reject(position, "name", "unknown store");
            }

            if (!seen.Add(name))
            {
                throw Reject(name, "name", "duplicate store");
            }

            RequireFields(store, name, "name", "type", "version", "actorStateStore", "keyPrefix", "componentPathKey", "scopes", "bindings");
            ExpectValue(Property(store, name, "type"), "state.postgresql", name, "type");
            ExpectValue(Property(store, name, "version"), "v1", name, "version");

            YamlNode actorFlag = Property(store, name, "actorStateStore");
            if (actorFlag is not YamlScalarNode { Style: ScalarStyle.Plain, Value: "true" or "false" })
            {
                throw Reject(name, "actorStateStore", "expected a plain boolean");
            }

            ExpectValue(actorFlag, expected.ActorFlag, name, "actorStateStore");
            ExpectValue(Property(store, name, "keyPrefix"), "none", name, "keyPrefix");
            ExpectValue(Property(store, name, "componentPathKey"), expected.PathKey, name, "componentPathKey");
            ValidateScopes(store, name, expected.Scopes);

            IEnumerable<(string AppId, string Key)> bindings = name switch
            {
                OperationalStore => gatewayKeys.Select(key => (GatewayApp, key)).Append((AdminApp, "AdminServer:StateStoreName")),
                TenantsStore => [
                    (TenantsApp, "EventStore:Projections:ReadModelStateStoreName"),
                    (TenantsApp, "EventStore:DataProtection:StateStoreName"),
                ],
                _ => [],
            };
            ValidateBindings(store, name, bindings.ToHashSet());
        }

        foreach (string name in _stores.Select(store => store.Name))
        {
            if (!seen.Contains(name))
            {
                throw Reject(name, "name", "missing store");
            }
        }
    }

    private static string[] ReadGatewayStateBindings(Stream stream)
    {
        const string resource = "gateway manifest";
        try
        {
            using JsonDocument manifest = JsonDocument.Parse(stream);
            JsonElement module = manifest.RootElement.GetProperty("modules").EnumerateArray()
                .Single(item => item.GetProperty("identity").GetProperty("moduleId").GetString() == GatewayApp);
            JsonElement servers = module.GetProperty("identity").GetProperty("servers");
            string?[] enabledServers = servers.EnumerateArray()
                .Where(server => server.GetProperty("enabled").GetBoolean())
                .Select(server => server.GetProperty("id").GetString())
                .ToArray();
            JsonElement gateway = servers.EnumerateArray()
                .Single(server => server.GetProperty("id").GetString() == GatewayServer);
            if (gateway.GetProperty("appId").GetString() != GatewayApp)
            {
                throw Reject(resource, "identity.servers.appId", "does not match the approved gateway app");
            }

            if (!gateway.GetProperty("enabled").GetBoolean())
            {
                throw Reject(resource, "identity.servers.enabled", "expected an enabled gateway");
            }

            JsonElement runtime = module.GetProperty("runtime");
            string[] keys = runtime.GetProperty("dapr").EnumerateArray()
                .Where(binding => binding.GetProperty("role").GetString() == "state"
                    && binding.GetProperty("capability").GetString() == "state")
                .Select(binding =>
                {
                    IEnumerable<string?> selected = binding.TryGetProperty("servers", out JsonElement scopes)
                        ? scopes.EnumerateArray().Select(server => server.GetString())
                        : enabledServers;
                    if (!selected.SequenceEqual([GatewayServer], StringComparer.Ordinal))
                    {
                        throw Reject(resource, "runtime.dapr.servers", "expected the gateway as the only state consumer");
                    }

                    return binding.GetProperty("configurationKey").GetString() ?? string.Empty;
                })
                .ToArray();
            if (keys.Length != _approvedGatewayStateKeys.Length
                || !keys.ToHashSet(StringComparer.Ordinal).SetEquals(_approvedGatewayStateKeys))
            {
                throw Reject(resource, "runtime.dapr.configurationKey", "expected each approved Story 5.6 gateway state key exactly once");
            }

            JsonElement inputs = runtime.GetProperty("extensions").EnumerateArray()
                .Single(extension => extension.GetProperty("packageId").GetString() == "Hexalith.EventStore.Aspire")
                .GetProperty("configurationInputs");
            foreach (string input in new[] { _stores[0].PathKey, _stores[1].PathKey, ResiliencyPathKey })
            {
                if (inputs.EnumerateArray().Count(entry => entry.GetProperty("key").GetString() == input) != 1
                    || !inputs.EnumerateArray().Any(entry => entry.GetProperty("key").GetString() == input
                        && entry.GetProperty("source").GetString() == "configuration"))
                {
                    throw Reject(resource, "runtime.extensions.configurationInputs", "expected each approved component or resiliency path key exactly once");
                }
            }

            return keys;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw Reject(resource, "runtime", "invalid or ambiguous manifest structure");
        }
    }

    private static void ValidateScopes(YamlNode store, string resource, string[] scopes)
    {
        HashSet<string> remaining = new(scopes, StringComparer.Ordinal);
        foreach (YamlNode node in Sequence(Property(store, resource, "scopes"), resource, "scopes").Children)
        {
            if (!remaining.Remove(Value(node, resource, "scopes")))
            {
                throw Reject(resource, "scopes", "expected each approved scope exactly once");
            }
        }

        if (remaining.Count != 0)
        {
            throw Reject(resource, "scopes", "missing an approved scope");
        }
    }

    private static void ValidateBindings(YamlNode store, string resource, HashSet<(string AppId, string Key)> remaining)
    {
        YamlSequenceNode bindings = Sequence(Property(store, resource, "bindings"), resource, "bindings");
        if (resource == ActorStore && bindings.Children.Count != 0)
        {
            throw Reject(resource, "bindings", "actor store does not accept application bindings");
        }

        HashSet<string> expectedApps = remaining.Select(binding => binding.AppId).ToHashSet(StringComparer.Ordinal);
        for (int i = 0; i < bindings.Children.Count; i++)
        {
            YamlNode binding = bindings.Children[i];
            string position = $"{resource}.{Indexed("bindings", i)}";
            RequireFields(binding, position, "appId", "configurationKey");
            string app = Value(Property(binding, position, "appId"), position, "appId");
            if (!expectedApps.Contains(app))
            {
                throw Reject(position, "appId", "unexpected binding app");
            }

            string key = Value(Property(binding, position, "configurationKey"), position, "configurationKey");
            if (!remaining.Remove((app, key)))
            {
                throw Reject(position, "configurationKey", "unexpected or duplicate binding");
            }
        }

        if (remaining.Count != 0)
        {
            throw Reject(resource, "bindings", "missing an approved binding");
        }
    }

    private static void ValidatePolicies(YamlNode target, string resource)
    {
        foreach ((string field, string reference, _) in _statePolicies)
        {
            ExpectValue(Property(target, resource, field), reference, resource, field);
        }
    }

    private static void ValidateAppHostMetadata(YamlNode spec, string resource, string field, string expected)
    {
        YamlNode[] matches = Sequence(Property(spec, resource, "metadata"), resource, "metadata").Children
            .Where(item => Value(Property(item, resource, "name"), resource, "name") == field)
            .ToArray();
        if (matches.Length != 1)
        {
            throw Reject(resource, field, "expected exactly one metadata entry");
        }

        ExpectValue(Property(matches[0], resource, "value"), expected, resource, field);
    }

    private static void RequireFields(YamlNode node, string resource, params string[] fields)
    {
        YamlMappingNode map = Mapping(node, resource, "fields");
        foreach (YamlNode key in map.Children.Keys)
        {
            if (key is not YamlScalarNode { Value: string name } || !IsImplicit(key) || !fields.Contains(name, StringComparer.Ordinal))
            {
                throw Reject(resource, "fields", string.Create(
                    CultureInfo.InvariantCulture,
                    $"unexpected field at line {key.Start.Line}, column {key.Start.Column}"));
            }
        }

        foreach (string field in fields)
        {
            _ = Property(map, resource, field);
        }
    }

    private static YamlNode Property(YamlNode node, string resource, string field)
        => Mapping(node, resource, field).Children.TryGetValue(new YamlScalarNode(field), out YamlNode? value)
            ? value
            : throw Reject(resource, field, "missing field");

    private static YamlMappingNode Mapping(YamlNode node, string resource, string field)
        => node is YamlMappingNode map && IsImplicit(node) ? map : throw Reject(resource, field, "expected a mapping");

    private static YamlSequenceNode Sequence(YamlNode node, string resource, string field)
        => node is YamlSequenceNode sequence && IsImplicit(node) ? sequence : throw Reject(resource, field, "expected a sequence");

    private static string Value(YamlNode node, string resource, string field)
        => node is YamlScalarNode { Value: string value } && IsImplicit(node)
            ? value
            : throw Reject(resource, field, "expected a scalar");

    private static bool IsImplicit(YamlNode node)
        => node.Anchor.IsEmpty && node.Tag.IsEmpty;

    private static void ExpectValue(YamlNode node, string expected, string resource, string field)
    {
        if (Value(node, resource, field) != expected)
        {
            throw Reject(resource, field, "does not match the approved value");
        }
    }

    private static string Indexed(string name, int index)
        => string.Create(CultureInfo.InvariantCulture, $"{name}[{index}]");

    private static InvalidDataException Reject(string resource, string field, string reason)
        => new($"{resource}.{field}: {reason}.");
}
