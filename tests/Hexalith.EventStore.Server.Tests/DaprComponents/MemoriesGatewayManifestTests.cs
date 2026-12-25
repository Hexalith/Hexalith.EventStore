using System.Text.Json;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.DaprComponents;

/// <summary>Checks the receiver contract exported to hosted compositions.</summary>
public sealed class MemoriesGatewayManifestTests
{
    /// <summary>Only the Server may invoke the two Memories operations, each exactly once by POST.</summary>
    [Fact]
    public void MemoriesHasOnlyBoundCommandAndStreamRead()
    {
        using JsonDocument document = LoadManifest();
        JsonElement module = GatewayModule(document);
        JsonElement gateway = module.GetProperty("surfaces").GetProperty("interfaces").EnumerateArray()
            .Single(i => i.GetProperty("name").GetString() == "eventstore-gateway");
        gateway.GetProperty("server").GetString().ShouldBe("gateway");
        gateway.GetProperty("callers").EnumerateArray().Select(c => c.GetString())
            .Where(IsMemoriesCaller).ShouldBe(["memories"]);

        string[] operations = gateway.GetProperty("invocationRules").EnumerateArray()
            .Where(rule => IsMemoriesCaller(rule.GetProperty("caller").GetString()))
            .Select(rule => $"{rule.GetProperty("caller").GetString()} {rule.GetProperty("verbs").EnumerateArray().Single().GetString()} {rule.GetProperty("path").GetString()}")
            .Order(StringComparer.Ordinal).ToArray();
        operations.ShouldBe([
            "memories POST /api/v1/commands/bound/workload",
            "memories POST /api/v1/streams/read/workload",
        ]);
    }

    /// <summary>One public key verifies both purposes, each with its own domain allowlist.</summary>
    [Fact]
    public void MemoriesExposesOnlyFullReadAndCommandVerificationInputs()
    {
        using JsonDocument document = LoadManifest();
        var inputs = GatewayModule(document).GetProperty("runtime").GetProperty("extensions").EnumerateArray()
            .Single(e => e.GetProperty("packageId").GetString() == "Hexalith.EventStore.Aspire")
            .GetProperty("configurationInputs").EnumerateArray()
            .Where(i => i.GetProperty("key").GetString()!.EndsWith(":memories", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(i => i.GetProperty("key").GetString()!, StringComparer.Ordinal);

        inputs.Count.ShouldBe(4);
        inputs.Values.ShouldAllBe(i => i.GetProperty("source").GetString() == "configuration");
        inputs["Authentication:BoundStreamRead:PublicKeys:memories"].GetProperty("reference").GetString()
            .ShouldBe("memories-bound-stream-read-public-key");
        inputs["Authentication:BoundStreamRead:AllowedDomains:memories"].GetProperty("reference").GetString()
            .ShouldBe("memories-bound-stream-read-allowed-domains");
        inputs["Authentication:BoundStreamRead:RequireProof:memories"].GetProperty("reference").GetString()
            .ShouldBe("memories-bound-stream-read-require-proof");
        inputs["Authentication:BoundCommand:AllowedDomains:memories"].GetProperty("reference").GetString()
            .ShouldBe("memories-bound-command-allowed-domains");
    }

    private static bool IsMemoriesCaller(string? caller)
        => caller == "memories" || caller?.StartsWith("memories-", StringComparison.Ordinal) == true;

    private static JsonDocument LoadManifest() => JsonDocument.Parse(File.ReadAllBytes(Path.Combine(
        AppContext.BaseDirectory, "DaprComponents", "InvocationDeliveryInputs", "hexalith.module-manifest.v2.json")));

    private static JsonElement GatewayModule(JsonDocument document) => document.RootElement.GetProperty("modules")
        .EnumerateArray().Single(m => m.GetProperty("identity").GetProperty("moduleId").GetString() == "eventstore");
}
