namespace Hexalith.EventStore.AppHost.Tests.Configuration;

using Hexalith.EventStore.Aspire;

/// <summary>
/// Story 5.6 (R6): validates DAPR placement/scheduler endpoint resolution, host:port format
/// validation, and mixed containerized/native runtime conflict detection.
/// </summary>
public sealed class AspireDaprLocalServiceEndpointsTests
{
    [Fact]
    public void Resolve_WhenContainerizedPortsReachable_ReturnsContainerizedEndpoints()
    {
        (string? placement, string? scheduler) = AspireDaprLocalServiceEndpoints.Resolve(
            null,
            null,
            static port => port is 6050 or 6060);

        placement.ShouldBe("localhost:6050");
        scheduler.ShouldBe("localhost:6060");
    }

    [Fact]
    public void Resolve_WhenNativePortsReachable_ReturnsNativeEndpoints()
    {
        (string? placement, string? scheduler) = AspireDaprLocalServiceEndpoints.Resolve(
            null,
            null,
            static port => port is 50005 or 50006);

        placement.ShouldBe("localhost:50005");
        scheduler.ShouldBe("localhost:50006");
    }

    [Fact]
    public void Resolve_WhenAbsentAndNoPortsReachable_ReturnsNullDefaults()
    {
        (string? placement, string? scheduler) = AspireDaprLocalServiceEndpoints.Resolve(
            null,
            string.Empty,
            static _ => false);

        placement.ShouldBeNull();
        scheduler.ShouldBeNull();
    }

    [Theory]
    [InlineData("localhost:6050", "localhost:6060")]
    [InlineData("127.0.0.1:50005", "127.0.0.1:50006")]
    [InlineData("[::1]:6050", "[::1]:6060")]
    [InlineData("placement.dapr.svc:50005", "scheduler.dapr.svc:50006")]
    public void Resolve_WhenExplicitValidConfig_PreservesTrimmedEndpoints(string placementInput, string schedulerInput)
    {
        (string? placement, string? scheduler) = AspireDaprLocalServiceEndpoints.Resolve(
            "  " + placementInput + "  ",
            "  " + schedulerInput + "  ",
            static _ => false);

        placement.ShouldBe(placementInput);
        scheduler.ShouldBe(schedulerInput);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("http://localhost:6050")]
    [InlineData("https://localhost:6050")]
    [InlineData("localhost:6050/path")]
    [InlineData("localhost:6050?q=1")]
    [InlineData("localhost")]
    [InlineData(":6050")]
    [InlineData("localhost:0")]
    [InlineData("localhost:65536")]
    [InlineData("localhost:-1")]
    [InlineData("localhost:abc")]
    [InlineData("local host:6050")]
    [InlineData("[::1]")]
    [InlineData("[not-an-ipv6]:6050")]
    public void Resolve_WhenPlacementMalformed_ThrowsArgumentExceptionWithOptionAndValue(string badPlacement)
    {
        ArgumentException ex = Should.Throw<ArgumentException>(() =>
            AspireDaprLocalServiceEndpoints.Resolve(badPlacement, null, static _ => false));

        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.PlacementHostAddressKey);
        ex.Message.ShouldContain(badPlacement);
    }

    [Theory]
    [InlineData("http://localhost:6060")]
    [InlineData("localhost:99999")]
    [InlineData("   ")]
    public void Resolve_WhenSchedulerMalformed_ThrowsArgumentExceptionWithOptionAndValue(string badScheduler)
    {
        ArgumentException ex = Should.Throw<ArgumentException>(() =>
            AspireDaprLocalServiceEndpoints.Resolve("localhost:6050", badScheduler, static _ => false));

        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.SchedulerHostAddressKey);
        ex.Message.ShouldContain(badScheduler);
    }

    [Theory]
    [InlineData("localhost:6050", "localhost:50006")]
    [InlineData("localhost:50005", "localhost:6060")]
    [InlineData("127.0.0.1:6050", "127.0.0.1:50006")]
    [InlineData("[::1]:50005", "[::1]:6060")]
    public void Resolve_WhenExplicitModesConflict_ThrowsInvalidOperationExceptionWithBothOptions(
        string placement,
        string scheduler)
    {
        InvalidOperationException ex = Should.Throw<InvalidOperationException>(() =>
            AspireDaprLocalServiceEndpoints.Resolve(placement, scheduler, static _ => false));

        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.PlacementHostAddressKey);
        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.SchedulerHostAddressKey);
        ex.Message.ShouldContain(placement);
        ex.Message.ShouldContain(scheduler);
    }

    [Fact]
    public void Resolve_WhenProbedModesConflict_ThrowsInvalidOperationException()
    {
        InvalidOperationException ex = Should.Throw<InvalidOperationException>(() =>
            AspireDaprLocalServiceEndpoints.Resolve(null, null, static port => port is 6050 or 50006));

        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.PlacementHostAddressKey);
        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.SchedulerHostAddressKey);
    }

    [Fact]
    public void Resolve_WhenBothContainerizedAndNativePlacementPortsReachable_ThrowsInvalidOperationException()
    {
        InvalidOperationException ex = Should.Throw<InvalidOperationException>(() =>
            AspireDaprLocalServiceEndpoints.Resolve(null, null, static port => port is 6050 or 50005));

        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.PlacementHostAddressKey);
        ex.Message.ShouldContain("localhost:6050");
        ex.Message.ShouldContain("localhost:50005");
    }

    [Fact]
    public void Resolve_WhenBothContainerizedAndNativeSchedulerPortsReachable_ThrowsInvalidOperationException()
    {
        InvalidOperationException ex = Should.Throw<InvalidOperationException>(() =>
            AspireDaprLocalServiceEndpoints.Resolve("localhost:6050", null, static port => port is 6060 or 50006));

        ex.Message.ShouldContain(AspireDaprLocalServiceEndpoints.SchedulerHostAddressKey);
        ex.Message.ShouldContain("localhost:6060");
        ex.Message.ShouldContain("localhost:50006");
    }
}
