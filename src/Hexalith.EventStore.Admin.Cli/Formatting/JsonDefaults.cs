using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Admin.Abstractions.Client;

namespace Hexalith.EventStore.Admin.Cli.Formatting;

/// <summary>
/// Shared JSON serializer options — single source of truth for both output formatting and compatibility formatting.
/// </summary>
public static class JsonDefaults {
    /// <summary>
    /// Gets the shared serializer options with camelCase naming and enum-as-string conversion.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new() {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new EventDetailJsonConverter(), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}
