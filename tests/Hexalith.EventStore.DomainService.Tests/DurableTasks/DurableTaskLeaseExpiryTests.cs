using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies immediate lease-expiry enforcement across step binding, lookup endpoint, lease metadata and execution.</summary>
public sealed class DurableTaskLeaseExpiryTests
{
    private const string StoreName = "g1-lease-expiry";
    private static readonly string RequestHash = new('d', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "original-actor", "sample.provision@1", "expiry-key");
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);

    /// <summary>Lease expiry rejects execution immediately at and after ExpiresAt before any replacement worker takes over.</summary>
    [Fact]
    public async Task ExpiredLeaseRefusesStepBindingAndHttpLookupBeforeTakeover()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var worker = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await worker.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        lease.ExpiresAt.ShouldBe(StartedAt + LeaseDuration);

        // Complete step 1 and leave step 2 pending so HTTP lookup fixture (granted on step 2) can observe it.
        IDurableTaskEffect step1 = Substitute.For<IDurableTaskEffect>();
        step1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, "receipt-1")));
        (await worker.RunStepAsync(lease, 1, step1)).ShouldBe("receipt-1");

        IDurableTaskEffect unavailable = Substitute.For<IDurableTaskEffect>();
        unavailable.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("unavailable")));
        await Should.ThrowAsync<IOException>(() => worker.RunStepAsync(lease, 2, unavailable));

        string step2Key = DurableTaskEffectStep.KeyFor(task.TaskId, 2);
        var step2 = new DurableTaskEffectStep(task, 2, step2Key, lease.Fence);

        // 1 tick before expiry: still active.
        clock.Advance(LeaseDuration - TimeSpan.FromTicks(1));
        DurableTaskStepBinding beforeExpiry = (await admission.ResolveStepAsync(task.TaskId, step2Key)).ShouldNotBeNull();
        beforeExpiry.LeaseExpiresAt.ShouldBe(StartedAt + LeaseDuration);
        beforeExpiry.AcceptsExecution(lease.Fence).ShouldBeTrue();
        beforeExpiry.AcceptsExecution(lease.Fence, clock.GetUtcNow()).ShouldBeTrue();
        (await admission.IsStepExecutionActiveAsync(step2, lease.Owner)).ShouldBeTrue();

        await using DurableTaskStepLookupFixture fixture = await DurableTaskStepLookupFixture.StartAsync(admission, Scope.Operation);
        await fixture.ExpectBindingAsync(lease, DurableTaskStatus.WaitingForDependency, receipt: null, acceptsExecution: true, number: 2);

        // Exact ExpiresAt boundary (BEFORE any replacement acquires fence 2): refused immediately!
        clock.Advance(TimeSpan.FromTicks(1));
        // The previously retained binding instance must evaluate the live clock without re-calling ResolveStepAsync.
        beforeExpiry.AcceptsExecution(lease.Fence).ShouldBeFalse();
        DurableTaskStepBinding atExpiry = (await admission.ResolveStepAsync(task.TaskId, step2Key)).ShouldNotBeNull();
        atExpiry.AcceptsExecution(lease.Fence).ShouldBeFalse();
        atExpiry.AcceptsExecution(lease.Fence, clock.GetUtcNow()).ShouldBeFalse();
        (await admission.IsStepExecutionActiveAsync(step2, lease.Owner)).ShouldBeFalse();
        await fixture.ExpectBindingAsync(lease, DurableTaskStatus.WaitingForDependency, receipt: null, acceptsExecution: false, number: 2);

        // Strictly past ExpiresAt (still BEFORE takeover): refused immediately!
        clock.Advance(TimeSpan.FromSeconds(5));
        DurableTaskStepBinding afterExpiry = (await admission.ResolveStepAsync(task.TaskId, step2Key)).ShouldNotBeNull();
        afterExpiry.AcceptsExecution(lease.Fence).ShouldBeFalse();
        afterExpiry.AcceptsExecution(lease.Fence, clock.GetUtcNow()).ShouldBeFalse();
        await fixture.ExpectBindingAsync(lease, DurableTaskStatus.WaitingForDependency, receipt: null, acceptsExecution: false, number: 2);

        // A binding without LeaseExpiresAt fails closed.
        var missingExpiry = new DurableTaskStepBinding(task, 2, step2Key, lease.Fence, DurableTaskStatus.Running, null);
        missingExpiry.AcceptsExecution(lease.Fence).ShouldBeFalse();
        missingExpiry.AcceptsExecution(lease.Fence, StartedAt).ShouldBeFalse();
    }

    /// <summary>Execution refuses to call LookupAsync or ExecuteAsync once the worker lease has expired.</summary>
    [Fact]
    public async Task ExecutionRefusesOwnerCallsWhenLeaseExpiresBeforeLookupOrExecute()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var worker = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);

        // Case 1: Lease expires before RunStepAsync is invoked -> LookupAsync and ExecuteAsync are never called.
        CommittedDurableTaskAdmission task1 = (await admission.AdmitAsync(Scope with { IdempotencyKey = "exp-before-lookup" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease1 = (await worker.TryAcquireAsync(task1.TaskId)).ShouldNotBeNull();
        clock.Advance(LeaseDuration);

        IDurableTaskEffect effect1 = Substitute.For<IDurableTaskEffect>();
        await Should.ThrowAsync<InvalidOperationException>(() => worker.RunStepAsync(lease1, 1, effect1));
        await effect1.DidNotReceive().LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        await effect1.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());

        // Case 2: Lease expires while LookupAsync is running -> ExecuteAsync is never called.
        CommittedDurableTaskAdmission task2 = (await admission.AdmitAsync(Scope with { IdempotencyKey = "exp-during-lookup" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease2 = (await worker.TryAcquireAsync(task2.TaskId)).ShouldNotBeNull();
        IDurableTaskEffect effect2 = Substitute.For<IDurableTaskEffect>();
        effect2.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            clock.Advance(LeaseDuration);
            return Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null));
        });

        await Should.ThrowAsync<InvalidOperationException>(() => worker.RunStepAsync(lease2, 1, effect2));
        await effect2.Received(1).LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        await effect2.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());

        // DurableTaskRecovery.TryClaimAsync also populates ExpiresAt.
        CommittedDurableTaskAdmission task3 = (await admission.AdmitAsync(Scope with { IdempotencyKey = "exp-recovery" }, RequestHash)).Task.ShouldNotBeNull();
        var recovery = new DurableTaskRecovery(store, StoreName, clock, LeaseDuration);
        DurableTaskLease claimed = (await recovery.TryClaimAsync(task3, "recovery-worker")).ShouldNotBeNull();
        claimed.ExpiresAt.ShouldBe(clock.GetUtcNow() + LeaseDuration);
    }

    private static IDurableTaskAdmissionAuthorizer Authority()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new DurableTaskAdmissionAuthority(true, false, null));
        return authorizer;
    }
}
