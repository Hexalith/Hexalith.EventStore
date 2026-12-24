
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Queries;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Queries;

[Collection("DaprProxyTimeouts")]
public class DaprETagServiceTests {
    [Fact]
    public async Task GetCurrentETagAsync_StalledProxyRequestFailsOpenAtConfiguredTimeout() {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string endpoint = $"http://{listener.LocalEndpoint}";
        var factory = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = endpoint });

        TimeSpan requestTimeout = TimeSpan.FromMilliseconds(500);
        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance, requestTimeout);
        using var testTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        testTimeout.CancelAfter(TimeSpan.FromSeconds(2));
        long start = Stopwatch.GetTimestamp();
        Task<string?> request = service.GetCurrentETagAsync("counter", "tenant1");

        // Accept the connection and keep it open without responding. A refused connection would
        // exercise the ordinary error handler without proving that the timeout interrupts a request.
        using TcpClient connection = await listener.AcceptTcpClientAsync(testTimeout.Token);
        (await request.WaitAsync(testTimeout.Token)).ShouldBeNull();
        // The runtime timer can fire a few milliseconds early relative to Stopwatch.
        Stopwatch.GetElapsedTime(start).ShouldBeGreaterThanOrEqualTo(requestTimeout - TimeSpan.FromMilliseconds(50));
        factory.DefaultOptions.RequestTimeout.ShouldBeNull();
    }

    [Fact]
    public async Task GetCurrentETagAsync_UsesEndpointTokenAndDefaultTimeoutFromServerRegistration() {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string apiToken = Guid.NewGuid().ToString("N");
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["DAPR_HTTP_PORT"] = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["DAPR_API_TOKEN"] = apiToken,
        }).Build();
        var services = new ServiceCollection();
        _ = services.AddSingleton(configuration).AddEventStoreServer(configuration);
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IETagService service = scope.ServiceProvider.GetRequiredService<IETagService>();

        using var testTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        testTimeout.CancelAfter(TimeSpan.FromSeconds(6));
        long start = Stopwatch.GetTimestamp();
        Task<string?> request = service.GetCurrentETagAsync("counter", "tenant1");

        using TcpClient connection = await listener.AcceptTcpClientAsync(testTimeout.Token);
        using var reader = new StreamReader(connection.GetStream());
        var headers = new List<string>();
        while (await reader.ReadLineAsync(testTimeout.Token) is { Length: > 0 } line) {
            headers.Add(line);
        }

        headers.ShouldContain(line => line.Equals($"dapr-api-token: {apiToken}", StringComparison.OrdinalIgnoreCase));
        (await request.WaitAsync(testTimeout.Token)).ShouldBeNull();
        Stopwatch.GetElapsedTime(start).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(2950));
    }

    [Fact]
    public async Task GetCurrentETagAsync_FailsOpenWhenServerProxyFactoryCannotBeConstructed() {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        _ = services.AddSingleton<IActorProxyFactory>(_ => throw new FormatException("Invalid actor proxy configuration."));
        _ = services.AddEventStoreServer(configuration);
        await using ServiceProvider provider = services.BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        IETagService service = scope.ServiceProvider.GetRequiredService<IETagService>();

        (await service.GetCurrentETagAsync("counter", "tenant1")).ShouldBeNull();
    }

    [Fact]
    public async Task GetCurrentETagAsync_CallerCancellationTakesPrecedenceOverReturningAnETag() {
        using var cancellation = new CancellationTokenSource();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(_ => {
            cancellation.Cancel();
            return Task.FromResult<string?>("unneeded-etag");
        });
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        _ = factory.CreateActorProxy<IETagActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions>())
            .Returns(actor);
        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        var error = await Should.ThrowAsync<OperationCanceledException>(
            () => service.GetCurrentETagAsync("counter", "tenant1", cancellation.Token));
        error.CancellationToken.ShouldBe(cancellation.Token);
    }

    [Fact]
    public async Task GetCurrentETagAsync_ReturnsETag_WhenActorReturnsValue() {
        // Arrange
        string selfRoutingETag = SelfRoutingETag.GenerateNew("counter");
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(selfRoutingETag);
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Is<ActorId>(id => id.GetId() == "counter:tenant1"),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act
        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        // Assert
        result.ShouldBe(selfRoutingETag);
        _ = result.ShouldNotBeNull();
        result.ShouldContain('.');

        _ = factory.Received(1).CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Is<ActorProxyOptions>(options => options.RequestTimeout == TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public async Task GetCurrentETagAsync_UsesSuppliedRequestTimeout_WhenOverrideProvided() {
        // Arrange
        string selfRoutingETag = SelfRoutingETag.GenerateNew("counter");
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(selfRoutingETag);

        // The timeout is snapshotted INSIDE the factory callback, i.e. at call time. Asserting it
        // through Arg.Is<ActorProxyOptions> on Received() would instead evaluate the predicate at
        // assert time against the captured reference, so an implementation that hands over the
        // right object and mutates it afterwards - or shares one ActorProxyOptions across
        // instances - would still pass. See GetCurrentETagAsync_KeepsRequestTimeoutPerInstance.
        TimeSpan? observedRequestTimeout = null;
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Is<ActorId>(id => id.GetId() == "counter:tenant1"),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(callInfo => {
                observedRequestTimeout = callInfo.Arg<ActorProxyOptions>().RequestTimeout;
                return actor;
            });

        var service = new DaprETagService(
            factory,
            NullLogger<DaprETagService>.Instance,
            requestTimeout: TimeSpan.FromSeconds(30));

        // Act
        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        // Assert
        observedRequestTimeout.ShouldBe(TimeSpan.FromSeconds(30));

        // Mirror the default-path test: the override must not cost the fetch its result.
        result.ShouldBe(selfRoutingETag);
        _ = result.ShouldNotBeNull();
        result.ShouldContain('.');
        _ = await actor.Received(1).GetCurrentETagAsync();

        _ = factory.Received(1).CreateActorProxy<IETagActor>(
            Arg.Is<ActorId>(id => id.GetId() == "counter:tenant1"),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>());
    }

    public static TheoryData<TimeSpan> UnsupportedRequestTimeouts => new() {
        TimeSpan.Zero,
        TimeSpan.FromTicks(1),
        TimeSpan.FromMilliseconds(1) - TimeSpan.FromTicks(1),
        TimeSpan.FromSeconds(-1),
        Timeout.InfiniteTimeSpan,
        TimeSpan.FromMinutes(5) + TimeSpan.FromTicks(1),
        TimeSpan.MaxValue,
    };

    [Theory]
    [MemberData(nameof(UnsupportedRequestTimeouts))]
    public void Constructor_RejectsRequestTimeoutOutsideFiniteBound(TimeSpan requestTimeout) {
        // A bad override must fail fast instead of being swallowed into a permanent fail-open
        // (zero/negative/oversized) or removing the bound entirely (InfiniteTimeSpan).
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();

        ArgumentOutOfRangeException exception = Should.Throw<ArgumentOutOfRangeException>(
            () => new DaprETagService(factory, NullLogger<DaprETagService>.Instance, requestTimeout));

        exception.ParamName.ShouldBe("requestTimeout");
    }

    public static TheoryData<TimeSpan> RequestTimeoutBoundaries => new() {
        TimeSpan.FromMilliseconds(1),
        TimeSpan.FromMinutes(5),
    };

    [Theory]
    [MemberData(nameof(RequestTimeoutBoundaries))]
    public async Task GetCurrentETagAsync_AcceptsRequestTimeoutBoundary(TimeSpan requestTimeout) {
        // Arrange
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(SelfRoutingETag.GenerateNew("counter"));
        TimeSpan? observedRequestTimeout = null;
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(callInfo => {
                observedRequestTimeout = callInfo.Arg<ActorProxyOptions>().RequestTimeout;
                return actor;
            });

        var service = new DaprETagService(
            factory, NullLogger<DaprETagService>.Instance, requestTimeout: requestTimeout);

        // Act
        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        // Assert
        _ = result.ShouldNotBeNull();
        observedRequestTimeout.ShouldBe(requestTimeout);
    }

    [Fact]
    public async Task GetCurrentETagAsync_KeepsRequestTimeoutPerInstance() {
        // Arrange - both services are constructed BEFORE either is invoked. That ordering is what
        // makes the assertion detect a shared (static) ActorProxyOptions: with per-instance options
        // each call still carries its own timeout, while a shared field would hand the last
        // constructed value to both calls.
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(SelfRoutingETag.GenerateNew("counter"));

        List<TimeSpan?> observedRequestTimeouts = [];
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(callInfo => {
                observedRequestTimeouts.Add(callInfo.Arg<ActorProxyOptions>().RequestTimeout);
                return actor;
            });

        var shortTimeoutService = new DaprETagService(
            factory, NullLogger<DaprETagService>.Instance, requestTimeout: TimeSpan.FromSeconds(5));
        var longTimeoutService = new DaprETagService(
            factory, NullLogger<DaprETagService>.Instance, requestTimeout: TimeSpan.FromSeconds(30));

        // Act
        _ = await shortTimeoutService.GetCurrentETagAsync("counter", "tenant1");
        _ = await longTimeoutService.GetCurrentETagAsync("counter", "tenant2");

        // Assert
        observedRequestTimeouts.ShouldBe([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)]);
    }

    [Fact]
    public async Task GetCurrentETagAsync_ReturnsNull_WhenActorReturnsNull() {
        // Arrange
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns((string?)null);
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act
        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public async Task GetCurrentETagAsync_ReturnsNull_WhenActorThrows() {
        // Arrange
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().ThrowsAsync(new InvalidOperationException("Actor unavailable"));
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act
        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        // Assert — fail-open: returns null instead of throwing
        result.ShouldBeNull();
    }

    [Fact]
    public async Task GetCurrentETagAsync_PreCancelledToken_ThrowsBeforeActorProxyCreation() {
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => service.GetCurrentETagAsync("counter", "tenant1", cts.Token));

        _ = factory.DidNotReceive().CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            Arg.Any<string>(),
            Arg.Any<ActorProxyOptions>());
    }

    [Fact]
    public async Task GetCurrentETagAsync_OperationCanceledException_IsNotFailOpenNull() {
        // ROOT CAUSE (investigated 2026-05-19): The .NET async state machine catches any
        // OperationCanceledException thrown inside an async method and transitions the returned
        // Task to TaskStatus.Canceled. When that canceled Task is later awaited, the runtime
        // surfaces a fresh System.Threading.Tasks.TaskCanceledException with the default
        // "A task was canceled." message — the original OCE instance, its concrete subclass,
        // its custom Message, and its inner exception are all lost. This is .NET behavior, not
        // NSubstitute or the DAPR actor SDK: a hand-rolled test double that throws a sentinel
        // OCE subclass inline produces the same fresh TaskCanceledException after the await.
        // Therefore message-text assertions on the surfaced exception cannot succeed for any
        // OCE that flows through async/await; the meaningful assertion is type identity plus
        // the absence of conversion to an adapter failure type (AC9).
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().ThrowsAsync(new OperationCanceledException("etag cancelled"));
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        OperationCanceledException exception = await Should.ThrowAsync<OperationCanceledException>(
            () => service.GetCurrentETagAsync("counter", "tenant1"));

        // The exception is OCE-derived (catches conversion to a fail-open null return).
        _ = exception.ShouldBeAssignableTo<OperationCanceledException>();

        // It is not converted to a Hexalith adapter failure type. The base OCE class is
        // exactly TaskCanceledException (runtime-minted on Task.Canceled awaits) or
        // OperationCanceledException — never a wrapped/derived adapter exception type.
        Type exceptionType = exception.GetType();
        bool isExpectedCancellationType = exceptionType == typeof(OperationCanceledException)
            || exceptionType == typeof(TaskCanceledException);
        isExpectedCancellationType.ShouldBeTrue(
            $"Expected OperationCanceledException or TaskCanceledException but got {exceptionType.FullName}");
    }

    [Fact]
    public async Task GetCurrentETagAsync_DerivesActorId_WithColonSeparator() {
        // Arrange
        string selfRoutingETag = SelfRoutingETag.GenerateNew("my-domain");
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(selfRoutingETag);
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            Arg.Any<string>(),
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act
        _ = await service.GetCurrentETagAsync("my-domain", "my-tenant");

        // Assert — actor ID is "{projectionType}:{tenantId}"
        _ = factory.Received(1).CreateActorProxy<IETagActor>(
            Arg.Is<ActorId>(id => id.GetId() == "my-domain:my-tenant"),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>());
    }

    [Fact]
    public async Task GetCurrentETagAsync_ReturnedValue_UsesSelfRoutingFormat() {
        // Arrange
        string selfRoutingETag = SelfRoutingETag.GenerateNew("counter");
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(selfRoutingETag);
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            Arg.Any<string>(),
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act
        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        // Assert
        _ = result.ShouldNotBeNull();
        SelfRoutingETag.TryDecode(result, out string? projectionType, out _).ShouldBeTrue();
        projectionType.ShouldBe("counter");
    }

    [Fact]
    public async Task GetCurrentETagAsync_InvokesActorThroughRemotingInterface() {
        // REGRESSION DOC (2026-05-25): the cancellation-token change invoked the actor through the
        // weakly-typed, *non-remoting* ActorProxy.InvokeMethodAsync<string?>(method, ct) after
        // casting a proxy built by the *remoting* CreateActorProxy<IETagActor> overload. A
        // remoting-built proxy has a null non-remoting interactor, so that call threw
        // NullReferenceException inside Dapr.Actors.Client.ActorProxy.InvokeMethodAsync, which the
        // fail-open catch silently converted to a null ETag on every production fetch.
        //
        // NOTE on coverage limits: a mocked IETagActor is NOT a real Dapr ActorProxy, so neither the
        // old nor the fixed code can be distinguished by a pure unit test — both reach the remoting
        // interface here. That is precisely why the bug shipped green. The durable guard is
        // structural: the service no longer branches on `proxy is ActorProxy` / non-remoting
        // invocation at all (see DaprETagService.GetCurrentETagAsync). This test pins the surviving
        // contract — the service awaits IETagActor.GetCurrentETagAsync() and returns its value.
        string selfRoutingETag = SelfRoutingETag.GenerateNew("counter");
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        IETagActor actor = Substitute.For<IETagActor>();
        _ = actor.GetCurrentETagAsync().Returns(selfRoutingETag);
        _ = factory.CreateActorProxy<IETagActor>(
            Arg.Any<ActorId>(),
            ETagActor.ETagActorTypeName,
            Arg.Any<ActorProxyOptions>()).Returns(actor);

        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        string? result = await service.GetCurrentETagAsync("counter", "tenant1");

        result.ShouldBe(selfRoutingETag);
        _ = await actor.Received(1).GetCurrentETagAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetCurrentETagAsync_ThrowsArgumentException_WhenProjectionTypeInvalid(string? projectionType) {
        // Arrange
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act & Assert
        _ = await Should.ThrowAsync<ArgumentException>(
            () => service.GetCurrentETagAsync(projectionType!, "tenant1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetCurrentETagAsync_ThrowsArgumentException_WhenTenantIdInvalid(string? tenantId) {
        // Arrange
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        var service = new DaprETagService(factory, NullLogger<DaprETagService>.Instance);

        // Act & Assert
        _ = await Should.ThrowAsync<ArgumentException>(
            () => service.GetCurrentETagAsync("counter", tenantId!));
    }
}
