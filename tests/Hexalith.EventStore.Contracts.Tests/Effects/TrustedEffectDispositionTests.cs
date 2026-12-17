using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Contracts.Effects;

using Shouldly;

namespace Hexalith.EventStore.Contracts.Tests.Effects;

/// <summary>Contract and serialization invariants for <see cref="TrustedEffectDisposition"/>.</summary>
public sealed class TrustedEffectDispositionTests
{
    /// <summary>Locks numeric wire values so additive dispositions remain backward-compatible.</summary>
    [Fact]
    public void EnumValuesPreserveWireOrdinals()
    {
        ((int)TrustedEffectDisposition.Success).ShouldBe(0);
        ((int)TrustedEffectDisposition.Rejection).ShouldBe(1);
        ((int)TrustedEffectDisposition.NoOp).ShouldBe(2);
        ((int)TrustedEffectDisposition.Denied).ShouldBe(3);
        ((int)TrustedEffectDisposition.Conflict).ShouldBe(4);
        ((int)TrustedEffectDisposition.Unavailable).ShouldBe(5);
    }

    /// <summary>Every defined disposition round-trips through JSON and DataContract serializers.</summary>
    [Theory]
    [InlineData(TrustedEffectDisposition.Success, false, "{\"ok\":true}")]
    [InlineData(TrustedEffectDisposition.Rejection, true, null)]
    [InlineData(TrustedEffectDisposition.NoOp, false, null)]
    [InlineData(TrustedEffectDisposition.Denied, false, null)]
    [InlineData(TrustedEffectDisposition.Denied, true, null)]
    [InlineData(TrustedEffectDisposition.Conflict, false, null)]
    [InlineData(TrustedEffectDisposition.Unavailable, false, null)]
    public void TrustedEffectResultRoundTripsEveryDisposition(
        TrustedEffectDisposition disposition,
        bool replayed,
        string? resultPayload)
    {
        var original = new TrustedEffectResult(
            "9S99K6NV36NBMFZTSV8ZSMQZPSF084R7K1RN0EQ6JPDK8MJVWNXG",
            disposition,
            replayed,
            resultPayload);

        string numericJson = JsonSerializer.Serialize(original);
        TrustedEffectResult? fromNumericJson = JsonSerializer.Deserialize<TrustedEffectResult>(numericJson);
        fromNumericJson.ShouldBe(original);

        JsonSerializerOptions stringEnumOptions = new(JsonSerializerDefaults.Web);
        stringEnumOptions.Converters.Add(new JsonStringEnumConverter());
        string stringJson = JsonSerializer.Serialize(original, stringEnumOptions);
        stringJson.ShouldContain($"\"{disposition}\"");
        TrustedEffectResult? fromStringJson = JsonSerializer.Deserialize<TrustedEffectResult>(stringJson, stringEnumOptions);
        fromStringJson.ShouldBe(original);

        var dataContractSerializer = new DataContractSerializer(typeof(TrustedEffectResult));
        using var stream = new MemoryStream();
        dataContractSerializer.WriteObject(stream, original);
        stream.Position = 0;
        var fromDataContract = (TrustedEffectResult?)dataContractSerializer.ReadObject(stream);
        fromDataContract.ShouldBe(original);
    }
}
