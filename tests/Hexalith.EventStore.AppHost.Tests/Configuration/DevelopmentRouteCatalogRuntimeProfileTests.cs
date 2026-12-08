using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Verifies explicit matched profile selection without infrastructure or changing legacy constructor semantics.</summary>
public sealed class DevelopmentRouteCatalogRuntimeProfileTests
{
    /// <summary>Existing constructor, deconstruction and omitted selection retain their original values.</summary>
    [Fact]
    public void OriginalConstructorAndSelectionRemainCompatible()
    {
        var options = new DevelopmentRouteCatalogTransportOptions("custody", "runtime", "127.0.0.1:17000", "127.0.0.1:17001");
        var (custody, runtime, placement, scheduler) = options;
        custody.ShouldBe("custody"); runtime.ShouldBe("runtime"); placement.ShouldBe("127.0.0.1:17000"); scheduler.ShouldBe("127.0.0.1:17001");
        options.RuntimeProfile.ShouldBeSameAs(DevelopmentRouteCatalogRuntimeProfile.Original);
        DevelopmentRouteCatalogRuntimeProfile.Select(null).ShouldBeSameAs(options.RuntimeProfile);
        options.RuntimeProfile.Version.ShouldBe("1.18.7");
        options.RuntimeProfile.CliSha256.ShouldBe("43429557ff18a7230737b945699417ec391ad41bd431244c175b79ab3c904ce5");
    }

    /// <summary>The candidate is an explicit matched tuple; arbitrary versions cannot be composed.</summary>
    [Fact]
    public void CandidateRequiresExplicitMatchedSelection()
    {
        var profile = DevelopmentRouteCatalogRuntimeProfile.Select("1.19.1");
        var options = new DevelopmentRouteCatalogTransportOptions("custody", "runtime") { RuntimeProfile = profile };
        options.RuntimeProfile.Version.ShouldBe("1.19.1");
        profile.RuntimeSha256.ShouldBe("b1ece5da76674bf6e15126aeb019fa58e444b5b8edf4d0ac59e32df895ae8fd2");
        profile.SentryImage.ShouldContain("@sha256:"); profile.PlacementImage.ShouldContain("@sha256:"); profile.SchedulerImage.ShouldContain("@sha256:");
        profile.ShouldNotBeSameAs(DevelopmentRouteCatalogRuntimeProfile.Original);
        var profile1193 = DevelopmentRouteCatalogRuntimeProfile.Select("1.19.3");
        profile1193.ShouldBeSameAs(DevelopmentRouteCatalogRuntimeProfile.Dapr1193);
        profile1193.Version.ShouldBe("1.19.3");
        profile1193.RuntimeSha256.ShouldBe("eecfb131d22f815492a2e485bc07a2e90031d24dc73c99072d78686618c9ca85");
        profile1193.CliSha256.ShouldBe("b651f5fcfe0b261ca6b26058dde31927efc8e17b12267d6743bdbeddca09bafd");
        profile1193.SentryImage.ShouldContain("@sha256:"); profile1193.PlacementImage.ShouldContain("@sha256:"); profile1193.SchedulerImage.ShouldContain("@sha256:");
        Should.Throw<ArgumentException>(() => DevelopmentRouteCatalogRuntimeProfile.Select("latest"));
        Should.Throw<ArgumentException>(() => DevelopmentRouteCatalogRuntimeProfile.Select("1.19.0"));
    }
}
