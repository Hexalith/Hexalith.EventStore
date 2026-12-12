using System.Reflection;
using System.Text;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.DomainServices;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

using ServerEventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>
/// Guard tests proving the canonical replay path under
/// admin-ui-aggregate-state-replay-correctness:
///   - <see cref="AdminStreamQueryController"/> no longer owns aggregate state reconstruction
///     (no DeepMerge / ReconstructState helpers exist).
///   - Every aggregate-state surface (state, diff, blame, bisect, step, sandbox) delegates to
///     <see cref="IAggregateStateReconstructor"/>.
///   - Failed/Partial replay results map to the documented RFC 7807 ProblemDetails matrix
///     (Failure and HTTP Semantics Matrix in the story Dev Notes).
/// </summary>
public class AdminStreamQueryControllerReplayDelegationTests {
    private const string _tenantId = "tenant-a";
    private const string _domain = "counter";
    private const string _aggregateId = "counter-1";

    private static ServerEventEnvelope BuildEnvelope(long seq)
        => new(
            MessageId: $"msg-{seq}",
            AggregateId: _aggregateId,
            AggregateType: "Counter",
            TenantId: _tenantId,
            Domain: _domain,
            SequenceNumber: seq,
            GlobalPosition: seq,
            Timestamp: new DateTimeOffset(2026, 05, 07, 12, 0, 0, TimeSpan.Zero).AddSeconds(seq),
            CorrelationId: $"corr-{seq}",
            CausationId: string.Empty,
            UserId: "test-user",
            DomainServiceVersion: "1.0.0",
            EventTypeName: "CounterIncremented",
            MetadataVersion: 1,
            SerializationFormat: "json",
            Payload: Encoding.UTF8.GetBytes("{}"),
            Extensions: null);

    private static AdminStreamQueryController CreateController(
        IAggregateActor actor,
        IAggregateStateReconstructor reconstructor,
        IDomainServiceInvoker? invoker = null) {
        IActorProxyFactory actorProxyFactory = Substitute.For<IActorProxyFactory>();
        _ = actorProxyFactory
            .CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>())
            .Returns(actor);
        return new AdminStreamQueryController(
            actorProxyFactory,
            invoker ?? Substitute.For<IDomainServiceInvoker>(),
            reconstructor,
            NullLogger<AdminStreamQueryController>.Instance);
    }

    private sealed record SerializedTestEvent(string EventTypeName, byte[] PayloadBytes, string SerializationFormat)
        : ISerializedEventPayload;

    private static IAggregateStateReconstructor BuildReconstructor(AggregateReconstructionResult preset) {
        IAggregateStateReconstructor r = Substitute.For<IAggregateStateReconstructor>();
        _ = r.ReconstructAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
                Arg.Any<long>(),
                Arg.Any<bool>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(preset));
        return r;
    }

    // ---------------------------------------------------------------
    // Guard 1: deep-merge is unreachable
    // ---------------------------------------------------------------

    [Fact]
    public void Controller_HasNoDeepMergeOrReconstructStateMember_ProvingFallbackRemoved() {
        // The canonical replay path forbids any controller-side aggregate reconstruction.
        // If a future change reintroduces a DeepMerge or ReconstructState helper this guard
        // breaks and forces the reviewer to confirm the ADR allows it.
        Type controller = typeof(AdminStreamQueryController);
        IEnumerable<MethodInfo> methods = controller.GetMethods(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        methods
            .Where(m => m.Name.Contains("DeepMerge", StringComparison.Ordinal)
                || m.Name.Contains("ReconstructState", StringComparison.Ordinal))
            .ShouldBeEmpty(
                "admin-ui-aggregate-state-replay-correctness: AdminStreamQueryController must not "
                + "own DeepMerge/ReconstructState methods. Aggregate replay is owned by IAggregateStateReconstructor.");
    }

    [Fact]
    public void Controller_RequiresIAggregateStateReconstructorInConstructor() {
        ConstructorInfo[] ctors = typeof(AdminStreamQueryController).GetConstructors();
        ctors.Length.ShouldBe(1);
        ctors[0].GetParameters()
            .Any(p => p.ParameterType == typeof(IAggregateStateReconstructor))
            .ShouldBeTrue(
                "Controller must depend on IAggregateStateReconstructor — the canonical replay path.");
    }

    // ---------------------------------------------------------------
    // Guard 2: per-surface delegation
    // ---------------------------------------------------------------

    [Fact]
    public async Task GetAggregateStateAsync_DelegatesToReconstructor() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":1}", 1));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.Received(1).ReconstructAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<string>(),
            Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
            1,
            includeTimeline: false,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DiffAggregateStateAsync_DelegatesToReconstructorWithTimeline() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1), BuildEnvelope(2)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":2}", 2,
                timeline: [
                    new AggregateReconstructionTimelineEntry(1, "CounterIncremented", "{\"count\":1}"),
                    new AggregateReconstructionTimelineEntry(2, "CounterIncremented", "{\"count\":2}"),
                ]));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.DiffAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, 2, CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.Received(1).ReconstructAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<string>(),
            Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
            2,
            includeTimeline: true,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAggregateBlameAsync_DelegatesToReconstructorWithTimeline() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":1}", 1,
                timeline: [new AggregateReconstructionTimelineEntry(1, "CounterIncremented", "{\"count\":1}")]));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateBlameAsync(_tenantId, _domain, _aggregateId, at: null, ct: CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.Received(1).ReconstructAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<string>(),
            Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
            Arg.Any<long>(),
            includeTimeline: true,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BisectAggregateStateAsync_DelegatesToReconstructorWithTimeline() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1), BuildEnvelope(2), BuildEnvelope(3)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":3}", 3,
                timeline: [
                    new AggregateReconstructionTimelineEntry(1, "CounterIncremented", "{\"count\":1}"),
                    new AggregateReconstructionTimelineEntry(2, "CounterIncremented", "{\"count\":2}"),
                    new AggregateReconstructionTimelineEntry(3, "CounterIncremented", "{\"count\":3}"),
                ]));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.BisectAggregateStateAsync(
            _tenantId, _domain, _aggregateId, good: 1, bad: 3, fields: "count", ct: CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.Received(1).ReconstructAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<string>(),
            Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
            3,
            includeTimeline: true,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEventStepFrameAsync_DelegatesToReconstructorWithTimeline() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1), BuildEnvelope(2)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":2}", 2,
                timeline: [
                    new AggregateReconstructionTimelineEntry(1, "CounterIncremented", "{\"count\":1}"),
                    new AggregateReconstructionTimelineEntry(2, "CounterIncremented", "{\"count\":2}"),
                ]));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetEventStepFrameAsync(_tenantId, _domain, _aggregateId, at: 2, ct: CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.Received(1).ReconstructAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<string>(),
            Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
            2,
            includeTimeline: true,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SandboxCommandAsync_HistoricalAtSequence_ReplaysOnlyEventsUpToSandboxPointPlusSyntheticEvents() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1), BuildEnvelope(2)]);

        var replayCalls = new List<IReadOnlyList<ServerEventEnvelope>>();
        IAggregateStateReconstructor r = Substitute.For<IAggregateStateReconstructor>();
        _ = r.ReconstructAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ServerEventEnvelope>>(),
                Arg.Any<long>(),
                Arg.Any<bool>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(call => {
                var envelopes = (IReadOnlyList<ServerEventEnvelope>)call[2]!;
                replayCalls.Add(envelopes);
                long target = (long)call[3]!;
                return Task.FromResult(AggregateReconstructionResult.Succeeded($"{{\"count\":{target}}}", target));
            });

        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(DomainResult.Success([
                new SerializedTestEvent("CounterIncremented", Encoding.UTF8.GetBytes("{}"), "json"),
            ])));
        AdminStreamQueryController controller = CreateController(actor, r, invoker);
        var request = new SandboxCommandRequest(
            CommandType: "IncrementCounter",
            PayloadJson: "{}",
            AtSequence: 1,
            CorrelationId: "corr-sandbox",
            UserId: "user-1");

        IActionResult result = await controller.SandboxCommandAsync(_tenantId, _domain, _aggregateId, request, CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        replayCalls.Count.ShouldBe(2);
        replayCalls[1].Count.ShouldBe(2);
        replayCalls[1].Select(e => e.MessageId).ShouldBe(["msg-1", "sandbox-2"]);
    }

    [Fact]
    public async Task SandboxCommandAsync_DomainInvocationFailure_ReturnsSafeOperatorMessage() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        IAggregateStateReconstructor r = BuildReconstructor(AggregateReconstructionResult.Succeeded("{}", 0));
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns<DomainResult>(_ => throw new InvalidOperationException(
                "Response status code does not indicate success: 500 (Internal Server Error). No Handle method found."));
        AdminStreamQueryController controller = CreateController(actor, r, invoker);
        var request = new SandboxCommandRequest(
            CommandType: "Hexalith.EventStore.Sample.Counter.Events.CounterIncremented",
            PayloadJson: "{}",
            AtSequence: 0,
            CorrelationId: null,
            UserId: null);

        IActionResult result = await controller.SandboxCommandAsync(_tenantId, _domain, _aggregateId, request, CancellationToken.None);

        OkObjectResult ok = result.ShouldBeOfType<OkObjectResult>();
        SandboxResult sandbox = ok.Value.ShouldBeOfType<SandboxResult>();
        sandbox.Outcome.ShouldBe("error");
        _ = sandbox.ErrorMessage.ShouldNotBeNull();
        sandbox.ErrorMessage!.ShouldContain("Verify the command type");
        sandbox.ErrorMessage.ShouldContain("looks like an event type");
        sandbox.ErrorMessage.ShouldNotContain("500");
        sandbox.ErrorMessage.ShouldNotContain("No Handle method");
    }

    [Fact]
    public async Task DiffAggregateStateAsync_SucceededReplayMissingTimeline_ReturnsProblem() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1), BuildEnvelope(2)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":2}", 2, timeline: null));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.DiffAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, 2, CancellationToken.None);

        ObjectResult obj = result.ShouldBeOfType<ObjectResult>();
        obj.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
        ProblemDetails problem = obj.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["errorCategory"]!.ToString().ShouldBe(AggregateReconstructionErrorCategory.Unexpected.ToString());
    }

    [Fact]
    public async Task GetAggregateBlameAsync_TruncatedWindow_ReplaysFullHistoryUpToTarget() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1), BuildEnvelope(2), BuildEnvelope(3)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Succeeded("{\"count\":3}", 3,
                timeline: [
                    new AggregateReconstructionTimelineEntry(1, "CounterIncremented", "{\"count\":1}"),
                    new AggregateReconstructionTimelineEntry(2, "CounterIncremented", "{\"count\":2}"),
                    new AggregateReconstructionTimelineEntry(3, "CounterIncremented", "{\"count\":3}"),
                ]));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateBlameAsync(
            _tenantId, _domain, _aggregateId, at: 3, maxEvents: 1, maxFields: 10, ct: CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.Received(1).ReconstructAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<string>(),
            Arg.Is<IReadOnlyList<ServerEventEnvelope>>(events => events.Count == 3),
            3,
            includeTimeline: true,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    // ---------------------------------------------------------------
    // Guard 3: ProblemDetails matrix
    // ---------------------------------------------------------------

    /// <summary>Checks approved evolution outcomes map safely with no partial state or timeline.</summary>
    [Theory]
    [InlineData(AggregateReconstructionErrorCategory.Hold, "TimelineEvidenceHold", 503, "replay-hold")]
    [InlineData(AggregateReconstructionErrorCategory.Limit, "LegacyArrayLimit", 422, "replay-limit")]
    [InlineData(AggregateReconstructionErrorCategory.Conflict, "ReplayScalarInvalid", 409, "replay-conflict")]
    public async Task GetAggregateStateAsync_EvolutionOutcomeMapsStatusAndExactSafeReason(
        AggregateReconstructionErrorCategory category, string reason, int status, string slug) {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor reconstructor = BuildReconstructor(
            AggregateReconstructionResult.Failed(category, "private payload and stack text") with { ReasonCode = reason });
        AdminStreamQueryController controller = CreateController(actor, reconstructor);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        ObjectResult response = (await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None)).ShouldBeOfType<ObjectResult>();
        response.StatusCode.ShouldBe(status);
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe($"urn:hexalith:eventstore:replay:{slug}");
        problem.Extensions["reasonCode"].ShouldBe(reason);
        problem.Detail.ShouldNotContain("private payload");
        problem.Extensions.ContainsKey("stateJson").ShouldBeFalse();
        problem.Extensions.ContainsKey("timeline").ShouldBeFalse();
        controller.Response.Headers.RetryAfter.ToString().ShouldBe(category == AggregateReconstructionErrorCategory.Hold ? "30" : string.Empty);
    }

    /// <summary>Checks contradictory evolution results never disclose state, timeline or private progress.</summary>
    [Theory]
    [InlineData(AggregateReconstructionErrorCategory.Hold, "TimelineEvidenceHold", "success")]
    [InlineData(AggregateReconstructionErrorCategory.Hold, "TimelineEvidenceHold", "partial")]
    [InlineData(AggregateReconstructionErrorCategory.Hold, "TimelineEvidenceHold", "state")]
    [InlineData(AggregateReconstructionErrorCategory.Hold, "TimelineEvidenceHold", "timeline")]
    [InlineData(AggregateReconstructionErrorCategory.Hold, "TimelineEvidenceHold", "progress")]
    [InlineData(AggregateReconstructionErrorCategory.Limit, "LegacyArrayLimit", "success")]
    [InlineData(AggregateReconstructionErrorCategory.Limit, "LegacyArrayLimit", "partial")]
    [InlineData(AggregateReconstructionErrorCategory.Limit, "LegacyArrayLimit", "state")]
    [InlineData(AggregateReconstructionErrorCategory.Limit, "LegacyArrayLimit", "timeline")]
    [InlineData(AggregateReconstructionErrorCategory.Limit, "LegacyArrayLimit", "progress")]
    [InlineData(AggregateReconstructionErrorCategory.Conflict, "ReplayScalarInvalid", "success")]
    [InlineData(AggregateReconstructionErrorCategory.Conflict, "ReplayScalarInvalid", "partial")]
    [InlineData(AggregateReconstructionErrorCategory.Conflict, "ReplayScalarInvalid", "state")]
    [InlineData(AggregateReconstructionErrorCategory.Conflict, "ReplayScalarInvalid", "timeline")]
    [InlineData(AggregateReconstructionErrorCategory.Conflict, "ReplayScalarInvalid", "progress")]
    public async Task GetAggregateStateAsync_ContradictoryEvolutionOutcomeFailsSafely(
        AggregateReconstructionErrorCategory category, string reason, string shape) {
        AggregateReconstructionResult replay = AggregateReconstructionResult.Failed(category, "private-secret") with { ReasonCode = reason };
        replay = shape switch {
            "success" => replay with { Status = AggregateReconstructionStatus.Succeeded, StateJson = "{\"private-secret\":true}" },
            "partial" => replay with { Status = AggregateReconstructionStatus.Partial },
            "state" => replay with { StateJson = "{\"private-secret\":true}" },
            "timeline" => replay with { Timeline = [new(1, "event", "{\"private-secret\":true}")] },
            "progress" => replay with { PagedProgress = new("private-secret"u8.ToArray(), new byte[32], new byte[32], 1, 1, 1, false) },
            _ => throw new ArgumentException("Unknown malformed replay shape.", nameof(shape)),
        };
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        AdminStreamQueryController controller = CreateController(actor, BuildReconstructor(replay));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        ObjectResult response = (await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None)).ShouldBeOfType<ObjectResult>();
        response.StatusCode.ShouldBe(500);
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["errorCategory"].ShouldBe("Unexpected");
        problem.Extensions.ContainsKey("reasonCode").ShouldBeFalse();
        System.Text.Json.JsonSerializer.Serialize(problem).ShouldNotContain("private-secret");
        controller.Response.Headers.RetryAfter.ToString().ShouldBeEmpty();
    }

    /// <summary>Checks missing, unsafe and wrong-category typed reasons cannot be disclosed or treated as an approved outcome.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("private-secret-value")]
    [InlineData("LegacyArrayLimit")]
    public async Task GetAggregateStateAsync_UnknownTypedReasonFailsSafely(string? reason) {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        AdminStreamQueryController controller = CreateController(actor, BuildReconstructor(
            AggregateReconstructionResult.Failed(AggregateReconstructionErrorCategory.Hold, "secret") with { ReasonCode = reason }));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        ObjectResult response = (await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None)).ShouldBeOfType<ObjectResult>();
        response.StatusCode.ShouldBe(500);
        ProblemDetails problem = response.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions.ContainsKey("reasonCode").ShouldBeFalse();
        problem.Detail.ShouldNotContain("secret");
        controller.Response.Headers.RetryAfter.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(AggregateReconstructionErrorCategory.UnknownAggregateType, StatusCodes.Status404NotFound, "unknown-aggregate-type")]
    [InlineData(AggregateReconstructionErrorCategory.UnknownEventType, StatusCodes.Status422UnprocessableEntity, "unknown-event-type")]
    [InlineData(AggregateReconstructionErrorCategory.AmbiguousEventType, StatusCodes.Status422UnprocessableEntity, "ambiguous-event-type")]
    [InlineData(AggregateReconstructionErrorCategory.DeserializationFailed, StatusCodes.Status422UnprocessableEntity, "deserialization-failed")]
    [InlineData(AggregateReconstructionErrorCategory.ApplyHandlerMissing, StatusCodes.Status422UnprocessableEntity, "apply-handler-missing")]
    [InlineData(AggregateReconstructionErrorCategory.UnsupportedVersion, StatusCodes.Status422UnprocessableEntity, "unsupported-version")]
    [InlineData(AggregateReconstructionErrorCategory.Unexpected, StatusCodes.Status500InternalServerError, "unexpected")]
    public async Task GetAggregateStateAsync_FailedReplay_ReturnsExpectedRfc7807ProblemDetails(
        AggregateReconstructionErrorCategory category,
        int expectedStatus,
        string expectedTypeSlug) {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Failed(category, "boom", failedSequenceNumber: 1, failedEventType: "BogusEvent"));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None);

        ObjectResult obj = result.ShouldBeOfType<ObjectResult>();
        obj.StatusCode.ShouldBe(expectedStatus);
        ProblemDetails problem = obj.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe($"urn:hexalith:eventstore:replay:{expectedTypeSlug}");
        problem.Extensions["status"]!.ToString().ShouldBe("Failed");
        problem.Extensions["errorCategory"]!.ToString().ShouldBe(category.ToString());
        problem.Extensions["failedSequenceNumber"].ShouldBe(1L);
        problem.Extensions["failedEventType"]!.ToString().ShouldBe("BogusEvent");
    }

    /// <summary>Verifies RFC 7807 ProblemDetails distinguishes <see cref="AggregateReconstructionErrorCategory.AmbiguousEventType"/> from <see cref="AggregateReconstructionErrorCategory.UnknownEventType"/>.</summary>
    [Fact]
    public async Task GetAggregateStateAsync_AmbiguousEventType_ReturnsDistinctProblemDetailsFromUnknownEventType()
    {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        AdminStreamQueryController ambiguousController = CreateController(
            actor,
            BuildReconstructor(AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.AmbiguousEventType,
                "Event type 'ItemAdded' matches 2 Apply methods.",
                failedSequenceNumber: 1,
                failedEventType: "ItemAdded")));
        AdminStreamQueryController unknownController = CreateController(
            actor,
            BuildReconstructor(AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.UnknownEventType,
                "Event type 'ItemAdded' is not recognized.",
                failedSequenceNumber: 1,
                failedEventType: "ItemAdded")));

        ObjectResult ambiguousObj = (await ambiguousController.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None))
            .ShouldBeOfType<ObjectResult>();
        ObjectResult unknownObj = (await unknownController.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None))
            .ShouldBeOfType<ObjectResult>();

        ambiguousObj.StatusCode.ShouldBe(StatusCodes.Status422UnprocessableEntity);
        ProblemDetails ambiguousProblem = ambiguousObj.Value.ShouldBeOfType<ProblemDetails>();
        ProblemDetails unknownProblem = unknownObj.Value.ShouldBeOfType<ProblemDetails>();

        ambiguousProblem.Type.ShouldBe("urn:hexalith:eventstore:replay:ambiguous-event-type");
        ambiguousProblem.Type.ShouldNotBe(unknownProblem.Type);
        ambiguousProblem.Title.ShouldBe("Ambiguous event type");
        ambiguousProblem.Title.ShouldNotBe(unknownProblem.Title);
        ambiguousProblem.Detail.ShouldBe("Ambiguous event type at sequence 1.");
        ambiguousProblem.Extensions["errorCategory"]!.ToString().ShouldBe(nameof(AggregateReconstructionErrorCategory.AmbiguousEventType));
        ambiguousProblem.Extensions["errorCategory"]!.ToString().ShouldNotBe(unknownProblem.Extensions["errorCategory"]!.ToString());
        ambiguousProblem.Extensions.ContainsKey("reasonCode").ShouldBeFalse();
    }

    [Fact]
    public async Task GetAggregateStateAsync_PartialReplay_Returns409ConflictWithApplyFailedType() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Partial(
                stateJson: "{\"count\":3}",
                lastAppliedSequenceNumber: 3,
                failedSequenceNumber: 4,
                failedEventType: "BogusEvent",
                errorCategory: AggregateReconstructionErrorCategory.ApplyFailed,
                message: "Apply threw."));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None);

        ObjectResult obj = result.ShouldBeOfType<ObjectResult>();
        obj.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        ProblemDetails problem = obj.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe("urn:hexalith:eventstore:replay:apply-failed");
        problem.Extensions["status"]!.ToString().ShouldBe("Partial");
        problem.Extensions["lastAppliedSequenceNumber"].ShouldBe(3L);
    }

    [Fact]
    public async Task FailedReplay_NeverReturns200OkWithEmptyState() {
        // Negative-evidence guard (AC #4): a Failed replay must not surface as a 200 OK with {}.
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Failed(
                AggregateReconstructionErrorCategory.ApplyHandlerMissing,
                "Missing handler",
                failedSequenceNumber: 1,
                failedEventType: "BogusEvent"));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None);

        ObjectResult obj = result.ShouldBeOfType<ObjectResult>();
        obj.StatusCode.ShouldNotBe(StatusCodes.Status200OK);
        _ = obj.Value.ShouldBeOfType<ProblemDetails>();
    }

    [Fact]
    public async Task FailedReplay_ProblemDetailsAlwaysContainsReplayExtensionKeys() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = BuildReconstructor(
            AggregateReconstructionResult.Failed(AggregateReconstructionErrorCategory.Unexpected, "raw detail"));
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.GetAggregateStateAsync(_tenantId, _domain, _aggregateId, 1, CancellationToken.None);

        ProblemDetails problem = result.ShouldBeOfType<ObjectResult>().Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions.Keys.ShouldContain("status");
        problem.Extensions.Keys.ShouldContain("failedSequenceNumber");
        problem.Extensions.Keys.ShouldContain("failedEventType");
        problem.Extensions.Keys.ShouldContain("errorCategory");
        problem.Extensions.Keys.ShouldContain("message");
        problem.Extensions.Keys.ShouldContain("lastAppliedSequenceNumber");
        _ = problem.Detail.ShouldNotBeNull();
        problem.Detail.ShouldNotContain("raw detail");
        string extensionMessage = problem.Extensions["message"]!.ToString().ShouldNotBeNull();
        extensionMessage.ShouldNotContain("raw detail");
    }

    // ---------------------------------------------------------------
    // CausationChainView: confirms it intentionally does NOT depend on replay.
    // (No state reconstruction in this surface; only event linkage.)
    // ---------------------------------------------------------------

    [Fact]
    public async Task TraceCausationChainAsync_DoesNotInvokeReconstructor() {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        _ = actor.GetEventsAsync(0).Returns([BuildEnvelope(1)]);
        IAggregateStateReconstructor r = Substitute.For<IAggregateStateReconstructor>();
        AdminStreamQueryController controller = CreateController(actor, r);

        IActionResult result = await controller.TraceCausationChainAsync(_tenantId, _domain, _aggregateId, at: 1, ct: CancellationToken.None);

        _ = result.ShouldBeOfType<OkObjectResult>();
        _ = await r.DidNotReceiveWithAnyArgs().ReconstructAsync(
            default!, default!, default!, default, default, default, default);
    }
}
