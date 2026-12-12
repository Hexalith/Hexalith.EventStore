using System.Globalization;

using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>Reads structural evidence with diagnostics made only of test-owned field names and positions.</summary>
internal sealed class CandidatePolicyYaml
{
    private readonly YamlNode _node;
    private readonly string _field;

    private CandidatePolicyYaml(YamlNode node, string field)
    {
        _node = node;
        _field = field;
        Require(node.Anchor.IsEmpty && node.Tag.IsEmpty, "anchors and tags are not accepted.");
    }

    /// <summary>Wraps a node with a test-owned resource name.</summary>
    internal static CandidatePolicyYaml At(YamlNode node, string resource) => new(node, resource);

    /// <summary>Gets a required property whose name comes from the test contract.</summary>
    internal CandidatePolicyYaml Field(string name)
    {
        string field = _field + "." + name;
        if (Map().Children.TryGetValue(new YamlScalarNode(name), out YamlNode? child))
        {
            return new(child, field);
        }

        throw new InvalidDataException(field + ": required field is missing.");
    }

    /// <summary>Tests a lookup without using the queried name in a diagnostic.</summary>
    internal bool HasField(string name) => Map().Children.ContainsKey(new YamlScalarNode(name));

    /// <summary>Requires the complete mapping shape and does not print unexpected keys.</summary>
    internal void Fields(params string[] names)
    {
        YamlMappingNode map = Map();
        foreach (string name in names)
        {
            _ = Field(name);
        }

        Require(map.Children.Count == names.Length, "unexpected mapping field.");
        Require(map.Children.Keys.All(key => key is YamlScalarNode && key.Anchor.IsEmpty && key.Tag.IsEmpty),
            "mapping keys must be untagged scalars.");
    }

    /// <summary>Gets the sequence items with safe field paths.</summary>
    internal CandidatePolicyYaml[] Items()
    {
        Require(_node is YamlSequenceNode, "expected a sequence.");
        return [.. ((YamlSequenceNode)_node).Children.Select((node, index) => new CandidatePolicyYaml(node,
            string.Create(CultureInfo.InvariantCulture, $"{_field}[{index}]")))];
    }

    /// <summary>Gets a scalar without using the value in a diagnostic.</summary>
    internal string Text()
    {
        Require(_node is YamlScalarNode { Value.Length: > 0 }, "expected a non-empty scalar.");
        return ((YamlScalarNode)_node).Value!;
    }

    /// <summary>Checks an exact scalar.</summary>
    internal void Expect(string value) => Require(Text() == value, "value does not match the approved contract.");

    /// <summary>Checks an exact plain YAML scalar, for flags and numeric policy values.</summary>
    internal void ExpectPlain(string value)
    {
        Require(_node is YamlScalarNode { Style: ScalarStyle.Plain }, "expected a plain scalar.");
        Expect(value);
    }

    /// <summary>Checks a test-owned assertion without interpolating input.</summary>
    internal void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidDataException(_field + ": " + message);
        }
    }

    private YamlMappingNode Map()
    {
        Require(_node is YamlMappingNode, "expected a mapping.");
        return (YamlMappingNode)_node;
    }
}
