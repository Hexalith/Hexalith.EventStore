using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Isolated parallel class for the 32,769-event bounded-identity live scale qualification.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class ProjectionBoundedIdentityScale32769LiveTests(DaprStateSidecarFixture fixture)
    : IClassFixture<DaprStateSidecarFixture>
{
    /// <summary>Qualifies 32,769-event staging and promoted handoff across distinct processes in parallel with the 10,001-event tier.</summary>
    [Theory(Explicit = true)]
    [Trait("Lane", "LiveScale")]
    [InlineData(32_769, false, Traits = ["DispatcherOwner", "streamed"])]
    [InlineData(32_769, true, Traits = ["DispatcherOwner", "buffered"])]
    public Task ProductionDispatcherResumesStagingAndPromotedHandoffAcrossDistinctProcesses(int count, bool bufferedOwner)
        => ProjectionBoundedIdentityLiveTests.RunProcessReplacementAsync(fixture, count, bufferedOwner, inheritOwner: false);
}
