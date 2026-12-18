using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>Owns private Redis Streams names for one probe, including its consumer groups.</summary>
internal sealed class ProbeStreamSet : IDisposable
{
    private readonly RedisDirectProbeClient _redis = new();
    private readonly Dictionary<string, string> _topics = new(StringComparer.Ordinal);
    private readonly string _suffix = Guid.NewGuid().ToString("N");

    /// <summary>Allocates a unique, initially absent stream. Never adopts shared topics, even empty ones.</summary>
    internal string Reserve(string topic)
    {
        string key = $"{topic}.{_suffix}";
        if (_redis.KeyExists(0, key))
        {
            throw new InvalidOperationException("Probe stream already exists.");
        }

        _topics.Add(topic, key);
        return key;
    }

    /// <summary>Preserves the staged grant map while isolating the fixture's stream names.</summary>
    internal void BindSubscriptionTopics(string stagedPath)
    {
        YamlMappingNode root = StrictTopologyYamlLoader.LoadFile(stagedPath, "probe", "pubsub");
        YamlSequenceNode metadata = (YamlSequenceNode)root["spec"]["metadata"];
        YamlMappingNode scopes = metadata.Children.Cast<YamlMappingNode>()
            .Single(static entry => entry["name"].ToString() == "subscriptionScopes");
        string[] mappings = scopes["value"].ToString().Split(';');
        for (int i = 0; i < mappings.Length; i++)
        {
            string[] parts = mappings[i].Split('=');
            string[] topics = parts[1].Split(',');
            mappings[i] = parts[0] + "=" + string.Join(",", topics.Select(t => _topics.GetValueOrDefault(t, t)));
        }

        scopes.Children["value"] = string.Join(";", mappings);
        using StreamWriter writer = new(stagedPath);
        new YamlStream(new YamlDocument(root)).Save(writer, assignAnchors: false);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        using (_redis)
        {
            foreach (string key in _topics.Values)
            {
                _redis.DeleteKey(0, key);
            }
        }
    }
}
