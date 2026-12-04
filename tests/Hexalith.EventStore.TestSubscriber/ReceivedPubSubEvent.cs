using System.Text.Json;

namespace Hexalith.EventStore.TestSubscriber;

/// <summary>Metadata observed on a live broker callback, independent of persisted handler effects.</summary>
internal sealed record ReceivedPubSubEvent(
    string? Topic,
    string? Type,
    string? Source,
    string? Id,
    string? CorrelationId,
    string? SequenceNumber,
    string? TenantId,
    string? Domain,
    string? AggregateId,
    int StatusCode,
    DateTimeOffset ReceivedAt)
{
    /// <summary>Projects only metadata from the broker delivery.</summary>
    internal static ReceivedPubSubEvent? Observe(JsonElement cloudEvent)
    {
        if (cloudEvent.ValueKind != JsonValueKind.Object
            || !cloudEvent.TryGetProperty("data", out JsonElement data)
            || data.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new ReceivedPubSubEvent(
            Get(cloudEvent, "topic"),
            Get(cloudEvent, "type"),
            Get(cloudEvent, "source"),
            Get(cloudEvent, "id"),
            Get(data, "correlationId"),
            Get(data, "sequenceNumber"),
            Get(data, "tenantId"),
            Get(data, "domain"),
            Get(data, "aggregateId"),
            0,
            DateTimeOffset.UtcNow);
    }

    private static string? Get(JsonElement element, string propertyName)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.ToString();
            }
        }

        return null;
    }
}
