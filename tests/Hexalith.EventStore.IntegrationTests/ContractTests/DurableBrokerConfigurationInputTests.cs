using Hexalith.EventStore.IntegrationTests.Fixtures;

using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Verifies bounded configuration forwarding without starting live infrastructure.</summary>
public class DurableBrokerConfigurationInputTests
{
    /// <summary>Preserves the historical invocation and full broker matrix.</summary>
    [Fact]
    public void HistoricalInvocationRemainsUnchanged()
    {
        DurableBrokerQualificationFixture.QualificationArguments("deploy/dapr/qualification/runtime-lock.json", null, "output")
            .ShouldBe(["tools/qualify-dapr-brokers.py", "--profile", "deploy/dapr/qualification/runtime-lock.json", "--brokers", "rabbitmq,kafka", "--output", "output"]);
    }

    /// <summary>Forwards the separate input with either explicit Platform profile.</summary>
    /// <param name="profile">The selected Platform execution profile.</param>
    [Theory]
    [InlineData("runtime-lock-1.19.1-platform-config-v1.json")]
    [InlineData("runtime-lock-1.19.2-platform-config-v1.json")]
    public void PlatformInvocationForwardsConfigurationAndFullMatrix(string profile)
    {
        string[] arguments = DurableBrokerQualificationFixture.QualificationArguments(
            $"deploy/dapr/qualification/{profile}", "platform.json", "output");
        arguments.ShouldContain("rabbitmq,kafka");
        arguments[^2].ShouldBe("--platform-config");
        arguments[^1].ShouldBe("platform.json");
    }

    /// <summary>Forwards the separate input with the Kafka-only Phase A profiles and kafka-only broker scope.</summary>
    /// <param name="profile">The selected Kafka-only qualification lock.</param>
    [Theory]
    [InlineData("runtime-lock-1.19.2-kafka-only-v1.json")]
    [InlineData("runtime-lock-1.19.2-kafka-only-v2.json")]
    public void KafkaOnlyInvocationForwardsConfigurationAndKafkaOnlyBroker(string profile)
    {
        string profilePath = $"deploy/dapr/qualification/{profile}";
        string[] arguments = DurableBrokerQualificationFixture.QualificationArguments(
            profilePath, "kafka-only.json", "output");
        arguments.ShouldBe([
            "tools/qualify-dapr-brokers.py",
            "--profile",
            profilePath,
            "--brokers",
            "kafka",
            "--output",
            "output",
            "--platform-config",
            "kafka-only.json",
        ]);
    }

    /// <summary>Returns profile-scoped expected broker keys for two-broker and Kafka-only profiles.</summary>
    /// <param name="profile">The selected qualification lock path.</param>
    /// <param name="expectedBrokers">The exact expected broker names.</param>
    [Theory]
    [InlineData("deploy/dapr/qualification/runtime-lock.json", new[] { "rabbitmq", "kafka" })]
    [InlineData("deploy/dapr/qualification/runtime-lock-1.19.1.json", new[] { "rabbitmq", "kafka" })]
    [InlineData("deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json", new[] { "rabbitmq", "kafka" })]
    [InlineData("deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json", new[] { "rabbitmq", "kafka" })]
    [InlineData("deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json", new[] { "kafka" })]
    [InlineData("deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json", new[] { "kafka" })]
    public void ExpectedBrokersMatchSelectedProfile(string profile, string[] expectedBrokers)
    {
        DurableBrokerQualificationFixture.ExpectedBrokers(profile).ShouldBe(expectedBrokers);
    }

    /// <summary>Rejects missing configuration and attempts to relabel historical captures.</summary>
    /// <param name="profile">The selected profile.</param>
    /// <param name="configuration">The optional configuration path.</param>
    [Theory]
    [InlineData("runtime-lock.json", "platform.json")]
    [InlineData("runtime-lock-1.19.1.json", "platform.json")]
    [InlineData("runtime-lock-1.19.2.json", "platform.json")]
    [InlineData("runtime-lock-1.19.1-platform-config-v1.json", null)]
    [InlineData("runtime-lock-1.19.1-platform-config-v1.json", " ")]
    [InlineData("runtime-lock-1.19.2-platform-config-v1.json", null)]
    [InlineData("runtime-lock-1.19.2-kafka-only-v1.json", null)]
    [InlineData("runtime-lock-1.19.2-kafka-only-v1.json", " ")]
    [InlineData("runtime-lock-1.19.2-kafka-only-v2.json", null)]
    [InlineData("runtime-lock-1.19.2-kafka-only-v2.json", " ")]
    public void ConfigurationRequiresExplicitPairedProfile(string profile, string? configuration)
    {
        Should.Throw<ArgumentException>(() => DurableBrokerQualificationFixture.QualificationArguments(profile, configuration, "output"));
    }
}
