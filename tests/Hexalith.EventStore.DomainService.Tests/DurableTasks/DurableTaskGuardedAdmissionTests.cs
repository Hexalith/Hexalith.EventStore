using System.Text;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies atomic expected-version guarded admission, delegation provenance persistence, retry preservation, and non-atomic fallback refusal.</summary>
public sealed class DurableTaskGuardedAdmissionTests
{
    private const string StoreName = "guarded-admission-store";
    private const string PrivateIntentSentinel = "PRIVATE-WORKFLOW-INTENT-7788";
    private const string ProvenanceSentinel = "ATTESTED-PROVENANCE-TOKENLESS-9900";
    private static readonly string RequestHash = new('a', 64);
    private static readonly string DifferentHash = new('b', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "actor-1", "sample.guarded.v1", "ga-key-1");
    private static readonly DurableTaskAggregateTarget Target = new("tenant-1", "sample-domain", "res-ga-1");
    private static readonly DateTimeOffset StartedAt = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Admits task, index, private intent, and provenance atomically at expected head, preserves retry after head advance, and never leaks secrets.</summary>
    [Fact]
    public async Task GuardedAdmission_PersistsAtomically_PreservesRetryAfterHeadAdvance_AndNeverDisclosesSecrets()
    {
        var store = new InMemoryReadModelStore();
        store.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        // Seed aggregate stream at version 1.
        (await commitStore.AppendNonTaskEventsAsync(
            Target, 0, [new DurableTaskStepEvent("Created", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            "actor-1", "corr-1", "msg-1")).ShouldBe(1);

        var options = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(PrivateIntentSentinel, 1024),
            DelegationProvenance = new DurableTaskDelegationProvenance(ProvenanceSentinel, 1024),
            ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(Target, 1),
            MaxCombinedPrivateBytes = 2048,
        };

        options.ToString().ShouldNotContain(PrivateIntentSentinel);
        options.ToString().ShouldNotContain(ProvenanceSentinel);
        options.DelegationProvenance.ToString().ShouldNotContain(ProvenanceSentinel);

        DurableTaskAdmissionResult admitted = await admission.AdmitAsync(Scope, RequestHash, options);
        admitted.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Admitted);
        CommittedDurableTaskAdmission task = admitted.Task.ShouldNotBeNull();

        // Trusted worker snapshot retrieves both private intent and provenance; public status never leaks them.
        DurableTaskWorkerSnapshot workerSnapshot = (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull();
        workerSnapshot.PrivateIntent.ShouldBe(PrivateIntentSentinel);
        workerSnapshot.DelegationProvenance.ShouldBe(ProvenanceSentinel);
        workerSnapshot.ToString().ShouldNotContain(PrivateIntentSentinel);
        workerSnapshot.ToString().ShouldNotContain(ProvenanceSentinel);

        DurableTaskSnapshot publicSnapshot = (await admission.GetStatusAsync(task.TaskId)).ShouldNotBeNull();
        publicSnapshot.ToString().ShouldNotContain(PrivateIntentSentinel);
        publicSnapshot.ToString().ShouldNotContain(ProvenanceSentinel);

        // Advance aggregate stream to version 2.
        (await commitStore.AppendNonTaskEventsAsync(
            Target, 1, [new DurableTaskStepEvent("Updated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            "actor-1", "corr-2", "msg-2")).ShouldBe(2);

        // Equivalent retry for the already-committed key still succeeds even though head is now 2, and never replaces original provenance.
        DurableTaskGuardedAdmissionOptions retryOptions = options with
        {
            DelegationProvenance = new DurableTaskDelegationProvenance("NEW-PROVENANCE-MUST-NOT-OVERWRITE", 1024),
        };
        DurableTaskAdmissionResult retry = await admission.AdmitAsync(Scope, RequestHash, retryOptions);
        retry.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Admitted);
        retry.Task.ShouldBe(task);
        (await admission.ResolveWorkerSnapshotAsync(task.TaskId))!.DelegationProvenance.ShouldBe(ProvenanceSentinel);

        // Different digest on the same key returns Conflict.
        (await admission.AdmitAsync(Scope, DifferentHash, options)).Outcome.ShouldBe(DurableTaskAdmissionOutcome.Conflict);

        // New key requesting stale expected version 1 returns StaleStreamVersion with zero task created.
        DurableTaskScope newKeyScope = Scope with { IdempotencyKey = "ga-key-stale" };
        DurableTaskAdmissionResult stale = await admission.AdmitAsync(newKeyScope, RequestHash, options);
        stale.Outcome.ShouldBe(DurableTaskAdmissionOutcome.StaleStreamVersion);
        stale.Task.ShouldBeNull();
        (await admission.ResolveWorkerSnapshotByScopeAsync(newKeyScope)).ShouldBeNull();
    }

    /// <summary>When a competing stream write wins between head read and admission transaction commit, admission rolls back completely with zero task or index rows.</summary>
    [Fact]
    public async Task GuardedAdmission_ConcurrentStreamAdvanceBeforeCommit_RollsBackWithZeroTaskOrIndex()
    {
        var store = new InMemoryReadModelStore();
        store.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        (await commitStore.AppendNonTaskEventsAsync(
            Target, 0, [new DurableTaskStepEvent("Created", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            "actor-1", "corr-1", "msg-1")).ShouldBe(1);

        // Inject a competing stream advance v1 -> v2 immediately before the admission transaction executes!
        bool raced = false;
        store.BatchFaultHook = async (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.BeforeCommit && !raced)
            {
                raced = true;
                store.BatchFaultHook = null;
                (await commitStore.AppendNonTaskEventsAsync(
                    Target, 1, [new DurableTaskStepEvent("CompetingWrite", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                    "other-actor", "corr-race", "msg-race", ct)).ShouldBe(2);
            }
        };

        var options = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(PrivateIntentSentinel, 1024),
            DelegationProvenance = new DurableTaskDelegationProvenance(ProvenanceSentinel, 1024),
            ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(Target, 1),
        };

        DurableTaskAdmissionResult result = await admission.AdmitAsync(Scope, RequestHash, options);
        raced.ShouldBeTrue();
        result.Outcome.ShouldBe(DurableTaskAdmissionOutcome.StaleStreamVersion);
        result.Task.ShouldBeNull();

        // Zero admission row persisted for scope, and stream head is cleanly at version 2.
        (await admission.ResolveWorkerSnapshotByScopeAsync(Scope)).ShouldBeNull();
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(2);
        // Zero admission or task-index row leaked alongside the competing event + head keys.
        string admissionKey = DurableTaskAdmission.ValidateAndGetKey(Scope, RequestHash);
        (await store.GetAsync<DurableTaskAdmissionState>(StoreName, admissionKey)).Value.ShouldBeNull();
        store.SnapshotRawEntries(StoreName).Keys
            .Where(static k => k.StartsWith("durable-task-id-v1-", StringComparison.Ordinal))
            .ShouldBeEmpty();
    }

    /// <summary>Rejects non-TransactionQualified stores, oversize combined private payloads, Bearer tokens, and tenant mismatches before writing.</summary>
    [Fact]
    public async Task GuardedAdmission_RejectsNonAtomicStore_OversizeCombinedPayload_BearerToken_AndTenantMismatch()
    {
        // Default InMemoryReadModelStore profile is Resumable -> must fail closed!
        var resumableStore = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var resumableAdmission = new DurableTaskAdmission(resumableStore, StoreName, AllowAll(), clock);
        var guardedOptions = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(PrivateIntentSentinel, 1024),
            ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(Target, 0),
        };

        await Should.ThrowAsync<InvalidOperationException>(() => resumableAdmission.AdmitAsync(Scope, RequestHash, guardedOptions));
        resumableStore.Count.ShouldBe(0);

        // Non-batch IReadModelStore fails closed!
        IReadModelStore nonBatchStore = Substitute.For<IReadModelStore>();
        var nonBatchAdmission = new DurableTaskAdmission(nonBatchStore, StoreName, AllowAll(), clock);
        await Should.ThrowAsync<InvalidOperationException>(() => nonBatchAdmission.AdmitAsync(Scope, RequestHash, guardedOptions));

        // Validation failures throw before storage access on a qualified store.
        var qualifiedStore = new InMemoryReadModelStore();
        qualifiedStore.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var qualifiedAdmission = new DurableTaskAdmission(qualifiedStore, StoreName, AllowAll(), clock);

        // Combined size exceeded.
        var oversize = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(new string('x', 80), 100),
            DelegationProvenance = new DurableTaskDelegationProvenance(new string('y', 80), 100),
            MaxCombinedPrivateBytes = 100,
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, oversize));

        // Bearer prefix variants (uppercase, lowercase, leading whitespace) and whitespace-only rejected.
        string bearerScheme = string.Concat("Be", "arer");
        var bearer = new DurableTaskGuardedAdmissionOptions
        {
            DelegationProvenance = new DurableTaskDelegationProvenance($"{bearerScheme} sample-value", 1024),
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, bearer));

        var lowerBearer = new DurableTaskGuardedAdmissionOptions
        {
            DelegationProvenance = new DurableTaskDelegationProvenance($"{bearerScheme.ToLowerInvariant()} sample-value", 1024),
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, lowerBearer));

        var paddedBearer = new DurableTaskGuardedAdmissionOptions
        {
            DelegationProvenance = new DurableTaskDelegationProvenance($"   {bearerScheme} sample-value", 1024),
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, paddedBearer));

        var whitespaceOnly = new DurableTaskGuardedAdmissionOptions
        {
            DelegationProvenance = new DurableTaskDelegationProvenance("   \t\n ", 1024),
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, whitespaceOnly));

        // Multi-byte UTF-8 ceiling enforced on byte count, not char count ("é" is 2 UTF-8 bytes).
        var multiByteOversize = new DurableTaskGuardedAdmissionOptions
        {
            DelegationProvenance = new DurableTaskDelegationProvenance("ééé", MaxBytes: 5),
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, multiByteOversize));

        // Cross-tenant target rejected.
        var crossTenant = new DurableTaskGuardedAdmissionOptions
        {
            ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(Target with { TenantId = "tenant-other" }, 0),
        };
        await Should.ThrowAsync<ArgumentException>(() => qualifiedAdmission.AdmitAsync(Scope, RequestHash, crossTenant));

        qualifiedStore.Count.ShouldBe(0);
    }

    private static IDurableTaskAdmissionAuthorizer AllowAll()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<DurableTaskAdmissionAuthority>(new DurableTaskAdmissionAuthority(true, false, null)));
        return authorizer;
    }
}
