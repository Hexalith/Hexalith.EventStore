using System.Globalization;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>
/// Qualifies mixed-version <see cref="RouteCatalogAuthority"/> writer compatibility between Axis 3B hosts
/// and simulated pre-Axis 3B (5.6.0) legacy writers sharing one JSON-serialized authority state store.
/// </summary>
public sealed class RouteCatalogMixedVersionWriterTests
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Rolling-upgrade mode (<see cref="RouteCatalogHostOptions.ShareActiveGenerationFences"/> = <see langword="false"/>):
    /// Axis 3B and legacy writers interleave acquisitions, borrowing, read-only verification, lifecycle transitions,
    /// and cross-version reconciliation with zero <c>sharedAdmissionSealed</c> JSON fields emitted and zero orphaned fences.
    /// </summary>
    [Fact]
    public async Task RollingUpgradeModeInterleavesAxis3BAndLegacyWritersWithoutSharedAdmissionFieldOrOrphans()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        RouteCatalogActivation gen2 = fixture.Candidate(generation: 2, predecessor: gen1.RootDigest);
        var verifier = Substitute.For<IRouteCatalogQuiescenceVerifier>();
        CancellationToken token = TestContext.Current.CancellationToken;

        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select(host => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: false,
            verifier: verifier))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];
            var legacy = new PreAxis3BLegacyWriter(sharedStore, fixture.Hosts[1]);

            // 1. Interleave Axis 3B AcquireActiveGenerationAsync, AcquireActiveGenerationOrBorrowScopeAsync,
            //    AcquireReadOnlyAsync, AcquireAsync, and legacy standalone lease acquisition.
            await using (RouteCatalogDispatchLease active = await axis3B.AcquireActiveGenerationAsync(token))
            {
                active.ActiveGeneration.ShouldBeNull();
                active.IsBorrowed.ShouldBeFalse();

                // Enclosing durable lease is still borrowed without extra CAS writes.
                int exchangesBeforeBorrow = sharedStore.Exchanges;
                using (RouteCatalogRemoteCall.Enter(active))
                {
                    await using RouteCatalogDispatchLease borrowed = await RouteCatalogAuthority.AcquireActiveGenerationOrBorrowScopeAsync(axis3B, token);
                    borrowed.IsBorrowed.ShouldBeTrue();
                    borrowed.Root.ShouldBeSameAs(active);
                    sharedStore.Exchanges.ShouldBe(exchangesBeforeBorrow);
                }

                // Read-only verification does not mutate leases and is never borrowed by AcquireActiveGenerationOrBorrowScopeAsync.
                int exchangesBeforeReadOnly = sharedStore.Exchanges;
                await using RouteCatalogDispatchLease readOnly = await axis3B.AcquireReadOnlyAsync(token);
                sharedStore.Exchanges.ShouldBe(exchangesBeforeReadOnly);
                using (RouteCatalogRemoteCall.Enter(readOnly))
                {
                    await using RouteCatalogDispatchLease standalone = await RouteCatalogAuthority.AcquireActiveGenerationOrBorrowScopeAsync(axis3B, token);
                    standalone.IsBorrowed.ShouldBeFalse();
                    standalone.ActiveGeneration.ShouldBeNull();
                    sharedStore.Exchanges.ShouldBe(exchangesBeforeReadOnly + 1);
                }

                // Standalone AcquireAsync + legacy writer acquire/release overlap cleanly.
                await using RouteCatalogDispatchLease direct = await axis3B.AcquireAsync(token);
                string legacyLeaseId = await legacy.AcquireStandaloneLeaseAsync(token);
                (await sharedStore.ReadAsync(token)).State.Leases.Count.ShouldBe(3);

                await legacy.ReleaseLeaseAsync(legacyLeaseId, token);
                (await sharedStore.ReadAsync(token)).State.Leases.Count.ShouldBe(2);
            }

            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();

            // 2. Cross-version ReconcileAsync on an abandoned legacy fence.
            string abandonedLegacyLease = await legacy.AcquireStandaloneLeaseAsync(token);
            RouteCatalogDispatchFence abandonedFence = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            abandonedFence.LeaseId.ShouldBe(abandonedLegacyLease);
            abandonedFence.SharedAdmissionSealed.ShouldBeNull();

            var reconcile = new RouteCatalogQuiescenceRequest(abandonedFence.LeaseId, abandonedFence.RootDigest, abandonedFence.Epoch, "owner-proof");
            await axis3B.ReconcileAsync(reconcile, token);
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();

            // 3. Interleaved PrepareAsync / ReadyAsync / CommitAsync / RollbackAsync across legacy and Axis 3B writers.
            await legacy.PrepareAsync(gen2, token);
            foreach (RouteCatalogAuthority host in allHosts)
            {
                await host.ReadyAsync(gen2.AttemptId, token);
            }

            await axis3B.CommitAsync(gen2.AttemptId, token);
            (await sharedStore.ReadAsync(token)).State.Epoch.ShouldBe(2);

            await using (RouteCatalogDispatchLease gen2Lease = await axis3B.AcquireActiveGenerationAsync(token))
            {
                gen2Lease.ActiveGeneration.ShouldBeNull();
                gen2Lease.Snapshot.Epoch.ShouldBe(2);
                gen2Lease.Snapshot.RootDigest.ShouldBe(gen2.RootDigest);
            }

            var rollback = new RouteCatalogRollbackRequest(
                gen2.AttemptId,
                RouteCatalogActivationBinding.ComputeDigest(gen2),
                ExpectedEpoch: 2,
                Phase: "committed");
            await legacy.RollbackCommittedAsync(rollback, token);
            (await sharedStore.ReadAsync(token)).State.Epoch.ShouldBe(3);
            (await sharedStore.ReadAsync(token)).State.Committed!.RootDigest.ShouldBe(gen1.RootDigest);
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();
            await using (RouteCatalogDispatchLease postRollback = await axis3B.AcquireActiveGenerationAsync(token))
            {
                postRollback.ActiveGeneration.ShouldBeNull();
                postRollback.Snapshot.Epoch.ShouldBe(3);
                postRollback.Snapshot.RootDigest.ShouldBe(gen1.RootDigest);
            }

            // Every single persisted JSON payload across the entire run must omit sharedAdmissionSealed.
            sharedStore.PersistedJsonHistory.ShouldNotBeEmpty();
            sharedStore.PersistedJsonHistory.ShouldAllBe(
                static json => !json.Contains("sharedAdmissionSealed", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// Mixed-version legacy strip while <see cref="RouteCatalogHostOptions.ShareActiveGenerationFences"/> = <see langword="true"/>:
    /// a legacy writer stripping <c>SharedAdmissionSealed</c> during an unrelated CAS write causes overlapping Axis 3B joins
    /// to fail closed, while owner final <c>DisposeAsync</c> cleanly releases the exact fence without orphaning so subsequent
    /// <c>ReadyAsync</c>/<c>CommitAsync</c> succeed.
    /// </summary>
    [Fact]
    public async Task LegacyStripBlocksOverlappingJoinButOwnerFinalDisposeReleasesFenceAndUnblocksLifecycle()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        RouteCatalogActivation gen2 = fixture.Candidate(generation: 2, predecessor: gen1.RootDigest);
        CancellationToken token = TestContext.Current.CancellationToken;

        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select(host => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: true))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];
            var legacy = new PreAxis3BLegacyWriter(sharedStore, fixture.Hosts[1]);

            RouteCatalogDispatchLease owner = await axis3B.AcquireActiveGenerationAsync(token);
            owner.ActiveGeneration.ShouldNotBeNull();
            RouteCatalogDispatchFence originalFence = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            originalFence.SharedAdmissionSealed.ShouldBe(false);
            sharedStore.CurrentJson.ShouldContain("\"sharedAdmissionSealed\":false");

            // Legacy writer performs an unrelated lease acquire+release CAS write, naturally stripping sharedAdmissionSealed.
            string legacyLeaseId = await legacy.AcquireStandaloneLeaseAsync(token);
            await legacy.ReleaseLeaseAsync(legacyLeaseId, token);

            RouteCatalogDispatchFence strippedFence = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            strippedFence.LeaseId.ShouldBe(originalFence.LeaseId);
            strippedFence.Sequence.ShouldBe(originalFence.Sequence);
            strippedFence.HostId.ShouldBe(originalFence.HostId);
            strippedFence.RootDigest.ShouldBe(originalFence.RootDigest);
            strippedFence.Epoch.ShouldBe(originalFence.Epoch);
            strippedFence.SharedAdmissionSealed.ShouldBeNull();
            sharedStore.CurrentJson.ShouldNotContain("sharedAdmissionSealed");

            // Overlapping Axis 3B active-generation join must fail closed (RequireFence requires exact SharedAdmissionSealed == false).
            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => axis3B.AcquireActiveGenerationAsync(token));

            // Owner final DisposeAsync cleanly removes the exact legacy-stripped fence without orphaning.
            await owner.DisposeAsync();
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();

            // Subsequent lifecycle ReadyAsync/CommitAsync is completely unblocked.
            await axis3B.PrepareAsync(gen2, token);
            foreach (RouteCatalogAuthority host in allHosts)
            {
                await host.ReadyAsync(gen2.AttemptId, token);
            }

            await axis3B.CommitAsync(gen2.AttemptId, token);
            (await sharedStore.ReadAsync(token)).State.Epoch.ShouldBe(2);
            (await sharedStore.ReadAsync(token)).State.Committed!.RootDigest.ShouldBe(gen2.RootDigest);
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// Altering any immutable core identity field alongside a legacy-stripped <c>SharedAdmissionSealed = null</c>
    /// must still fail closed in <c>ReleaseCoreAsync</c> and preserve the fence.
    /// </summary>
    [Theory]
    [InlineData("HostId")]
    [InlineData("Sequence")]
    [InlineData("RootDigest")]
    [InlineData("Epoch")]
    public async Task ReleaseStillFailsClosedAndPreservesFenceWhenCoreIdentityFieldIsTamperedAlongsideNullSealedFlag(string tamperedField)
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        CancellationToken token = TestContext.Current.CancellationToken;

        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select(host => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: true))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];

            RouteCatalogDispatchLease owner = await axis3B.AcquireActiveGenerationAsync(token);
            (RouteCatalogActivationState state, string etag) = await sharedStore.ReadAsync(token);
            RouteCatalogDispatchFence original = state.Leases.Single();
            original.SharedAdmissionSealed.ShouldBe(false);

            RouteCatalogDispatchFence tampered = tamperedField switch
            {
                "HostId" => original with { HostId = fixture.Hosts[1].HostId, SharedAdmissionSealed = null },
                "Sequence" => original with { Sequence = original.Sequence + 1, SharedAdmissionSealed = null },
                "RootDigest" => original with { RootDigest = new string('f', 64), SharedAdmissionSealed = null },
                "Epoch" => original with { Epoch = original.Epoch + 1, SharedAdmissionSealed = null },
                _ => throw new ArgumentOutOfRangeException(nameof(tamperedField), tamperedField, null),
            };
            RouteCatalogActivationState next = state with
            {
                LastLease = Math.Max(state.LastLease, tampered.Sequence),
                Leases = [tampered],
            };
            (await sharedStore.CompareExchangeAsync(next, etag, token)).ShouldBeTrue();

            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => owner.DisposeAsync().AsTask());
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBe([tampered]);

            // Restore exact legacy-stripped fence (matching all 5 core fields) so cleanup release succeeds.
            (RouteCatalogActivationState persisted, string currentEtag) = await sharedStore.ReadAsync(token);
            RouteCatalogDispatchFence exactStripped = original with { SharedAdmissionSealed = null };
            (await sharedStore.CompareExchangeAsync(persisted with { Leases = [exactStripped] }, currentEtag, token)).ShouldBeTrue();
            await owner.DisposeAsync();
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// Legacy lifecycle interleaving (<c>PrepareAsync</c>, <c>CommitAsync</c>, <c>RollbackAsync</c>) with Axis 3B
    /// <c>AcquireReadOnlyAsync</c> and <c>AcquireActiveGenerationAsync</c> under <c>HostObservationReuseWindow &gt; 0</c>:
    /// legacy <c>PrepareAsync</c> immediately blocks Axis 3B admissions, and legacy <c>CommitAsync</c>/<c>RollbackAsync</c>
    /// advance <c>Epoch</c> and invalidate Axis 3B cached snapshots and bounded host-observation reuse.
    /// </summary>
    [Fact]
    public async Task LegacyLifecycleInterleavingBlocksAxis3BAdmissionsAndInvalidatesCachedSnapshotsAndObservationReuse()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        RouteCatalogActivation gen2 = fixture.Candidate(generation: 2, predecessor: gen1.RootDigest);
        CancellationToken token = TestContext.Current.CancellationToken;

        int hostCaptures = 0;
        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select((host, index) => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: true,
            hostObservationReuseWindow: TimeSpan.FromSeconds(5),
            onHostCapture: index == 0 ? () => Interlocked.Increment(ref hostCaptures) : null))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];
            var legacy = new PreAxis3BLegacyWriter(sharedStore, fixture.Hosts[1]);

            // Prime Axis 3B snapshot cache and bounded host observation reuse on Epoch 1.
            await using (RouteCatalogDispatchLease firstRead = await axis3B.AcquireReadOnlyAsync(token))
            {
                firstRead.Snapshot.Epoch.ShouldBe(1);
                firstRead.Snapshot.RootDigest.ShouldBe(gen1.RootDigest);
            }

            int capturesAfterPrime = Volatile.Read(ref hostCaptures);
            await using (RouteCatalogDispatchLease warmRead = await axis3B.AcquireReadOnlyAsync(token))
            {
                warmRead.Snapshot.Epoch.ShouldBe(1);
            }

            await using (RouteCatalogDispatchLease warmActive = await axis3B.AcquireActiveGenerationAsync(token))
            {
                warmActive.Snapshot.Epoch.ShouldBe(1);
            }

            // Confirm bounded host-observation reuse was active before legacy lifecycle transition.
            Volatile.Read(ref hostCaptures).ShouldBe(capturesAfterPrime);

            // Legacy PrepareAsync immediately blocks both Axis 3B read-only and active-generation admissions.
            await legacy.PrepareAsync(gen2, token);
            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => axis3B.AcquireReadOnlyAsync(token));
            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => axis3B.AcquireActiveGenerationAsync(token));

            // Legacy pending RollbackAsync unblocks Epoch 1.
            var pendingRollback = new RouteCatalogRollbackRequest(
                gen2.AttemptId,
                RouteCatalogActivationBinding.ComputeDigest(gen2),
                ExpectedEpoch: 1,
                Phase: "pending");
            await legacy.RollbackPendingAsync(pendingRollback, token);
            await using (RouteCatalogDispatchLease afterPendingRollback = await axis3B.AcquireReadOnlyAsync(token))
            {
                afterPendingRollback.Snapshot.Epoch.ShouldBe(1);
                afterPendingRollback.Snapshot.RootDigest.ShouldBe(gen1.RootDigest);
            }

            // Legacy Prepare + Commit of generation 2 advances Epoch to 2 and invalidates snapshot + host-observation reuse.
            RouteCatalogActivation gen2Retry = fixture.Candidate(generation: 2, predecessor: gen1.RootDigest, attempt: "attempt-2-legacy");
            await legacy.PrepareAndCommitAsync(gen2Retry, fixture.Hosts, token);

            int capturesBeforeGen2 = Volatile.Read(ref hostCaptures);
            await using (RouteCatalogDispatchLease gen2Read = await axis3B.AcquireReadOnlyAsync(token))
            {
                gen2Read.Snapshot.Epoch.ShouldBe(2);
                gen2Read.Snapshot.RootDigest.ShouldBe(gen2Retry.RootDigest);
            }

            Volatile.Read(ref hostCaptures).ShouldBeGreaterThan(capturesBeforeGen2);
            await using (RouteCatalogDispatchLease gen2Active = await axis3B.AcquireActiveGenerationAsync(token))
            {
                gen2Active.Snapshot.Epoch.ShouldBe(2);
                gen2Active.Snapshot.RootDigest.ShouldBe(gen2Retry.RootDigest);
            }

            // Legacy committed Rollback advances Epoch to 3 (back to gen1) and again invalidates cached snapshot/observation.
            var committedRollback = new RouteCatalogRollbackRequest(
                gen2Retry.AttemptId,
                RouteCatalogActivationBinding.ComputeDigest(gen2Retry),
                ExpectedEpoch: 2,
                Phase: "committed");
            await legacy.RollbackCommittedAsync(committedRollback, token);

            int capturesBeforeGen3 = Volatile.Read(ref hostCaptures);
            await using (RouteCatalogDispatchLease gen3Read = await axis3B.AcquireReadOnlyAsync(token))
            {
                gen3Read.Snapshot.Epoch.ShouldBe(3);
                gen3Read.Snapshot.RootDigest.ShouldBe(gen1.RootDigest);
            }

            Volatile.Read(ref hostCaptures).ShouldBeGreaterThan(capturesBeforeGen3);
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// Cross-version reconciliation: Axis 3B reconciles an abandoned legacy standalone fence
    /// (<c>SharedAdmissionSealed = null</c>) in a single owner-verified step, and lost-CAS readback
    /// after a legacy strip fails closed without opening a shared group.
    /// </summary>
    [Fact]
    public async Task CrossVersionReconcileRemovesLegacyFenceInOneStepAndLostCasAfterLegacyStripFailsClosed()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        var verifier = Substitute.For<IRouteCatalogQuiescenceVerifier>();
        CancellationToken token = TestContext.Current.CancellationToken;

        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select(host => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: true,
            verifier: verifier))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];
            var legacy = new PreAxis3BLegacyWriter(sharedStore, fixture.Hosts[1]);

            // Part 1: Axis 3B reconciles an abandoned legacy standalone fence in exactly 1 owner-verified step.
            string abandonedLegacyLease = await legacy.AcquireStandaloneLeaseAsync(token);
            RouteCatalogDispatchFence legacyFence = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            legacyFence.LeaseId.ShouldBe(abandonedLegacyLease);
            legacyFence.SharedAdmissionSealed.ShouldBeNull();

            var reconcile = new RouteCatalogQuiescenceRequest(legacyFence.LeaseId, legacyFence.RootDigest, legacyFence.Epoch, "owner-proof");
            await axis3B.ReconcileAsync(reconcile, token);

            await verifier.Received(1).VerifyAsync(reconcile, legacyFence, token);
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();

            // Part 2: Lost-CAS opening acknowledgement where a concurrent legacy CAS write strips SharedAdmissionSealed.
            bool intercepted = false;
            var interceptingStore = new CatalogAdmissionRebaseStore(sharedStore)
            {
                Exchange = async (attempt, state, etag, cancellation) =>
                {
                    if (attempt != 1 || intercepted)
                    {
                        return null;
                    }

                    intercepted = true;
                    (await sharedStore.CompareExchangeAsync(state, etag, cancellation)).ShouldBeTrue();
                    // Immediately simulate a concurrent legacy writer stripping SharedAdmissionSealed via unrelated CAS.
                    string peerLease = await legacy.AcquireStandaloneLeaseAsync(cancellation);
                    await legacy.ReleaseLeaseAsync(peerLease, cancellation);
                    // Simulate lost CAS acknowledgement to the Axis 3B opener.
                    return false;
                },
            };

            using RouteCatalogAuthority openingAuthority = CreateAxis3BAuthority(
                fixture,
                fixture.Hosts[0],
                interceptingStore,
                shareActiveGenerationFences: true,
                verifier: verifier);

            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => openingAuthority.AcquireActiveGenerationAsync(token));

            // The stripped fence remains persisted for owner-verified reconciliation, and no shared group was opened.
            RouteCatalogDispatchFence strandedStripped = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            strandedStripped.SharedAdmissionSealed.ShouldBeNull();

            await using (RouteCatalogDispatchLease freshGroup = await openingAuthority.AcquireActiveGenerationAsync(token))
            {
                freshGroup.ActiveGeneration.ShouldNotBeNull();
                freshGroup.ActiveGeneration.Fence.LeaseId.ShouldNotBe(strandedStripped.LeaseId);
                (await sharedStore.ReadAsync(token)).State.Leases.Count.ShouldBe(2);
            }

            // Reconcile the stranded legacy-stripped fence cleanly in 1 owner-verified step.
            var reconcileStranded = new RouteCatalogQuiescenceRequest(
                strandedStripped.LeaseId,
                strandedStripped.RootDigest,
                strandedStripped.Epoch,
                "owner-proof-stranded");
            await openingAuthority.ReconcileAsync(reconcileStranded, token);
            await verifier.Received(1).VerifyAsync(reconcileStranded, strandedStripped, token);
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// <see cref="RouteCatalogHostOptions.ShareActiveGenerationFences"/> defaults to <see langword="true"/>
    /// and binds to <see langword="false"/> through standard DI configuration binding.
    /// </summary>
    [Fact]
    public void ShareActiveGenerationFencesDefaultsTrueAndBindsFromConfiguration()
    {
        new RouteCatalogHostOptions().ShareActiveGenerationFences.ShouldBeTrue();

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RouteCatalog:ShareActiveGenerationFences"] = "false",
            })
            .Build();
        var services = new ServiceCollection();
        _ = services.AddOptions<RouteCatalogHostOptions>().Bind(configuration.GetSection("RouteCatalog"));
        using ServiceProvider provider = services.BuildServiceProvider();

        provider.GetRequiredService<IOptions<RouteCatalogHostOptions>>().Value.ShareActiveGenerationFences.ShouldBeFalse();
    }

    /// <summary>
    /// Rolling-upgrade mode (<see cref="RouteCatalogHostOptions.ShareActiveGenerationFences"/> = <see langword="false"/>)
    /// still reuses the bounded local host observation on <c>AcquireActiveGenerationAsync</c> attempt 0 while emitting
    /// standalone fences without <c>sharedAdmissionSealed</c>, and keeps standalone <c>AcquireAsync</c> capturing fresh.
    /// </summary>
    [Fact]
    public async Task RollingUpgradeModePreservesBoundedHostObservationReuseOnActiveGenerationAcquisitions()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        CancellationToken token = TestContext.Current.CancellationToken;

        int hostCaptures = 0;
        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select((host, index) => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: false,
            hostObservationReuseWindow: TimeSpan.FromSeconds(5),
            onHostCapture: index == 0 ? () => Interlocked.Increment(ref hostCaptures) : null))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];

            await using (RouteCatalogDispatchLease first = await axis3B.AcquireActiveGenerationAsync(token))
            {
                first.ActiveGeneration.ShouldBeNull();
            }

            int capturesAfterFirst = Volatile.Read(ref hostCaptures);
            await using (RouteCatalogDispatchLease second = await axis3B.AcquireActiveGenerationAsync(token))
            {
                second.ActiveGeneration.ShouldBeNull();
            }

            // Second AcquireActiveGenerationAsync reused the bounded host observation.
            Volatile.Read(ref hostCaptures).ShouldBe(capturesAfterFirst);

            // Standalone AcquireAsync still forces a fresh host capture.
            await using (RouteCatalogDispatchLease standalone = await axis3B.AcquireAsync(token))
            {
                standalone.ActiveGeneration.ShouldBeNull();
            }

            Volatile.Read(ref hostCaptures).ShouldBe(capturesAfterFirst + 1);
            sharedStore.PersistedJsonHistory.ShouldAllBe(
                static json => !json.Contains("sharedAdmissionSealed", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// If a legacy writer strips an already-sealed shared fence (<c>SharedAdmissionSealed = true -&gt; null</c>)
    /// mid-<c>ReconcileAsync</c>, overlapping joins still fail closed, owner final <c>DisposeAsync</c> releases
    /// cleanly without orphaning, and a subsequent peer <c>ReconcileAsync</c> can also remove a retained fence.
    /// </summary>
    [Fact]
    public async Task LegacyStripOfAlreadySealedFenceMidReconcileAllowsCleanOwnerReleaseAndSubsequentReconcile()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        CancellationToken token = TestContext.Current.CancellationToken;

        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select(host => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: true))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];
            var legacy = new PreAxis3BLegacyWriter(sharedStore, fixture.Hosts[1]);

            // Sub-case A: peer seals false -> true, legacy strips true -> null during second proof, owner disposes cleanly.
            RouteCatalogDispatchLease owner = await axis3B.AcquireActiveGenerationAsync(token);
            RouteCatalogDispatchFence originalFence = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            originalFence.SharedAdmissionSealed.ShouldBe(false);
            var reconcile = new RouteCatalogQuiescenceRequest(originalFence.LeaseId, originalFence.RootDigest, originalFence.Epoch, "owner-proof-a");
            var verifierA = Substitute.For<IRouteCatalogQuiescenceVerifier>();
            verifierA.VerifyAsync(reconcile, originalFence with { SharedAdmissionSealed = true }, token).Returns(async _ =>
            {
                (await sharedStore.ReadAsync(token)).State.Leases.Single().SharedAdmissionSealed.ShouldBe(true);
                string peerLease = await legacy.AcquireStandaloneLeaseAsync(token);
                await legacy.ReleaseLeaseAsync(peerLease, token);
                throw new RouteCatalogUnavailableException("Remote work still in progress.");
            });
            using (RouteCatalogAuthority peerA = CreateAxis3BAuthority(fixture, fixture.Hosts[1], sharedStore, shareActiveGenerationFences: true, verifier: verifierA))
            {
                _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => peerA.ReconcileAsync(reconcile, token));
            }

            (await sharedStore.ReadAsync(token)).State.Leases.Single().SharedAdmissionSealed.ShouldBeNull();
            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => axis3B.AcquireActiveGenerationAsync(token));
            await owner.DisposeAsync();
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();

            // Sub-case B: same true -> null strip mid-ReconcileAsync on a retained fence, then peer reconciles cleanly in 1 step.
            RouteCatalogDispatchLease retainedOwner = await axis3B.AcquireActiveGenerationAsync(token);
            RouteCatalogDispatchFence retainedFence = (await sharedStore.ReadAsync(token)).State.Leases.Single();
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<bool> enrolled = retainedOwner.InvokeRemoteAsync(() => pending.Task, token);
            await retainedOwner.DisposeAsync();
            pending.SetException(new TimeoutException("Lost remote response."));
            _ = await Should.ThrowAsync<TimeoutException>(() => enrolled);

            var reconcileB = new RouteCatalogQuiescenceRequest(retainedFence.LeaseId, retainedFence.RootDigest, retainedFence.Epoch, "owner-proof-b");
            var verifierB = Substitute.For<IRouteCatalogQuiescenceVerifier>();
            bool strippedOnce = false;
            verifierB.VerifyAsync(reconcileB, retainedFence with { SharedAdmissionSealed = true }, token).Returns(async _ =>
            {
                strippedOnce = true;
                string peerLease = await legacy.AcquireStandaloneLeaseAsync(token);
                await legacy.ReleaseLeaseAsync(peerLease, token);
                throw new RouteCatalogUnavailableException("Retry after strip.");
            });
            using (RouteCatalogAuthority peerB = CreateAxis3BAuthority(fixture, fixture.Hosts[1], sharedStore, shareActiveGenerationFences: true, verifier: verifierB))
            {
                _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => peerB.ReconcileAsync(reconcileB, token));
                strippedOnce.ShouldBeTrue();
                RouteCatalogDispatchFence strippedNow = (await sharedStore.ReadAsync(token)).State.Leases.Single();
                strippedNow.SharedAdmissionSealed.ShouldBeNull();

                await peerB.ReconcileAsync(reconcileB, token);
                await verifierB.Received(1).VerifyAsync(reconcileB, strippedNow, token);
            }

            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    /// <summary>
    /// Authority-level drift (<c>state.Epoch</c>, <c>state.Committed.RootDigest</c>) or duplicate <c>LeaseId</c>
    /// alongside a legacy-stripped <c>SharedAdmissionSealed = null</c> must still fail closed in <c>ReleaseCoreAsync</c>
    /// and preserve the persisted fence(s).
    /// </summary>
    [Theory]
    [InlineData("StateEpoch")]
    [InlineData("StateCommittedRootDigest")]
    [InlineData("DuplicateLeaseId")]
    public async Task ReleaseFailsClosedOnAuthorityDriftOrDuplicateLeaseIdAlongsideNullSealedFlag(string driftKind)
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        var sharedStore = new JsonSharedRouteCatalogStateStore();
        RouteCatalogActivation gen1 = fixture.Candidate(generation: 1);
        RouteCatalogActivation gen2 = fixture.Candidate(generation: 2, predecessor: gen1.RootDigest);
        CancellationToken token = TestContext.Current.CancellationToken;

        RouteCatalogAuthority[] allHosts = [.. fixture.Hosts.Select(host => CreateAxis3BAuthority(
            fixture,
            host,
            sharedStore,
            shareActiveGenerationFences: true))];
        try
        {
            await ActivateAllAsync(allHosts, gen1, token);
            RouteCatalogAuthority axis3B = allHosts[0];

            RouteCatalogDispatchLease owner = await axis3B.AcquireActiveGenerationAsync(token);
            (RouteCatalogActivationState originalState, string etag) = await sharedStore.ReadAsync(token);
            RouteCatalogDispatchFence exactStripped = originalState.Leases.Single() with { SharedAdmissionSealed = null };

            RouteCatalogActivationState drifted = driftKind switch
            {
                "StateEpoch" => originalState with { Epoch = originalState.Epoch + 1, Leases = [exactStripped] },
                "StateCommittedRootDigest" => originalState with { Committed = gen2, Leases = [exactStripped] },
                "DuplicateLeaseId" => originalState with { Leases = [exactStripped, exactStripped] },
                _ => throw new ArgumentOutOfRangeException(nameof(driftKind), driftKind, null),
            };
            (await sharedStore.CompareExchangeAsync(drifted, etag, token)).ShouldBeTrue();

            _ = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => owner.DisposeAsync().AsTask());
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBe(drifted.Leases);

            // Restore consistent authority state with exact legacy-stripped fence and verify clean release.
            (RouteCatalogActivationState _, string currentEtag) = await sharedStore.ReadAsync(token);
            (await sharedStore.CompareExchangeAsync(originalState with { Leases = [exactStripped] }, currentEtag, token)).ShouldBeTrue();
            await owner.DisposeAsync();
            (await sharedStore.ReadAsync(token)).State.Leases.ShouldBeEmpty();
        }
        finally
        {
            foreach (RouteCatalogAuthority host in allHosts)
            {
                host.Dispose();
            }
        }
    }

    private static RouteCatalogAuthority CreateAxis3BAuthority(
        RouteCatalogTestFixture fixture,
        RouteCatalogHostIdentity host,
        IRouteCatalogStateStore store,
        bool shareActiveGenerationFences,
        TimeSpan? hostObservationReuseWindow = null,
        IRouteCatalogQuiescenceVerifier? verifier = null,
        Action? onHostCapture = null)
    {
        var local = new RouteCatalogHostOptions
        {
            Identity = host,
            Profile = "Development",
            DevelopmentFixture = true,
            ShareActiveGenerationFences = shareActiveGenerationFences,
            HostObservationReuseWindow = hostObservationReuseWindow ?? TimeSpan.FromSeconds(2),
        };
        IOptions<RouteCatalogHostOptions> options = Options.Create(local);
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns("Development");
        RouteCatalogHostObservation observation = fixture.Observations.Single(candidate => candidate.HostId == host.HostId);
        var observer = new ObservedRouteCatalogHost(_ =>
        {
            onHostCapture?.Invoke();
            return Task.FromResult(observation);
        });
        return new RouteCatalogAuthority(
            store,
            new DevelopmentRouteCatalogTrustValidator(options, environment),
            options,
            observer,
            verifier);
    }

    private static async Task ActivateAllAsync(
        IReadOnlyList<RouteCatalogAuthority> authorities,
        RouteCatalogActivation candidate,
        CancellationToken cancellationToken)
    {
        await authorities[0].PrepareAsync(candidate, cancellationToken);
        foreach (RouteCatalogAuthority authority in authorities)
        {
            await authority.ReadyAsync(candidate.AttemptId, cancellationToken);
        }

        await authorities[0].CommitAsync(candidate.AttemptId, cancellationToken);
    }

    /// <summary>
    /// Shared JSON-serialized authority store using the same <see cref="JsonSerializerDefaults.Web"/>
    /// contract as <see cref="DaprRouteCatalogStateStore"/>, retaining every raw JSON payload written.
    /// </summary>
    private sealed class JsonSharedRouteCatalogStateStore : IRouteCatalogStateStore
    {
        private readonly Lock _gate = new();
        private readonly List<string> _persistedJsonHistory = [];
        private byte[] _state = JsonSerializer.SerializeToUtf8Bytes(RouteCatalogActivationState.Empty, s_jsonOptions);
        private long _version;
        private int _exchanges;

        public RouteCatalogStateCoordinates Coordinates { get; } = new("route-catalog", "route-catalog-authority-v1", "http://127.0.0.1:3500/");

        public int Exchanges => Volatile.Read(ref _exchanges);

        public IReadOnlyList<string> PersistedJsonHistory
        {
            get
            {
                lock (_gate)
                {
                    return [.. _persistedJsonHistory];
                }
            }
        }

        public string CurrentJson
        {
            get
            {
                lock (_gate)
                {
                    return Encoding.UTF8.GetString(_state);
                }
            }
        }

        public Task<(RouteCatalogActivationState State, string ETag)> ReadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                RouteCatalogActivationState state = JsonSerializer.Deserialize<RouteCatalogActivationState>(_state, s_jsonOptions)!;
                return Task.FromResult((state, _version.ToString(CultureInfo.InvariantCulture)));
            }
        }

        public Task<bool> CompareExchangeAsync(RouteCatalogActivationState state, string etag, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            byte[] encoded = JsonSerializer.SerializeToUtf8Bytes(state, s_jsonOptions);
            return Task.FromResult(CompareExchangeRawJson(encoded, etag));
        }

        public (byte[] RawJson, string ETag) ReadRawJson()
        {
            lock (_gate)
            {
                return (_state.ToArray(), _version.ToString(CultureInfo.InvariantCulture));
            }
        }

        public bool CompareExchangeRawJson(byte[] encoded, string etag)
        {
            lock (_gate)
            {
                if (etag != _version.ToString(CultureInfo.InvariantCulture))
                {
                    return false;
                }

                _state = encoded;
                _version++;
                _persistedJsonHistory.Add(Encoding.UTF8.GetString(encoded));
                Interlocked.Increment(ref _exchanges);
                return true;
            }
        }
    }

    /// <summary>
    /// Simulates a pre-Axis 3B (5.6.0) authority writer whose dispatch-fence record lacks <c>SharedAdmissionSealed</c>,
    /// so deserializing and re-serializing state naturally drops <c>sharedAdmissionSealed</c> on CAS writes.
    /// </summary>
    private sealed class PreAxis3BLegacyWriter(JsonSharedRouteCatalogStateStore store, RouteCatalogHostIdentity host)
    {
        public Task<string> AcquireStandaloneLeaseAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string leaseId = Hexalith.Commons.UniqueIds.UniqueIdHelper.GenerateSortableUniqueStringId();
            UpdateLegacy(state =>
            {
                if (state.Pending is not null || state.Committed is null)
                {
                    throw new RouteCatalogUnavailableException("Legacy writer: no complete generation is serving.");
                }

                long sequence = checked(state.LastLease + 1);
                var fence = new LegacyRouteCatalogDispatchFence(sequence, leaseId, host.HostId, state.Committed.RootDigest, state.Epoch);
                return state with { LastLease = sequence, Leases = [.. state.Leases, fence] };
            });
            return Task.FromResult(leaseId);
        }

        public Task ReleaseLeaseAsync(string leaseId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            UpdateLegacy(state => state with { Leases = [.. state.Leases.Where(lease => lease.LeaseId != leaseId)] });
            return Task.CompletedTask;
        }

        public Task PrepareAsync(RouteCatalogActivation candidate, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string binding = RouteCatalogActivationBinding.ComputeDigest(candidate);
            UpdateLegacy(state => state with
            {
                Pending = candidate,
                Ready = [],
                Attempts = [.. state.Attempts, new RouteCatalogAttemptBinding(candidate.AttemptId, binding)],
            });
            return Task.CompletedTask;
        }

        public Task RollbackPendingAsync(RouteCatalogRollbackRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            UpdateLegacy(state => state with
            {
                Pending = null,
                Ready = [],
                CompletedTransitions = [.. state.CompletedTransitions, request],
            });
            return Task.CompletedTask;
        }

        public Task PrepareAndCommitAsync(
            RouteCatalogActivation candidate,
            IReadOnlyList<RouteCatalogHostIdentity> requiredHosts,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string binding = RouteCatalogActivationBinding.ComputeDigest(candidate);
            RouteCatalogEnvelope envelope = RouteCatalogCodec.Decode(candidate.CanonicalCatalog, candidate.RootDigest);
            RouteCatalogHostAttestation[] receipts = [.. requiredHosts.Select(requiredHost => new RouteCatalogHostAttestation(
                candidate.AttemptId,
                binding,
                envelope.Generation,
                candidate.RootDigest,
                envelope.RouteFacetDigest,
                envelope.IdempotencyFacetDigest,
                envelope.Profile,
                requiredHost))];
            UpdateLegacy(state => state with
            {
                Pending = candidate,
                Ready = receipts,
                Attempts = [.. state.Attempts, new RouteCatalogAttemptBinding(candidate.AttemptId, binding)],
            });
            UpdateLegacy(state => state with
            {
                Epoch = checked(state.Epoch + 1),
                Previous = state.Committed,
                Committed = candidate,
                Pending = null,
                Ready = [],
            });
            return Task.CompletedTask;
        }

        public Task RollbackCommittedAsync(RouteCatalogRollbackRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            UpdateLegacy(state => state with
            {
                Epoch = checked(state.Epoch + 1),
                Committed = state.Previous,
                Previous = null,
                Ready = [],
                CompletedTransitions = [.. state.CompletedTransitions, request],
            });
            return Task.CompletedTask;
        }

        private void UpdateLegacy(Func<LegacyRouteCatalogActivationState, LegacyRouteCatalogActivationState> transform)
        {
            for (int attempt = 0; attempt < 32; attempt++)
            {
                (byte[] raw, string etag) = store.ReadRawJson();
                LegacyRouteCatalogActivationState current = JsonSerializer.Deserialize<LegacyRouteCatalogActivationState>(raw, s_jsonOptions)!;
                LegacyRouteCatalogActivationState next = transform(current);
                byte[] encoded = JsonSerializer.SerializeToUtf8Bytes(next, s_jsonOptions);
                if (store.CompareExchangeRawJson(encoded, etag))
                {
                    return;
                }
            }

            throw new InvalidOperationException("Legacy writer could not complete CAS.");
        }
    }

    private sealed record LegacyRouteCatalogDispatchFence(
        long Sequence,
        string LeaseId,
        string HostId,
        string RootDigest,
        long Epoch);

    private sealed record LegacyRouteCatalogActivationState(
        long Epoch,
        RouteCatalogActivation? Committed,
        RouteCatalogActivation? Previous,
        RouteCatalogActivation? Pending,
        IReadOnlyList<RouteCatalogHostAttestation> Ready,
        long LastLease,
        IReadOnlyList<LegacyRouteCatalogDispatchFence> Leases)
    {
        public IReadOnlyList<RouteCatalogAttemptBinding> Attempts { get; init; } = [];

        public IReadOnlyList<RouteCatalogRollbackRequest> CompletedTransitions { get; init; } = [];
    }
}
