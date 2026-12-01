using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Server.Queries;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Queries;

public class ProjectionQueryETagTests
{
    [Theory]
    [InlineData("counter")]
    [InlineData("order-list")]
    [InlineData("données")]
    [InlineData("日本語")]
    public void Create_RoundTripsThroughSelfRoutingETagTryDecode(string projectionType)
    {
        string eTag = ProjectionQueryETag.Create(projectionType, """{ "count": 42 }"""u8).ShouldNotBeNull();

        SelfRoutingETag.TryDecode(eTag, out string? decodedProjectionType, out string? suffix).ShouldBeTrue();
        decodedProjectionType.ShouldBe(projectionType);
        suffix.ShouldNotBeNull().Length.ShouldBe(22);
    }

    [Fact]
    public void Create_At100CharacterBoundary_RoundTripsThroughSelfRoutingETagTryDecode()
    {
        string projectionType = new('c', 100);
        string eTag = ProjectionQueryETag.Create(projectionType, """{"count":42}"""u8).ShouldNotBeNull();

        SelfRoutingETag.TryDecode(eTag, out string? decodedProjectionType, out string? suffix).ShouldBeTrue();
        decodedProjectionType.ShouldBe(projectionType);
        suffix.ShouldNotBeNull().Length.ShouldBe(22);
    }
}
