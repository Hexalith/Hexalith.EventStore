using System.Net;
using System.Net.Http.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.Options;

using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Exercises the actual Development catalog's durable scan dispatch and refusal paths.</summary>
public sealed class NativeScanFenceTests
{
    private const string Scan = "api/v1/streams/scan/workload";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A page shares only an active durable fence. Every page still checks the current authority.</summary>
    [Fact]
    public async Task ScanRechecksAuthorityAndSharesOnlyTheExactPost()
    {
        await using var fixture = new HeldMetadataDispatchFixture();
        await fixture.StartAsync(invocations: [new("eventstore", "api/v1/**", ["POST"])], includeNativeScan: true);
        using var client = CreateClient(fixture);
        await using (var owner = await fixture.Authority.AcquireActiveGenerationAsync(Token))
        {
            int reads = fixture.Reads;
            int writes = fixture.Writes;
            using var request = Page();
            using var result = await client.SendAsync(request, Token);
            result.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            fixture.Reads.ShouldBeGreaterThan(reads);
            fixture.Writes.ShouldBe(writes);
            request.Headers.GetValues(RouteCatalogInvocationHandler.RootHeader).Single().ShouldBe(owner.Snapshot.RootDigest);
            request.Headers.Contains(RouteCatalogInvocationHandler.BindingHeader).ShouldBeTrue();
            request.Headers.Contains(RouteCatalogInvocationHandler.ProcessBindingHeader).ShouldBeFalse();

            using var other = Page();
            other.Headers.Remove(BoundNativeSourceScanProof.HeaderName);
            using var separate = await client.SendAsync(other, Token);
            fixture.Writes.ShouldBe(writes + 2);
            using var wrong = Page(Scan + "/other");
            await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(wrong, Token));
            fixture.Writes.ShouldBe(writes + 4);
            using var get = Page();
            get.Method = HttpMethod.Get;
            using var getResult = await client.SendAsync(get, Token);
            fixture.Writes.ShouldBe(writes + 6);
            using var differentTarget = Page();
            differentTarget.Headers.Add("dapr-app-id", "other");
            await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(differentTarget, Token));
            fixture.Writes.ShouldBe(writes + 6);
            (await fixture.Store.ReadAsync(Token)).State.Leases.Count.ShouldBe(1);
        }
        (await fixture.Store.ReadAsync(Token)).State.Leases.ShouldBeEmpty();
    }

    /// <summary>Cancellation during the fresh authority read releases the reserved reference.</summary>
    [Fact]
    public async Task CancelledAdmissionCannotLeakAReferenceOrStartTransport()
    {
        await using var fixture = new HeldMetadataDispatchFixture();
        await fixture.StartAsync(invocations: [new("eventstore", "api/v1/**", ["POST"])], includeNativeScan: true);
        using var client = CreateClient(fixture);
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var store = fixture.Receiver.Catalog.Store;
        await using (var owner = await fixture.Authority.AcquireActiveGenerationAsync(Token))
        {
            fixture.Store.ReadAsync(Arg.Any<CancellationToken>()).Returns(call =>
            {
                cancelled.Cancel();
                return store.ReadAsync(call.Arg<CancellationToken>());
            });
            using var request = Page();
            await Should.ThrowAsync<OperationCanceledException>(() => client.SendAsync(request, cancelled.Token));
            request.Headers.Contains(RouteCatalogInvocationHandler.RootHeader).ShouldBeFalse();
            (await store.ReadAsync(Token)).State.Leases.Count.ShouldBe(1);
        }
        (await store.ReadAsync(Token)).State.Leases.ShouldBeEmpty();
    }

    /// <summary>New admission cannot use the open lease after prepare or a local trust refusal.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ScanCannotJoinAfterGenerationChangeOrTrustDenial(bool prepare)
    {
        await using var fixture = new HeldMetadataDispatchFixture();
        await fixture.StartAsync(invocations: [new("eventstore", "api/v1/**", ["POST"])], includeNativeScan: true);
        using var client = CreateClient(fixture);
        await using var owner = await fixture.Authority.AcquireActiveGenerationAsync(Token);
        if (prepare)
        {
            var next = fixture.Receiver.Catalog.Candidate(generation: 2, predecessor: owner.Snapshot.RootDigest)
                with { AuxiliaryOperations = owner.Snapshot.AuxiliaryOperations };
            next = next with { TrustProof = RouteCatalogActivationBinding.ComputeDigest(next) };
            await fixture.Authority.PrepareAsync(next, Token);
        }
        else
        {
            fixture.DenyTrust = true;
        }

        using var request = Page();
        await Should.ThrowAsync<RouteCatalogUnavailableException>(() => client.SendAsync(request, Token));
        request.Headers.Contains(RouteCatalogInvocationHandler.RootHeader).ShouldBeFalse();
        (await fixture.Store.ReadAsync(Token)).State.Leases.Count.ShouldBe(1);
    }

    /// <summary>The installed gateway must deny an invalid proof even during a shared dispatch.</summary>
    [Fact]
    public async Task ReceiverSharesDurableFenceWithoutGrantingSourceAccess()
    {
        await using var fixture = new HeldMetadataDispatchFixture();
        await fixture.StartAsync(invocations: [new("eventstore-admin-server", "api/v1/**", ["POST"])], includeNativeScan: true);
        var receiver = fixture.Receiver;
        var client = receiver.Client;
        receiver.Workload(client, EventStoreOperationIdentifiers.GatewayNativeSourceScan,
            caller: "eventstore-admin-server", tenant: "tenant-a", domain: "counter");
        await using var owner = await receiver.Catalog.Authorities[0].AcquireActiveGenerationAsync(Token);
        var before = await receiver.Catalog.Store.ReadAsync(Token);
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.RootHeader, owner.Snapshot.RootDigest);
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.EpochHeader, "1");
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.BindingHeader, owner.Snapshot.ActivationBindingDigest);
        client.DefaultRequestHeaders.Add(BoundNativeSourceScanProof.HeaderName, "invalid");
        using var result = await client.PostAsJsonAsync("/" + Scan,
            new StreamReadRequest("tenant-a", "counter", "counter-a", 0, 0, PageSize: 1) { RequireNativeProof = true }, Token);
        result.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await receiver.Catalog.Store.ReadAsync(Token)).ETag.ShouldBe(before.ETag);
    }

    private static HttpRequestMessage Page(string method = Scan)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3500/v1.0/invoke/eventstore/method/" + method);
        request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, "fixture");
        request.Headers.Add(BoundNativeSourceScanProof.HeaderName, "fixture");
        return request;
    }

    private static HttpClient CreateClient(HeldMetadataDispatchFixture fixture)
        => new(new RouteCatalogInvocationHandler(fixture.Authority,
            new HeldMetadataTestTransport((_, _) => throw new InvalidOperationException("Unexpected transport.")),
            Options.Create(fixture.Options)));
}
