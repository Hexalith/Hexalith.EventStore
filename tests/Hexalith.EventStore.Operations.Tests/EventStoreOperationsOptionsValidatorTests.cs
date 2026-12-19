using Hexalith.EventStore.Operations.Configuration;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Operations.Tests;

/// <summary>
/// Verifies bounded operations configuration.
/// </summary>
public sealed class EventStoreOperationsOptionsValidatorTests
{
    /// <summary>Additional subscriptions require canonical distinct names and isolated Development recovery.</summary>
    [Theory]
    [InlineData("work-tree", true, true)]
    [InlineData("work-tree", false, false)]
    [InlineData("work", true, false)]
    [InlineData("../work", true, false)]
    [InlineData("WORK", true, false)]
    [InlineData("work-tree\n", true, false)]
    public void AdditionalDomainMustBeBoundAndDistinct(string domain, bool isolated, bool valid)
    {
        var validator = new EventStoreOperationsOptionsValidator();
        ValidateOptionsResult result = validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = isolated, AdditionalSubscriberDomains = [domain],
        });
        result.Succeeded.ShouldBe(valid);
    }

    /// <summary>Verifies null, duplicate, and >16 additional domains fail validation with clear reasons.</summary>
    [Fact]
    public void AdditionalSubscriberDomainsRejectsNullDuplicatesAndMoreThanSixteen()
    {
        var validator = new EventStoreOperationsOptionsValidator();

        ValidateOptionsResult nullResult = validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            AdditionalSubscriberDomains = null!,
        });
        nullResult.Failed.ShouldBeTrue();
        nullResult.Failures.ShouldContain(failure => failure.Contains("AdditionalSubscriberDomains", StringComparison.Ordinal)
            && failure.Contains("null", StringComparison.OrdinalIgnoreCase));

        ValidateOptionsResult nullElement = validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            AdditionalSubscriberDomains = [null!],
        });
        nullElement.Failed.ShouldBeTrue();

        ValidateOptionsResult duplicates = validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            AdditionalSubscriberDomains = ["work-tree", "work-tree"],
        });
        duplicates.Failed.ShouldBeTrue();

        string[] sixteen = [.. Enumerable.Range(0, 16).Select(i => $"extra-{i}")];
        validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            AdditionalSubscriberDomains = sixteen,
        }).Succeeded.ShouldBeTrue();

        string[] seventeen = [.. sixteen, "extra-16"];
        validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            AdditionalSubscriberDomains = seventeen,
        }).Failed.ShouldBeTrue();
    }

    /// <summary>Verifies non-conventional primary topic or replay settings fail when additional domains are configured.</summary>
    [Theory]
    [InlineData("work.other", "deadletter.work.events", "work/events")]
    [InlineData("work.events", "deadletter.custom.events", "work/events")]
    [InlineData("work.events", "deadletter.work.events", "/work/events")]
    [InlineData("work.events", "deadletter.work.events", "other/events")]
    public void AdditionalSubscriberDomainsRejectsNonConventionalPrimary(string liveTopic, string topic, string replayMethod)
    {
        var validator = new EventStoreOperationsOptionsValidator();

        ValidateOptionsResult result = validator.Validate(null, new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            LiveTopicName = liveTopic,
            TopicName = topic,
            ReplayMethodName = replayMethod,
            AdditionalSubscriberDomains = ["work-tree"],
        });

        result.Failed.ShouldBeTrue();
    }

    /// <summary>Verifies action limits outside the supported range fail startup validation.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1_001)]
    public void InvalidActionLimitFailsValidation(int value)
    {
        var validator = new EventStoreOperationsOptionsValidator();

        ValidateOptionsResult result = validator.Validate(
            null,
            new EventStoreOperationsOptions { MaxActionItems = value });

        result.Failed.ShouldBeTrue();
        result.Failures.ShouldContain(failure => failure.Contains("MaxActionItems", StringComparison.Ordinal));
    }
}
