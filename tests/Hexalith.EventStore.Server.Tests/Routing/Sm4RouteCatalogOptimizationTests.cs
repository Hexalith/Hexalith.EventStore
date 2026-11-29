using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Verifies bounded SM4 routing-codec and activation-backoff optimizations preserve exact protocol semantics.</summary>
public sealed class Sm4RouteCatalogOptimizationTests
{
    /// <summary>Direct v2 binding serialization produces the exact byte-for-byte SHA-256 of the legacy JsonNode preimage.</summary>
    [Fact]
    public void DirectV2BindingDigestMatchesLegacyJsonNodePreimageByteForByte()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        RouteCatalogActivation candidate = fixture.Candidate();
        RouteCatalogActivation withTechnical = candidate with
        {
            TechnicalHttpReceivers =
            [
                new(
                    candidate.RequiredHosts[0].AppId,
                    RouteCatalogTechnicalHttpPolicy.FenceVersion,
                    [
                        new(
                            "/api/v1/streams/read/workload",
                            ["POST"],
                            "Hexalith.EventStore.Controllers.StreamsController.ReadWorkloadStreamAsync",
                            new string('a', 64),
                            new string('b', 64),
                            ["DaprInternal:eventstore:stream-read"],
                            new string('c', 64),
                            new string('d', 64))
                        {
                            CredentialKind = "workload",
                        },
                        new(
                            "/api/v1/streams/read/health",
                            ["GET"],
                            "Hexalith.EventStore.Controllers.StreamsController.HealthAsync",
                            new string('e', 64),
                            new string('f', 64),
                            ["EventStoreHuman"],
                            new string('1', 64),
                            new string('2', 64)),
                    ])
                {
                    Invocations =
                    [
                        new("folders", "api/v1/streams/read/workload", ["POST", "GET"]),
                        new("tenants", "api/v1/streams/read/health", ["GET"]),
                    ],
                },
            ],
        };

        RouteCatalogEnvelope envelope = RouteCatalogCodec.Decode(withTechnical.CanonicalCatalog, withTechnical.RootDigest);
        var capabilities = withTechnical.ProjectionCapabilities ?? [];
        byte[] legacyV1 = JsonSerializer.SerializeToUtf8Bytes(new
        {
            purpose = "route-catalog-activation",
            version = 1,
            withTechnical.AttemptId,
            withTechnical.RootDigest,
            withTechnical.PredecessorRootDigest,
            envelope.Generation,
            envelope.Profile,
            envelope.RouteFacetDigest,
            envelope.IdempotencyFacetDigest,
            withTechnical.Owner,
            hosts = withTechnical.RequiredHosts.OrderBy(h => h.HostId, StringComparer.Ordinal).ToArray(),
            auxiliary = (withTechnical.AuxiliaryOperations ?? []).OrderBy(a => a.AppId, StringComparer.Ordinal)
                .ThenBy(a => a.Domain, StringComparer.Ordinal).ThenBy(a => a.Method, StringComparer.Ordinal)
                .ThenBy(a => a.Operation, StringComparer.Ordinal).ToArray(),
            capabilities = capabilities.OrderBy(c => c.AppId, StringComparer.Ordinal)
                .ThenBy(c => c.Domain, StringComparer.Ordinal)
                .ThenBy(c => c.ContractVersion, StringComparer.Ordinal)
                .Select(c => c with { ProjectionTypes = c.ProjectionTypes.Order(StringComparer.Ordinal).ToArray() })
                .ToArray(),
        });
        JsonObject versioned = JsonNode.Parse(legacyV1)!.AsObject();
        versioned["version"] = 2;
        versioned["technicalHttpReceivers"] = JsonSerializer.SerializeToNode(
            withTechnical.TechnicalHttpReceivers!.OrderBy(receiver => receiver.AppId, StringComparer.Ordinal)
                .Select(receiver => receiver with
                {
                    Endpoints = receiver.Endpoints.OrderBy(TechnicalHttpCatalogBinding.Key, StringComparer.Ordinal).ToArray(),
                    Invocations = receiver.Invocations?.OrderBy(TechnicalHttpCatalogBinding.InvocationKey, StringComparer.Ordinal)
                        .Select(invocation => invocation with { HttpMethods = invocation.HttpMethods.Order(StringComparer.Ordinal).ToArray() })
                        .ToArray(),
                }).ToArray());
        string legacyExpected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(versioned.ToJsonString())));

        RouteCatalogActivationBinding.ComputeDigest(withTechnical).ShouldBe(legacyExpected);
    }

    /// <summary>Default-mode ReadProfile returns the exact validated profile and still rejects wrong root digests or altered bytes.</summary>
    [Fact]
    public void ReadProfileWithoutDecodeScopeVerifiesExactBytesAndExpectedRoot()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        RouteCatalogActivation candidate = fixture.Candidate();

        // Prime validated encoding through ordinary Decode.
        RouteCatalogEnvelope decoded = RouteCatalogCodec.Decode(candidate.CanonicalCatalog, candidate.RootDigest);
        RouteCatalogCodec.ReadProfile(candidate.CanonicalCatalog, candidate.RootDigest).ShouldBe(decoded.Profile);
        RouteCatalogCodec.ReadProfile(candidate.CanonicalCatalog, null).ShouldBe(decoded.Profile);

        // Wrong expected root must still fail closed.
        Should.Throw<RouteCatalogValidationException>(() =>
            RouteCatalogCodec.ReadProfile(candidate.CanonicalCatalog, new string('0', 64)));

        // Altered bytes must still fail closed.
        byte[] tampered = candidate.CanonicalCatalog.ToArray();
        tampered[^1] = (byte)' ';
        Should.Throw<RouteCatalogValidationException>(() =>
            RouteCatalogCodec.ReadProfile(tampered, candidate.RootDigest));
    }

    /// <summary>ProjectionActivationWorker backs off exponentially across repeated deferrals on both refusal and exception paths and clamps at RetryMaxDelay.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProjectionActivationWorkerAppliesBoundedExponentialBackoffAcrossRepeatedDeferrals(bool throwException)
    {
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
        var identity = new AggregateIdentity("tenant-a", "folders", "folder-a");
        var options = new ProjectionDispatchOptions
        {
            RetryBaseDelay = TimeSpan.FromMilliseconds(100),
            RetryMaxDelay = TimeSpan.FromSeconds(120),
        };
        ProjectionActivationWorkItem current = ProjectionActivationWorkItem.Create(identity, clock.GetUtcNow());
        var deferredUntil = new List<DateTimeOffset>();
        IProjectionActivationOutbox outbox = Substitute.For<IProjectionActivationOutbox>();
        outbox.GetDueAsync(Arg.Any<DateTimeOffset>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => new[] { current });
        outbox.DeferAsync(Arg.Any<ProjectionActivationWorkItem>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                DateTimeOffset due = call.ArgAt<DateTimeOffset>(1);
                deferredUntil.Add(due);
                current = current with { Attempt = current.Attempt + 1, NextDueUtc = due };
                return Task.CompletedTask;
            });

        IProjectionSourceGuardDelivery guard = Substitute.For<IProjectionSourceGuardDelivery>();
        guard.ReclaimCompletedReplayAsync(identity, Arg.Any<CancellationToken>()).Returns(true);
        if (throwException)
        {
            guard.TryDeliverAsync(identity, Arg.Any<CancellationToken>())
                .Returns<Task<ProjectionSourceGuardDeliveryResult>>(_ => throw new IOException("transient failure"));
        }
        else
        {
            guard.TryDeliverAsync(identity, Arg.Any<CancellationToken>())
                .Returns(new ProjectionSourceGuardDeliveryResult(true, false, "delivery_state_unavailable"));
        }

        using var worker = new ProjectionActivationWorker(
            outbox,
            Substitute.For<IProjectionUpdateOrchestrator>(),
            Options.Create(options),
            clock,
            guard);

        DateTimeOffset t0 = clock.GetUtcNow();
        await worker.RunOnceAsync(TestContext.Current.CancellationToken); // Attempt 0 -> +100ms
        clock.Advance(TimeSpan.FromMilliseconds(100));
        await worker.RunOnceAsync(TestContext.Current.CancellationToken); // Attempt 1 -> +200ms
        clock.Advance(TimeSpan.FromMilliseconds(200));
        await worker.RunOnceAsync(TestContext.Current.CancellationToken); // Attempt 2 -> +400ms
        // Jump to high attempt > 10 and extreme overflow boundaries (62, int.MaxValue) to prove full clamp without overflow.
        current = current with { Attempt = 12, NextDueUtc = clock.GetUtcNow() };
        await worker.RunOnceAsync(TestContext.Current.CancellationToken); // Attempt 12 -> +120s
        current = current with { Attempt = 62, NextDueUtc = clock.GetUtcNow() };
        await worker.RunOnceAsync(TestContext.Current.CancellationToken); // Attempt 62 -> +120s
        current = current with { Attempt = int.MaxValue, NextDueUtc = clock.GetUtcNow() };
        await worker.RunOnceAsync(TestContext.Current.CancellationToken); // Attempt int.MaxValue -> +120s

        deferredUntil.ShouldBe(
        [
            t0 + TimeSpan.FromMilliseconds(100),
            t0 + TimeSpan.FromMilliseconds(300),
            t0 + TimeSpan.FromMilliseconds(700),
            t0 + TimeSpan.FromMilliseconds(300) + TimeSpan.FromSeconds(120),
            t0 + TimeSpan.FromMilliseconds(300) + TimeSpan.FromSeconds(120),
            t0 + TimeSpan.FromMilliseconds(300) + TimeSpan.FromSeconds(120),
        ]);
    }

    /// <summary>ObservedRouteCatalogHost and CommittedRouteCatalogSnapshot reject or recompute invalid binding digests.</summary>
    [Fact]
    public async Task ValidatedBindingHelpersRejectOrFallbackOnMalformedDigests()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        RouteCatalogActivation candidate = fixture.Candidate();
        string expectedDigest = RouteCatalogActivationBinding.ComputeDigest(candidate);
        var host = new ObservedRouteCatalogHost(_ => Task.FromResult(fixture.Observations[0]));

        await Should.ThrowAsync<ArgumentException>(() =>
            host.ObserveWithValidatedBindingAsync(candidate, string.Empty, fixture.Store.Coordinates, TestContext.Current.CancellationToken));
        await Should.ThrowAsync<ArgumentException>(() =>
            host.ObserveWithValidatedBindingAsync(candidate, "not-a-hex-digest", fixture.Store.Coordinates, TestContext.Current.CancellationToken));

        RouteCatalogHostIdentity observed = await host.ObserveWithValidatedBindingAsync(
            candidate, expectedDigest, fixture.Store.Coordinates, TestContext.Current.CancellationToken);
        observed.ShouldBe(fixture.Hosts[0]);

        var fallbackSnapshot = new CommittedRouteCatalogSnapshot(candidate, 1, fixture.Hosts[0].AppId, fixture.Store.Coordinates, string.Empty);
        fallbackSnapshot.CompleteActivationBindingDigest.ShouldBe(expectedDigest);

        var reusedSnapshot = new CommittedRouteCatalogSnapshot(candidate, 1, fixture.Hosts[0].AppId, fixture.Store.Coordinates, expectedDigest);
        reusedSnapshot.CompleteActivationBindingDigest.ShouldBe(expectedDigest);
    }

    /// <summary>Read-only metadata verification leases are never borrowed by AcquireOrBorrowScopeAsync as durable command fences.</summary>
    [Fact]
    public async Task AcquireOrBorrowScopeNeverBorrowsReadOnlyVerificationLease()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        await fixture.ActivateAsync(fixture.Candidate());
        int writes = 0;
        IRouteCatalogStateStore store = Substitute.For<IRouteCatalogStateStore>();
        store.Coordinates.Returns(fixture.Store.Coordinates);
        store.ReadAsync(Arg.Any<CancellationToken>()).Returns(call => fixture.Store.ReadAsync(call.Arg<CancellationToken>()));
        store.CompareExchangeAsync(Arg.Any<RouteCatalogActivationState>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Interlocked.Increment(ref writes);
                return fixture.Store.CompareExchangeAsync(
                    call.ArgAt<RouteCatalogActivationState>(0),
                    call.ArgAt<string>(1),
                    call.ArgAt<CancellationToken>(2));
            });

        var options = Options.Create(new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = true,
        });
        IHostEnvironment environment = CreateDevelopmentEnvironment();
        using var authority = new RouteCatalogAuthority(
            store,
            new DevelopmentRouteCatalogTrustValidator(options, environment),
            options,
            new ObservedRouteCatalogHost(_ => Task.FromResult(fixture.Observations[0])),
            environment: environment);

        // A read-only lease must never satisfy a durable command fence request.
        await using RouteCatalogDispatchLease readOnly = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken);
        using (RouteCatalogRemoteCall.Enter(readOnly))
        {
            int writesBeforeDurable = writes;
            await using RouteCatalogDispatchLease durable = await RouteCatalogAuthority.AcquireOrBorrowScopeAsync(authority, TestContext.Current.CancellationToken);
            durable.ShouldNotBeSameAs(readOnly);
            writes.ShouldBeGreaterThan(writesBeforeDurable);
        }

        (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
    }

    /// <summary>AcquireReadOnlyAsync verifies fresh committed authority with one read, zero CAS writes, and fails closed when a successor is pending.</summary>
    [Fact]
    public async Task AcquireReadOnlyVerifiesAuthorityWithoutStoreWritesAndFailsClosedOnPendingGeneration()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        await fixture.ActivateAsync(fixture.Candidate());
        int reads = 0;
        int writes = 0;
        IRouteCatalogStateStore store = Substitute.For<IRouteCatalogStateStore>();
        store.Coordinates.Returns(fixture.Store.Coordinates);
        store.ReadAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            Interlocked.Increment(ref reads);
            return fixture.Store.ReadAsync(call.Arg<CancellationToken>());
        });
        store.CompareExchangeAsync(Arg.Any<RouteCatalogActivationState>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Interlocked.Increment(ref writes);
                return fixture.Store.CompareExchangeAsync(
                    call.ArgAt<RouteCatalogActivationState>(0),
                    call.ArgAt<string>(1),
                    call.ArgAt<CancellationToken>(2));
            });

        var options = Options.Create(new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = true,
        });
        IHostEnvironment environment = CreateDevelopmentEnvironment();
        using var authority = new RouteCatalogAuthority(
            store,
            new DevelopmentRouteCatalogTrustValidator(options, environment),
            options,
            new ObservedRouteCatalogHost(_ => Task.FromResult(fixture.Observations[0])),
            environment: environment);

        await using (RouteCatalogDispatchLease first = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            reads.ShouldBe(2);
            writes.ShouldBe(0);
            (await fixture.Store.ReadAsync(TestContext.Current.CancellationToken)).State.Leases.ShouldBeEmpty();
        }

        writes.ShouldBe(0);

        // Preparing a successor must immediately fail closed read-only verification.
        RouteCatalogActivation nextCandidate = fixture.Candidate(generation: 2, predecessor: fixture.Candidate().RootDigest);
        await fixture.Authorities[0].PrepareAsync(nextCandidate, TestContext.Current.CancellationToken);
        await Should.ThrowAsync<RouteCatalogUnavailableException>(() =>
            authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken));
        writes.ShouldBe(0);
    }

    /// <summary>Read-only classification predicates admit only strictly side-effect-free native proof probes and enrolled Gateway stream-read endpoints.</summary>
    [Fact]
    public void ReadOnlyClassificationPredicatesAllowOnlyStrictSideEffectFreePaths()
    {
        var methodTransport = new RouteCatalogNativeActorTransport("method", "PUT", new string('a', 64), new string('b', 64), new string('c', 64));
        var reminderTransport = methodTransport with { Kind = "reminder" };
        var timerTransport = methodTransport with { Kind = "timer" };

        foreach (string allowedMethod in new[]
        {
            "InspectSourceProofAsync",
            "InspectSourceMetadataPairAsync",
            "ReadNativeSourceBatchAsync",
            "ReadNativeEventsBoundedRangeAsync",
        })
        {
            var ctx = new DefaultHttpContext();
            ctx.Request.Method = HttpMethods.Put;
            ctx.Request.RouteValues["actorTypeName"] = "AggregateActor";
            ctx.Request.RouteValues["methodName"] = allowedMethod;
            TechnicalHttpRouteCatalogReceiver.IsReadOnlyAggregateActorMethod(ctx, methodTransport).ShouldBeTrue();

            ctx.Request.Method = HttpMethods.Post;
            TechnicalHttpRouteCatalogReceiver.IsReadOnlyAggregateActorMethod(ctx, methodTransport).ShouldBeFalse();

            ctx.Request.Method = HttpMethods.Put;
            TechnicalHttpRouteCatalogReceiver.IsReadOnlyAggregateActorMethod(ctx, reminderTransport).ShouldBeFalse();
            TechnicalHttpRouteCatalogReceiver.IsReadOnlyAggregateActorMethod(ctx, timerTransport).ShouldBeFalse();
        }

        // Barrier-recovery read methods, mutating actor methods, and non-AggregateActor types must stay durably fenced.
        foreach (string excludedMethod in new[] { "GetStreamMetadataAsync", "ReadEventsRangeAsync", "ProcessCommandAsync", "BootstrapSourceProofAsync" })
        {
            var ctx = new DefaultHttpContext();
            ctx.Request.Method = HttpMethods.Put;
            ctx.Request.RouteValues["actorTypeName"] = "AggregateActor";
            ctx.Request.RouteValues["methodName"] = excludedMethod;
            TechnicalHttpRouteCatalogReceiver.IsReadOnlyAggregateActorMethod(ctx, methodTransport).ShouldBeFalse();
        }

        var wrongActor = new DefaultHttpContext();
        wrongActor.Request.Method = HttpMethods.Put;
        wrongActor.Request.RouteValues["actorTypeName"] = "IdempotencyAdmissionActor";
        wrongActor.Request.RouteValues["methodName"] = "InspectSourceProofAsync";
        TechnicalHttpRouteCatalogReceiver.IsReadOnlyAggregateActorMethod(wrongActor, methodTransport).ShouldBeFalse();

        var gatewayEndpoint = new RouteCatalogTechnicalHttpEndpoint(
            "/api/v1/streams/read/workload", ["POST"],
            "Hexalith.EventStore.Gateway,Hexalith.EventStore.Controllers.StreamsController.ReadWorkloadStreamAsync",
            new string('a', 64), new string('b', 64), ["DaprInternal:eventstore:stream-read"], new string('c', 64), new string('d', 64))
        { CredentialKind = "workload" };
        var nonGatewayEndpoint = gatewayEndpoint with { ActionIdentity = "Hexalith.Other.Server,OtherController.ReadAsync" };
        var humanEndpoint = gatewayEndpoint with { CredentialKind = "human" };

        var streamCtx = new DefaultHttpContext();
        streamCtx.Request.Method = HttpMethods.Post;
        streamCtx.Request.Path = "/api/v1/streams/read/workload";
        TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpoint(streamCtx, gatewayEndpoint).ShouldBeTrue();
        TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpoint(streamCtx, nonGatewayEndpoint).ShouldBeFalse();
        TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpoint(streamCtx, humanEndpoint).ShouldBeFalse();
        TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpoint(streamCtx, null).ShouldBeFalse();

        streamCtx.Request.Method = HttpMethods.Get;
        TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpoint(streamCtx, gatewayEndpoint).ShouldBeFalse();

        RouteCatalogInvocationHandler.IsReadOnlyStreamWorkloadRequest("api/v1/streams/read/workload", HttpMethod.Post).ShouldBeTrue();
        RouteCatalogInvocationHandler.IsReadOnlyStreamWorkloadRequest("/api/v1/streams/read/workload/", HttpMethod.Post).ShouldBeTrue();
        RouteCatalogInvocationHandler.IsReadOnlyStreamWorkloadRequest("api/v1/streams/read/workload", HttpMethod.Get).ShouldBeFalse();
        RouteCatalogInvocationHandler.IsReadOnlyStreamWorkloadRequest("api/v1/commands", HttpMethod.Post).ShouldBeFalse();
    }

    /// <summary>AcquireReadOnlyAsync fails closed on unactivated store, post-validation cancellation, mid-verification authority drift, and concurrent PrepareAsync.</summary>
    [Theory]
    [InlineData("unactivated")]
    [InlineData("cancel")]
    [InlineData("identity")]
    [InlineData("profile")]
    [InlineData("coordinates")]
    [InlineData("concurrent-prepare")]
    public async Task AcquireReadOnlyFailsClosedOnUnactivatedStoreCancellationDriftAndConcurrentPrepare(string scenario)
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        if (scenario != "unactivated")
        {
            await fixture.ActivateAsync(fixture.Candidate());
        }

        int writes = 0;
        RouteCatalogStateCoordinates activeCoordinates = fixture.Store.Coordinates;
        IRouteCatalogStateStore store = Substitute.For<IRouteCatalogStateStore>();
        store.Coordinates.Returns(_ => activeCoordinates);
        store.ReadAsync(Arg.Any<CancellationToken>()).Returns(call => fixture.Store.ReadAsync(call.Arg<CancellationToken>()));
        store.CompareExchangeAsync(Arg.Any<RouteCatalogActivationState>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Interlocked.Increment(ref writes);
                return fixture.Store.CompareExchangeAsync(
                    call.ArgAt<RouteCatalogActivationState>(0),
                    call.ArgAt<string>(1),
                    call.ArgAt<CancellationToken>(2));
            });

        var local = new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = true,
        };
        using var cts = new CancellationTokenSource();
        var options = Options.Create(local);
        IHostEnvironment environment = CreateDevelopmentEnvironment();
        using var authority = new RouteCatalogAuthority(
            store,
            new DevelopmentRouteCatalogTrustValidator(options, environment),
            options,
            new ObservedRouteCatalogHost(async _ =>
            {
                if (scenario == "cancel") cts.Cancel();
                if (scenario == "identity") local.Identity = fixture.Hosts[1];
                if (scenario == "profile") local.Profile = "Production";
                if (scenario == "coordinates") activeCoordinates = activeCoordinates with { StateKey = "drifted-key" };
                if (scenario == "concurrent-prepare")
                {
                    RouteCatalogActivation next = fixture.Candidate(generation: 2, predecessor: fixture.Candidate().RootDigest);
                    await fixture.Authorities[0].PrepareAsync(next, CancellationToken.None);
                }

                return fixture.Observations[0];
            }),
            environment: environment);

        if (scenario == "cancel")
        {
            await Should.ThrowAsync<OperationCanceledException>(() => authority.AcquireReadOnlyAsync(cts.Token));
        }
        else
        {
            await Should.ThrowAsync<RouteCatalogUnavailableException>(() => authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken));
        }

        writes.ShouldBe(0);
    }

    /// <summary>Snapshot memo reuses immutable snapshots when enabled, invalidates on LocalAppId change, clears on opt-out, and never retains after Dispose.</summary>
    [Fact]
    public async Task SnapshotMemoReusesInvalidatesOnAppIdClearsOnOptOutAndDoesNotRetainAfterDispose()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        await fixture.ActivateAsync(fixture.Candidate());
        var local = new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = true,
            ScopedDecodeReuse = true,
            RetainValidatedCatalogBytes = true,
        };
        int hostIndex = 0;
        var options = Options.Create(local);
        IHostEnvironment environment = CreateDevelopmentEnvironment();
        using var authority = new RouteCatalogAuthority(
            fixture.Store,
            new DevelopmentRouteCatalogTrustValidator(options, environment),
            options,
            new ObservedRouteCatalogHost(_ => Task.FromResult(fixture.Observations[hostIndex])),
            environment: environment);

        CommittedRouteCatalogSnapshot firstSnapshot;
        await using (RouteCatalogDispatchLease first = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            firstSnapshot = first.Snapshot;
        }

        await using (RouteCatalogDispatchLease second = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            second.Snapshot.ShouldBeSameAs(firstSnapshot);
        }

        // Switching LocalAppId within the same RequiredHosts set must produce a new snapshot with the updated AppId.
        hostIndex = 1;
        local.Identity = fixture.Hosts[1];
        await using (RouteCatalogDispatchLease otherHost = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            otherHost.Snapshot.ShouldNotBeSameAs(firstSnapshot);
            otherHost.Snapshot.LocalAppId.ShouldBe(fixture.Hosts[1].AppId);
        }

        // Disabling RetainValidatedCatalogBytes must bypass and clear the cached snapshot.
        local.RetainValidatedCatalogBytes = false;
        CommittedRouteCatalogSnapshot uncachedA;
        await using (RouteCatalogDispatchLease leaseA = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            uncachedA = leaseA.Snapshot;
        }

        await using (RouteCatalogDispatchLease leaseB = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            leaseB.Snapshot.ShouldNotBeSameAs(uncachedA);
        }

        // Re-enable, populate, then Dispose and verify post-disposal never retains a cached snapshot.
        local.RetainValidatedCatalogBytes = true;
        await using (await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken)) { }
        authority.Dispose();
        System.Reflection.FieldInfo cachedField = typeof(RouteCatalogAuthority).GetField(
            "_cachedSnapshot", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        cachedField.GetValue(authority).ShouldBeNull();

        await using (RouteCatalogDispatchLease afterDispose = await authority.AcquireReadOnlyAsync(TestContext.Current.CancellationToken))
        {
            afterDispose.Snapshot.LocalAppId.ShouldBe(fixture.Hosts[1].AppId);
        }

        cachedField.GetValue(authority).ShouldBeNull();
    }

    /// <summary>RouteCatalogInvocationHandler uses zero-write read-only verification only for enrolled Gateway stream reads and retains durable CAS leases for other calls.</summary>
    [Fact]
    public async Task InvocationHandlerUsesReadOnlyVerificationForGatewayStreamReadsAndDurableLeasesForMutations()
    {
        await using var fixture = new HeldMetadataDispatchFixture();
        await fixture.StartAsync();
        int writesBefore = fixture.Writes;
        using var handler = new RouteCatalogInvocationHandler(
            fixture.Authority,
            new StaticOkHandler(),
            Options.Create(fixture.Options));
        using var client = new HttpClient(handler);

        // 1. Enrolled Gateway POST api/v1/streams/read/workload uses AcquireReadOnlyAsync (0 CAS writes).
        using HttpRequestMessage streamRead = HeldMetadataDispatchFixture.Request();
        using HttpResponseMessage streamResponse = await client.SendAsync(streamRead, TestContext.Current.CancellationToken);
        streamResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
        fixture.Writes.ShouldBe(writesBefore);

        // 2. A non-stream-read POST (an enrolled domain route) must still acquire and release a durable CAS lease (writes > 0).
        RouteCatalogActivation active = fixture.Receiver.Catalog.Candidate();
        RouteCatalogEntry enrolledRoute = RouteCatalogCodec.Decode(active.CanonicalCatalog, active.RootDigest).Routes[0];
        using var processRequest = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri(fixture.Store.Coordinates.HttpEndpoint.TrimEnd('/') + $"/v1.0/invoke/{enrolledRoute.AppId}/method/{enrolledRoute.Method}"))
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage processResponse = await client.SendAsync(processRequest, TestContext.Current.CancellationToken);
        processResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
        fixture.Writes.ShouldBeGreaterThan(writesBefore);
    }

    /// <summary>Wildcard api/v1/** gateway grants qualify for zero-CAS-write read-only verification while non-matching grants, wrong verbs, and non-metadata routes fall back or fail closed.</summary>
    [Fact]
    public async Task InvocationHandlerUsesZeroCasWritesForWildcardGatewayMetadataGrantAndFallsBackOtherwise()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using var wildcardFixture = new HeldMetadataDispatchFixture();
        await wildcardFixture.StartAsync(invocations: [new("eventstore", "api/v1/**", ["POST"])]);
        int writesBefore = wildcardFixture.Writes;
        using var wildcardHandler = new RouteCatalogInvocationHandler(
            wildcardFixture.Authority,
            new StaticOkHandler(),
            Options.Create(wildcardFixture.Options));
        using var wildcardClient = new HttpClient(wildcardHandler);

        using HttpRequestMessage metadataRequest = HeldMetadataDispatchFixture.Request();
        using HttpResponseMessage metadataResponse = await wildcardClient.SendAsync(metadataRequest, token);
        metadataResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
        wildcardFixture.Writes.ShouldBe(writesBefore);

        // Verify exact IsGateway matching for wildcard, non-matching grants, wrong verbs, and non-metadata routes.
        var cell = await wildcardFixture.Receiver.Catalog.Store.ReadAsync(token);
        RouteCatalogActivation activation = cell.State.Committed!;
        CommittedRouteCatalogSnapshot Snapshot(RouteCatalogActivation value)
            => new(value, cell.State.Epoch, "eventstore", wildcardFixture.Store.Coordinates);
        RouteCatalogTechnicalHttpReceiver gateway = activation.TechnicalHttpReceivers!.Single();

        RouteCatalogMetadataRequest.IsGateway(Snapshot(activation), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeTrue();
        RouteCatalogMetadataRequest.IsGateway(Snapshot(activation), "eventstore", "api/v1/streams/read/workload", HttpMethod.Get).ShouldBeFalse();
        RouteCatalogMetadataRequest.IsGateway(Snapshot(activation), "eventstore", "api/v1/commands", HttpMethod.Post).ShouldBeFalse();

        RouteCatalogActivation nonMatchingWildcard = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "api/v2/**", ["POST"])] }],
        };
        RouteCatalogMetadataRequest.IsGateway(Snapshot(nonMatchingWildcard), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeFalse();

        RouteCatalogActivation deeperPath = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "api/v1/streams/read/workload/other", ["POST"])] }],
        };
        RouteCatalogMetadataRequest.IsGateway(Snapshot(deeperPath), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeFalse();

        RouteCatalogActivation wrongVerbGrant = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "api/v1/**", ["GET"])] }],
        };
        RouteCatalogMetadataRequest.IsGateway(Snapshot(wrongVerbGrant), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeFalse();

        // Null HttpMethods fails closed both at snapshot validation and inside RouteCatalogMetadataRequest.IsGateway without NullReferenceException.
        RouteCatalogActivation nullMethodsGrant = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "api/v1/**", null!)] }],
        };
        Should.Throw<RouteCatalogUnavailableException>(() => Snapshot(nullMethodsGrant));
        CommittedRouteCatalogSnapshot snapshotWithNullMethods = Snapshot(activation);
        System.Reflection.FieldInfo receiversField = typeof(CommittedRouteCatalogSnapshot).GetField(
            "<TechnicalHttpReceivers>k__BackingField",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        receiversField.SetValue(
            snapshotWithNullMethods,
            Array.AsReadOnly(new[] { gateway with { Invocations = [new("eventstore", "api/v1/**", null!)] } }));
        RouteCatalogMetadataRequest.IsGateway(snapshotWithNullMethods, "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeFalse();

        // Wildcard trie shapes: final-segment '*' matches workload, mid-path 'api/v1/streams/*' does not, '**' matches.
        RouteCatalogActivation finalSegmentWildcard = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "api/v1/streams/read/*", ["POST"])] }],
        };
        RouteCatalogMetadataRequest.IsGateway(Snapshot(finalSegmentWildcard), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeTrue();

        RouteCatalogActivation nonMatchingScalarWildcard = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "api/v1/streams/*", ["POST"])] }],
        };
        RouteCatalogMetadataRequest.IsGateway(Snapshot(nonMatchingScalarWildcard), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeFalse();

        RouteCatalogActivation recursiveRootWildcard = activation with
        {
            TechnicalHttpReceivers = [gateway with { Invocations = [new("eventstore", "**", ["POST"])] }],
        };
        RouteCatalogMetadataRequest.IsGateway(Snapshot(recursiveRootWildcard), "eventstore", "api/v1/streams/read/workload", HttpMethod.Post).ShouldBeTrue();

        // Held metadata dispatch also qualifies under wildcard api/v1/** grant without extra reads or writes.
        await using (RouteCatalogDispatchLease parent = await wildcardFixture.Authority.AcquireAsync(token))
        {
            using var receiverScope = RouteCatalogRemoteCall.EnterReceiver(parent, token);
            int heldReadsBefore = wildcardFixture.Reads;
            int heldWritesBefore = wildcardFixture.Writes;
            using HttpRequestMessage heldRequest = HeldMetadataDispatchFixture.Request();
            using RouteCatalogHeldMetadataDispatch? held = await wildcardFixture.Authority.GetHeldMetadataDispatchAsync(
                heldRequest, "eventstore", "api/v1/streams/read/workload", token);
#if DEBUG
            held.ShouldNotBeNull().Lease.ShouldBeSameAs(parent);
            wildcardFixture.Reads.ShouldBe(heldReadsBefore);
            wildcardFixture.Writes.ShouldBe(heldWritesBefore);
#else
            held.ShouldBeNull();
#endif
        }

        // Non-matching caller grant through RouteCatalogInvocationHandler must fall back from AcquireReadOnlyAsync to mutating AcquireAsync.
        using var getStreamRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "http://127.0.0.1:3500/v1.0/invoke/eventstore/method/api/v1/streams/read/workload");
        await using (var nonMatchingFixture = new HeldMetadataDispatchFixture())
        {
            await nonMatchingFixture.StartAsync(invocations: [new("sample", "api/v1/**", ["POST"])]);
            int fallbackWritesBefore = nonMatchingFixture.Writes;
            using var fallbackHandler = new RouteCatalogInvocationHandler(
                nonMatchingFixture.Authority,
                new StaticOkHandler(),
                Options.Create(nonMatchingFixture.Options));
            using var fallbackClient = new HttpClient(fallbackHandler);

            using HttpRequestMessage fallbackRequest = HeldMetadataDispatchFixture.Request();
            using HttpResponseMessage fallbackResponse = await fallbackClient.SendAsync(fallbackRequest, token);
            fallbackResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
            nonMatchingFixture.Writes.ShouldBeGreaterThan(fallbackWritesBefore);
        }

        int commandWritesBefore = wildcardFixture.Writes;
        using var commandRequest = new HttpRequestMessage(
            HttpMethod.Post,
            "http://127.0.0.1:3500/v1.0/invoke/eventstore/method/api/v1/commands")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        await Should.ThrowAsync<RouteCatalogUnavailableException>(() => wildcardClient.SendAsync(commandRequest, token));
        wildcardFixture.Writes.ShouldBeGreaterThan(commandWritesBefore);

        int getWritesBefore = wildcardFixture.Writes;
        using HttpResponseMessage getResponse = await wildcardClient.SendAsync(getStreamRequest, token);
        getResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);
        wildcardFixture.Writes.ShouldBeGreaterThan(getWritesBefore);
    }

    /// <summary>Core gateway receiver classification admits only exact Gateway StreamsController.ReadWorkloadStreamAsync on POST /api/v1/streams/read/workload with a bounded requireNativeProof:true body.</summary>
    [Fact]
    public async Task CoreGatewayStreamsControllerReadWorkloadStreamClassificationMatchesOnlyExactAction()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        static ControllerActionDescriptor Descriptor(Type controllerType, string methodName)
            => new()
            {
                ControllerTypeInfo = System.Reflection.IntrospectionExtensions.GetTypeInfo(controllerType),
                MethodInfo = controllerType.GetMethod(methodName)!,
            };

        static DefaultHttpContext JsonContext(string method, string path, string body, string contentType = "application/json; charset=utf-8", string? contentEncoding = null)
        {
            var ctx = new DefaultHttpContext();
            ctx.Request.Method = method;
            ctx.Request.Path = path;
            ctx.Request.ContentType = contentType;
            byte[] bytes = Encoding.UTF8.GetBytes(body);
            ctx.Request.Body = new MemoryStream(bytes);
            ctx.Request.ContentLength = bytes.Length;
            if (contentEncoding is not null)
            {
                ctx.Request.Headers.ContentEncoding = contentEncoding;
            }

            return ctx;
        }

        ControllerActionDescriptor readWorkload = Descriptor(typeof(StreamsController), nameof(StreamsController.ReadWorkloadStreamAsync));
        ControllerActionDescriptor readStream = Descriptor(typeof(StreamsController), nameof(StreamsController.ReadStreamAsync));
        ControllerActionDescriptor readNativeScan = Descriptor(typeof(StreamsController), nameof(StreamsController.ReadNativeSourceScanPageAsync));
        ControllerActionDescriptor fakeController = Descriptor(typeof(FakeStreamsController), nameof(FakeStreamsController.ReadWorkloadStreamAsync));

        const string nativeProofTrueJson = """{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","fromSequence":0,"toSequence":0,"pageSize":1,"requireNativeProof":true}""";

        DefaultHttpContext validContext = JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson);
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(validContext, null, "core:abc123", readWorkload, token)).ShouldBeTrue();
        validContext.Request.Body.Position.ShouldBe(0);

        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson), null, "core:abc123", readStream, token)).ShouldBeFalse();
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson), null, "core:abc123", readNativeScan, token)).ShouldBeFalse();
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson), null, "core:abc123", fakeController, token)).ShouldBeFalse();
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson), null, "technical:abc123", readWorkload, token)).ShouldBeFalse();
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson), null, null, readWorkload, token)).ShouldBeFalse();
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(JsonContext(HttpMethods.Get, "/api/v1/streams/read/workload", nativeProofTrueJson), null, "core:abc123", readWorkload, token)).ShouldBeFalse();

        foreach (string wrongPath in new[] { "/api/v1/streams/read", "/api/v1/streams/scan/workload", "/api/v1/commands" })
        {
            (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(
                JsonContext(HttpMethods.Post, wrongPath, nativeProofTrueJson), null, "core:abc123", readWorkload, token)).ShouldBeFalse();
        }

        // Body edge cases: false, missing, duplicate, non-boolean, malformed, encoded, oversized must fail closed to durable AcquireAsync.
        foreach (string rejectingBody in new[]
        {
            """{"tenant":"tenant-a","requireNativeProof":false}""",
            """{"tenant":"tenant-a"}""",
            """{"requireNativeProof":true,"RequireNativeProof":false}""",
            """{"requireNativeProof":true,"requireNativeProof":true}""",
            """{"requireNativeProof":"true"}""",
            """{"requireNativeProof":1}""",
            """not-json""",
            """[]""",
            "",
            "{\"requireNativeProof\":true,\"pad\":\"" + new string('x', 33000) + "\"}",
        })
        {
            DefaultHttpContext ctx = JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", rejectingBody);
            (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(ctx, null, "core:abc123", readWorkload, token)).ShouldBeFalse();
            ctx.Request.Body.Position.ShouldBe(0);
        }

        DefaultHttpContext encoded = JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson, contentEncoding: "gzip");
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(encoded, null, "core:abc123", readWorkload, token)).ShouldBeFalse();

        DefaultHttpContext nonUtf8 = JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", nativeProofTrueJson, contentType: "application/json; charset=latin1");
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(nonUtf8, null, "core:abc123", readWorkload, token)).ShouldBeFalse();

        // Chunked (ContentLength == null) valid body <= 32 KiB succeeds; chunked body > 32 KiB fails closed to durable lease.
        DefaultHttpContext chunkedValid = JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", "{\"requireNativeProof\":true,\"pad\":\"" + new string('a', 31000) + "\"}");
        chunkedValid.Request.ContentLength = null;
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(chunkedValid, null, "core:abc123", readWorkload, token)).ShouldBeTrue();
        chunkedValid.Request.Body.Position.ShouldBe(0);

        DefaultHttpContext chunkedOversized = JsonContext(HttpMethods.Post, "/api/v1/streams/read/workload", "{\"requireNativeProof\":true,\"pad\":\"" + new string('a', 33000) + "\"}");
        chunkedOversized.Request.ContentLength = null;
        (await TechnicalHttpRouteCatalogReceiver.IsReadOnlyStreamWorkloadEndpointAsync(chunkedOversized, null, "core:abc123", readWorkload, token)).ShouldBeFalse();
        chunkedOversized.Request.Body.Position.ShouldBe(0);
    }

    /// <summary>Real TechnicalHttpRouteCatalogReceiver HTTP middleware uses zero CAS writes for requireNativeProof:true core workload stream reads and acquires durable leases for requireNativeProof:false, duplicate/missing proof, and scan/workload.</summary>
    [Fact]
    public async Task RealTechnicalHttpReceiverUsesZeroWritesForNativeProofTrueCoreStreamReadAndDurableLeaseOtherwise()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        int actorProxyCreations = 0;
        var actorFactory = Substitute.For<IActorProxyFactory>();
        var actor = Substitute.For<IAggregateActor>();
        actor.InspectSourceProofAsync().Returns(Task.FromResult<SourceProofInspection>(null!));
        actor.ReadNativeSourceBatchAsync(Arg.Any<long>(), Arg.Any<long?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>())
            .Returns(Task.FromResult<SourceNativeReadBatch>(null!));
        actor.GetStreamMetadataAsync().Returns(Task.FromResult(new AggregateStreamMetadata(false, 0)));
        actorFactory.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), Arg.Any<string>(), Arg.Any<ActorProxyOptions?>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref actorProxyCreations);
                return actor;
            });

        await using var fixture = new TechnicalHttpCatalogFixture();
        await fixture.StartAsync(
            token,
            services: services =>
            {
                services.AddSingleton(actorFactory);
                services.AddControllers().ConfigureApplicationPartManager(manager => manager.FeatureProviders.Add(new HeldMetadataStreamFeatureProvider()));
            },
            fullInventory: true,
            activate: false,
            inventoryAssembly: "Hexalith.EventStore.Gateway",
            invocations: [new("eventstore-admin-server", "api/v1/**", ["POST"])]);

        var auxiliary = new RouteCatalogAuxiliaryOperation("eventstore", "api/v1/streams/read/workload", "eventstore:stream-read", "gateway");
        fixture.Catalog.UpdateObservation(0, fixture.Catalog.Observations[0] with { AuxiliaryOperations = [auxiliary] });
        RouteCatalogActivation activation = fixture.Catalog.Candidate() with { AuxiliaryOperations = [auxiliary] };
        string binding = RouteCatalogActivationBinding.ComputeDigest(activation);
        await fixture.Catalog.ActivateAsync(activation with { TrustProof = binding });

        async Task<HttpResponseMessage> PostCoreStreamAsync(string path, string operation, string jsonBody)
        {
            using var client = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { BaseAddress = fixture.Client.BaseAddress };
            fixture.Workload(client, operation, caller: "eventstore-admin-server", tenant: "tenant-a", domain: "counter");
            client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.RootHeader, activation.RootDigest);
            client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.EpochHeader, "1");
            client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.BindingHeader, binding);
            using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
            return await client.PostAsync(path, content, token);
        }

        // 1. requireNativeProof:true -> 0 CAS writes (store ETag unchanged), body rewound and parsed by StreamsController.
        string etagBefore = (await fixture.Catalog.Store.ReadAsync(token)).ETag;
        using (HttpResponseMessage nativeProofTrue = await PostCoreStreamAsync(
            "/api/v1/streams/read/workload",
            EventStoreOperationIdentifiers.GatewayStreamRead,
            """{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","fromSequence":0,"toSequence":0,"pageSize":1,"requireNativeProof":true}"""))
        {
            nativeProofTrue.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
            actorProxyCreations.ShouldBeGreaterThan(0);
        }

        (await fixture.Catalog.Store.ReadAsync(token)).ETag.ShouldBe(etagBefore);

        // 2. requireNativeProof:false -> acquires and releases durable CAS lease (ETag advances).
        using (HttpResponseMessage nativeProofFalse = await PostCoreStreamAsync(
            "/api/v1/streams/read/workload",
            EventStoreOperationIdentifiers.GatewayStreamRead,
            """{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","fromSequence":0,"toSequence":0,"pageSize":1,"requireNativeProof":false}"""))
        {
            nativeProofFalse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        string etagAfterFalse = (await fixture.Catalog.Store.ReadAsync(token)).ETag;
        etagAfterFalse.ShouldNotBe(etagBefore);

        // 3. Duplicate requireNativeProof -> fails closed to durable CAS lease.
        using (await PostCoreStreamAsync(
            "/api/v1/streams/read/workload",
            EventStoreOperationIdentifiers.GatewayStreamRead,
            """{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","fromSequence":0,"toSequence":0,"pageSize":1,"requireNativeProof":true,"RequireNativeProof":false}"""))
        {
        }

        string etagAfterDuplicate = (await fixture.Catalog.Store.ReadAsync(token)).ETag;
        etagAfterDuplicate.ShouldNotBe(etagAfterFalse);

        // 4. Missing requireNativeProof -> fails closed to durable CAS lease.
        using (await PostCoreStreamAsync(
            "/api/v1/streams/read/workload",
            EventStoreOperationIdentifiers.GatewayStreamRead,
            """{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","fromSequence":0,"toSequence":0,"pageSize":1}"""))
        {
        }

        string etagAfterMissing = (await fixture.Catalog.Store.ReadAsync(token)).ETag;
        etagAfterMissing.ShouldNotBe(etagAfterDuplicate);

        // 5. Non-read-only core stream route POST /api/v1/streams/scan/workload -> acquires durable CAS lease.
        using (await PostCoreStreamAsync(
            "/api/v1/streams/scan/workload",
            EventStoreOperationIdentifiers.GatewayNativeSourceScan,
            """{"tenant":"tenant-a","domain":"counter","aggregateId":"counter-1","fromSequence":0,"toSequence":0,"pageSize":1,"requireNativeProof":true}"""))
        {
        }

        string etagAfterScan = (await fixture.Catalog.Store.ReadAsync(token)).ETag;
        etagAfterScan.ShouldNotBe(etagAfterMissing);
        (await fixture.Catalog.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();
    }

    /// <summary>DomainServiceResolver borrows an active durable lease with 0 CAS writes, acquires fresh when none is active, and never borrows a read-only verification lease.</summary>
    [Fact]
    public async Task DomainServiceResolverBorrowsActiveDurableLeaseAndNeverBorrowsReadOnlyLease()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        await fixture.ActivateAsync(fixture.Candidate());
        int reads = 0;
        int writes = 0;
        IRouteCatalogStateStore store = Substitute.For<IRouteCatalogStateStore>();
        store.Coordinates.Returns(fixture.Store.Coordinates);
        store.ReadAsync(Arg.Any<CancellationToken>()).Returns(call =>
        {
            Interlocked.Increment(ref reads);
            return fixture.Store.ReadAsync(call.Arg<CancellationToken>());
        });
        store.CompareExchangeAsync(Arg.Any<RouteCatalogActivationState>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Interlocked.Increment(ref writes);
                return fixture.Store.CompareExchangeAsync(
                    call.ArgAt<RouteCatalogActivationState>(0),
                    call.ArgAt<string>(1),
                    call.ArgAt<CancellationToken>(2));
            });

        var options = Options.Create(new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = true,
        });
        IHostEnvironment environment = CreateDevelopmentEnvironment();
        using var authority = new RouteCatalogAuthority(
            store,
            new DevelopmentRouteCatalogTrustValidator(options, environment),
            options,
            new ObservedRouteCatalogHost(_ => Task.FromResult(fixture.Observations[0])),
            environment: environment);
        var resolver = new DomainServiceResolver(
            authority,
            Substitute.For<DaprClient>(),
            Options.Create(new DomainServiceOptions()),
            NullLogger<DomainServiceResolver>.Instance);

        // 1. With no active lease, ResolveAsync acquires and releases a fresh durable CAS lease.
        DomainServiceRegistration? unnested = await resolver.ResolveAsync("tenant-a", "counter", "v1", token);
        unnested.ShouldNotBeNull();
        unnested.AppId.ShouldBe("sample");
        writes.ShouldBe(2);
        (await fixture.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();

        // 2. Inside an active durable lease, ResolveAsync borrows it with 0 extra CAS writes or reads.
        RouteCatalogDispatchLease parent = await authority.AcquireAsync(token);
        await using (new RouteCatalogLeaseReleaser(parent))
        {
            int readsBefore = reads;
            int writesBefore = writes;
            DomainServiceRegistration? borrowed = await resolver.ResolveAsync("tenant-a", "counter", "v1", token);
            borrowed.ShouldNotBeNull();
            borrowed.AppId.ShouldBe("sample");
            reads.ShouldBe(readsBefore);
            writes.ShouldBe(writesBefore);
            (await fixture.Store.ReadAsync(token)).State.Leases.Count.ShouldBe(1);
        }

        (await fixture.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();

        // 3. Inside a read-only verification lease, ResolveAsync never borrows it and acquires a fresh durable lease.
        await using RouteCatalogDispatchLease readOnly = await authority.AcquireReadOnlyAsync(token);
        using (RouteCatalogRemoteCall.Enter(readOnly))
        {
            int writesBefore = writes;
            DomainServiceRegistration? resolved = await resolver.ResolveAsync("tenant-a", "counter", "v1", token);
            resolved.ShouldNotBeNull();
            resolved.AppId.ShouldBe("sample");
            writes.ShouldBe(writesBefore + 2);
        }

        (await fixture.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();

        // 4. Inside a shared active-generation lease, ResolveAsync borrows it with 0 extra CAS writes or reads.
        RouteCatalogDispatchLease shared = await authority.AcquireActiveGenerationAsync(token);
        await using (new RouteCatalogLeaseReleaser(shared))
        {
            int readsBefore = reads;
            int writesBefore = writes;
            DomainServiceRegistration? sharedResolved = await resolver.ResolveAsync("tenant-a", "counter", "v1", token);
            sharedResolved.ShouldNotBeNull();
            sharedResolved.AppId.ShouldBe("sample");
            reads.ShouldBe(readsBefore);
            writes.ShouldBe(writesBefore);
            (await fixture.Store.ReadAsync(token)).State.Leases.Count.ShouldBe(1);
        }

        (await fixture.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();

        // 5. Inside a closed receiver scope or with a cancelled token, ResolveAsync fails closed without acquiring a fresh lease.
        RouteCatalogDispatchLease closedParent = await authority.AcquireAsync(token);
        using (RouteCatalogRemoteCall.EnterReceiver(closedParent, token))
        {
            await closedParent.DisposeAsync();
            int writesBefore = writes;
            await Should.ThrowAsync<RouteCatalogUnavailableException>(() => resolver.ResolveAsync("tenant-a", "counter", "v1", token));
            writes.ShouldBe(writesBefore);
        }

        using (var cancelled = new CancellationTokenSource())
        {
            await cancelled.CancelAsync();
            int writesBefore = writes;
            await Should.ThrowAsync<OperationCanceledException>(() => resolver.ResolveAsync("tenant-a", "counter", "v1", cancelled.Token));
            writes.ShouldBe(writesBefore);
        }

        (await fixture.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();
    }

    private sealed class FakeStreamsController
    {
        public static Task ReadWorkloadStreamAsync() => Task.CompletedTask;
    }

    private sealed class StaticOkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
    }

    private static IHostEnvironment CreateDevelopmentEnvironment()
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        return environment;
    }

    /// <summary>Bounded host-observation reuse avoids redundant hot-path captures within the freshness window while forcing fresh captures on TTL expiry, change-token signal, opt-out, drift, standalone acquire, lifecycle transition, or disposal.</summary>
    [Fact]
    public async Task BoundedHostObservationReuseRespectsWindowChangeTokenOptOutDriftAndLifecycle()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        RouteCatalogActivation firstActivation = fixture.Candidate();
        await fixture.ActivateAsync(firstActivation);
        CancellationToken token = TestContext.Current.CancellationToken;

        var clock = new TestTimeProvider(new DateTimeOffset(2026, 11, 28, 22, 0, 0, TimeSpan.Zero));
        var activeToken = new TestChangeToken();
        int captures = 0;
        int hostIndex = 0;
        var hostOptions = new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = true,
            ScopedDecodeReuse = true,
            RetainValidatedCatalogBytes = true,
            HostObservationReuseWindow = TimeSpan.FromSeconds(2),
        };
        var trust = Substitute.For<IRouteCatalogTrustValidator>();
        trust.ValidateAsync(Arg.Any<RouteCatalogActivation>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var observer = new ObservedRouteCatalogHost(
            _ =>
            {
                Interlocked.Increment(ref captures);
                return Task.FromResult(fixture.Observations[hostIndex]);
            },
            () => activeToken,
            clock);
        using var authority = new RouteCatalogAuthority(
            fixture.Store,
            trust,
            Options.Create(hostOptions),
            observer,
            environment: CreateDevelopmentEnvironment());

        // 1. Cold active-generation opening runs a fresh capture; warm active-generation joins, read-only hops,
        // and subsequent active-generation openings within the freshness window reuse the verified host observation.
        await using (RouteCatalogDispatchLease owner = await authority.AcquireActiveGenerationAsync(token))
        {
            captures.ShouldBe(1);
            await using RouteCatalogDispatchLease warmJoin = await authority.AcquireActiveGenerationAsync(token);
            captures.ShouldBe(1);
            await using RouteCatalogDispatchLease readOnly1 = await authority.AcquireReadOnlyAsync(token);
            captures.ShouldBe(1);
            await using RouteCatalogDispatchLease readOnly2 = await authority.AcquireReadOnlyAsync(token);
            captures.ShouldBe(1);
        }

        await using (RouteCatalogDispatchLease nextCommand = await authority.AcquireActiveGenerationAsync(token))
        {
            captures.ShouldBe(1);
        }

        // 2. Standalone AcquireAsync always performs a fresh capture even within the reuse window.
        await using (await authority.AcquireAsync(token))
        {
            captures.ShouldBe(2);
        }

        // 3. Advancing monotonic time past HostObservationReuseWindow forces a fresh capture on the next read-only hop.
        clock.Advance(TimeSpan.FromSeconds(3));
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(3);
        }

        // 4. Signalling the change token immediately invalidates reuse even at 0 elapsed time.
        activeToken.HasChanged = true;
        activeToken = new TestChangeToken();
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(4);
        }

        // 5. Explicit HostObservationReuseWindow = TimeSpan.Zero, ScopedDecodeReuse = false, and RetainValidatedCatalogBytes = false opt-outs force fresh captures;
        // invalid negative or oversized (> 10s) windows fail closed with Configuration refusal.
        hostOptions.HostObservationReuseWindow = TimeSpan.Zero;
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(5);
        }

        hostOptions.HostObservationReuseWindow = TimeSpan.FromSeconds(2);
        hostOptions.ScopedDecodeReuse = false;
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(6);
        }

        hostOptions.ScopedDecodeReuse = true;
        hostOptions.RetainValidatedCatalogBytes = false;
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(7);
        }

        hostOptions.RetainValidatedCatalogBytes = true;
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(7);
        }

        // Exact boundary: elapsed == maxAge reuses; elapsed > maxAge recaptures; negative elapsed (backward clock) recaptures.
        clock.Advance(TimeSpan.FromSeconds(2));
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(7);
        }

        clock.Advance(TimeSpan.FromTicks(1));
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(8);
        }

        clock.Advance(TimeSpan.FromSeconds(-1));
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(9);
        }

        // ReadbackAsync always forces a fresh capture.
        _ = await authority.ReadbackAsync(token);
        captures.ShouldBe(10);

        hostOptions.HostObservationReuseWindow = TimeSpan.FromMilliseconds(-1);
        RouteCatalogUnavailableException negEx = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => authority.AcquireReadOnlyAsync(token));
        negEx.Category.ShouldBe(RouteCatalogRefusalReason.Configuration);
        hostOptions.HostObservationReuseWindow = TimeSpan.FromSeconds(11);
        RouteCatalogUnavailableException overEx = await Should.ThrowAsync<RouteCatalogUnavailableException>(() => authority.AcquireReadOnlyAsync(token));
        overEx.Category.ShouldBe(RouteCatalogRefusalReason.Configuration);
        hostOptions.HostObservationReuseWindow = TimeSpan.FromSeconds(2);

        // 6. Local identity drift forces a fresh capture.
        hostIndex = 1;
        hostOptions.Identity = fixture.Hosts[1];
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(11);
        }

        hostIndex = 0;
        hostOptions.Identity = fixture.Hosts[0];
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(12);
        }

        // 7. Lifecycle PrepareAsync invalidates and captures; pending RollbackAsync also explicitly invalidates even if prepared by a peer.
        RouteCatalogActivation successor = fixture.Candidate(2, firstActivation.RootDigest);
        await authority.PrepareAsync(successor, token);
        captures.ShouldBe(13);
        await Should.ThrowAsync<RouteCatalogUnavailableException>(() => authority.AcquireReadOnlyAsync(token));
        await authority.RollbackAsync(
            new RouteCatalogRollbackRequest(successor.AttemptId, RouteCatalogActivationBinding.ComputeDigest(successor), 1, "pending"),
            token);
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(14);
        }

        // Peer PrepareAsync + local pending RollbackAsync clears local _validated for firstActivation.
        RouteCatalogActivation successor2 = fixture.Candidate(3, firstActivation.RootDigest);
        await fixture.Authorities[1].PrepareAsync(successor2, token);
        await authority.RollbackAsync(
            new RouteCatalogRollbackRequest(successor2.AttemptId, RouteCatalogActivationBinding.ComputeDigest(successor2), 1, "pending"),
            token);
        await using (await authority.AcquireReadOnlyAsync(token))
        {
            captures.ShouldBe(15);
        }

        // 8. Disposing authority clears the shared observer's _validated so a fresh authority sharing the same observer must recapture.
        authority.Dispose();
        string firstBinding = RouteCatalogActivationBinding.ComputeDigest(firstActivation);
        _ = await observer.ObserveBoundedWithValidatedBindingAsync(
            firstActivation,
            firstBinding,
            fixture.Hosts[0],
            fixture.Store.Coordinates,
            TimeSpan.FromSeconds(2),
            token);
        captures.ShouldBe(16);
    }

    /// <summary>Proves concurrent Invalidate() during in-flight capture cannot resurrect stale cache and failed fresh capture clears prior validated state.</summary>
    [Fact]
    public async Task ObservedHostInvalidationEpochBlocksStalePublishAndFailureClearsPriorCache()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        RouteCatalogActivation activation = fixture.Candidate();
        await fixture.ActivateAsync(activation);
        CancellationToken token = TestContext.Current.CancellationToken;
        string binding = RouteCatalogActivationBinding.ComputeDigest(activation);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int captures = 0;
        bool failNext = false;
        var clock = new TestTimeProvider(new DateTimeOffset(2026, 11, 28, 22, 5, 0, TimeSpan.Zero));
        var observer = new ObservedRouteCatalogHost(
            async ct =>
            {
                int call = Interlocked.Increment(ref captures);
                if (call == 1)
                {
                    entered.TrySetResult();
                    await release.Task.WaitAsync(ct);
                }

                if (failNext)
                {
                    return fixture.Observations[0] with { TopologyDocuments = [] };
                }

                return fixture.Observations[0];
            },
            getChangeToken: null,
            clock);

        // Concurrent Invalidate() during in-flight capture prevents publishing into _validated.
        Task<RouteCatalogHostIdentity> inflight = observer.ObserveWithValidatedBindingAsync(activation, binding, fixture.Store.Coordinates, token);
        await entered.Task.WaitAsync(token);
        observer.Invalidate();
        release.TrySetResult();
        _ = await inflight;
        captures.ShouldBe(1);

        // Next bounded read must miss because invalidation epoch advanced during call 1.
        _ = await observer.ObserveBoundedWithValidatedBindingAsync(activation, binding, fixture.Hosts[0], fixture.Store.Coordinates, TimeSpan.FromSeconds(2), token);
        captures.ShouldBe(2);

        // Warm hit succeeds with no recapture.
        _ = await observer.ObserveBoundedWithValidatedBindingAsync(activation, binding, fixture.Hosts[0], fixture.Store.Coordinates, TimeSpan.FromSeconds(2), token);
        captures.ShouldBe(2);

        // A failing fresh capture invalidates the prior cached entry so subsequent bounded reads recapture instead of reusing stale state.
        failNext = true;
        await Should.ThrowAsync<RouteCatalogUnavailableException>(() =>
            observer.ObserveWithValidatedBindingAsync(activation, binding, fixture.Store.Coordinates, token));
        captures.ShouldBe(3);

        failNext = false;
        _ = await observer.ObserveBoundedWithValidatedBindingAsync(activation, binding, fixture.Hosts[0], fixture.Store.Coordinates, TimeSpan.FromSeconds(2), token);
        captures.ShouldBe(4);
    }

    /// <summary>Proves DI-wired AddEventStoreRouteCatalogObservation invalidates bounded reuse on both IConfiguration reload and EndpointDataSource change, and enforces ActorStateOwnerBoundary on warm reuse hits.</summary>
    [Fact]
    public async Task DiWiredHostObservationChangeTokensAndOwnerBoundaryInvalidateWarmReuse()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        RouteCatalogActivation activation = fixture.Candidate();
        await fixture.ActivateAsync(activation);
        CancellationToken token = TestContext.Current.CancellationToken;

        string tempDir = Path.Combine(Path.GetTempPath(), "sm4-owner-boundary-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string ownersPath = Path.Combine(tempDir, fixture.Hosts[0].HostId + ".actor-state-owners.json");
            var ownerObservations = new[]
            {
                new DevelopmentActorStateOwnerObservation("eventstore", "http://127.0.0.1:3500/", true),
            };
            await File.WriteAllTextAsync(ownersPath, System.Text.Json.JsonSerializer.Serialize(ownerObservations), token);

            var reloadableSource = new MutableConfigSource(new Dictionary<string, string?>
            {
                ["EventStore:RouteCatalog:DevelopmentBootstrap:Directory"] = tempDir,
                ["EventStore:RouteCatalog:DevelopmentBootstrap:HostId"] = fixture.Hosts[0].HostId,
                ["EventStore:RouteCatalog:DevelopmentBootstrap:ActorStateOwnersPath"] = ownersPath,
                ["EventStore:RouteCatalog:DevelopmentBootstrap:SelectedAppIds:0"] = "eventstore",
                ["EventStore:RouteCatalog:DevelopmentActorStateOwners:0:AppId"] = "eventstore",
                ["EventStore:RouteCatalog:DevelopmentActorStateOwners:0:HttpEndpoint"] = "http://127.0.0.1:3500",
                ["EventStore:RouteCatalog:DevelopmentActorStateOwners:0:ApiToken"] = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
                ["AdminServer:EventStoreAppId"] = "eventstore",
                ["AdminServer:EventStoreDaprHttpEndpoint"] = "http://127.0.0.1:3500",
            });
            Microsoft.Extensions.Configuration.IConfigurationRoot config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Add(reloadableSource).Build();
            var mutableEndpoints = new MutableEndpointDataSource();
            int captures = 0;

            var services = new ServiceCollection();
            services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(config);
            services.AddSingleton<IHostEnvironment>(CreateDevelopmentEnvironment());
            services.AddSingleton<Microsoft.AspNetCore.Routing.EndpointDataSource>(mutableEndpoints);
            services.AddEventStoreRouteCatalog(config);
            services.AddSingleton<IRouteCatalogStateStore>(fixture.Store);
            var trust = Substitute.For<IRouteCatalogTrustValidator>();
            trust.ValidateAsync(Arg.Any<RouteCatalogActivation>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
            services.AddSingleton<IRouteCatalogTrustValidator>(trust);
            services.AddEventStoreRouteCatalogObservation((_, _) =>
            {
                Interlocked.Increment(ref captures);
                return Task.FromResult(fixture.Observations[0]);
            });
            services.Configure<RouteCatalogHostOptions>(o =>
            {
                o.Identity = fixture.Hosts[0];
                o.Profile = "Development";
                o.DevelopmentFixture = true;
                o.HostObservationReuseWindow = TimeSpan.FromSeconds(5);
            });

            await using ServiceProvider provider = services.BuildServiceProvider();
            var authority = (RouteCatalogAuthority)provider.GetRequiredService<IRouteCatalogAuthority>();

            // Cold capture + warm reuse.
            await using (await authority.AcquireReadOnlyAsync(token)) { }
            captures.ShouldBe(1);
            await using (await authority.AcquireReadOnlyAsync(token)) { }
            captures.ShouldBe(1);

            // IConfiguration reload immediately invalidates warm reuse.
            reloadableSource.Reload();
            await using (await authority.AcquireReadOnlyAsync(token)) { }
            captures.ShouldBe(2);

            // EndpointDataSource change immediately invalidates warm reuse.
            mutableEndpoints.TriggerChange();
            await using (await authority.AcquireReadOnlyAsync(token)) { }
            captures.ShouldBe(3);

            // Tampering with actor-state-owners.json fails closed immediately on a warm bounded-reuse hit.
            await File.WriteAllTextAsync(ownersPath, "[]", token);
            await Should.ThrowAsync<RouteCatalogUnavailableException>(() => authority.AcquireReadOnlyAsync(token));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private sealed class MutableConfigSource(Dictionary<string, string?> initial) : Microsoft.Extensions.Configuration.IConfigurationSource
    {
        private MutableConfigProvider? _provider;

        public Microsoft.Extensions.Configuration.IConfigurationProvider Build(Microsoft.Extensions.Configuration.IConfigurationBuilder builder)
        {
            _provider = new MutableConfigProvider(initial);
            return _provider;
        }

        public void Reload() => _provider?.TriggerReload();

        private sealed class MutableConfigProvider(Dictionary<string, string?> initial) : Microsoft.Extensions.Configuration.ConfigurationProvider
        {
            public override void Load() => Data = new Dictionary<string, string?>(initial, StringComparer.OrdinalIgnoreCase);

            public void TriggerReload() => OnReload();
        }
    }

    private sealed class MutableEndpointDataSource : Microsoft.AspNetCore.Routing.EndpointDataSource
    {
        private CancellationTokenSource _cts = new();

        public override IReadOnlyList<Endpoint> Endpoints => [];

        public override Microsoft.Extensions.Primitives.IChangeToken GetChangeToken()
            => new Microsoft.Extensions.Primitives.CancellationChangeToken(_cts.Token);

        public void TriggerChange()
        {
            CancellationTokenSource prior = Interlocked.Exchange(ref _cts, new CancellationTokenSource());
            prior.Cancel();
            prior.Dispose();
        }
    }

    /// <summary>Outbound domain /process invocations join the host's active-generation fence with zero extra CAS writes while preserving binding headers and leaving non-process mutating invocations on standalone fences.</summary>
    [Fact]
    public async Task InvocationHandlerProcessSharesActiveGenerationFenceWithZeroExtraCasWrites()
    {
        var fixture = new RouteCatalogTestFixture(compiledSchemaThree: true);
        await fixture.ActivateAsync(fixture.Candidate());
        CancellationToken token = TestContext.Current.CancellationToken;

        int exchanges = 0;
        var countingStore = Substitute.For<IRouteCatalogStateStore>();
        countingStore.Coordinates.Returns(_ => fixture.Store.Coordinates);
        countingStore.ReadAsync(Arg.Any<CancellationToken>()).Returns(call => fixture.Store.ReadAsync(call.Arg<CancellationToken>()));
        countingStore.CompareExchangeAsync(Arg.Any<RouteCatalogActivationState>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            Interlocked.Increment(ref exchanges);
            return fixture.Store.CompareExchangeAsync(
                call.Arg<RouteCatalogActivationState>(),
                call.Arg<string>(),
                call.Arg<CancellationToken>());
        });

        var options = Options.Create(new RouteCatalogHostOptions
        {
            Identity = fixture.Hosts[0],
            Profile = "Development",
            DevelopmentFixture = true,
            RequireTechnicalHttpBinding = false,
            ScopedDecodeReuse = true,
            RetainValidatedCatalogBytes = true,
            HostObservationReuseWindow = TimeSpan.FromSeconds(2),
            InvocationTransportFactory = _ => new StaticOkHandler(),
        });
        var trust = Substitute.For<IRouteCatalogTrustValidator>();
        trust.ValidateAsync(Arg.Any<RouteCatalogActivation>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        using var authority = new RouteCatalogAuthority(
            countingStore,
            trust,
            options,
            new ObservedRouteCatalogHost(_ => Task.FromResult(fixture.Observations[0])),
            environment: CreateDevelopmentEnvironment());
        using var handler = new RouteCatalogInvocationHandler(authority, new StaticOkHandler(), options);
        using var client = new HttpClient(handler);

        await using (RouteCatalogDispatchLease owner = await authority.AcquireActiveGenerationAsync(token))
        {
            exchanges.ShouldBe(1);
            string processTargetApp = owner.Snapshot.Envelope.Routes.First(route => route.Method == "process").AppId;

            using var processRequest = new HttpRequestMessage(HttpMethod.Post, $"http://localhost:3500/v1.0/invoke/{processTargetApp}/method/process");
            using HttpResponseMessage response = await client.SendAsync(processRequest, token);
            response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
            processRequest.Headers.Contains(RouteCatalogInvocationHandler.RootHeader).ShouldBeTrue();
            processRequest.Headers.Contains(RouteCatalogInvocationHandler.EpochHeader).ShouldBeTrue();
            processRequest.Headers.Contains(RouteCatalogInvocationHandler.ProcessBindingHeader).ShouldBeTrue();
            exchanges.ShouldBe(1);

            // Non-POST /process must not join the active-generation fence; it takes a standalone fence (+2 CAS writes).
            using var getProcessRequest = new HttpRequestMessage(HttpMethod.Get, $"http://localhost:3500/v1.0/invoke/{processTargetApp}/method/process");
            using HttpResponseMessage getResponse = await client.SendAsync(getProcessRequest, token);
            getResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
            exchanges.ShouldBe(3);

            // Non-process enrolled route also keeps a standalone fence (+2 CAS writes) even while owner is active.
            RouteCatalogEntry nonProcessRoute = owner.Snapshot.Envelope.Routes.First(route => route.Method != "process");
            using var otherRequest = new HttpRequestMessage(HttpMethod.Post, $"http://localhost:3500/v1.0/invoke/{nonProcessRoute.AppId}/method/{nonProcessRoute.Method}");
            using HttpResponseMessage otherResponse = await client.SendAsync(otherRequest, token);
            otherResponse.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK);
            exchanges.ShouldBe(5);
        }

        // Owner release removes the single active-generation fence cleanly.
        exchanges.ShouldBe(6);
        (await fixture.Store.ReadAsync(token)).State.Leases.ShouldBeEmpty();
    }

    private sealed class TestChangeToken : Microsoft.Extensions.Primitives.IChangeToken
    {
        public bool HasChanged { get; set; }

        public bool ActiveChangeCallbacks => false;

        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state) => NullDisposable.Instance;

        private sealed class NullDisposable : IDisposable
        {
            public static NullDisposable Instance { get; } = new();

            public void Dispose() { }
        }
    }

    private sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now.UtcTicks;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
