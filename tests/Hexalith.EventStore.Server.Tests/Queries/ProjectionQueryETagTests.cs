using Hexalith.EventStore.Server.Queries;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Queries;

public class ProjectionQueryETagTests
{
    [Fact]
    public void Create_UsesProjectionNameAndExactRepresentationBytes()
    {
        string? eTag = ProjectionQueryETag.Create("counter", """{ "count": 42 }"""u8);

        eTag.ShouldBe("Y291bnRlcg.-MgRMZaOot2T-_g3q-E4Tw");
        ProjectionQueryETag.Create("counter", """{"count":42}"""u8).ShouldNotBeNull().ShouldNotBe(eTag);
        ProjectionQueryETag.Create("other", """{ "count": 42 }"""u8).ShouldNotBeNull().ShouldNotBe(eTag);
    }
}
