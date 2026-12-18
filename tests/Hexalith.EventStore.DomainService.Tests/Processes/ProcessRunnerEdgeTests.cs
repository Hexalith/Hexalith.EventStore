using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Client.Effects;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Processes;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Failure classification, byte bounds, and per-envelope progress cases.</summary>
/// <remarks>Blocking adapter and control-read tests hold process-wide worker slots until their callbacks exit.</remarks>
[Collection("Process read slots")]
public sealed class ProcessRunnerEdgeTests
{
    private static readonly ProcessSource Source = new("tenant-a", "sample", "runner-edge");

    /// <summary>Stable gateway corruption is invalid source evidence, even without a returned page.</summary>
    [Theory]
    [InlineData(StreamReplayReasonCodes.MissingEvent, false)]
    [InlineData(StreamReplayReasonCodes.CorruptEvent, false)]
    [InlineData(StreamReplayReasonCodes.MissingEvent, true)]
    [InlineData(StreamReplayReasonCodes.CorruptEvent, true)]
    public async Task GatewayCorruptionQuarantinesWithUnknownPosition(string reason, bool codeOnly)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StreamReadPage>(codeOnly
                ? new EventStoreGatewayException(409, "synthetic corruption", code: reason)
                : new EventStoreGatewayException(409, "synthetic corruption", reasonCode: reason)));

        ProcessRunResult result = await Runner(store, options, gateway, Translator([]), Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.ReasonCode.ShouldBe("invalid-evidence");
        persisted.FailureSequence.ShouldBeNull();
    }

    /// <summary>Malformed gateway JSON is invalid source evidence, not a transient read outage.</summary>
    [Fact]
    public async Task MalformedGatewayJsonQuarantinesWithoutCheckpoint()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StreamReadPage>(new JsonException("Malformed synthetic gateway response.")));

        ProcessRunResult result = await Runner(store, options, gateway, Translator([]), Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(0);
        persisted.FailureSequence.ShouldBeNull();
        persisted.ReasonCode.ShouldBe("invalid-evidence");
    }

    /// <summary>Translator read-pool admission failure leaves a durable unresolved source at its old checkpoint.</summary>
    [Fact]
    public async Task TranslatorAdmissionFailurePersistsRetryEvidence()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<IReadOnlyList<ProcessEffect>>(new ProcessReadAdmissionException()));

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), translator, Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Retrying);
        result.ReasonCode.ShouldBe("read-worker-exhausted");
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(0);
        persisted.FailureSequence.ShouldBe(1);
    }

    /// <summary>Admission pressure leaves retry evidence and preserves the budget for genuine source failures.</summary>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 1)]
    public async Task ReadAdmissionPressureDoesNotParkSource(bool gatewayRefused, int priorAttempts)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 2 };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);

        if (priorAttempts != 0)
        {
            IProcessTranslator unavailable = Substitute.For<IProcessTranslator>();
            unavailable.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromException<IReadOnlyList<ProcessEffect>>(new TimeoutException("Synthetic translation outage.")));
            ProcessRunResult failed = await Runner(store, options, Gateway(OneEventPage()), unavailable, Delegation(), Submitter()).RunAsync(Source);
            failed.Status.ShouldBe(ProcessSourceStatus.Retrying);
            (await checkpoints.GetAsync(Source)).Attempts.ShouldBe(priorAttempts);
        }

        IEventStoreGatewayClient gateway = Gateway(OneEventPage());
        IProcessTranslator translator = Translator([]);
        if (gatewayRefused)
        {
            gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromException<StreamReadPage>(new ProcessReadAdmissionException()));
        }
        else
        {
            translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromException<IReadOnlyList<ProcessEffect>>(new ProcessReadAdmissionException()));
        }

        for (int attempt = 0; attempt < 3; attempt++)
        {
            ProcessRunResult deferred = await Runner(store, options, gateway, translator, Delegation(), Submitter()).RunAsync(Source);

            deferred.Status.ShouldBe(ProcessSourceStatus.Retrying);
            deferred.ReasonCode.ShouldBe("read-worker-exhausted");
            ProcessSourceState persisted = await checkpoints.GetAsync(Source);
            persisted.Status.ShouldBe(ProcessSourceStatus.Retrying);
            persisted.ReasonCode.ShouldBe("read-worker-exhausted");
            persisted.Attempts.ShouldBe(priorAttempts);
            persisted.Checkpoint.ShouldBe(0);
            persisted.FailureSequence.ShouldBe(!gatewayRefused || priorAttempts != 0 ? 1L : null);
        }

        ProcessRunResult resumed = await Runner(store, options, Gateway(OneEventPage()), Translator([]), Delegation(), Submitter()).RunAsync(Source);

        resumed.Status.ShouldBe(ProcessSourceStatus.Active);
        resumed.Checkpoint.ShouldBe(1);
        ProcessSourceState recovered = await checkpoints.GetAsync(Source);
        recovered.Checkpoint.ShouldBe(1);
        recovered.Attempts.ShouldBe(0);
        recovered.ReasonCode.ShouldBeNull();
        recovered.FailureSequence.ShouldBeNull();
    }

    /// <summary>Control-state admission can defer the plan or renewal without charging a retry or changing an effect on replay.</summary>
    [Theory]
    [InlineData("plan")]
    [InlineData("before-submit")]
    [InlineData("after-submit")]
    public async Task ControlReadAdmissionPreservesPlanAndEffectIdentity(string stage)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 1 };
        OneShotSourceReadAdmissionStore pressure = new(store, ProcessStateKeys.Source(Source));
        ProcessCheckpointStore checkpoints = new(pressure, Options.Create(options), TimeProvider.System);
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (stage == "plan")
                {
                    pressure.Arm();
                }

                return new ValueTask<IReadOnlyList<ProcessEffect>>([Effect([1])]);
            });
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (stage == "before-submit")
                {
                    pressure.Arm();
                }

                return Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token"));
            });
        List<TrustedEffectSubmission> submissions = [];
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                TrustedEffectSubmission submission = call.Arg<TrustedEffectSubmission>();
                submissions.Add(submission);
                if (stage == "after-submit" && submissions.Count == 1)
                {
                    pressure.Arm();
                }

                return Task.FromResult(new TrustedEffectResult(
                    EffectIdentityCodec.ComputeEffectId(submission.Identity), TrustedEffectDisposition.Success, false, null));
            });
        CheckpointedProcessRunner pressured = new(Gateway(OneEventPage()), translator, delegation, submitter, checkpoints, Options.Create(options));

        ProcessRunResult deferred = await pressured.RunAsync(Source);

        pressure.Fired.ShouldBeTrue();
        deferred.Status.ShouldBe(ProcessSourceStatus.Retrying);
        ProcessSourceState persisted = await checkpoints.GetAsync(Source);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Attempts.ShouldBe(0);
        persisted.ReasonCode.ShouldBe("read-worker-exhausted");
        persisted.FailureSequence.ShouldBe(1);
        if (stage == "plan")
        {
            persisted.PendingPlan.ShouldBeNull();
        }
        else
        {
            persisted.PendingPlan.ShouldNotBeNull().Sequence.ShouldBe(1);
        }
        submissions.Count.ShouldBe(stage == "after-submit" ? 1 : 0);

        IProcessTranslator resumedTranslator = Translator([Effect([1])]);
        ProcessRunResult resumed = await Runner(store, options, Gateway(OneEventPage()), resumedTranslator, Delegation(), submitter).RunAsync(Source);

        resumed.Status.ShouldBe(ProcessSourceStatus.Active);
        ProcessSourceState recovered = await checkpoints.GetAsync(Source);
        recovered.Checkpoint.ShouldBe(1);
        recovered.Attempts.ShouldBe(0);
        recovered.PendingPlan.ShouldBeNull();
        submissions.Count.ShouldBe(stage == "after-submit" ? 2 : 1);
        if (stage != "plan")
        {
            _ = resumedTranslator.DidNotReceive().TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>());
        }

        if (stage == "after-submit")
        {
            submissions[0].Identity.ShouldBe(submissions[1].Identity);
            submissions[0].MessageId.ShouldBe(submissions[1].MessageId);
            submissions[0].CommandType.ShouldBe(submissions[1].CommandType);
            submissions[0].CommandPayload.ShouldBe(submissions[1].CommandPayload);
        }
    }

    /// <summary>Read outages retain a known failed envelope so alternating failures exhaust one retry budget.</summary>
    [Fact]
    public async Task AlternatingReadAndEnvelopeFailuresReachParked()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 3 };
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<IReadOnlyList<ProcessEffect>>(new TimeoutException("Synthetic translation outage.")));
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        int reads = 0;
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => ++reads == 2
                ? Task.FromException<StreamReadPage>(new TimeoutException("Synthetic read outage."))
                : Task.FromResult(OneEventPage()));
        CheckpointedProcessRunner runner = Runner(store, options, gateway, translator, Delegation(), Submitter());

        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Parked);

        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Attempts.ShouldBe(3);
        persisted.FailureSequence.ShouldBe(1);
    }

    /// <summary>An unknown receipt enum is invalid target evidence even when its effect ID matches.</summary>
    [Fact]
    public async Task UndefinedReceiptDispositionQuarantinesWithoutCheckpoint()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                TrustedEffectSubmission submission = call.Arg<TrustedEffectSubmission>();
                return Task.FromResult(new TrustedEffectResult(EffectIdentityCodec.ComputeEffectId(submission.Identity),
                    (TrustedEffectDisposition)999, false, null));
            });

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).ReasonCode.ShouldBe("invalid-receipt");
    }

    /// <summary>A lease-release store fault cannot turn a committed checkpoint into a failed run.</summary>
    [Fact]
    public async Task ReleaseFailureDoesNotReplaceSuccessfulRunResult()
    {
        InMemoryReadModelStore durable = new();
        EventStoreProcessOptions options = new();
        FaultInjectingProcessStore fault = new(durable, (key, value) => key == ProcessStateKeys.Source(Source)
            && value is ProcessSourceState { Owner: null, Checkpoint: 1 });
        ProcessCheckpointStore checkpoints = new(fault, Options.Create(options), TimeProvider.System);
        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), Translator([]), Delegation(), Submitter(), checkpoints, Options.Create(options));

        ProcessRunResult result = await runner.RunAsync(Source);

        fault.Fired.ShouldBeTrue();
        result.Status.ShouldBe(ProcessSourceStatus.Active);
        result.Checkpoint.ShouldBe(1);
        (await new ProcessCheckpointStore(durable, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(1);
    }

    /// <summary>A repeated translation failure at the same validated head consumes the hot retry budget.</summary>
    [Fact]
    public async Task SameHeadTranslationFailuresReachParked()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 3 };
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<IReadOnlyList<ProcessEffect>>(new TimeoutException("Synthetic repeat failure.")));
        CheckpointedProcessRunner runner = Runner(store, options, Gateway(OneEventPage()), translator, Delegation(), Submitter());

        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Parked);

        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Attempts.ShouldBe(3);
        persisted.FailureSequence.ShouldBe(1);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Parked);
        await translator.Received(3).TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Delegation and target outages at one envelope also consume the same durable retry budget.</summary>
    [Theory]
    [InlineData("delegation")]
    [InlineData("target")]
    public async Task SameHeadEffectFailuresReachParked(string failure)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 3 };
        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();
        if (failure == "delegation")
            delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<TrustedEffectContext>(new TimeoutException("Synthetic delegation outage.")));
        else
            submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<TrustedEffectResult>(new TimeoutException("Synthetic target outage.")));
        CheckpointedProcessRunner runner = Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter);

        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Parked);

        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Attempts.ShouldBe(3);
        persisted.FailureSequence.ShouldBe(1);
        persisted.Checkpoint.ShouldBe(0);
    }

    /// <summary>An empty head cannot erase unresolved evidence for an envelope already seen at this checkpoint.</summary>
    [Fact]
    public async Task EmptyHeadAfterEnvelopeFailureQuarantinesMissingEvidence()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IProcessTranslator failing = Substitute.For<IProcessTranslator>();
        failing.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<IReadOnlyList<ProcessEffect>>(new TimeoutException("Synthetic translation outage.")));
        (await Runner(store, options, Gateway(OneEventPage()), failing, Delegation(), Submitter()).RunAsync(Source))
            .Status.ShouldBe(ProcessSourceStatus.Retrying);
        StreamReadPage empty = new(Source.Tenant, Source.Domain, Source.Aggregate, [],
            new StreamReadMetadata(0, null, null, 0, 0, false, null));

        ProcessRunResult result = await Runner(store, options, Gateway(empty), Translator([]), Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(0);
        persisted.FailureSequence.ShouldBe(1);
    }

    /// <summary>A blocking adapter is isolated before it returns its task.</summary>
    [Fact]
    public async Task SynchronouslyBlockingTranslatorCannotHoldSourceDeadline()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(100),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(800),
            MaxEffectsPerEnvelope = 1,
        };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                release.Task.GetAwaiter().GetResult();
                return new ValueTask<IReadOnlyList<ProcessEffect>>([]);
            });

        try
        {
            ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), translator, Delegation(), Submitter())
                .RunAsync(Source).WaitAsync(TimeSpan.FromSeconds(2));
            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(0);
        }
        finally
        {
            release.SetResult();
        }
    }

    /// <summary>Moving wall time backwards does not extend the source service quantum.</summary>
    [Fact]
    public async Task BackwardWallClockMoveDoesNotExtendSourceQuantum()
    {
        InMemoryReadModelStore store = new();
        ManualProcessTimeProvider time = new(DateTimeOffset.UtcNow);
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(200),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(1600),
            MaxEffectsPerEnvelope = 1,
        };
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                time.MoveWallClock(TimeSpan.FromHours(-1));
                time.Advance(TimeSpan.FromSeconds(2));
                return new ValueTask<IReadOnlyList<ProcessEffect>>([]);
            });
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), time);
        CheckpointedProcessRunner runner = new(Gateway(TwoEventPage()), translator, Delegation(), Submitter(), checkpoints, Options.Create(options), time);

        ProcessRunResult result = await runner.RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Incomplete);
        result.Checkpoint.ShouldBe(1);
        (await checkpoints.GetAsync(Source)).Checkpoint.ShouldBe(1);
    }

    /// <summary>A target sees durable incomplete coverage, including on the first effect of an active source.</summary>
    [Fact]
    public async Task FirstEffectSeesReadinessInvalidated()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        await checkpoints.EnsureCandidateAsync(Source);
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        ProcessSweepState acquired = (await sweeps.AcquireAsync()).ShouldNotBeNull();
        ProcessSweepState completed = await sweeps.UpdateOwnedAsync(acquired, state => state with
        {
            Complete = true,
            CatalogComplete = true,
            CandidatesComplete = true,
            LastCompleteAt = DateTimeOffset.UtcNow,
        });
        await sweeps.ReleaseAsync(completed);
        (await new ProcessReadinessHealthCheck(sweeps, Options.Create(options), TimeProvider.System)
            .CheckHealthAsync(new HealthCheckContext())).Status.ShouldBe(HealthStatus.Healthy);

        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            ProcessSourceState source = store.Snapshot<ProcessSourceState>(options.StateStoreName, ProcessStateKeys.Source(Source)).ShouldNotBeNull();
            source.Status.ShouldBe(ProcessSourceStatus.Incomplete);
            ProcessSweepState sweep = store.Snapshot<ProcessSweepState>(options.StateStoreName, ProcessStateKeys.Sweep).ShouldNotBeNull();
            sweep.Complete.ShouldBeFalse();
            sweep.PendingTransitions.ShouldContainKey(ProcessStateKeys.SourceId(Source));
            TrustedEffectSubmission submission = call.Arg<TrustedEffectSubmission>();
            return Task.FromResult(new TrustedEffectResult(EffectIdentityCodec.ComputeEffectId(submission.Identity), TrustedEffectDisposition.Success, false, null));
        });

        (await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter).RunAsync(Source)).Checkpoint.ShouldBe(1);
    }

    /// <summary>A recovered nonempty head starts a fresh hot retry budget.</summary>
    [Fact]
    public async Task ValidatedHeadResetsPriorRetryAttempts()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 3 };
        IEventStoreGatewayClient failed = Substitute.For<IEventStoreGatewayClient>();
        failed.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StreamReadPage>(new HttpRequestException("synthetic outage")));
        CheckpointedProcessRunner retry = Runner(store, options, failed, Translator([]), Delegation(), Submitter());
        (await retry.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await retry.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);

        IProcessTranslator timedOut = Substitute.For<IProcessTranslator>();
        timedOut.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IReadOnlyList<ProcessEffect>>(Task.FromException<IReadOnlyList<ProcessEffect>>(new TimeoutException("synthetic"))));
        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), timedOut, Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Attempts.ShouldBe(1);
    }

    /// <summary>A changed retry budget parks persisted exhausted work before a new source read.</summary>
    [Fact]
    public async Task LoweredRetryLimitParksPersistedRetryingSourceBeforeRead()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions oldOptions = new() { RetryLimit = 3 };
        IEventStoreGatewayClient failedGateway = Substitute.For<IEventStoreGatewayClient>();
        failedGateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<StreamReadPage>(new HttpRequestException("synthetic outage")));
        CheckpointedProcessRunner oldRunner = Runner(store, oldOptions, failedGateway, Translator([]), Delegation(), Submitter());
        (await oldRunner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await oldRunner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Retrying);

        EventStoreProcessOptions lowered = new() { RetryLimit = 2 };
        IEventStoreGatewayClient newGateway = Gateway(OneEventPage());
        ProcessRunResult result = await Runner(store, lowered, newGateway, Translator([]), Delegation(), Submitter()).RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Parked);
        result.Checkpoint.ShouldBe(0);
        (await new ProcessCheckpointStore(store, Options.Create(lowered), TimeProvider.System).GetAsync(Source)).Attempts.ShouldBe(3);
        _ = newGateway.DidNotReceive().ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A crash after marking an envelope incomplete does not bypass a lowered retry limit.</summary>
    [Fact]
    public async Task LoweredRetryLimitParksPersistedIncompleteSourceBeforeRead()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { RetryLimit = 2 };
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Source(Source),
            new ProcessSourceState(1, Source, 0, ProcessSourceStatus.Incomplete, 2, 1, null,
                null, null, 0, 0, DateTimeOffset.UtcNow));
        IEventStoreGatewayClient gateway = Gateway(OneEventPage());

        ProcessRunResult result = await Runner(store, options, gateway, Translator([]), Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Parked);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(0);
        _ = gateway.DidNotReceive().ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A translator deadline is an operational retry, not evidence of an unknown source event.</summary>
    [Fact]
    public async Task TranslationTimeoutRetriesWithoutQuarantine()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromMilliseconds(100) };
        TaskCompletionSource<IReadOnlyList<ProcessEffect>> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<IReadOnlyList<ProcessEffect>>(held.Task));

        try
        {
            ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), translator, Delegation(), Submitter()).RunAsync(Source);
            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            result.Checkpoint.ShouldBe(0);
            (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).ReasonCode.ShouldBe("translation-timeout");
        }
        finally
        {
            held.TrySetResult([]);
        }
    }

    /// <summary>Caller cancellation during pure translation or target submission does not consume retry budget.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelledRunDoesNotRecordOperationalFailure(bool duringSubmission)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromSeconds(5) };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        await checkpoints.EnsureCandidateAsync(Source);
        ProcessSourceState initial = new(1, Source, 0, ProcessSourceStatus.Incomplete, 0, null, null,
            null, null, 0, 0, DateTimeOffset.UtcNow);
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Source(Source), initial);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(call => duringSubmission
                ? new ValueTask<IReadOnlyList<ProcessEffect>>([Effect([1])])
                : new ValueTask<IReadOnlyList<ProcessEffect>>(WaitForTranslationCancellationAsync(call.Arg<CancellationToken>(), entered)));
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call => WaitForSubmissionCancellationAsync(call.Arg<CancellationToken>(), entered));
        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), translator, Delegation(), submitter,
            checkpoints, Options.Create(options));
        using CancellationTokenSource cancellation = new();

        Task<ProcessRunResult> running = runner.RunAsync(Source, cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => running);

        ProcessSourceState after = await checkpoints.GetAsync(Source);
        after.Checkpoint.ShouldBe(initial.Checkpoint);
        after.Status.ShouldBe(initial.Status);
        after.Attempts.ShouldBe(initial.Attempts);
        after.ReasonCode.ShouldBe(initial.ReasonCode);
        after.Owner.ShouldBeNull();
        after.LeaseUntil.ShouldBeNull();
        ProcessSourceState reacquired = (await checkpoints.AcquireAsync(Source)).ShouldNotBeNull();
        reacquired.Fence.ShouldBeGreaterThan(after.Fence);
        await checkpoints.ReleaseAsync(reacquired);
        (await Runner(store, options, Gateway(OneEventPage()), Translator([]), Delegation(), Submitter()).RunAsync(Source)).Checkpoint.ShouldBe(1);
    }

    /// <summary>A committed effect survives caller cancellation and replays under its original identity.</summary>
    [Fact]
    public async Task CancelledSubmissionAfterCommitReplaysOneDurableEffect()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromSeconds(5) };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        TaskCompletionSource committed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        HashSet<string> durable = [];
        List<string> submitted = [];
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string id = EffectIdentityCodec.ComputeEffectId(call.Arg<TrustedEffectSubmission>().Identity);
                submitted.Add(id);
                bool replayed = !durable.Add(id);
                if (!replayed) return WaitForSubmissionCancellationAsync(call.Arg<CancellationToken>(), committed);
                return Task.FromResult(new TrustedEffectResult(id, TrustedEffectDisposition.Success, true, null));
            });
        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter,
            checkpoints, Options.Create(options));
        using CancellationTokenSource cancellation = new();

        Task<ProcessRunResult> first = runner.RunAsync(Source, cancellation.Token);
        await committed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        cancellation.Cancel();
        await Should.ThrowAsync<OperationCanceledException>(() => first);
        (await checkpoints.GetAsync(Source)).Checkpoint.ShouldBe(0);

        (await runner.RunAsync(Source)).Checkpoint.ShouldBe(1);
        submitted.Count.ShouldBe(2);
        submitted[1].ShouldBe(submitted[0]);
        durable.Count.ShouldBe(1);
    }

    /// <summary>A delegation provider conflict is retryable and must never be labeled a target conflict.</summary>
    [Fact]
    public async Task DelegationConflictRetriesBeforeTargetSubmission()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<TrustedEffectContext>(new HttpRequestException("synthetic delegation conflict", null, HttpStatusCode.Conflict)));
        ITrustedEffectSubmitter submitter = Submitter();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter).RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Retrying);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).ReasonCode.ShouldBe("delegation-unavailable");
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A missing delegation is an unavailable credential and never reaches the target.</summary>
    [Fact]
    public async Task NullDelegationRetriesBeforeTargetSubmission()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TrustedEffectContext>(null!));
        ITrustedEffectSubmitter submitter = Submitter();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Retrying);
        result.Checkpoint.ShouldBe(0);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).ReasonCode.ShouldBe("delegation-unavailable");
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A delegation for another cause cannot submit this envelope and remains recoverable.</summary>
    [Theory]
    [InlineData("other-message")]
    [InlineData("")]
    [InlineData(null)]
    public async Task MismatchedDelegationCausationRetriesBeforeSubmission(string? causation)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TrustedEffectContext("synthetic", "process", causation!, "token")));
        ITrustedEffectSubmitter submitter = Submitter();
        CheckpointedProcessRunner runner = Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter);
        ProcessRunResult result = await runner.RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Retrying);
        result.Checkpoint.ShouldBe(0);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Attempts.ShouldBe(1);
        persisted.ReasonCode.ShouldBe("delegation-unavailable");
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token")));
        (await runner.RunAsync(Source)).Checkpoint.ShouldBe(1);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Active);
    }

    /// <summary>A null receipt is invalid target evidence and cannot advance the checkpoint.</summary>
    [Fact]
    public async Task NullReceiptQuarantinesWithoutCheckpoint()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TrustedEffectResult>(null!));

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter).RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).ReasonCode.ShouldBe("invalid-receipt");
    }

    /// <summary>A command that cannot fit with any delegation stops before delegation or transport.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IntrinsicallyOversizedEffectStopsWithoutLosingAStoredPlan(bool hasRetainedPlan)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxCommandBytesPerEnvelope = 1024 * 1024,
            OperationTimeout = TimeSpan.FromSeconds(5),
        };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        ProcessEffect effect = Effect(new byte[800_000]);
        IEventStoreGatewayClient gateway = Gateway(OneEventPage());
        IProcessDelegationProvider delegation = Delegation();
        ProcessEnvelopePlan? retained = null;
        if (hasRetainedPlan)
        {
            ITrustedEffectSubmitter earlierSubmitter = Substitute.For<ITrustedEffectSubmitter>();
            earlierSubmitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<TrustedEffectResult>(new HttpRequestException("Simulated ambiguous transport loss.")));
            (await Runner(store, options, gateway, Translator([effect]), Delegation(), earlierSubmitter).RunAsync(Source))
                .Status.ShouldBe(ProcessSourceStatus.Retrying);
            retained = (await checkpoints.GetAsync(Source)).PendingPlan.ShouldNotBeNull();
        }

        await using WebApplication transport = CreateEffectTransport(
            _ => throw new InvalidOperationException("The oversized request must not reach transport."));
        await transport.StartAsync(TestContext.Current.CancellationToken);
        using HttpClient http = transport.GetTestClient();
        IProcessTranslator translator = Translator([effect]);
        ProcessRunResult result = await Runner(store, options, gateway, translator, delegation, new HttpTrustedEffectSubmitter(http)).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        ProcessSourceState saved = await checkpoints.GetAsync(Source);
        saved.Checkpoint.ShouldBe(0);
        saved.ReasonCode.ShouldBe("effect-request-too-large");
        saved.FailureSequence.ShouldBe(1);
        saved.Attempts.ShouldBe(hasRetainedPlan ? 1 : 0);
        _ = delegation.DidNotReceive().CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        if (retained is null)
        {
            saved.PendingPlan.ShouldBeNull();
        }
        else
        {
            saved.PendingPlan.ShouldNotBeNull().EvidenceDigest.ShouldBe(retained.EvidenceDigest);
            saved.PendingPlan.Effects.Single().CommandPayload.ShouldBe(retained.Effects.Single().CommandPayload);
            _ = translator.DidNotReceive().TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>());
        }
    }

    /// <summary>The HTTP client admits exactly 1 MiB of JSON and refuses one additional delegation byte locally.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task TrustedEffectUsesExactRequestBodyLimit(int excessBytes)
    {
        const string purpose = "process/λ";
        const string causationId = "message-1";
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxCommandBytesPerEnvelope = 1024 * 1024,
            OperationTimeout = TimeSpan.FromSeconds(5),
        };
        ProcessEffect effect = Effect(new byte[780_000]) with { CommandType = "Do<\"é>" };
        var identity = new EffectIdentity(Source.Tenant, Source.Domain, Source.Aggregate, 1, effect.Kind,
            effect.TargetDomain, effect.TargetAggregate, effect.Ordinal);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        var submission = new TrustedEffectSubmission(identity, effect.CommandType, effect.CommandPayload, messageId, messageId);
        var incompleteRequest = new TrustedEffectSubmitRequest(submission, purpose, causationId, string.Empty);
        int tokenBytes = TrustedEffectSubmitRequest.MaximumBodyBytes
            - JsonSerializer.SerializeToUtf8Bytes(incompleteRequest, JsonSerializerOptions.Web).Length;
        string token = new('a', tokenBytes + excessBytes);
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), causationId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TrustedEffectContext("synthetic", purpose, causationId, token)));

        int requests = 0;
        await using WebApplication transport = CreateEffectTransport(async context =>
        {
            Interlocked.Increment(ref requests);
            context.Request.Path.Value.ShouldBe("/" + HttpTrustedEffectSubmitter.Route);
            context.Request.ContentLength.ShouldBe(TrustedEffectSubmitRequest.MaximumBodyBytes);
            TrustedEffectSubmitRequest received = (await context.Request.ReadFromJsonAsync<TrustedEffectSubmitRequest>()).ShouldNotBeNull();
            received.Submission.CommandPayload.ShouldBe(effect.CommandPayload);
            received.Submission.CommandType.ShouldBe(effect.CommandType);
            received.Purpose.ShouldBe(purpose);
            received.CausationId.ShouldBe(causationId);
            received.DelegationToken.ShouldBe(token);
            await context.Response.WriteAsJsonAsync(new TrustedEffectResult(
                EffectIdentityCodec.ComputeEffectId(received.Submission.Identity), TrustedEffectDisposition.Success, false, null));
        });
        await transport.StartAsync(TestContext.Current.CancellationToken);
        using HttpClient http = transport.GetTestClient();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([effect]), delegation,
            new HttpTrustedEffectSubmitter(http)).RunAsync(Source);

        ProcessSourceState saved = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        saved.Attempts.ShouldBe(0);
        if (excessBytes == 0)
        {
            requests.ShouldBe(1);
            result.Status.ShouldBe(ProcessSourceStatus.Active);
            saved.Checkpoint.ShouldBe(1);
            saved.PendingPlan.ShouldBeNull();
            saved.ReasonCode.ShouldBeNull();
        }
        else
        {
            requests.ShouldBe(0);
            result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
            saved.Checkpoint.ShouldBe(0);
            saved.PendingPlan.ShouldNotBeNull().Effects.Single().CommandPayload.ShouldBe(effect.CommandPayload);
            saved.ReasonCode.ShouldBe("effect-request-too-large");
            saved.FailureSequence.ShouldBe(1);
        }
    }

    /// <summary>The command name is part of the translated byte budget.</summary>
    [Fact]
    public async Task OversizedEncodedCommandTypeQuarantinesBeforeSubmission()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { MaxCommandBytesPerEnvelope = 8, MaxCommandBytesPerPage = 8 };
        ITrustedEffectSubmitter submitter = Submitter();
        ProcessEffect effect = Effect([]) with { CommandType = "ééééé" };

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([effect]), Delegation(), submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>The complete serialized envelope, including metadata, is bounded before translation.</summary>
    [Fact]
    public async Task OversizedEnvelopeMetadataQuarantinesBeforeTranslation()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { MaxEventBytes = 256, MaxPageBytes = 1024 };
        StreamReadEvent oversized = new(1, new string('E', 512), [1], "json", 1, "message-1", null, null, DateTimeOffset.UtcNow, null);
        StreamReadPage page = new(Source.Tenant, Source.Domain, Source.Aggregate, [oversized],
            new StreamReadMetadata(0, null, 1, 1, 1, false, null));
        IProcessTranslator translator = Translator([]);

        ProcessRunResult result = await Runner(store, options, Gateway(page), translator, Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        _ = translator.DidNotReceive().TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A raw payload at the producer ceiling survives base64 expansion and reaches a durable checkpoint.</summary>
    [Fact]
    public async Task MaximumProducerPayloadAdvancesCheckpointWithLargerEnvelopeBudget()
    {
        const int producerPayloadLimit = 1024 * 1024;
        const string emptyEventJson = """{"Value":""}""";
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new { Value = new string('x', producerPayloadLimit - emptyEventJson.Length) });
        payload.Length.ShouldBe(producerPayloadLimit);
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { MaxEventBytes = 2 * 1024 * 1024 };
        options.Validate().ShouldBeEmpty();
        StreamReadPage page = OneEventPage();
        StreamReadEvent envelope = page.Events[0] with { Payload = payload };
        page = page with { Events = [envelope] };
        JsonSerializer.SerializeToUtf8Bytes(envelope).Length.ShouldBeGreaterThan(producerPayloadLimit);
        IProcessTranslator translator = Translator([]);

        ProcessRunResult result = await Runner(store, options, Gateway(page), translator, Delegation(), Submitter()).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Active);
        _ = translator.Received(1).TranslateAsync(Source, envelope, Arg.Any<CancellationToken>());
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(1);
        persisted.ReasonCode.ShouldBeNull();
    }

    /// <summary>Configuration rejects envelope ceilings above the supported memory budget.</summary>
    [Fact]
    public void EventByteBudgetRejectsValuesAboveTwoMiB()
    {
        EventStoreProcessOptions options = new() { MaxEventBytes = (2 * 1024 * 1024) + 1 };

        options.Validate().ShouldContain(error => error.StartsWith("MaxEventBytes ", StringComparison.Ordinal));
    }

    /// <summary>The target command and delegation causation come from the translated command and source envelope.</summary>
    [Fact]
    public async Task SubmissionUsesTranslatedCommandTypeAndSourceMessageCausation()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        ProcessEffect effect = Effect([1]) with { CommandType = "ApplySynthetic" };
        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();

        (await Runner(store, options, Gateway(OneEventPage()), Translator([effect]), delegation, submitter).RunAsync(Source)).Checkpoint.ShouldBe(1);

        await delegation.Received(1).CreateAsync(
            Arg.Is<TrustedEffectSubmission>(submission => submission.CommandType == "ApplySynthetic"),
            "message-1", Arg.Any<CancellationToken>());
        await submitter.Received(1).SubmitAsync(
            Arg.Is<TrustedEffectSubmission>(submission => submission.CommandType == "ApplySynthetic"),
            Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Command-byte admission requests a smaller page and makes valid work durable.</summary>
    [Fact]
    public async Task CumulativeCommandBytesYieldBeforeSecondValidEnvelope()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { MaxCommandBytesPerEnvelope = 5, MaxCommandBytesPerPage = 6 };
        ITrustedEffectSubmitter submitter = Submitter();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            StreamReadRequest request = call.Arg<StreamReadRequest>();
            request.PageSize.ShouldBe(1);
            long next = request.FromSequence + 1;
            StreamReadEvent[] events = [new(next, "SyntheticEvent", [123], "json", 1, $"message-{next}", null, null, DateTimeOffset.UtcNow, null)];
            return Task.FromResult(new StreamReadPage(Source.Tenant, Source.Domain, Source.Aggregate, events,
                new StreamReadMetadata(request.FromSequence, null, next, 2, 1, next < 2, null)));
        });
        CheckpointedProcessRunner runner = Runner(store, options, gateway, Translator([Effect([1, 2, 3])]), Delegation(), submitter);
        (await runner.RunAsync(Source)).Checkpoint.ShouldBe(1);
        ProcessRunResult result = await runner.RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Active);
        result.Checkpoint.ShouldBe(2);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Checkpoint.ShouldBe(2);
        persisted.ReasonCode.ShouldBeNull();
        await submitter.Received(2).SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>The source-byte budget caps the gateway request independently of command-byte admission.</summary>
    [Fact]
    public async Task SourceByteBudgetRequestsOneEnvelopeAndAdvancesAcrossPages()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxEventBytes = 1024,
            MaxPageBytes = 1100,
            MaxCommandBytesPerEnvelope = 1,
            MaxCommandBytesPerPage = 1024,
        };
        var cursors = new List<long>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            StreamReadRequest request = call.Arg<StreamReadRequest>();
            request.PageSize.ShouldBe(1);
            cursors.Add(request.FromSequence);
            long next = request.FromSequence + 1;
            StreamReadEvent[] events = [new(next, "SyntheticEvent", [1, 2, 3], "json", 1,
                $"message-{next}", null, null, DateTimeOffset.UtcNow, null)];
            return Task.FromResult(new StreamReadPage(Source.Tenant, Source.Domain, Source.Aggregate, events,
                new StreamReadMetadata(request.FromSequence, null, next, 2, 1, next < 2, null)));
        });
        CheckpointedProcessRunner runner = Runner(store, options, gateway, Translator([]), Delegation(), Submitter());

        (await runner.RunAsync(Source)).Status.ShouldBe(ProcessSourceStatus.Incomplete);
        ProcessRunResult final = await runner.RunAsync(Source);

        final.Status.ShouldBe(ProcessSourceStatus.Active);
        final.Checkpoint.ShouldBe(2);
        cursors.ShouldBe([0L, 1L]);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(2);
    }

    /// <summary>A slow delegation cannot submit with the source lease close to expiry.</summary>
    [Fact]
    public async Task DelegationRenewsSourceLeaseImmediatelyBeforeTargetSubmission()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(100),
            LeaseDuration = TimeSpan.FromMilliseconds(300),
        };
        options.Validate().ShouldBeEmpty();
        ManualProcessTimeProvider clock = new(DateTimeOffset.UtcNow);
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), clock);
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            clock.Advance(TimeSpan.FromMilliseconds(240));
            return Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token"));
        });
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            ProcessSourceState state = store.Snapshot<ProcessSourceState>(options.StateStoreName, ProcessStateKeys.Source(Source)).ShouldNotBeNull();
            (state.LeaseUntil.ShouldNotBeNull() - clock.GetUtcNow()).ShouldBeGreaterThan(TimeSpan.FromMilliseconds(100));
            TrustedEffectSubmission submission = call.Arg<TrustedEffectSubmission>();
            clock.Advance(TimeSpan.FromMilliseconds(270));
            return Task.FromResult(new TrustedEffectResult(EffectIdentityCodec.ComputeEffectId(submission.Identity), TrustedEffectDisposition.Success, false, null));
        });
        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter, checkpoints, Options.Create(options));

        (await runner.RunAsync(Source)).Checkpoint.ShouldBe(1);
        await submitter.Received(1).SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A target that completes after its deadline cannot advance the source; replay uses the same effect identity.</summary>
    [Fact]
    public async Task LateTargetCompletionLeavesCheckpointForDeterministicReplay()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromMilliseconds(150) };
        TaskCompletionSource<TrustedEffectResult> late = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> effectIds = [];
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string effectId = EffectIdentityCodec.ComputeEffectId(call.Arg<TrustedEffectSubmission>().Identity);
                effectIds.Add(effectId);
                return effectIds.Count == 1
                    ? late.Task
                    : Task.FromResult(new TrustedEffectResult(effectId, TrustedEffectDisposition.Success, true, null));
            });
        CheckpointedProcessRunner runner = Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter);

        ProcessRunResult first = await runner.RunAsync(Source);
        first.Status.ShouldBe(ProcessSourceStatus.Retrying);
        first.ReasonCode.ShouldBe("effect-unknown");
        first.Checkpoint.ShouldBe(0);
        late.SetResult(new TrustedEffectResult(effectIds[0], TrustedEffectDisposition.Success, false, null));
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(0);

        ProcessRunResult replay = await runner.RunAsync(Source);
        replay.Checkpoint.ShouldBe(1);
        replay.Status.ShouldBe(ProcessSourceStatus.Active);
        effectIds.Count.ShouldBe(2);
        effectIds[1].ShouldBe(effectIds[0]);
    }

    /// <summary>Zero freshness slack cannot admit any supported catalog.</summary>
    [Fact]
    public void EqualReadinessAgeAndIntervalIsRejected()
    {
        EventStoreProcessOptions options = new()
        {
            ReconciliationInterval = TimeSpan.FromSeconds(30),
            ReadinessMaxAge = TimeSpan.FromSeconds(30),
        };

        options.Validate().ShouldContain(error => error.Contains("ReadinessMaxAge", StringComparison.Ordinal));
    }

    /// <summary>Two valid translations may exceed one operation timeout in total while each envelope still commits.</summary>
    [Fact]
    public async Task MultiEnvelopeTranslationMakesDurableProgressAcrossOperationDeadlines()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromMilliseconds(500), PageSize = 2 };
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(call => new ValueTask<IReadOnlyList<ProcessEffect>>(DelayedEmptyAsync(call.Arg<CancellationToken>())));

        ProcessRunResult result = await Runner(store, options, Gateway(TwoEventPage()), translator, Delegation(), Submitter()).RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Active);
        result.Checkpoint.ShouldBe(2);
        result.Processed.ShouldBe(2);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(2);
    }

    /// <summary>A finite source service quantum yields only after a durable checkpoint, then resumes the remainder.</summary>
    [Fact]
    public async Task SourceServiceQuantumYieldsAndResumesAfterCheckpoint()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(500),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(4500),
            MaxEffectsPerEnvelope = 1,
            MaxEnvelopesPerRun = 20,
            PageSize = 20,
            MaxCommandBytesPerEnvelope = 32 * 1024,
        };
        options.Validate().ShouldBeEmpty();
        var cursors = new List<long>();
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            StreamReadRequest request = call.Arg<StreamReadRequest>();
            cursors.Add(request.FromSequence);
            StreamReadEvent[] events = Enumerable.Range(checked((int)request.FromSequence + 1), 20 - (int)request.FromSequence)
                .Select(sequence => new StreamReadEvent(sequence, "SyntheticEvent", [123], "json", 1,
                    $"message-{sequence}", null, null, DateTimeOffset.UtcNow, null)).ToArray();
            return Task.FromResult(new StreamReadPage(Source.Tenant, Source.Domain, Source.Aggregate, events,
                new StreamReadMetadata(request.FromSequence, null, 20, 20, events.Length, false, null)));
        });
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(call => new ValueTask<IReadOnlyList<ProcessEffect>>(DelayedEmptyAsync(call.Arg<CancellationToken>())));
        CheckpointedProcessRunner runner = Runner(store, options, gateway, translator, Delegation(), Submitter());

        ProcessRunResult first = await runner.RunAsync(Source);
        first.Status.ShouldBe(ProcessSourceStatus.Incomplete);
        first.Checkpoint.ShouldBeGreaterThan(0);
        first.Checkpoint.ShouldBeLessThan(20);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(first.Checkpoint);

        ProcessRunResult resumed = await runner.RunAsync(Source);
        for (int pass = 0; pass < 3 && resumed.Checkpoint < 20; pass++)
            resumed = await runner.RunAsync(Source);

        resumed.Checkpoint.ShouldBe(20);
        resumed.Status.ShouldBe(ProcessSourceStatus.Active);
        cursors[0].ShouldBe(0);
        cursors[1].ShouldBe(first.Checkpoint);
        (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source)).Checkpoint.ShouldBe(20);
    }

    /// <summary>A real plan-persist/cancel crash cannot become healthy when the authoritative source disappears.</summary>
    [Fact]
    public async Task EmptyHeadQuarantinesAuthenticPendingPlanAfterCancellation()
    {
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions();
        using var cancellation = new CancellationTokenSource();
        var delegation = Delegation();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            cancellation.Cancel();
            return Task.FromCanceled<TrustedEffectContext>(cancellation.Token);
        });
        var submitter = Submitter();
        await Should.ThrowAsync<OperationCanceledException>(() => Runner(store, options, Gateway(OneEventPage()),
            Translator([Effect([1])]), delegation, submitter).RunAsync(Source, cancellation.Token));
        var checkpoints = new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System);
        ProcessSourceState before = await checkpoints.GetAsync(Source);
        before.PendingPlan.ShouldNotBeNull().Sequence.ShouldBe(1);
        before.FailureSequence.ShouldBeNull();
        var empty = new StreamReadPage(Source.Tenant, Source.Domain, Source.Aggregate, [],
            new StreamReadMetadata(0, null, null, 0, 0, false, null));
        ProcessRunResult result = await Runner(store, options, Gateway(empty), Translator([]), Delegation(), submitter).RunAsync(Source);
        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        ProcessSourceState after = await checkpoints.GetAsync(Source);
        after.Checkpoint.ShouldBe(0);
        JsonSerializer.Serialize(after.PendingPlan).ShouldBe(JsonSerializer.Serialize(before.PendingPlan));
        after.ReasonCode.ShouldBe("invalid-evidence");
        after.FailureSequence.ShouldBe(1);
        submitter.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>A blocking or lazy returned effect collection is bounded by the translation read deadline.</summary>
    /// <param name="stage">The collection access or enumeration stage that blocks synchronously.</param>
    [Theory]
    [InlineData("count")]
    [InlineData("get-enumerator")]
    [InlineData("move-next")]
    [InlineData("current")]
    public async Task BlockingTranslatedEffectCollectionTimesOutInsideTranslationDeadline(string stage)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(100),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(800),
            MaxEffectsPerEnvelope = 2,
        };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ProcessEffect[] items =
        [
            Effect([1]),
            Effect([2]) with { Ordinal = 1 },
        ];
        BlockingProcessEffectList collection = new(
            items,
            onCount: stage == "count" ? () => release.Task.GetAwaiter().GetResult() : null,
            onGetEnumerator: stage == "get-enumerator" ? () => release.Task.GetAwaiter().GetResult() : null,
            onMoveNext: stage == "move-next" ? index => { if (index == 1) release.Task.GetAwaiter().GetResult(); } : null,
            onCurrent: stage == "current" ? index => { if (index == 0) release.Task.GetAwaiter().GetResult(); } : null);
        ITrustedEffectSubmitter submitter = Submitter();

        try
        {
            ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator(collection), Delegation(), submitter)
                .RunAsync(Source).WaitAsync(TimeSpan.FromSeconds(2));

            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            result.Checkpoint.ShouldBe(0);
            result.ReasonCode.ShouldBe("translation-timeout");
            ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
            persisted.Checkpoint.ShouldBe(0);
            persisted.Status.ShouldBe(ProcessSourceStatus.Retrying);
            persisted.ReasonCode.ShouldBe("translation-timeout");
            persisted.FailureSequence.ShouldBe(1);
            persisted.Attempts.ShouldBe(1);
            persisted.PendingPlan.ShouldBeNull();
            persisted.Owner.ShouldBeNull();
            await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            release.TrySetResult();
        }

        ProcessRunResult recovered = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter).RunAsync(Source);
        recovered.Status.ShouldBe(ProcessSourceStatus.Active);
        recovered.Checkpoint.ShouldBe(1);
    }

    /// <summary>Caller cancellation interrupts a blocking returned effect collection promptly without recording failure.</summary>
    /// <param name="stage">The collection stage that blocks synchronously while waiting for cancellation.</param>
    [Theory]
    [InlineData("count")]
    [InlineData("move-next")]
    public async Task CallerCancellationDuringBlockingTranslatedCollectionCancelsPromptly(string stage)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromSeconds(5), MaxEffectsPerEnvelope = 2 };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        await checkpoints.EnsureCandidateAsync(Source);
        ProcessSourceState initial = new(1, Source, 0, ProcessSourceStatus.Incomplete, 0, null, null,
            null, null, 0, 0, DateTimeOffset.UtcNow);
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Source(Source), initial);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        BlockingProcessEffectList collection = new(
            [Effect([1]), Effect([2]) with { Ordinal = 1 }],
            onCount: stage == "count"
                ? () =>
                {
                    entered.TrySetResult();
                    release.Task.GetAwaiter().GetResult();
                }
                : null,
            onMoveNext: stage == "move-next"
                ? index =>
                {
                    if (index == 0)
                    {
                        entered.TrySetResult();
                        release.Task.GetAwaiter().GetResult();
                    }
                }
                : null);
        ITrustedEffectSubmitter submitter = Submitter();
        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), Translator(collection), Delegation(), submitter,
            checkpoints, Options.Create(options));
        using CancellationTokenSource cancellation = new();

        try
        {
            Task<ProcessRunResult> running = runner.RunAsync(Source, cancellation.Token);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            cancellation.Cancel();
            await Should.ThrowAsync<OperationCanceledException>(() => running.WaitAsync(TimeSpan.FromSeconds(2)));

            ProcessSourceState after = await checkpoints.GetAsync(Source);
            after.Checkpoint.ShouldBe(initial.Checkpoint);
            after.Status.ShouldBe(initial.Status);
            after.Attempts.ShouldBe(initial.Attempts);
            after.ReasonCode.ShouldBe(initial.ReasonCode);
            after.PendingPlan.ShouldBeNull();
            after.Owner.ShouldBeNull();
            after.LeaseUntil.ShouldBeNull();
            await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            release.TrySetResult();
        }
    }

    /// <summary>Caller cancellation observed before or during synchronous effect collection enumeration stops capture immediately.</summary>
    /// <param name="stage">The synchronous capture stage at which caller cancellation is triggered.</param>
    [Theory]
    [InlineData("before-count")]
    [InlineData("during-count")]
    [InlineData("during-move-next")]
    [InlineData("during-current")]
    public async Task CallerCancellationObservedDuringSynchronousCollectionEnumerationStopsCapture(string stage)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromSeconds(5), MaxEffectsPerEnvelope = 2 };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        await checkpoints.EnsureCandidateAsync(Source);
        ProcessSourceState initial = new(1, Source, 0, ProcessSourceStatus.Incomplete, 0, null, null,
            null, null, 0, 0, DateTimeOffset.UtcNow);
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Source(Source), initial);
        using CancellationTokenSource cancellation = new();
        BlockingProcessEffectList collection = new(
            [Effect([1]), Effect([2]) with { Ordinal = 1 }],
            onCount: stage == "during-count" ? () => cancellation.Cancel() : null,
            onMoveNext: stage == "during-move-next" ? index => { if (index == 0) cancellation.Cancel(); } : null,
            onCurrent: stage == "during-current" ? index => { if (index == 0) cancellation.Cancel(); } : null);
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (stage == "before-count")
                {
                    cancellation.Cancel();
                }

                return new ValueTask<IReadOnlyList<ProcessEffect>>(collection);
            });
        ITrustedEffectSubmitter submitter = Submitter();
        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), translator, Delegation(), submitter,
            checkpoints, Options.Create(options));

        await Should.ThrowAsync<OperationCanceledException>(() => runner.RunAsync(Source, cancellation.Token).WaitAsync(TimeSpan.FromSeconds(2)));

        switch (stage)
        {
            case "before-count":
                collection.CountReads.ShouldBe(0);
                collection.GetEnumeratorCalls.ShouldBe(0);
                break;
            case "during-count":
                collection.CountReads.ShouldBe(1);
                collection.GetEnumeratorCalls.ShouldBe(0);
                break;
            case "during-move-next":
                collection.MoveNextCalls.ShouldBe(1);
                collection.CurrentReads.ShouldBe(0);
                break;
            case "during-current":
                collection.MoveNextCalls.ShouldBe(1);
                collection.CurrentReads.ShouldBe(1);
                break;
            default:
                throw new InvalidOperationException("Unknown cancellation stage.");
        }

        ProcessSourceState after = await checkpoints.GetAsync(Source);
        after.Checkpoint.ShouldBe(initial.Checkpoint);
        after.Status.ShouldBe(initial.Status);
        after.Attempts.ShouldBe(initial.Attempts);
        after.ReasonCode.ShouldBe(initial.ReasonCode);
        after.PendingPlan.ShouldBeNull();
        after.Owner.ShouldBeNull();
        after.LeaseUntil.ShouldBeNull();
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>An inconsistent effect collection that under-reports <see cref="IReadOnlyCollection{T}.Count"/> cannot bypass <see cref="EventStoreProcessOptions.MaxEffectsPerEnvelope"/>.</summary>
    /// <param name="reportedCount">The misleading count reported before enumeration begins.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task UnderReportedEffectCollectionYieldingOverLimitQuarantinesBeforeSubmission(int reportedCount)
    {
        const int maxEffects = 2;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxEffectsPerEnvelope = maxEffects,
            MaxCommandBytesPerEnvelope = 64 * 1024,
            MaxCommandBytesPerPage = 64 * 1024,
        };
        ProcessEffect[] yielded =
        [
            Effect([1]) with { Ordinal = 0 },
            Effect([2]) with { Ordinal = 1 },
            Effect([3]) with { Ordinal = 2 },
        ];
        InconsistentProcessEffectList collection = new(
            countProvider: () => reportedCount,
            hasItemAt: index => index < yielded.Length,
            itemAt: index => yielded[index]);
        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator(collection), delegation, submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        result.ReasonCode.ShouldBe("invalid-evidence");
        collection.CountReads.ShouldBe(1);
        collection.MoveNextCalls.ShouldBe(maxEffects + 1);
        collection.CurrentReads.ShouldBe(maxEffects);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        persisted.ReasonCode.ShouldBe("invalid-evidence");
        persisted.FailureSequence.ShouldBe(1);
        persisted.Checkpoint.ShouldBe(0);
        persisted.PendingPlan.ShouldBeNull();
        persisted.Owner.ShouldBeNull();
        await delegation.DidNotReceive().CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A mutating effect collection that grows during enumeration stops immediately on the first excess element.</summary>
    [Fact]
    public async Task MutatingEffectCollectionGrowingPastLimitStopsImmediatelyAndQuarantines()
    {
        const int maxEffects = 2;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxEffectsPerEnvelope = maxEffects,
            MaxCommandBytesPerEnvelope = 64 * 1024,
            MaxCommandBytesPerPage = 64 * 1024,
        };
        List<ProcessEffect> backing = [Effect([1]) with { Ordinal = 0 }];
        InconsistentProcessEffectList collection = new(
            countProvider: () => backing.Count,
            hasItemAt: index =>
            {
                if (backing.Count < 10)
                {
                    backing.Add(Effect([checked((byte)(backing.Count + 1))]) with { Ordinal = backing.Count });
                }

                return index < backing.Count;
            },
            itemAt: index => backing[index]);
        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator(collection), delegation, submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        result.ReasonCode.ShouldBe("invalid-evidence");
        collection.CountReads.ShouldBe(1);
        collection.MoveNextCalls.ShouldBe(maxEffects + 1);
        collection.CurrentReads.ShouldBe(maxEffects);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        persisted.ReasonCode.ShouldBe("invalid-evidence");
        persisted.FailureSequence.ShouldBe(1);
        persisted.Checkpoint.ShouldBe(0);
        persisted.PendingPlan.ShouldBeNull();
        persisted.Owner.ShouldBeNull();
        await delegation.DidNotReceive().CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>An unbounded effect collection terminates on the first excess step without reading or copying the excess element.</summary>
    [Fact]
    public async Task UnboundedEffectCollectionTerminatesBeforeReadingExcessElement()
    {
        const int maxEffects = 2;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxEffectsPerEnvelope = maxEffects,
            MaxCommandBytesPerEnvelope = 64 * 1024,
            MaxCommandBytesPerPage = 64 * 1024,
        };
        InconsistentProcessEffectList collection = new(
            countProvider: () => 0,
            hasItemAt: _ => true,
            itemAt: index => index < maxEffects
                ? Effect([checked((byte)(index + 1))]) with { Ordinal = index }
                : throw new InvalidOperationException("Excess element Current must not be accessed."));
        ITrustedEffectSubmitter submitter = Submitter();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator(collection), Delegation(), submitter)
            .RunAsync(Source).WaitAsync(TimeSpan.FromSeconds(2));

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        result.ReasonCode.ShouldBe("invalid-evidence");
        collection.MoveNextCalls.ShouldBe(maxEffects + 1);
        collection.CurrentReads.ShouldBe(maxEffects);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        persisted.ReasonCode.ShouldBe("invalid-evidence");
        persisted.FailureSequence.ShouldBe(1);
        persisted.Checkpoint.ShouldBe(0);
        persisted.PendingPlan.ShouldBeNull();
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A collection yielding exactly <see cref="EventStoreProcessOptions.MaxEffectsPerEnvelope"/> valid distinct effects succeeds, even when <see cref="IReadOnlyCollection{T}.Count"/> under-reports.</summary>
    /// <param name="reportedCount">The declared count reported by the collection up front (at or below the limit).</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task EffectCollectionYieldingExactLimitSucceeds(int reportedCount)
    {
        const int maxEffects = 2;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            MaxEffectsPerEnvelope = maxEffects,
            MaxCommandBytesPerEnvelope = 64 * 1024,
            MaxCommandBytesPerPage = 64 * 1024,
        };
        ProcessEffect[] yielded =
        [
            Effect([1]) with { Ordinal = 0 },
            Effect([2]) with { Ordinal = 1 },
        ];
        InconsistentProcessEffectList collection = new(
            countProvider: () => reportedCount,
            hasItemAt: index => index < yielded.Length,
            itemAt: index => yielded[index]);
        List<long> submittedOrdinals = [];
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                TrustedEffectSubmission submission = call.Arg<TrustedEffectSubmission>();
                submittedOrdinals.Add(submission.Identity.Ordinal);
                return Task.FromResult(new TrustedEffectResult(
                    EffectIdentityCodec.ComputeEffectId(submission.Identity), TrustedEffectDisposition.Success, false, null));
            });

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator(collection), Delegation(), submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Active);
        result.Checkpoint.ShouldBe(1);
        result.ReasonCode.ShouldBeNull();
        collection.MoveNextCalls.ShouldBe(maxEffects + 1);
        collection.CurrentReads.ShouldBe(maxEffects);
        submittedOrdinals.ShouldBe([0L, 1L]);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.Checkpoint.ShouldBe(1);
        persisted.PendingPlan.ShouldBeNull();
        persisted.ReasonCode.ShouldBeNull();
    }

    /// <summary>A collection declaring a count above <see cref="EventStoreProcessOptions.MaxEffectsPerEnvelope"/> fails fast before enumeration.</summary>
    [Fact]
    public async Task OverReportedDeclaredEffectCountFailsFastBeforeEnumeration()
    {
        const int maxEffects = 2;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { MaxEffectsPerEnvelope = maxEffects };
        InconsistentProcessEffectList collection = new(
            countProvider: () => maxEffects + 1,
            hasItemAt: index => index < 1,
            itemAt: _ => Effect([1]));
        ITrustedEffectSubmitter submitter = Submitter();

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator(collection), Delegation(), submitter).RunAsync(Source);

        result.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        result.Checkpoint.ShouldBe(0);
        result.ReasonCode.ShouldBe("invalid-evidence");
        collection.CountReads.ShouldBe(1);
        collection.GetEnumeratorCalls.ShouldBe(0);
        collection.MoveNextCalls.ShouldBe(0);
        collection.CurrentReads.ShouldBe(0);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Status.ShouldBe(ProcessSourceStatus.Quarantined);
        persisted.ReasonCode.ShouldBe("invalid-evidence");
        persisted.Checkpoint.ShouldBe(0);
        persisted.PendingPlan.ShouldBeNull();
        await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
    }

    /// <summary>A delegation provider that blocks synchronously before returning a task times out within OperationTimeout without hanging.</summary>
    /// <param name="cooperative">Whether the blocking provider observes the operation cancellation token.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronouslyBlockingDelegationProviderTimesOutWithinOperationTimeout(bool cooperative)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(100),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(800),
            MaxEffectsPerEnvelope = 1,
        };
        using ManualResetEventSlim release = new();
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IProcessDelegationProvider delegation = Substitute.For<IProcessDelegationProvider>();
        delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                CancellationToken token = call.Arg<CancellationToken>();
                try
                {
                    if (cooperative)
                    {
                        release.Wait(token);
                    }
                    else
                    {
                        release.Wait();
                    }

                    return Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token"));
                }
                finally
                {
                    exited.TrySetResult();
                }
            });
        ITrustedEffectSubmitter submitter = Submitter();

        try
        {
            ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter)
                .RunAsync(Source).WaitAsync(TimeSpan.FromSeconds(2));

            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            result.Checkpoint.ShouldBe(0);
            result.ReasonCode.ShouldBe("delegation-unavailable");
            ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
            persisted.Status.ShouldBe(ProcessSourceStatus.Retrying);
            persisted.ReasonCode.ShouldBe("delegation-unavailable");
            persisted.Checkpoint.ShouldBe(0);
            persisted.FailureSequence.ShouldBe(1);
            persisted.Attempts.ShouldBe(1);
            persisted.PendingPlan.ShouldNotBeNull().Sequence.ShouldBe(1);
            persisted.Owner.ShouldBeNull();
            persisted.LeaseUntil.ShouldBeNull();
            await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());

            if (cooperative)
            {
                await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
            }
        }
        finally
        {
            release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }

        ProcessRunResult recovered = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), submitter).RunAsync(Source);
        recovered.Status.ShouldBe(ProcessSourceStatus.Active);
        recovered.Checkpoint.ShouldBe(1);
    }

    /// <summary>A submitter that blocks synchronously before returning a task times out within OperationTimeout and replays deterministically.</summary>
    /// <param name="cooperative">Whether the blocking submitter observes the operation cancellation token.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronouslyBlockingSubmitterTimesOutWithinOperationTimeout(bool cooperative)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(100),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(800),
            MaxEffectsPerEnvelope = 1,
        };
        using ManualResetEventSlim release = new();
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<string> submittedEffectIds = [];
        ITrustedEffectSubmitter blockingSubmitter = Substitute.For<ITrustedEffectSubmitter>();
        blockingSubmitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                TrustedEffectSubmission submission = call.Arg<TrustedEffectSubmission>();
                string effectId = EffectIdentityCodec.ComputeEffectId(submission.Identity);
                submittedEffectIds.Add(effectId);
                CancellationToken token = call.Arg<CancellationToken>();
                try
                {
                    if (cooperative)
                    {
                        release.Wait(token);
                    }
                    else
                    {
                        release.Wait();
                    }

                    return Task.FromResult(new TrustedEffectResult(effectId, TrustedEffectDisposition.Success, false, null));
                }
                finally
                {
                    exited.TrySetResult();
                }
            });

        try
        {
            ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), Delegation(), blockingSubmitter)
                .RunAsync(Source).WaitAsync(TimeSpan.FromSeconds(2));

            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            result.Checkpoint.ShouldBe(0);
            result.ReasonCode.ShouldBe("effect-unknown");
            ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
            persisted.Status.ShouldBe(ProcessSourceStatus.Retrying);
            persisted.ReasonCode.ShouldBe("effect-unknown");
            persisted.Checkpoint.ShouldBe(0);
            persisted.FailureSequence.ShouldBe(1);
            persisted.Attempts.ShouldBe(1);
            persisted.PendingPlan.ShouldNotBeNull().Sequence.ShouldBe(1);
            persisted.Owner.ShouldBeNull();
            persisted.LeaseUntil.ShouldBeNull();

            if (cooperative)
            {
                await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
            }
        }
        finally
        {
            release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }

        ITrustedEffectSubmitter replaySubmitter = Substitute.For<ITrustedEffectSubmitter>();
        replaySubmitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string effectId = EffectIdentityCodec.ComputeEffectId(call.Arg<TrustedEffectSubmission>().Identity);
                submittedEffectIds.Add(effectId);
                return Task.FromResult(new TrustedEffectResult(effectId, TrustedEffectDisposition.Success, true, null));
            });

        ProcessRunResult replayed = await Runner(store, options, Gateway(OneEventPage()), Translator([]), Delegation(), replaySubmitter).RunAsync(Source);
        replayed.Status.ShouldBe(ProcessSourceStatus.Active);
        replayed.Checkpoint.ShouldBe(1);
        submittedEffectIds.Count.ShouldBe(2);
        submittedEffectIds[1].ShouldBe(submittedEffectIds[0]);
    }

    /// <summary>Synchronous exceptions from delegation providers and submitters preserve exact exception types and runner classification.</summary>
    /// <param name="stage">The pipeline stage throwing synchronously ("delegation" or "submitter").</param>
    /// <param name="exceptionKind">The exception kind thrown synchronously before returning a task.</param>
    /// <param name="expectedStatus">The expected persisted source status.</param>
    /// <param name="expectedReason">The expected persisted reason code.</param>
    /// <param name="expectedAttempts">The expected persisted retry attempt count.</param>
    [Theory]
    [InlineData("delegation", "http-conflict", ProcessSourceStatus.Retrying, "delegation-unavailable", 1)]
    [InlineData("delegation", "evidence-unavailable", ProcessSourceStatus.Retrying, "delegation-unavailable", 1)]
    [InlineData("delegation", "timeout", ProcessSourceStatus.Retrying, "delegation-unavailable", 1)]
    [InlineData("delegation", "internal-cancel", ProcessSourceStatus.Retrying, "delegation-unavailable", 1)]
    [InlineData("delegation", "admission", ProcessSourceStatus.Retrying, "read-worker-exhausted", 0)]
    [InlineData("submitter", "http-conflict", ProcessSourceStatus.Quarantined, "effect-conflict", 0)]
    [InlineData("submitter", "body-size-refusal", ProcessSourceStatus.Quarantined, "effect-request-too-large", 0)]
    [InlineData("submitter", "http-transient", ProcessSourceStatus.Retrying, "effect-unknown", 1)]
    [InlineData("submitter", "evidence-unavailable", ProcessSourceStatus.Retrying, "effect-unknown", 1)]
    [InlineData("submitter", "timeout", ProcessSourceStatus.Retrying, "effect-unknown", 1)]
    [InlineData("submitter", "internal-cancel", ProcessSourceStatus.Retrying, "effect-unknown", 1)]
    [InlineData("submitter", "admission", ProcessSourceStatus.Retrying, "read-worker-exhausted", 0)]
    public async Task SynchronousExceptionsFromDelegationAndSubmitterPreserveRunnerClassification(
        string stage,
        string exceptionKind,
        ProcessSourceStatus expectedStatus,
        string expectedReason,
        int expectedAttempts)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();

        Exception CreateException() => exceptionKind switch
        {
            "http-conflict" => new HttpRequestException("synthetic conflict", null, HttpStatusCode.Conflict),
            "body-size-refusal" => new HttpRequestException(HttpRequestError.ConfigurationLimitExceeded,
                "Trusted effect request exceeds the gateway body limit.", null, HttpStatusCode.RequestEntityTooLarge),
            "http-transient" => new HttpRequestException("synthetic transient failure"),
            "evidence-unavailable" => new ProcessEvidenceUnavailableException(new HttpRequestException("synthetic outage")),
            "timeout" => new TimeoutException("synthetic synchronous timeout"),
            "internal-cancel" => new OperationCanceledException("synthetic internal cancellation"),
            "admission" => new ProcessReadAdmissionException(),
            _ => throw new InvalidOperationException("Unknown exception kind."),
        };

        if (stage == "delegation")
        {
            delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns<Task<TrustedEffectContext>>(_ => throw CreateException());
        }
        else
        {
            submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
                .Returns<Task<TrustedEffectResult>>(_ => throw CreateException());
        }

        ProcessRunResult result = await Runner(store, options, Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter).RunAsync(Source);

        result.Status.ShouldBe(expectedStatus);
        result.ReasonCode.ShouldBe(expectedReason);
        result.Checkpoint.ShouldBe(0);
        ProcessSourceState persisted = await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).GetAsync(Source);
        persisted.Status.ShouldBe(expectedStatus);
        persisted.ReasonCode.ShouldBe(expectedReason);
        persisted.Attempts.ShouldBe(expectedAttempts);
        persisted.FailureSequence.ShouldBe(1);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Owner.ShouldBeNull();
        if (stage == "delegation")
        {
            await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
        }
    }

    /// <summary>Outer cancellation interrupts a synchronously blocking delegation provider or submitter promptly without recording failure.</summary>
    /// <param name="stage">The pipeline stage that blocks synchronously ("delegation" or "submitter").</param>
    [Theory]
    [InlineData("delegation")]
    [InlineData("submitter")]
    public async Task CallerCancellationInterruptsSynchronouslyBlockingDelegationOrSubmitterPromptly(string stage)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromSeconds(5) };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        await checkpoints.EnsureCandidateAsync(Source);
        ProcessSourceState initial = new(1, Source, 0, ProcessSourceStatus.Incomplete, 0, null, null,
            null, null, 0, 0, DateTimeOffset.UtcNow);
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Source(Source), initial);

        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource providerCanceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();

        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();
        if (stage == "delegation")
        {
            delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    CancellationToken token = call.Arg<CancellationToken>();
                    using CancellationTokenRegistration registration = token.Register(() => providerCanceled.TrySetResult());
                    entered.TrySetResult();
                    try
                    {
                        release.Wait();
                        return Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token"));
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                });
        }
        else
        {
            submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    CancellationToken token = call.Arg<CancellationToken>();
                    using CancellationTokenRegistration registration = token.Register(() => providerCanceled.TrySetResult());
                    entered.TrySetResult();
                    try
                    {
                        release.Wait();
                        string effectId = EffectIdentityCodec.ComputeEffectId(call.Arg<TrustedEffectSubmission>().Identity);
                        return Task.FromResult(new TrustedEffectResult(effectId, TrustedEffectDisposition.Success, false, null));
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                });
        }

        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter,
            checkpoints, Options.Create(options));
        using CancellationTokenSource cancellation = new();

        try
        {
            Task<ProcessRunResult> running = runner.RunAsync(Source, cancellation.Token);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            cancellation.Cancel();
            (await Should.ThrowAsync<OperationCanceledException>(() => running.WaitAsync(TimeSpan.FromSeconds(2))))
                .CancellationToken.ShouldBe(cancellation.Token);
            await providerCanceled.Task.WaitAsync(TimeSpan.FromSeconds(2));

            ProcessSourceState after = await checkpoints.GetAsync(Source);
            after.Checkpoint.ShouldBe(initial.Checkpoint);
            after.Status.ShouldBe(initial.Status);
            after.Attempts.ShouldBe(initial.Attempts);
            after.ReasonCode.ShouldBe(initial.ReasonCode);
            after.PendingPlan.ShouldNotBeNull().Sequence.ShouldBe(1);
            after.Owner.ShouldBeNull();
            after.LeaseUntil.ShouldBeNull();
            if (stage == "delegation")
            {
                await submitter.DidNotReceive().SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>());
            }
        }
        finally
        {
            release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }
    }

    /// <summary>A synchronously blocking delegation provider or submitter cannot hold ProcessReconciler.RunPassAsync beyond OperationTimeout.</summary>
    /// <param name="stage">The pipeline stage that blocks synchronously ("delegation" or "submitter").</param>
    [Theory]
    [InlineData("delegation")]
    [InlineData("submitter")]
    public async Task SynchronouslyBlockingEffectAdapterDoesNotHoldReconciliationBeyondTimeout(string stage)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new()
        {
            OperationTimeout = TimeSpan.FromMilliseconds(100),
            LeaseDuration = TimeSpan.FromSeconds(2),
            SourceServiceQuantum = TimeSpan.FromMilliseconds(800),
            MaxEffectsPerEnvelope = 1,
            SourcesPerPass = 2,
            SupportedCandidateCount = 1,
        };
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        IProcessSourceCatalog catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProcessSourcePage([Source], null)));

        using ManualResetEventSlim release = new();
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IProcessDelegationProvider delegation = Delegation();
        ITrustedEffectSubmitter submitter = Submitter();
        if (stage == "delegation")
        {
            delegation.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    try
                    {
                        release.Wait();
                        return Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token"));
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                });
        }
        else
        {
            submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
                .Returns(call =>
                {
                    try
                    {
                        release.Wait();
                        string effectId = EffectIdentityCodec.ComputeEffectId(call.Arg<TrustedEffectSubmission>().Identity);
                        return Task.FromResult(new TrustedEffectResult(effectId, TrustedEffectDisposition.Success, false, null));
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                });
        }

        CheckpointedProcessRunner runner = new(Gateway(OneEventPage()), Translator([Effect([1])]), delegation, submitter,
            checkpoints, Options.Create(options));
        var services = new ServiceCollection();
        services.AddSingleton(catalog);
        services.AddSingleton(runner);
        await using ServiceProvider provider = services.BuildServiceProvider();
        using ProcessReconciler reconciler = new(
            provider.GetRequiredService<IServiceScopeFactory>(),
            sweeps,
            checkpoints,
            Options.Create(options),
            TimeProvider.System);

        try
        {
            ProcessReconciliationPass pass = await reconciler.RunPassAsync().WaitAsync(TimeSpan.FromSeconds(2));

            pass.Sources.ShouldBeGreaterThanOrEqualTo(1);
            pass.Unresolved.ShouldBe(1);
            string expectedReason = stage == "delegation" ? "delegation-unavailable" : "effect-unknown";
            ProcessSourceState persisted = await checkpoints.GetAsync(Source);
            persisted.Status.ShouldBe(ProcessSourceStatus.Retrying);
            persisted.ReasonCode.ShouldBe(expectedReason);
            persisted.Attempts.ShouldBe(1);
            persisted.Owner.ShouldBeNull();
            (await sweeps.GetAsync()).Reasons.ShouldContainKey(expectedReason);
        }
        finally
        {
            release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }
    }

    private static CheckpointedProcessRunner Runner(InMemoryReadModelStore store, EventStoreProcessOptions options,
        IEventStoreGatewayClient gateway, IProcessTranslator translator, IProcessDelegationProvider delegation, ITrustedEffectSubmitter submitter)
        => new(gateway, translator, delegation, submitter, new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System), Options.Create(options));

    private static IEventStoreGatewayClient Gateway(StreamReadPage page)
    {
        IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
        gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(page));
        return gateway;
    }

    private static IProcessTranslator Translator(IReadOnlyList<ProcessEffect> effects)
    {
        IProcessTranslator translator = Substitute.For<IProcessTranslator>();
        translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IReadOnlyList<ProcessEffect>>(effects));
        return translator;
    }

    private static IProcessDelegationProvider Delegation()
    {
        IProcessDelegationProvider provider = Substitute.For<IProcessDelegationProvider>();
        provider.CreateAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(new TrustedEffectContext("synthetic", "process", call.ArgAt<string>(1), "token")));
        return provider;
    }

    private static ITrustedEffectSubmitter Submitter()
    {
        ITrustedEffectSubmitter submitter = Substitute.For<ITrustedEffectSubmitter>();
        submitter.SubmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(new TrustedEffectResult(
                EffectIdentityCodec.ComputeEffectId(call.Arg<TrustedEffectSubmission>().Identity), TrustedEffectDisposition.Success, false, null)));
        return submitter;
    }

    private static ProcessEffect Effect(byte[] bytes) => new(EffectKindCatalog.Registry, "sample", "target", 0, "Do", bytes);

    private static WebApplication CreateEffectTransport(RequestDelegate handler)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        _ = builder.WebHost.UseTestServer();
        WebApplication app = builder.Build();
        app.Run(handler);
        return app;
    }

    private static async Task<IReadOnlyList<ProcessEffect>> DelayedEmptyAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(300, cancellationToken);
        return [];
    }

    private static async Task<IReadOnlyList<ProcessEffect>> WaitForTranslationCancellationAsync(CancellationToken cancellationToken, TaskCompletionSource entered)
    {
        entered.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return [];
    }

    private static async Task<TrustedEffectResult> WaitForSubmissionCancellationAsync(CancellationToken cancellationToken, TaskCompletionSource entered)
    {
        entered.TrySetResult();
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        throw new InvalidOperationException("Cancellation should complete this synthetic submission.");
    }

    private static StreamReadPage OneEventPage() => Page(1);

    private static StreamReadPage TwoEventPage() => Page(2);

    private static StreamReadPage Page(int count)
    {
        StreamReadEvent[] events = Enumerable.Range(1, count).Select(position =>
            new StreamReadEvent(position, "SyntheticEvent", [123], "json", 1, $"message-{position}", null, null, DateTimeOffset.UtcNow, null)).ToArray();
        return new StreamReadPage(Source.Tenant, Source.Domain, Source.Aggregate, events,
            new StreamReadMetadata(0, null, count, count, count, false, null));
    }
}
