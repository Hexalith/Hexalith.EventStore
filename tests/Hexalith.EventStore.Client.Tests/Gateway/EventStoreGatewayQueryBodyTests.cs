using System.Net;
using System.Net.Http.Headers;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Tests.Streams;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Gateway;

/// <summary>Exercises the SDK body phase after its HTTP handler has returned the response headers.</summary>
public sealed class EventStoreGatewayQueryBodyTests
{
    private static readonly SubmitQueryRequest Query = new("tenant-a", "party", "party-1", "GetParty", EntityId: "party-1");

    [Theory]
    [InlineData(HttpStatusCode.OK, -1, 29, 30)]
    [InlineData(HttpStatusCode.ServiceUnavailable, -1, 29, 30)]
    [InlineData(HttpStatusCode.OK, 10, 7, 3)]
    public async Task StalledQueryBodyHasItsOwnBudgetAndKeepsShorterHttpTimeout(
        HttpStatusCode status,
        int httpTimeout,
        int headerSeconds,
        int bodySeconds)
    {
        var clock = new AuthoritativeReadTimeProvider();
        CancellationToken watchdog = TestContext.Current.CancellationToken;
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(watchdog);
        using var content = new GatewayQueryTestContent((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token));
        using var http = CreateHttpClient(status, content, () => clock.Advance(TimeSpan.FromSeconds(headerSeconds)));
        http.Timeout = httpTimeout == -1 ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(httpTimeout);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        Task<EventStoreQueryResult> query = gateway.SubmitQueryAsync(Query, cancellationToken: caller.Token);
        try
        {
            CancellationToken bodyToken = await content.Started.WaitAsync(TimeSpan.FromSeconds(5), watchdog);
            clock.Advance(TimeSpan.FromSeconds(bodySeconds - 1));
            bodyToken.IsCancellationRequested.ShouldBeFalse();
            query.IsCompleted.ShouldBeFalse();
            clock.Advance(TimeSpan.FromSeconds(1));

            EventStoreGatewayException error = await Should.ThrowAsync<EventStoreGatewayException>(
                () => query.WaitAsync(TimeSpan.FromSeconds(5), watchdog));
            error.StatusCode.ShouldBe(503);
            error.Reason.ShouldBe("gateway-timeout");
            bodyToken.IsCancellationRequested.ShouldBeTrue();
            content.Disposed.ShouldBeTrue();
        }
        finally
        {
            await caller.CancelAsync();
        }
    }

    [Fact]
    public async Task CallerCancellationDuringBodyReadKeepsTheOriginalCancellationToken()
    {
        var clock = new AuthoritativeReadTimeProvider();
        CancellationToken watchdog = TestContext.Current.CancellationToken;
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(watchdog);
        using var content = new GatewayQueryTestContent((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token));
        using var http = CreateHttpClient(HttpStatusCode.OK, content);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        Task<EventStoreQueryResult> query = gateway.SubmitQueryAsync(Query, cancellationToken: caller.Token);
        CancellationToken bodyToken = await content.Started.WaitAsync(TimeSpan.FromSeconds(5), watchdog);
        await caller.CancelAsync();

        OperationCanceledException error = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => query.WaitAsync(TimeSpan.FromSeconds(5), watchdog));
        error.CancellationToken.ShouldBe(caller.Token);
        bodyToken.IsCancellationRequested.ShouldBeTrue();
        content.Disposed.ShouldBeTrue();
    }

    [Fact]
    public async Task IndependentlyCanceledBodyRetainsTransportTimeoutClassification()
    {
        var clock = new AuthoritativeReadTimeProvider();
        using var content = new GatewayQueryTestContent((_, _) => Task.FromCanceled(new CancellationToken(canceled: true)));
        using var http = CreateHttpClient(HttpStatusCode.OK, content);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        EventStoreGatewayException error = await Should.ThrowAsync<EventStoreGatewayException>(
            () => gateway.SubmitQueryAsync(Query, cancellationToken: TestContext.Current.CancellationToken));

        error.StatusCode.ShouldBe(503);
        error.Reason.ShouldBe("gateway-timeout");
        error.InnerException.ShouldBeOfType<TaskCanceledException>();
        (await content.Started).IsCancellationRequested.ShouldBeFalse();
        content.Disposed.ShouldBeTrue();
    }

    [Fact]
    public async Task UnrelatedOperationCanceledExceptionIsNotMappedToTransportTimeout()
    {
        var clock = new AuthoritativeReadTimeProvider();
        var original = new OperationCanceledException();
        using var content = new GatewayQueryTestContent((_, _) => Task.FromException(original));
        using var http = CreateHttpClient(HttpStatusCode.OK, content);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        OperationCanceledException error = await Assert.ThrowsAsync<OperationCanceledException>(
            () => gateway.SubmitQueryAsync(Query, cancellationToken: TestContext.Current.CancellationToken));

        error.ShouldBeSameAs(original);
        content.Disposed.ShouldBeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    public async Task QueryBodyRetainsLowerCallerBufferCap(HttpStatusCode status, bool hasContentLength)
    {
        var clock = new AuthoritativeReadTimeProvider();
        byte[] body = new byte[33];
        using var content = new GatewayQueryTestContent(
            (stream, token) => stream.WriteAsync(body.AsMemory(), token).AsTask(), hasContentLength ? body.Length : null);
        using var http = CreateHttpClient(status, content);
        http.MaxResponseContentBufferSize = 32;
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        EventStoreGatewayException error = await Should.ThrowAsync<EventStoreGatewayException>(
            () => gateway.SubmitQueryAsync(Query, cancellationToken: TestContext.Current.CancellationToken));
        error.StatusCode.ShouldBe(503);
        error.Reason.ShouldBe("gateway-unreachable");
        error.InnerException.ShouldBeOfType<HttpRequestException>().HttpRequestError.ShouldBe(HttpRequestError.ConfigurationLimitExceeded);
        content.Started.IsCompleted.ShouldBe(!hasContentLength);
        content.Disposed.ShouldBeTrue();
    }

    [Fact]
    public async Task NotModifiedNeverStartsBodyConsumption()
    {
        var clock = new AuthoritativeReadTimeProvider();
        using var content = new GatewayQueryTestContent((_, _) => throw new InvalidOperationException("Unexpected body read."));
        using var http = CreateHttpClient(HttpStatusCode.NotModified, content);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        EventStoreQueryResult result = await gateway.SubmitQueryAsync(Query, "cached", TestContext.Current.CancellationToken);

        result.IsNotModified.ShouldBeTrue();
        result.ETag.ShouldBe("cached");
        content.Started.IsCompleted.ShouldBeFalse();
        content.Disposed.ShouldBeTrue();
    }

    [Fact]
    public async Task LateSuccessfulBodyIsRejectedEvenIfTimerDeliveryIsDelayed()
    {
        var clock = new AuthoritativeReadTimeProvider();
        using var content = new GatewayQueryTestContent(async (stream, token) =>
        {
            clock.Advance(TimeSpan.FromSeconds(30), fireTimers: false);
            await stream.WriteAsync("""{"correlationId":"corr-1","payload":{}}"""u8.ToArray(), token).ConfigureAwait(false);
        });
        using var http = CreateHttpClient(HttpStatusCode.OK, content);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        EventStoreGatewayException error = await Should.ThrowAsync<EventStoreGatewayException>(
            () => gateway.SubmitQueryAsync(Query, cancellationToken: TestContext.Current.CancellationToken));
        error.Reason.ShouldBe("gateway-timeout");
        content.Disposed.ShouldBeTrue();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "{\"status\":400,\"title\":\"Bad Request\"}")]
    [InlineData(HttpStatusCode.OK, "not-json")]
    public async Task BodyDeadlineTakesPrecedenceOverAnErrorMappedAfterBuffering(HttpStatusCode status, string body)
    {
        var clock = new GatewayQueryPhaseTimeProvider();
        using var content = new GatewayQueryTestContent(async (stream, token) =>
        {
            await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(body), token).ConfigureAwait(false);
            // The post-buffer checkpoint still sees time available. The next check
            // observes expiry while parsing without relying on timer delivery.
            clock.AdvanceAfterNextTimestamp(TimeSpan.FromSeconds(30));
        });
        using var http = CreateHttpClient(status, content);
        EventStoreGatewayClient gateway = CreateGateway(http, clock);

        EventStoreGatewayException error = await Should.ThrowAsync<EventStoreGatewayException>(
            () => gateway.SubmitQueryAsync(Query, cancellationToken: TestContext.Current.CancellationToken));
        error.StatusCode.ShouldBe(503);
        error.Reason.ShouldBe("gateway-timeout");
        content.Disposed.ShouldBeTrue();
    }

    private static EventStoreGatewayClient CreateGateway(HttpClient http, TimeProvider clock)
        => new(http, Options.Create(new EventStoreGatewayClientOptions()), null, null, clock);

    private static HttpClient CreateHttpClient(HttpStatusCode status, GatewayQueryTestContent content, Action? observeHeaders = null)
        => new(new MockHttpMessageHandler(_ =>
        {
            observeHeaders?.Invoke();
            var response = new HttpResponseMessage(status) { Content = content };
            if (status == HttpStatusCode.NotModified)
            {
                response.Headers.ETag = new EntityTagHeaderValue("\"cached\"");
                response.Headers.Add("X-Hexalith-Query-Provenance", "ProjectionBacked");
            }
            return response;
        }))
        {
            BaseAddress = new Uri("https://eventstore.local/"),
            Timeout = Timeout.InfiniteTimeSpan,
        };
}
