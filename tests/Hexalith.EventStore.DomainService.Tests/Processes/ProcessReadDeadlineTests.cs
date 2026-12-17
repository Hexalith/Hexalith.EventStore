using System.Diagnostics;
using System.Security.Claims;
using System.Runtime.CompilerServices;

using Hexalith.EventStore.Client.Effects;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Processes;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Bounded admission for uncooperative synchronous and asynchronous adapter reads.</summary>
[Collection("Process read slots")]
public sealed class ProcessReadDeadlineTests
{
    /// <summary>Ordinary concurrency waits for a live worker without adding running workers.</summary>
    /// <param name="control">Whether to exercise the independently bounded control-state pool.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActiveWorkersAdmitQueuedReadWhenSlotReturns(bool control)
    {
        TimeSpan limit = TimeSpan.FromSeconds(5);
        int workers = control ? 8 : 16;
        int remainingWorkers = workers;
        TaskCompletionSource allEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<int>[] releases = Enumerable.Range(0, workers)
            .Select(_ => new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        Task<int>[] held = releases.Select(release => ReadAsync(_ =>
        {
            if (Interlocked.Decrement(ref remainingWorkers) == 0) allEntered.SetResult();
            return release.Task;
        }, CancellationToken.None)).ToArray();
        TaskCompletionSource queuedEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            await allEntered.Task.WaitAsync(limit);
            Task<int> queued = ReadAsync(_ =>
            {
                queuedEntered.SetResult();
                return Task.FromResult(2);
            }, CancellationToken.None);
            queued.IsCompleted.ShouldBeFalse();
            queuedEntered.Task.IsCompleted.ShouldBeFalse();

            releases[0].SetResult(1);
            (await queued.WaitAsync(limit)).ShouldBe(2);
            queuedEntered.Task.IsCompletedSuccessfully.ShouldBeTrue();
        }
        finally
        {
            foreach (TaskCompletionSource<int> release in releases) release.TrySetResult(1);
            await Task.WhenAll(held).WaitAsync(limit);
        }

        Task<int> ReadAsync(Func<CancellationToken, Task<int>> read, CancellationToken cancellationToken)
            => control ? ProcessReadDeadline.RunControlAsync(read, limit, cancellationToken)
                : ProcessReadDeadline.RunAsync(read, limit, cancellationToken);
    }

    /// <summary>Cancellation and elapsed admission deadlines both free a waiting slot without starting the provider.</summary>
    /// <param name="cancel">Whether queued callers cancel instead of reaching their admission deadline.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FullWaitQueueRejectsAdditionalReadAndReleasesWaiters(bool cancel)
    {
        TimeSpan limit = TimeSpan.FromSeconds(5);
        TaskCompletionSource<int> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenSource caller = new();
        int remainingWorkers = 8;
        TaskCompletionSource allEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>[] held = Enumerable.Range(0, 8)
            .Select(_ => ProcessReadDeadline.RunControlAsync(_ =>
            {
                if (Interlocked.Decrement(ref remainingWorkers) == 0) allEntered.SetResult();
                return release.Task;
            }, limit, CancellationToken.None))
            .ToArray();
        int providerRuns = 0;
        Task<int>[] queued = [];

        try
        {
            await allEntered.Task.WaitAsync(limit);
            TimeSpan admissionLimit = cancel ? limit : TimeSpan.FromSeconds(1);
            queued = Enumerable.Range(0, 8).Select(_ => QueueAsync(caller.Token, admissionLimit)).ToArray();
            queued.ShouldAllBe(task => !task.IsCompleted);
            await Should.ThrowAsync<ProcessReadAdmissionException>(() => QueueAsync(CancellationToken.None, limit));

            if (cancel) await caller.CancelAsync();
            foreach (Task<int> waiter in queued)
            {
                if (cancel)
                {
                    (await Should.ThrowAsync<OperationCanceledException>(() => waiter.WaitAsync(limit)))
                        .CancellationToken.ShouldBe(caller.Token);
                }
                else
                {
                    await Should.ThrowAsync<ProcessReadAdmissionException>(() => waiter.WaitAsync(limit));
                }
            }

            providerRuns.ShouldBe(0);
            Task<int> newWaiter = QueueAsync(CancellationToken.None, limit);
            newWaiter.IsCompleted.ShouldBeFalse();
            release.SetResult(1);
            (await newWaiter.WaitAsync(limit)).ShouldBe(2);
            providerRuns.ShouldBe(1);
        }
        finally
        {
            release.TrySetResult(1);
            await caller.CancelAsync();
            await Task.WhenAll(held).WaitAsync(limit);
            Task waitUntilDrained = Task.WhenAll(queued);
            await waitUntilDrained.WaitAsync(limit)
                .ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        }

        Task<int> QueueAsync(CancellationToken cancellationToken, TimeSpan timeout)
            => ProcessReadDeadline.RunControlAsync(_ =>
            {
                Interlocked.Increment(ref providerRuns);
                return Task.FromResult(2);
            }, timeout, cancellationToken);
    }

    /// <summary>Queue time reduces the time left for an admitted provider.</summary>
    [Fact]
    public async Task AdmissionAndProviderShareOneDeadline()
    {
        TimeSpan limit = TimeSpan.FromSeconds(5);
        TimeSpan readTimeout = TimeSpan.FromSeconds(2);
        TaskCompletionSource<int> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<int> queuedRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource queuedEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int remainingWorkers = 8;
        TaskCompletionSource allEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>[] held = Enumerable.Range(0, 8)
            .Select(_ => ProcessReadDeadline.RunControlAsync(_ =>
            {
                if (Interlocked.Decrement(ref remainingWorkers) == 0) allEntered.SetResult();
                return release.Task;
            }, limit, CancellationToken.None))
            .ToArray();
        Task<int>? queued = null;

        try
        {
            await allEntered.Task.WaitAsync(limit);
            queued = ProcessReadDeadline.RunControlAsync(_ =>
            {
                queuedEntered.SetResult();
                return queuedRead.Task;
            }, readTimeout, CancellationToken.None);
            await Task.Delay(TimeSpan.FromMilliseconds(1200));
            release.SetResult(1);
            await queuedEntered.Task.WaitAsync(limit);
            (await Task.WhenAny(queued, Task.Delay(TimeSpan.FromMilliseconds(1300)))).ShouldBeSameAs(queued);
            await Should.ThrowAsync<TimeoutException>(() => queued);
        }
        finally
        {
            release.TrySetResult(1);
            queuedRead.TrySetResult(2);
            await Task.WhenAll(held).WaitAsync(limit);
            if (queued is Task waitUntilDrained)
            {
                await waitUntilDrained.WaitAsync(limit)
                    .ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    /// <summary>A pure worker fault arriving after timeout is observed without waiting past the deadline.</summary>
    [Fact]
    public async Task LateWorkerFaultIsObservedAfterDeadline()
    {
        bool unobservedWorker = false;
        bool controlCollected = false;
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            string[] messages = args.Exception.Flatten().InnerExceptions.Select(exception => exception.Message).ToArray();
            if (messages.Contains("synthetic-late-process-fault", StringComparer.Ordinal)) unobservedWorker = true;
            if (messages.Contains("synthetic-unobserved-control", StringComparer.Ordinal)) controlCollected = true;
            if (messages.Contains("synthetic-late-process-fault", StringComparer.Ordinal)
                || messages.Contains("synthetic-unobserved-control", StringComparer.Ordinal)) args.SetObserved();
        }
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            await CompleteLateWorkerFaultAsync();
            CreateUnobservedControl();
            for (int attempt = 0; attempt < 50 && !controlCollected; attempt++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                await Task.Delay(10);
            }
            controlCollected.ShouldBeTrue();
            unobservedWorker.ShouldBeFalse();
            (await ProcessReadDeadline.RunAsync(_ => Task.FromResult(1), TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldBe(1);
        }
        finally { TaskScheduler.UnobservedTaskException -= OnUnobserved; }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task CompleteLateWorkerFaultAsync()
    {
        TaskCompletionSource<int> late = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Should.ThrowAsync<TimeoutException>(() => ProcessReadDeadline.RunAsync(_ => late.Task,
            TimeSpan.FromMilliseconds(100), CancellationToken.None));
        late.SetException(new InvalidOperationException("synthetic-late-process-fault"));
        await Task.Delay(100);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateUnobservedControl()
        => _ = Task.FromException<int>(new InvalidOperationException("synthetic-unobserved-control"));

    /// <summary>Caller abandonment stays bounded and retains convergence admission through slow provider callbacks.</summary>
    /// <param name="cancelByCaller">Whether the caller cancels before the operation deadline.</param>
    /// <param name="providerCompletesFirst">Whether the provider finishes before its callback leaves.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AbandonedWorkerRetainsAdmissionUntilProviderCancellationFinishes(
        bool cancelByCaller,
        bool providerCompletesFirst)
    {
        TimeSpan safetyBound = TimeSpan.FromSeconds(5);
        TimeSpan heldBudget = TimeSpan.FromSeconds(30);
        object scope = new();
        const string actor = "blocked-callback";
        using var caller = new CancellationTokenSource();
        using var releaseCallback = new ManualResetEventSlim();
        // Finishing this task can run the worker's completion inline on the signaling thread.
        TaskCompletionSource<int> provider = new();
        TaskCompletionSource<int> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource operationStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource callbackStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource callbackExited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int> abandoned = ProcessReadDeadline.RunConvergenceAsync(scope, actor, token =>
        {
            token.Register(() =>
            {
                callbackStarted.SetResult();
                releaseCallback.Wait();
                callbackExited.SetResult();
                if (cancelByCaller && !providerCompletesFirst)
                {
                    throw new InvalidOperationException("synthetic-process-cancellation-callback-fault");
                }
            });
            operationStarted.SetResult();
            return provider.Task;
        }, cancelByCaller ? heldBudget : TimeSpan.FromSeconds(1), caller.Token);
        Task<int>[] peers = Enumerable.Range(0, 7)
            .Select(index => ProcessReadDeadline.RunConvergenceAsync(scope, $"peer-{index}",
                _ => held.Task, heldBudget, CancellationToken.None))
            .ToArray();
        Task? callerCancellation = null;

        try
        {
            await operationStarted.Task.WaitAsync(safetyBound);
            if (cancelByCaller)
            {
                callerCancellation = Task.Run(() => caller.Cancel());
            }

            await callbackStarted.Task.WaitAsync(safetyBound);
            if (callerCancellation is not null)
            {
                await callerCancellation.WaitAsync(safetyBound);
                (await Should.ThrowAsync<OperationCanceledException>(() => abandoned.WaitAsync(safetyBound)))
                    .CancellationToken.ShouldBe(caller.Token);
            }
            else
            {
                (await Task.WhenAny(abandoned, Task.Delay(safetyBound))).ShouldBeSameAs(abandoned);
                await Should.ThrowAsync<TimeoutException>(() => abandoned);
            }

            if (providerCompletesFirst)
            {
                provider.SetResult(1);
            }
            else
            {
                releaseCallback.Set();
                await callbackExited.Task.WaitAsync(safetyBound);
            }

            await Should.ThrowAsync<ProcessReadAdmissionException>(() => TryConvergeAsync("overflow"));
            held.SetResult(1);
            await Task.WhenAll(peers).WaitAsync(safetyBound);
            await Should.ThrowAsync<ProcessReadAdmissionException>(() => TryConvergeAsync(actor));
        }
        finally
        {
            releaseCallback.Set();
            provider.TrySetResult(1);
            held.TrySetResult(1);
            if (callerCancellation is not null)
            {
                await callerCancellation.WaitAsync(safetyBound);
            }

            await Task.WhenAll(peers).WaitAsync(safetyBound);
            try
            {
                _ = await abandoned.WaitAsync(safetyBound);
            }
            catch (OperationCanceledException)
            {
            }
            catch (TimeoutException)
            {
            }

            await callbackExited.Task.WaitAsync(safetyBound);
        }

        using var recoveryDeadline = new CancellationTokenSource(safetyBound);
        while (true)
        {
            try
            {
                (await TryConvergeAsync(actor)).ShouldBe(1);
                break;
            }
            catch (ProcessReadAdmissionException)
            {
                await Task.Delay(10, recoveryDeadline.Token);
            }
        }

        Task<int> TryConvergeAsync(string target)
            => ProcessReadDeadline.RunConvergenceAsync(scope, target, _ => Task.FromResult(1), safetyBound, CancellationToken.None);
    }

    /// <summary>Timed-out uncooperative workers exhaust a finite pool without blocking later callers in its queue.</summary>
    [Fact]
    public async Task ExhaustedWorkersRejectPromptlyAndRecoverAfterRelease()
    {
        TaskCompletionSource<int> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>[] timedOut = Enumerable.Range(0, 16)
            .Select(_ => ProcessReadDeadline.RunAsync(_ => held.Task, TimeSpan.FromMilliseconds(100), CancellationToken.None))
            .ToArray();
        try
        {
            await Should.ThrowAsync<TimeoutException>(() => Task.WhenAll(timedOut));
            Stopwatch elapsed = Stopwatch.StartNew();
            await Should.ThrowAsync<ProcessReadAdmissionException>(() =>
                ProcessReadDeadline.RunAsync(_ => Task.FromResult(1), TimeSpan.FromSeconds(1), CancellationToken.None));
            elapsed.Elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(400));
        }
        finally
        {
            held.SetResult(1);
            try { await Task.WhenAll(timedOut); }
            catch (TimeoutException) { }
        }

        try
        {
            int? recovered = null;
            for (int attempt = 0; attempt < 100 && recovered is null; attempt++)
            {
                try
                {
                    recovered = await ProcessReadDeadline.RunAsync(_ => Task.FromResult(1), TimeSpan.FromSeconds(1), CancellationToken.None);
                }
                catch (ProcessReadAdmissionException)
                {
                    await Task.Delay(10);
                }
            }
            recovered.ShouldBe(1);
        }
        finally
        {
            await DrainAdapterWorkersAsync();
        }
    }

    /// <summary>All adapter slots can be wedged while control reads still persist a degraded source.</summary>
    [Fact]
    public async Task AdapterSlotExhaustionLeavesControlReadsAvailableForSourceEvidence()
    {
        TaskCompletionSource<int> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>[] blocked = Enumerable.Range(0, 16)
            .Select(_ => ProcessReadDeadline.RunAsync(_ => held.Task, TimeSpan.FromMilliseconds(100), CancellationToken.None))
            .ToArray();
        try
        {
            await Should.ThrowAsync<TimeoutException>(() => Task.WhenAll(blocked));
            await Should.ThrowAsync<ProcessReadAdmissionException>(() =>
                ProcessReadDeadline.RunAsync(_ => Task.FromResult(1), TimeSpan.FromSeconds(1), CancellationToken.None));
            InMemoryReadModelStore store = new();
            EventStoreProcessOptions options = new();
            ProcessSource source = new("tenant-a", "sample", "exhausted-slots");
            ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
            CheckpointedProcessRunner runner = new(Substitute.For<IEventStoreGatewayClient>(), Substitute.For<IProcessTranslator>(),
                Substitute.For<IProcessDelegationProvider>(), Substitute.For<ITrustedEffectSubmitter>(), checkpoints, Options.Create(options));

            ProcessRunResult result = await runner.RunAsync(source);

            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            result.ReasonCode.ShouldBe("read-worker-exhausted");
            ProcessSourceState persisted = await checkpoints.GetAsync(source);
            persisted.Checkpoint.ShouldBe(0);
            persisted.ReasonCode.ShouldBe("read-worker-exhausted");
        }
        finally
        {
            held.SetResult(1);
            try { await Task.WhenAll(blocked); }
            catch (TimeoutException) { }
            await DrainAdapterWorkersAsync();
        }
    }

    /// <summary>Operator authorization and audit remain available when all pure-adapter slots are exhausted.</summary>
    [Fact]
    public async Task AdapterSlotExhaustionDoesNotBlockAuditedDisposition()
    {
        TaskCompletionSource<int> held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>[] blocked = Enumerable.Range(0, 16)
            .Select(_ => ProcessReadDeadline.RunAsync(_ => held.Task, TimeSpan.FromMilliseconds(100), CancellationToken.None))
            .ToArray();
        try
        {
            await Should.ThrowAsync<TimeoutException>(() => Task.WhenAll(blocked));
            await Should.ThrowAsync<ProcessReadAdmissionException>(() =>
                ProcessReadDeadline.RunAsync(_ => Task.FromResult(1), TimeSpan.FromSeconds(1), CancellationToken.None));
            InMemoryReadModelStore store = new();
            EventStoreProcessOptions options = new() { OperationTimeout = TimeSpan.FromSeconds(1) };
            ProcessSource source = new("tenant-a", "sample", "operator-slots");
            ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
            await checkpoints.EnsureCandidateAsync(source);
            ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
            IProcessDispositionAuthorizer authorizer = Substitute.For<IProcessDispositionAuthorizer>();
            authorizer.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), source, Arg.Any<CancellationToken>()).Returns(true);
            IProcessDispositionAuditSink audit = Substitute.For<IProcessDispositionAuditSink>();
            ProcessDispositionService disposition = new(authorizer, audit, checkpoints, sweeps, Options.Create(options));
            ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "operator")], "synthetic"));

            (await disposition.RevalidateAsync(principal, source, "retry")).ShouldBeTrue();

            await authorizer.Received(1).AuthorizeAsync(principal, source, Arg.Any<CancellationToken>());
            await audit.Received(1).RecordAsync(principal, source, "retry", Arg.Any<CancellationToken>());
            (await checkpoints.GetAsync(source)).Status.ShouldBe(ProcessSourceStatus.Revalidating);
        }
        finally
        {
            held.TrySetResult(1);
            try { await Task.WhenAll(blocked); }
            catch (TimeoutException) { }
            await DrainAdapterWorkersAsync();
        }
    }

    /// <summary>Exhausted effect workers fail fast without starving adapter or control workers and persist read pressure.</summary>
    [Fact]
    public async Task EffectSlotExhaustionLeavesControlAndAdapterWorkersAvailable()
    {
        const int WorkerCount = 16;
        TimeSpan setupLimit = TimeSpan.FromSeconds(5);
        using CancellationTokenSource callers = new();
        TaskCompletionSource allEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<int> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int remainingWorkers = WorkerCount;
        Task blocked = Task.WhenAll(Enumerable.Range(0, WorkerCount)
            .Select(_ => ProcessReadDeadline.RunEffectAsync(_ =>
            {
                if (Interlocked.Decrement(ref remainingWorkers) == 0) allEntered.SetResult();
                return release.Task;
            }, TimeSpan.FromSeconds(30), callers.Token)));
        try
        {
            // Cancel callers only after their delegates have started and are holding the slots.
            await allEntered.Task.WaitAsync(setupLimit);
            await callers.CancelAsync();
            await Should.ThrowAsync<OperationCanceledException>(() => blocked);
            Stopwatch elapsed = Stopwatch.StartNew();
            await Should.ThrowAsync<ProcessReadAdmissionException>(() =>
                ProcessReadDeadline.RunEffectAsync(_ => Task.FromResult(1), TimeSpan.FromSeconds(1), CancellationToken.None));
            elapsed.Elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(400));

            (await ProcessReadDeadline.RunAsync(_ => Task.FromResult(2), TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldBe(2);
            (await ProcessReadDeadline.RunControlAsync(_ => Task.FromResult(3), TimeSpan.FromSeconds(1), CancellationToken.None)).ShouldBe(3);

            InMemoryReadModelStore store = new();
            EventStoreProcessOptions options = new() { RetryLimit = 1 };
            ProcessSource source = new("tenant-a", "sample", "exhausted-effect-slots");
            ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
            IEventStoreGatewayClient gateway = Substitute.For<IEventStoreGatewayClient>();
            gateway.ReadWorkloadStreamAsync(Arg.Any<StreamReadRequest>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(new StreamReadPage(
                    source.Tenant,
                    source.Domain,
                    source.Aggregate,
                    [new StreamReadEvent(1, "SyntheticEvent", [123], "json", 1, "message-1", null, null, DateTimeOffset.UtcNow, null)],
                    new StreamReadMetadata(0, null, 1, 1, 1, false, null))));
            IProcessTranslator translator = Substitute.For<IProcessTranslator>();
            translator.TranslateAsync(Arg.Any<ProcessSource>(), Arg.Any<StreamReadEvent>(), Arg.Any<CancellationToken>())
                .Returns(new ValueTask<IReadOnlyList<ProcessEffect>>([new ProcessEffect(EffectKindCatalog.Registry, "sample", "target", 0, "Do", [1])]));
            CheckpointedProcessRunner runner = new(
                gateway,
                translator,
                Substitute.For<IProcessDelegationProvider>(),
                Substitute.For<ITrustedEffectSubmitter>(),
                checkpoints,
                Options.Create(options));

            ProcessRunResult result = await runner.RunAsync(source);

            result.Status.ShouldBe(ProcessSourceStatus.Retrying);
            result.ReasonCode.ShouldBe("read-worker-exhausted");
            ProcessSourceState persisted = await checkpoints.GetAsync(source);
            persisted.Checkpoint.ShouldBe(0);
            persisted.Attempts.ShouldBe(0);
            persisted.ReasonCode.ShouldBe("read-worker-exhausted");
        }
        finally
        {
            release.SetResult(1);
            await callers.CancelAsync();
            await blocked.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            await DrainEffectWorkersAsync();
        }
    }

    /// <summary>Synchronous faults arriving after timeout in effect and deadline helpers are observed without unobserved exceptions.</summary>
    /// <param name="mode">The helper overload to exercise ("effect", "deadline-result", or "deadline-void").</param>
    [Theory]
    [InlineData("effect")]
    [InlineData("deadline-result")]
    [InlineData("deadline-void")]
    public async Task LateSynchronousFaultAfterTimeoutIsObservedWithoutUnobservedException(string mode)
    {
        bool unobservedWorker = false;
        bool controlCollected = false;
        string marker = $"synthetic-late-sync-fault-{mode}";
        string controlMarker = $"synthetic-unobserved-sync-control-{mode}";
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            string[] messages = args.Exception.Flatten().InnerExceptions.Select(exception => exception.Message).ToArray();
            if (messages.Contains(marker, StringComparer.Ordinal)) unobservedWorker = true;
            if (messages.Contains(controlMarker, StringComparer.Ordinal)) controlCollected = true;
            if (messages.Contains(marker, StringComparer.Ordinal)
                || messages.Contains(controlMarker, StringComparer.Ordinal)) args.SetObserved();
        }
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            await CompleteLateSynchronousFaultAsync(mode, marker);
            CreateUnobservedControl(controlMarker);
            for (int attempt = 0; attempt < 50 && !controlCollected; attempt++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                await Task.Delay(10);
            }
            controlCollected.ShouldBeTrue();
            unobservedWorker.ShouldBeFalse();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }
    }

    /// <summary>RunDeadlineAsync bounds synchronous blocking on both generic and void overloads and preserves exact synchronous exceptions.</summary>
    [Fact]
    public async Task RunDeadlineAsyncBoundsSynchronousBlockingAndPreservesExactExceptions()
    {
        using ManualResetEventSlim voidRelease = new();
        TaskCompletionSource voidCanceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource voidExited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await Should.ThrowAsync<TimeoutException>(() => ProcessReadDeadline.RunDeadlineAsync(
                ct =>
                {
                    using CancellationTokenRegistration registration = ct.Register(() => voidCanceled.TrySetResult());
                    try
                    {
                        voidRelease.Wait();
                        return Task.CompletedTask;
                    }
                    finally
                    {
                        voidExited.TrySetResult();
                    }
                },
                TimeSpan.FromMilliseconds(100),
                CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(2)));
            await voidCanceled.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }
        finally
        {
            voidRelease.Set();
            await voidExited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }

        using CancellationTokenSource outer = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource cancelExited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim cancelRelease = new();
        try
        {
            Task blockedVoid = ProcessReadDeadline.RunDeadlineAsync(
                _ =>
                {
                    entered.TrySetResult();
                    try
                    {
                        cancelRelease.Wait();
                        return Task.CompletedTask;
                    }
                    finally
                    {
                        cancelExited.TrySetResult();
                    }
                },
                TimeSpan.FromSeconds(5),
                outer.Token);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            outer.Cancel();
            (await Should.ThrowAsync<OperationCanceledException>(() => blockedVoid.WaitAsync(TimeSpan.FromSeconds(2))))
                .CancellationToken.ShouldBe(outer.Token);
        }
        finally
        {
            cancelRelease.Set();
            await cancelExited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }

        ProcessEvidenceUnavailableException genericException = await Should.ThrowAsync<ProcessEvidenceUnavailableException>(() =>
            ProcessReadDeadline.RunDeadlineAsync<int>(
                _ => throw new ProcessEvidenceUnavailableException(new HttpRequestException("synthetic")),
                TimeSpan.FromSeconds(1),
                CancellationToken.None));
        genericException.InnerException.ShouldBeOfType<HttpRequestException>();

        HttpRequestException voidException = await Should.ThrowAsync<HttpRequestException>(() =>
            ProcessReadDeadline.RunDeadlineAsync(
                _ => throw new HttpRequestException("synthetic void conflict", null, System.Net.HttpStatusCode.Conflict),
                TimeSpan.FromSeconds(1),
                CancellationToken.None));
        voidException.StatusCode.ShouldBe(System.Net.HttpStatusCode.Conflict);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task CompleteLateSynchronousFaultAsync(string mode, string marker)
    {
        using ManualResetEventSlim release = new();
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            if (mode == "effect")
            {
                await Should.ThrowAsync<TimeoutException>(() => ProcessReadDeadline.RunEffectAsync<int>(_ =>
                {
                    try
                    {
                        release.Wait();
                        throw new InvalidOperationException(marker);
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                }, TimeSpan.FromMilliseconds(100), CancellationToken.None));
            }
            else if (mode == "deadline-result")
            {
                await Should.ThrowAsync<TimeoutException>(() => ProcessReadDeadline.RunDeadlineAsync<int>(_ =>
                {
                    try
                    {
                        release.Wait();
                        throw new InvalidOperationException(marker);
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                }, TimeSpan.FromMilliseconds(100), CancellationToken.None));
            }
            else
            {
                await Should.ThrowAsync<TimeoutException>(() => ProcessReadDeadline.RunDeadlineAsync(_ =>
                {
                    try
                    {
                        release.Wait();
                        throw new InvalidOperationException(marker);
                    }
                    finally
                    {
                        exited.TrySetResult();
                    }
                }, TimeSpan.FromMilliseconds(100), CancellationToken.None));
            }
        }
        finally
        {
            release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }

        await Task.Delay(100);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateUnobservedControl(string marker)
        => _ = Task.FromException<int>(new InvalidOperationException(marker));

    // Deadline wrappers can finish before their underlying workers return the static slots.
    // Hold every slot simultaneously, then await normal completion, before another test runs.
    private static async Task DrainEffectWorkersAsync()
    {
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(5));
        TaskCompletionSource<int> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<Task<int>> workers = [];
        try
        {
            while (workers.Count < 16)
            {
                TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
                Task<int> worker = ProcessReadDeadline.RunEffectAsync(_ =>
                {
                    entered.SetResult();
                    return release.Task;
                }, TimeSpan.FromSeconds(5), deadline.Token);
                await Task.WhenAny(worker, entered.Task).WaitAsync(deadline.Token);
                if (!entered.Task.IsCompleted)
                {
                    await Should.ThrowAsync<ProcessReadAdmissionException>(() => worker);
                    await Task.Delay(10, deadline.Token);
                    continue;
                }

                workers.Add(worker);
            }

            workers.Count.ShouldBe(16);
        }
        finally
        {
            release.SetResult(1);
            await Task.WhenAll(workers);
        }
    }

    // Deadline wrappers can finish before their underlying workers return the static slots.
    // Hold every slot simultaneously, then await normal completion, before another test runs.
    private static async Task DrainAdapterWorkersAsync()
    {
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(5));
        TaskCompletionSource<int> release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<Task<int>> workers = [];
        try
        {
            while (workers.Count < 16)
            {
                TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
                Task<int> worker = ProcessReadDeadline.RunAsync(_ =>
                {
                    entered.SetResult();
                    return release.Task;
                }, TimeSpan.FromSeconds(5), deadline.Token);
                await Task.WhenAny(worker, entered.Task).WaitAsync(deadline.Token);
                if (!entered.Task.IsCompleted)
                {
                    await Should.ThrowAsync<ProcessReadAdmissionException>(() => worker);
                    await Task.Delay(10, deadline.Token);
                    continue;
                }

                workers.Add(worker);
            }

            workers.Count.ShouldBe(16);
        }
        finally
        {
            release.SetResult(1);
            await Task.WhenAll(workers);
        }
    }
}
