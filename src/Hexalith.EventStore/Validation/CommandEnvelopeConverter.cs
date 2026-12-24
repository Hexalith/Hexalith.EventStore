using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hexalith.EventStore.Validation;

/// <summary>Rejects repeated command fields before MVC can silently replace a target or payload.</summary>
internal sealed class CommandEnvelopeConverter<T>(JsonSerializerOptions strict) : JsonConverter<T>
{
    /// <inheritdoc/>
    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => JsonSerializer.Deserialize<T>(ref reader, strict);

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, strict);
}
