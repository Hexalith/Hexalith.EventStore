using System.Diagnostics;
using System.Security.Claims;
using System.Runtime.CompilerServices;

using Hexalith.EventStore.Client.Effects;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Processes;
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
            await Task.Delay(150);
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
            await Task.Delay(150);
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
            await Task.Delay(150);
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
