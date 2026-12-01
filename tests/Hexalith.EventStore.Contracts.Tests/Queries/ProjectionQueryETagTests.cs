using Hexalith.EventStore.Contracts.Queries;

using Shouldly;

namespace Hexalith.EventStore.Contracts.Tests.Queries;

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

    [Fact]
    public void Create_EmptyRepresentationSpan_ProducesDeterministicValidator()
    {
        string? eTag = ProjectionQueryETag.Create("counter", ReadOnlySpan<byte>.Empty);

        // SHA-256("")[..16] = e3b0c44298fc1c149afbf4c8996fb924 -> base64url "47DEQpj8HBSa-_TImW-5JA"
        eTag.ShouldBe("Y291bnRlcg.47DEQpj8HBSa-_TImW-5JA");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData(":")]
    [InlineData("counter:tenant")]
    public void Create_InvalidProjectionName_ReturnsNull(string? projectionType)
    {
        ProjectionQueryETag.Create(projectionType, """{"count":1}"""u8).ShouldBeNull();
    }

    [Fact]
    public void Create_ProjectionNameExceeding100Characters_ReturnsNull()
    {
        string overLimit = new('a', 101);

        ProjectionQueryETag.Create(overLimit, """{"count":1}"""u8).ShouldBeNull();
    }

    [Theory]
    [InlineData("a", "YQ")]
    [InlineData("données", "ZG9ubsOpZXM")]
    [InlineData("日本語", "5pel5pys6Kqe")]
    [InlineData("\u087E", "4KG-")]
    [InlineData("\u087F", "4KG_")]
    public void Create_ValidShortAndUnicodeProjectionNames_ProducesExpectedBase64UrlShape(
        string projectionType,
        string expectedPrefix)
    {
        string? eTag = ProjectionQueryETag.Create(projectionType, """{"count":1}"""u8);

        string value = eTag.ShouldNotBeNull();
        string[] parts = value.Split('.');
        parts.Length.ShouldBe(2);
        parts[0].ShouldBe(expectedPrefix);
        parts[1].Length.ShouldBe(22);
        parts[1].ShouldNotContain("+");
        parts[1].ShouldNotContain("/");
        parts[1].ShouldNotContain("=");
    }

    [Fact]
    public void Create_ProjectionNameAt100CharacterBoundary_ReturnsValidator()
    {
        string atLimit = new('p', 100);

        string? eTag = ProjectionQueryETag.Create(atLimit, """{"count":1}"""u8);

        string value = eTag.ShouldNotBeNull();
        string[] parts = value.Split('.');
        parts.Length.ShouldBe(2);
        parts[1].Length.ShouldBe(22);
    }
}
