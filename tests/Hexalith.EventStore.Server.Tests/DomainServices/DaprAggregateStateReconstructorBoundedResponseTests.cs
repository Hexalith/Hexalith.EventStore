using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using ServerEventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>
/// Regression tests for bounded HTTP replay response streaming in <see cref="DaprAggregateStateReconstructor"/>.
/// Covers non-buffered <see cref="HttpCompletionOption.ResponseHeadersRead"/>, early <c>Content-Length</c> rejection,
/// chunked/streaming and compressed-expansion bounds, exact-boundary acceptance, constructor/DI compatibility,
/// and Admin replay ProblemDetails mapping without payload leakage.
/// </summary>
public sealed class DaprAggregateStateReconstructorBoundedResponseTests
{
    private static readonly AggregateIdentity Identity = new("tenant-a", "counter", "counter-1");

    private static ServerEventEnvelope BuildEnvelope(long seq)
        => new(
            MessageId: $"msg-{seq}",
            AggregateId: "counter-1",
            AggregateType: "Counter",
            TenantId: "tenant-a",
            Domain: "counter",
            SequenceNumber: seq,
            GlobalPosition: seq,
            Timestamp: new DateTimeOffset(2026, 05, 07, 12, 0, 0, TimeSpan.Zero).AddSeconds(seq),
            CorrelationId: $"corr-{seq}",
            CausationId: string.Empty,
            UserId: "test-user",
            DomainServiceVersion: "v1",
            EventTypeName: "CounterIncremented",
            MetadataVersion: 1,
            SerializationFormat: "json",
            Payload: Encoding.UTF8.GetBytes("{}"),
            Extensions: null);

    private static IDomainServiceResolver CreateResolver()
    {
        IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
        _ = resolver.ResolveAsync("tenant-a", "counter", "v1", Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration("counter-app", "process", "tenant-a", "counter", "v1"));
        return resolver;
    }

    private static IHttpClientFactory CreateHttpClientFactory(HttpClient httpClient)
    {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient().Returns(httpClient);
        return factory;
    }

    [Theory]
    [InlineData(256)]
    [InlineData(20_000)]
    public async Task ReconstructAsync_UsesResponseHeadersReadAndAbortsInfiniteStreamAtMaxBytesPlusOne(long maxBytes)
    {
        byte[] secretPattern = Encoding.UTF8.GetBytes("{\"secret\":\"SENSITIVE_PAYLOAD_MARKER\"}");
        TrackingReplayStream? trackedStream = null;
        StreamingReplayHttpContent? content = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            trackedStream = new TrackingReplayStream(secretPattern, maxChunkSize: 4096);
            content = new StreamingReplayHttpContent(() => trackedStream, declaredContentLength: null, failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var logger = new CapturingReplayLogger<DaprAggregateStateReconstructor>();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = maxBytes }),
            logger);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1,
            includeTimeline: false,
            requestId: "req-infinite");

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        result.StateJson.ShouldBeNull();
        result.Timeline.ShouldBeNull();
        result.Message.ShouldNotBeNull();
        result.Message.ShouldNotContain("SENSITIVE_PAYLOAD_MARKER");

        content.ShouldNotBeNull();
        content.SerializeToStreamCalled.ShouldBeFalse();
        content.ReadStreamRequested.ShouldBeTrue();

        trackedStream.ShouldNotBeNull();
        trackedStream.TotalBytesRead.ShouldBe(maxBytes + 1);
        trackedStream.IsDisposed.ShouldBeTrue();

        logger.Entries.ShouldContain(entry =>
            entry.Level == LogLevel.Warning
            && entry.Message.Contains("counter-app", StringComparison.Ordinal)
            && entry.Message.Contains(maxBytes.ToString(), StringComparison.Ordinal)
            && !entry.Message.Contains("SENSITIVE_PAYLOAD_MARKER", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReconstructAsync_ContentLengthExceedsLimit_RejectsEarlyWithoutReadingStream()
    {
        const long maxBytes = 512;
        StreamingReplayHttpContent? content = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            content = new StreamingReplayHttpContent(
                () => throw new InvalidOperationException("Body stream must not be opened when Content-Length exceeds limit."),
                declaredContentLength: maxBytes + 1,
                failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var logger = new CapturingReplayLogger<DaprAggregateStateReconstructor>();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = maxBytes }),
            logger);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1,
            requestId: "req-header");

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        result.StateJson.ShouldBeNull();

        content.ShouldNotBeNull();
        content.SerializeToStreamCalled.ShouldBeFalse();
        content.ReadStreamRequested.ShouldBeFalse();

        logger.Entries.ShouldContain(entry =>
            entry.Level == LogLevel.Warning
            && entry.Message.Contains("Content-Length", StringComparison.Ordinal)
            && entry.Message.Contains((maxBytes + 1).ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReconstructAsync_ChunkedResponseExceedsLimitByOneByte_RejectsWithoutDeserializing()
    {
        string json = JsonSerializer.Serialize(
            AggregateReconstructionResult.Succeeded("{\"count\":42}", 1),
            JsonSerializerOptions.Web);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(json);
        long maxBytes = payloadBytes.Length - 1;

        TrackingReplayStream? trackedStream = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            trackedStream = new TrackingReplayStream(new MemoryStream(payloadBytes), maxChunkSize: 7);
            var content = new StreamingReplayHttpContent(() => trackedStream, declaredContentLength: null, failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = maxBytes }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1);

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        result.StateJson.ShouldBeNull();
        trackedStream.ShouldNotBeNull();
        trackedStream.TotalBytesRead.ShouldBe(payloadBytes.Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReconstructAsync_ExactBoundaryPayload_SucceedsAndDeserializes(bool includeContentLength)
    {
        string json = JsonSerializer.Serialize(
            AggregateReconstructionResult.Succeeded("{\"count\":42}", 1),
            JsonSerializerOptions.Web);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(json);
        long exactLimit = payloadBytes.Length;

        TrackingReplayStream? trackedStream = null;
        StreamingReplayHttpContent? content = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            trackedStream = new TrackingReplayStream(new MemoryStream(payloadBytes), maxChunkSize: 11);
            content = new StreamingReplayHttpContent(
                () => trackedStream,
                declaredContentLength: includeContentLength ? exactLimit : null,
                failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = exactLimit }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1);

        result.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        result.StateJson.ShouldBe("{\"count\":42}");
        result.LastAppliedSequenceNumber.ShouldBe(1);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.None);
        content.ShouldNotBeNull();
        content.SerializeToStreamCalled.ShouldBeFalse();
        trackedStream.ShouldNotBeNull();
        trackedStream.TotalBytesRead.ShouldBe(exactLimit);
    }

    [Fact]
    public async Task ReconstructAsync_CompressedExpansionExceedingLimit_AbortsAtMaxBytesPlusOne()
    {
        const long maxBytes = 256;
        byte[] largeExpandedBytes = Encoding.UTF8.GetBytes("{\"stateJson\":\"" + new string('A', 64 * 1024) + "\"}");
        byte[] compressedBytes;
        using (var compressedStream = new MemoryStream())
        {
            using (var gzip = new GZipStream(compressedStream, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                gzip.Write(largeExpandedBytes, 0, largeExpandedBytes.Length);
            }

            compressedBytes = compressedStream.ToArray();
        }

        // Compressed payload is well below maxBytes, while decompressed stream expands far past maxBytes.
        compressedBytes.Length.ShouldBeLessThan((int)maxBytes);

        TrackingReplayStream? trackedDecompressed = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            var gzipReader = new GZipStream(new MemoryStream(compressedBytes), CompressionMode.Decompress);
            trackedDecompressed = new TrackingReplayStream(gzipReader, maxChunkSize: 1024);
            var content = new StreamingReplayHttpContent(
                () => trackedDecompressed,
                declaredContentLength: compressedBytes.Length,
                failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = maxBytes }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1);

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        trackedDecompressed.ShouldNotBeNull();
        trackedDecompressed.TotalBytesRead.ShouldBe(maxBytes + 1);
        trackedDecompressed.IsDisposed.ShouldBeTrue();
    }

    [Fact]
    public async Task ReconstructAsync_MisreportedSmallContentLengthWithOversizedBody_AbortsAtMaxBytesPlusOne()
    {
        const long maxBytes = 100;
        byte[] oversizedBody = new byte[500];
        Array.Fill(oversizedBody, (byte)'x');

        TrackingReplayStream? trackedStream = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            trackedStream = new TrackingReplayStream(new MemoryStream(oversizedBody), maxChunkSize: 64);
            var content = new StreamingReplayHttpContent(() => trackedStream, declaredContentLength: 10, failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = maxBytes }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1);

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        trackedStream.ShouldNotBeNull();
        trackedStream.TotalBytesRead.ShouldBe(maxBytes + 1);
    }

    [Fact]
    public async Task ReconstructAsync_FourArgumentConstructor_EnforcesDefaultBound()
    {
        StreamingReplayHttpContent? content = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            content = new StreamingReplayHttpContent(
                () => throw new InvalidOperationException("Must reject before opening stream."),
                declaredContentLength: DomainServiceOptions.DefaultMaxReplayResponseBytes + 1,
                failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        AggregateReconstructionResult result = await reconstructor.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1);

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        content.ShouldNotBeNull();
        content.ReadStreamRequested.ShouldBeFalse();
        content.SerializeToStreamCalled.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    [InlineData(DomainServiceOptions.MaximumReplayResponseBytes + 1)]
    public void Constructor_InvalidMaxReplayResponseBytes_ThrowsOptionsValidationException(long invalidLimit)
    {
        OptionsValidationException ex = Should.Throw<OptionsValidationException>(() =>
            new DaprAggregateStateReconstructor(
                Substitute.For<DaprClient>(),
                Substitute.For<IHttpClientFactory>(),
                Substitute.For<IDomainServiceResolver>(),
                Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = invalidLimit }),
                NullLogger<DaprAggregateStateReconstructor>.Instance));

        ex.OptionsType.ShouldBe(typeof(DomainServiceOptions));
        ex.Failures.ShouldContain(failure => failure.Contains(nameof(DomainServiceOptions.MaxReplayResponseBytes), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(DomainServiceOptions.MaximumReplayResponseBytes)]
    public void Constructor_ValidBoundaryMaxReplayResponseBytes_Succeeds(long validLimit)
    {
        var reconstructor = new DaprAggregateStateReconstructor(
            Substitute.For<DaprClient>(),
            Substitute.For<IHttpClientFactory>(),
            Substitute.For<IDomainServiceResolver>(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = validLimit }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        reconstructor.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReconstructAsync_CanceledWhileStreamingResponse_PropagatesOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            var stream = new TrackingReplayStream(
                Encoding.UTF8.GetBytes("{\"status\":0}"),
                maxChunkSize: 4,
                cancelAfterBytes: 8,
                cancellationToTrigger: cts);
            var content = new StreamingReplayHttpContent(() => stream, declaredContentLength: null, failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = 1024 }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        _ = await Should.ThrowAsync<OperationCanceledException>(() =>
            reconstructor.ReconstructAsync(
                Identity,
                "Counter",
                [BuildEnvelope(1)],
                upToSequence: 1,
                cancellationToken: cts.Token));
    }

    [Fact]
    public async Task ReconstructAsync_OversizedResponseThroughAdminStreamQueryController_Returns422ReplayLimitWithoutPayloadLeak()
    {
        const long maxBytes = 64;
        byte[] oversizedSecretPayload = Encoding.UTF8.GetBytes(
            "{\"status\":0,\"stateJson\":\"{\\\"secret\\\":\\\"SUPER_SECRET_ADMIN_STATE_VALUE\\\"}\",\"lastAppliedSequenceNumber\":1}");
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            var stream = new TrackingReplayStream(new MemoryStream(oversizedSecretPayload), maxChunkSize: 16);
            var content = new StreamingReplayHttpContent(() => stream, declaredContentLength: null, failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var reconstructor = new DaprAggregateStateReconstructor(
            daprClient,
            CreateHttpClientFactory(httpClient),
            CreateResolver(),
            Options.Create(new DomainServiceOptions { MaxReplayResponseBytes = maxBytes }),
            NullLogger<DaprAggregateStateReconstructor>.Instance);

        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        _ = actorProxyFactory
            .CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>())
            .Returns(actor);

        var controller = new AdminStreamQueryController(
            actorProxyFactory,
            Substitute.For<IDomainServiceInvoker>(),
            reconstructor,
            NullLogger<AdminStreamQueryController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        ObjectResult response = (await controller.GetAggregateStateAsync(
            Identity.TenantId,
            Identity.Domain,
            Identity.AggregateId,
            at: 1,
            CancellationToken.None)).ShouldBeOfType<ObjectResult>();

        response.StatusCode.ShouldBe(StatusCodes.Status422UnprocessableEntity);
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe("urn:hexalith:eventstore:replay:replay-limit");
        problem.Extensions["errorCategory"].ShouldBe(nameof(AggregateReconstructionErrorCategory.Limit));
        problem.Extensions["reasonCode"].ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        problem.Detail.ShouldNotBeNull();
        problem.Detail.ShouldNotContain("SUPER_SECRET_ADMIN_STATE_VALUE");
    }

    [Fact]
    public async Task AddEventStoreServer_ResolvesReconstructorHonoringConfiguredMaxReplayResponseBytes()
    {
        const long configuredLimit = 64;
        StreamingReplayHttpContent? content = null;
        using var handler = new DelegateReplayHttpHandler((_, _) =>
        {
            content = new StreamingReplayHttpContent(
                () => throw new InvalidOperationException("Must reject via Content-Length before opening stream."),
                declaredContentLength: configuredLimit + 1,
                failOnBuffer: true);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var httpClient = new HttpClient(handler);
        using DaprClient daprClient = new DaprClientBuilder().Build();

        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        _ = builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["EventStore:DomainServices:MaxReplayResponseBytes"] = configuredLimit.ToString(),
        });
        _ = builder.Services.AddSingleton(daprClient);
        _ = builder.Services.AddSingleton(CreateHttpClientFactory(httpClient));
        _ = builder.Services.AddSingleton(CreateResolver());
        _ = builder.Services.AddEventStoreServer(builder.Configuration);

        using IHost host = builder.Build();
        IAggregateStateReconstructor resolved = host.Services.GetRequiredService<IAggregateStateReconstructor>();
        _ = resolved.ShouldBeOfType<DaprAggregateStateReconstructor>();

        AggregateReconstructionResult result = await resolved.ReconstructAsync(
            Identity,
            "Counter",
            [BuildEnvelope(1)],
            upToSequence: 1);

        result.Status.ShouldBe(AggregateReconstructionStatus.Failed);
        result.ErrorCategory.ShouldBe(AggregateReconstructionErrorCategory.Limit);
        result.ReasonCode.ShouldBe(DaprAggregateStateReconstructor.FinalResponseLimitReasonCode);
        content.ShouldNotBeNull();
        content.ReadStreamRequested.ShouldBeFalse();
    }
}
