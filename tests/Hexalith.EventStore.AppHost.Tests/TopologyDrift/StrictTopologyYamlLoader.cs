using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Strictly loads single-document YAML files and strings while rejecting duplicate mapping keys,
/// duplicate metadata entries, duplicate scope items, and malformed YAML without leaking untrusted scalar text.
/// </summary>
internal static class StrictTopologyYamlLoader
{
    /// <summary>
    /// Loads a single-document YAML mapping from a file on disk.
    /// </summary>
    /// <param name="filePath">The full file path to load.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <returns>The validated root <see cref="YamlMappingNode"/>.</returns>
    public static YamlMappingNode LoadFile(string filePath, string sourceName, string resourceName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);

        if (!File.Exists(filePath))
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={resourceName}, field=file, expected=exists, observed=<missing>");
        }

        string content = File.ReadAllText(filePath, Encoding.UTF8);
        return LoadText(content, sourceName, resourceName);
    }

    /// <summary>
    /// Loads a single-document YAML mapping from raw YAML text while rejecting duplicate keys and multi-document streams.
    /// </summary>
    /// <param name="yamlText">The raw YAML text to parse.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <returns>The validated root <see cref="YamlMappingNode"/>.</returns>
    public static YamlMappingNode LoadText(string yamlText, string sourceName, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(yamlText);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);

        YamlStream stream = new();
        try
        {
            using StringReader reader = new(yamlText);
            stream.Load(reader);
        }
        catch (YamlException ex)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"source={sourceName}, resource={resourceName}, field=yaml, expected=valid-single-document-no-duplicate-keys, observed=invalid-yaml-at-line-{ex.Start.Line}-col-{ex.Start.Column}"));
        }

        if (stream.Documents.Count != 1)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"source={sourceName}, resource={resourceName}, field=yaml.documents, expected=1, observed={stream.Documents.Count}"));
        }

        return stream.Documents[0].RootNode is YamlMappingNode root
            ? root
            : throw new InvalidDataException(
                $"source={sourceName}, resource={resourceName}, field=yaml.root, expected=mapping, observed={stream.Documents[0].RootNode.NodeType}");
    }

    /// <summary>
    /// Computes the lowercase hexadecimal SHA-256 digest of a file's raw bytes.
    /// </summary>
    /// <param name="filePath">The absolute file path.</param>
    /// <returns>The lowercase SHA-256 hex string.</returns>
    public static string ComputeFileSha256Hex(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        byte[] bytes = File.ReadAllBytes(filePath);
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    /// <summary>
    /// Reads a required child mapping node.
    /// </summary>
    /// <param name="parent">The parent mapping node.</param>
    /// <param name="key">The child property name.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <returns>The child <see cref="YamlMappingNode"/>.</returns>
    public static YamlMappingNode GetRequiredMapping(YamlMappingNode parent, string key, string sourceName, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (!parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) || node is not YamlMappingNode mapping)
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={resourceName}, field={key}, expected=mapping, observed={node?.NodeType.ToString() ?? "<missing>"}");
        }

        return mapping;
    }

    /// <summary>
    /// Reads an optional child mapping node.
    /// </summary>
    /// <param name="parent">The parent mapping node.</param>
    /// <param name="key">The child property name.</param>
    /// <returns>The child mapping node, or <see langword="null"/> if absent.</returns>
    public static YamlMappingNode? GetOptionalMapping(YamlMappingNode parent, string key)
    {
        ArgumentNullException.ThrowIfNull(parent);
        return parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node)
            ? node as YamlMappingNode
            : null;
    }

    /// <summary>
    /// Reads an optional child sequence node.
    /// </summary>
    /// <param name="parent">The parent mapping node.</param>
    /// <param name="key">The child property name.</param>
    /// <returns>The child sequence node, or <see langword="null"/> if absent.</returns>
    public static YamlSequenceNode? GetOptionalSequence(YamlMappingNode parent, string key)
    {
        ArgumentNullException.ThrowIfNull(parent);
        return parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node)
            ? node as YamlSequenceNode
            : null;
    }

    /// <summary>
    /// Reads a required scalar value from a mapping node.
    /// </summary>
    /// <param name="parent">The parent mapping node.</param>
    /// <param name="key">The child property name.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <returns>The scalar string value.</returns>
    public static string GetRequiredScalar(YamlMappingNode parent, string key, string sourceName, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(parent);
        if (!parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node)
            || node is not YamlScalarNode scalar
            || scalar.Value is null)
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={resourceName}, field={key}, expected=scalar, observed={node?.NodeType.ToString() ?? "<missing>"}");
        }

        return scalar.Value;
    }

    /// <summary>
    /// Reads an optional scalar value from a mapping node.
    /// </summary>
    /// <param name="parent">The parent mapping node.</param>
    /// <param name="key">The child property name.</param>
    /// <returns>The scalar value, or <see langword="null"/> if absent.</returns>
    public static string? GetOptionalScalar(YamlMappingNode parent, string key)
    {
        ArgumentNullException.ThrowIfNull(parent);
        return parent.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) && node is YamlScalarNode scalar
            ? scalar.Value
            : null;
    }

    /// <summary>
    /// Reads a string sequence from a mapping node while rejecting duplicate items.
    /// </summary>
    /// <param name="parent">The parent mapping node.</param>
    /// <param name="key">The child sequence property name.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <returns>The ordered list of unique scalar strings.</returns>
    public static IReadOnlyList<string> GetUniqueScalarList(YamlMappingNode parent, string key, string sourceName, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(parent);
        YamlSequenceNode? sequence = GetOptionalSequence(parent, key);
        if (sequence is null)
        {
            return [];
        }

        List<string> items = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (YamlNode child in sequence.Children)
        {
            if (child is not YamlScalarNode scalar || scalar.Value is null)
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field={key}, expected=scalar-item, observed={child.NodeType}");
            }

            if (!seen.Add(scalar.Value))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field={key}, expected=unique-entries, observed=duplicate:{scalar.Value}");
            }

            items.Add(scalar.Value);
        }

        return items;
    }

    /// <summary>
    /// Extracts Dapr <c>spec.metadata</c> name/value pairs while rejecting duplicate metadata names.
    /// </summary>
    /// <param name="specNode">The component <c>spec</c> mapping node.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <returns>An exact ordinal dictionary of metadata names to values (or secretKeyRef markers).</returns>
    public static IReadOnlyDictionary<string, string> GetDaprMetadataEntries(YamlMappingNode specNode, string sourceName, string resourceName)
    {
        ArgumentNullException.ThrowIfNull(specNode);
        YamlSequenceNode? metadataSequence = GetOptionalSequence(specNode, "metadata");
        if (metadataSequence is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        Dictionary<string, string> entries = new(StringComparer.Ordinal);
        foreach (YamlNode item in metadataSequence.Children)
        {
            if (item is not YamlMappingNode entryMap)
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field=spec.metadata, expected=mapping-item, observed={item.NodeType}");
            }

            string name = GetRequiredScalar(entryMap, "name", sourceName, resourceName);
            if (entries.ContainsKey(name))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field=spec.metadata.{name}, expected=unique-metadata-key, observed=duplicate:{name}");
            }

            string? value = GetOptionalScalar(entryMap, "value");
            if (value?.StartsWith("secretKeyRef:", StringComparison.Ordinal) == true
                || (entryMap.Children.ContainsKey("value") && entryMap.Children.ContainsKey("secretKeyRef")))
            {
                throw new InvalidDataException($"source={sourceName}, resource={resourceName}, field=spec.metadata.{name}, expected=structured-secretKeyRef, observed=<redacted>");
            }

            if (value is null)
            {
                YamlMappingNode? secretKeyRef = GetOptionalMapping(entryMap, "secretKeyRef");
                if (secretKeyRef is not null)
                {
                    string secretName = GetOptionalScalar(secretKeyRef, "name") ?? string.Empty;
                    string secretKey = GetOptionalScalar(secretKeyRef, "key") ?? string.Empty;
                    value = $"secretKeyRef:{secretName}/{secretKey}";
                }
                else
                {
                    value = string.Empty;
                }
            }

            entries[name] = value;
        }

        return entries;
    }

    /// <summary>
    /// Parses Dapr semicolon-delimited <c>publishingScopes</c> or <c>subscriptionScopes</c> metadata
    /// into a deterministic map while rejecting duplicate app IDs or duplicate topics.
    /// </summary>
    /// <param name="rawScopeValue">The raw Dapr metadata string (for example <c>sample=;works=work.events</c>).</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="resourceName">The diagnostic resource identifier.</param>
    /// <param name="fieldName">The diagnostic metadata field name.</param>
    /// <returns>An ordinal dictionary mapping each app ID to its sorted list of authorized topics (empty means explicit deny).</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ParseDaprScopeMap(
        string? rawScopeValue,
        string sourceName,
        string resourceName,
        string fieldName)
    {
        Dictionary<string, IReadOnlyList<string>> result = new(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(rawScopeValue))
        {
            return result;
        }

        string[] segments = rawScopeValue.Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawSegment in segments)
        {
            string segment = rawSegment.Trim();
            int eqIndex = segment.IndexOf('=', StringComparison.Ordinal);
            if (eqIndex <= 0)
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field={fieldName}, expected=appId=topics-format, observed={segment}");
            }

            string appId = segment[..eqIndex].Trim();
            string topicsPart = segment[(eqIndex + 1)..].Trim();
            if (result.ContainsKey(appId))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field={fieldName}.{appId}, expected=unique-app-scope, observed=duplicate:{appId}");
            }

            if (string.IsNullOrEmpty(topicsPart))
            {
                result[appId] = [];
                continue;
            }

            List<string> topics = [];
            HashSet<string> seenTopics = new(StringComparer.Ordinal);
            foreach (string rawTopic in topicsPart.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                string topic = rawTopic.Trim();
                if (!seenTopics.Add(topic))
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource={resourceName}, field={fieldName}.{appId}, expected=unique-topics, observed=duplicate:{topic}");
                }

                topics.Add(topic);
            }

            topics.Sort(StringComparer.Ordinal);
            result[appId] = topics;
        }

        return result;
    }
}
