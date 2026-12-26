using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Services;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public class DaprSnapshotPolicyRepositoryTests
{
    [Fact]
    public async Task SetPolicyAsync_WritesBothVersionedIndexesAndPreservesCreatedAtOnUpdate()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DateTimeOffset createdAt = DateTimeOffset.Parse("2026-05-21T10:00:00Z");
        var existing = new List<SnapshotPolicy>
        {
            new("tenant-a", "orders", "OrderAggregate", 50, createdAt),
        };
        SetupReadByKey(daprClient, new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>
        {
            [StorageIndexKeys.GlobalSnapshotPolicies] = ScopedStorageIndex<SnapshotPolicy>.Global(existing),
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", existing),
        });
        SetupEtagByKey(daprClient, new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>
        {
            [StorageIndexKeys.GlobalSnapshotPolicies] = ScopedStorageIndex<SnapshotPolicy>.Global(existing),
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", existing),
        });
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        var result = await repository.SetPolicyAsync(new SnapshotPolicySetRequest("tenant-a", "orders", "orderaggregate", 100));

        result.Success.ShouldBeTrue();
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            StorageIndexKeys.TenantSnapshotPolicies("tenant-a"),
            Arg.Is<ScopedStorageIndex<SnapshotPolicy>>(env =>
                env.ScopeKind == StorageIndexKeys.TenantScopeKind
                && env.ScopeTenantId == "tenant-a"
                && env.Items.Count == 1
                && env.Items[0].IntervalEvents == 100
                && env.Items[0].CreatedAtUtc == createdAt),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            StorageIndexKeys.GlobalSnapshotPolicies,
            Arg.Is<ScopedStorageIndex<SnapshotPolicy>>(env =>
                env.ScopeKind == StorageIndexKeys.GlobalScopeKind
                && env.ScopeTenantId == null
                && env.Items.Count == 1
                && env.Items[0].IntervalEvents == 100
                && env.Items[0].CreatedAtUtc == createdAt),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LiteralTenantAllAndOrdinaryTenant_UseDisjointVersionedKeysAcrossSetGetAndDelete()
    {
        var store = new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>(StringComparer.Ordinal);
        DaprClient daprClient = CreateInMemoryDaprClient(store);
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        (await repository.SetPolicyAsync(new SnapshotPolicySetRequest("ALL", "orders", "OrderAggregate", 25))).Success.ShouldBeTrue();
        (await repository.SetPolicyAsync(new SnapshotPolicySetRequest("tenant-a", "orders", "OrderAggregate", 75))).Success.ShouldBeTrue();

        store.ContainsKey("admin:storage-snapshot-policies:all").ShouldBeFalse();
        store[StorageIndexKeys.TenantSnapshotPolicies("all")].Items.ShouldHaveSingleItem().IntervalEvents.ShouldBe(25);
        store[StorageIndexKeys.TenantSnapshotPolicies("tenant-a")].Items.ShouldHaveSingleItem().IntervalEvents.ShouldBe(75);
        store[StorageIndexKeys.GlobalSnapshotPolicies].Items.Count.ShouldBe(2);

        (await repository.GetIntervalAsync("all", "orders", "OrderAggregate")).ShouldBe(25);
        (await repository.GetIntervalAsync("tenant-a", "orders", "OrderAggregate")).ShouldBe(75);

        (await repository.DeletePolicyAsync(new SnapshotPolicyDeleteRequest("all", "orders", "OrderAggregate"))).Success.ShouldBeTrue();
        store[StorageIndexKeys.TenantSnapshotPolicies("all")].Items.ShouldBeEmpty();
        store[StorageIndexKeys.GlobalSnapshotPolicies].Items.ShouldHaveSingleItem().TenantId.ShouldBe("tenant-a");
        (await repository.GetIntervalAsync("all", "orders", "OrderAggregate")).ShouldBeNull();
        (await repository.GetIntervalAsync("tenant-a", "orders", "OrderAggregate")).ShouldBe(75);
    }

    [Fact]
    public async Task PoisonedVersionedEnvelope_FailsClosedOnWriteAndReturnsNullOnIntervalLookup()
    {
        var store = new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>(StringComparer.Ordinal)
        {
            [StorageIndexKeys.TenantSnapshotPolicies("all")] = ScopedStorageIndex<SnapshotPolicy>.ForTenant("all", [
                new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 25, DateTimeOffset.UtcNow),
            ]),
        };
        DaprClient daprClient = CreateInMemoryDaprClient(store);
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        (await repository.GetIntervalAsync("all", "orders", "OrderAggregate")).ShouldBeNull();

        var setResult = await repository.SetPolicyAsync(new SnapshotPolicySetRequest("all", "orders", "OrderAggregate", 50));
        setResult.Success.ShouldBeFalse();
        setResult.ErrorCode.ShouldBe("UpstreamUnavailable");
    }

    [Theory]
    [InlineData(9, "RejectedValidation")]
    [InlineData(10, null)]
    [InlineData(100000, null)]
    [InlineData(100001, "RejectedValidation")]
    public async Task SetPolicyAsync_EnforcesIntervalBoundaries(int intervalEvents, string? expectedErrorCode)
    {
        DaprClient daprClient = CreateInMemoryDaprClient(new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>(StringComparer.Ordinal));
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        var result = await repository.SetPolicyAsync(new SnapshotPolicySetRequest("tenant-a", "orders", "OrderAggregate", intervalEvents));

        result.ErrorCode.ShouldBe(expectedErrorCode);
    }

    [Fact]
    public async Task DeletePolicyAsync_MissingPolicyDoesNotMutateIndexes()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        var result = await repository.DeletePolicyAsync(new SnapshotPolicyDeleteRequest("tenant-a", "orders", "OrderAggregate"));

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe("NotFound");
        _ = await daprClient.DidNotReceiveWithAnyArgs().TrySaveStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            default!,
            default!,
            default!,
            default!,
            stateOptions: default,
            metadata: default!,
            cancellationToken: default);
    }

    [Fact]
    public async Task GetIntervalAsync_UsesExactAggregateTypeOnly()
    {
        var store = new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>(StringComparer.Ordinal)
        {
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", [
                new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 25, DateTimeOffset.UtcNow),
            ]),
        };
        DaprSnapshotPolicyRepository repository = CreateRepository(CreateInMemoryDaprClient(store));

        int? orderInterval = await repository.GetIntervalAsync("tenant-a", "orders", "OrderAggregate");
        int? invoiceInterval = await repository.GetIntervalAsync("tenant-a", "orders", "InvoiceAggregate");

        orderInterval.ShouldBe(25);
        invoiceInterval.ShouldBeNull();
    }

    [Fact]
    public async Task SetPolicyAsync_RepairsTenantScopeFromVerifiedGlobalScopeAndPreservesCreatedAt()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DateTimeOffset createdAt = DateTimeOffset.Parse("2026-05-21T10:00:00Z");
        var globalPolicies = ScopedStorageIndex<SnapshotPolicy>.Global([
            new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 50, createdAt),
        ]);
        var tenantPolicies = ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", []);
        SetupReadByKey(daprClient, new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>
        {
            [StorageIndexKeys.GlobalSnapshotPolicies] = globalPolicies,
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = tenantPolicies,
        });
        SetupEtagByKey(daprClient, new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>
        {
            [StorageIndexKeys.GlobalSnapshotPolicies] = globalPolicies,
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = tenantPolicies,
        });
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        var result = await repository.SetPolicyAsync(new SnapshotPolicySetRequest("tenant-a", "orders", "OrderAggregate", 75));

        result.Success.ShouldBeTrue();
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            StorageIndexKeys.TenantSnapshotPolicies("tenant-a"),
            Arg.Is<ScopedStorageIndex<SnapshotPolicy>>(env =>
                env.Items.Count == 1
                && env.Items[0].IntervalEvents == 75
                && env.Items[0].CreatedAtUtc == createdAt),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeletePolicyAsync_RepairsStaleTenantOnlyPolicyInBothScopes()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var tenantPolicies = ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", [
            new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 50, DateTimeOffset.UtcNow),
            new SnapshotPolicy("tenant-a", "orders", "InvoiceAggregate", 25, DateTimeOffset.UtcNow),
        ]);
        var globalPolicies = ScopedStorageIndex<SnapshotPolicy>.Global([]);
        SetupReadByKey(daprClient, new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>
        {
            [StorageIndexKeys.GlobalSnapshotPolicies] = globalPolicies,
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = tenantPolicies,
        });
        SetupEtagByKey(daprClient, new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>
        {
            [StorageIndexKeys.GlobalSnapshotPolicies] = globalPolicies,
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = tenantPolicies,
        });
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        var result = await repository.DeletePolicyAsync(new SnapshotPolicyDeleteRequest("tenant-a", "orders", "OrderAggregate"));

        result.Success.ShouldBeTrue();
        _ = await daprClient.Received(1).TrySaveStateAsync(
            "statestore",
            StorageIndexKeys.GlobalSnapshotPolicies,
            Arg.Is<ScopedStorageIndex<SnapshotPolicy>>(env =>
                env.Items.Count == 1
                && env.Items[0].AggregateType == "InvoiceAggregate"),
            Arg.Any<string>(),
            stateOptions: Arg.Any<StateOptions?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetPolicyAsync_MatchesRuntimeFullTypeNameToSimplePolicyName()
    {
        var store = new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>(StringComparer.Ordinal)
        {
            [StorageIndexKeys.TenantSnapshotPolicies("tenant-a")] = ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-a", [
                new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 25, DateTimeOffset.UtcNow),
            ]),
        };
        DaprSnapshotPolicyRepository repository = CreateRepository(CreateInMemoryDaprClient(store));

        int? interval = await repository.GetIntervalAsync("tenant-a", "orders", "Samples.Orders.OrderAggregate");

        interval.ShouldBe(25);
    }

    [Fact]
    public async Task SetPolicyAsync_WhenGlobalPolicyRebuildIncomplete_WritesTenantOnlyAndWithholdsGlobal()
    {
        var store = new Dictionary<string, ScopedStorageIndex<SnapshotPolicy>>(StringComparer.Ordinal);
        DaprClient daprClient = CreateInMemoryDaprClient(store);
        var incompleteCheckpoint = new StorageIndexRebuildCheckpoint(
            "run-1",
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            ["all", "tenant-a"],
            [],
            ["all", "tenant-a"],
            true,
            ["all", "tenant-a"],
            GlobalPoliciesCompleted: false,
            [],
            false,
            Completed: true);
        _ = daprClient.GetStateAsync<StorageIndexRebuildCheckpoint>(
                "statestore",
                StorageIndexKeys.RebuildCheckpoint,
                ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(incompleteCheckpoint);

        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        AdminOperationResult result = await repository.SetPolicyAsync(
            new SnapshotPolicySetRequest("all", "orders", "OrderAggregate", 25));

        result.Success.ShouldBeTrue();
        store.ContainsKey(StorageIndexKeys.TenantSnapshotPolicies("all")).ShouldBeTrue();
        store[StorageIndexKeys.TenantSnapshotPolicies("all")].Items.ShouldHaveSingleItem().IntervalEvents.ShouldBe(25);
        store.ContainsKey(StorageIndexKeys.GlobalSnapshotPolicies).ShouldBeFalse();
    }

    [Fact]
    public async Task ReservedSystemTenant_GetIntervalReturnsNullQuietlyAndSetPolicyRejectsValidation()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprSnapshotPolicyRepository repository = CreateRepository(daprClient);

        int? interval = await repository.GetIntervalAsync("system", "tenants", "TenantAggregate");
        AdminOperationResult? validation = DaprSnapshotPolicyRepository.Validate(
            new SnapshotPolicySetRequest("system", "tenants", "TenantAggregate", 100));
        AdminOperationResult setResult = await repository.SetPolicyAsync(
            new SnapshotPolicySetRequest("system", "tenants", "TenantAggregate", 100));

        interval.ShouldBeNull();
        validation.ShouldNotBeNull();
        validation.ErrorCode.ShouldBe("RejectedValidation");
        setResult.Success.ShouldBeFalse();
        setResult.ErrorCode.ShouldBe("RejectedValidation");
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    private static DaprSnapshotPolicyRepository CreateRepository(DaprClient daprClient)
        => new(
            daprClient,
            Options.Create(new CommandStatusOptions { StateStoreName = "statestore" }),
            NullLogger<DaprSnapshotPolicyRepository>.Instance);

    private static DaprClient CreateInMemoryDaprClient(Dictionary<string, ScopedStorageIndex<SnapshotPolicy>> store)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
                "statestore",
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(callInfo => store.TryGetValue(callInfo.ArgAt<string>(1), out var env) ? env : null!);
        _ = daprClient.GetStateAndETagAsync<ScopedStorageIndex<SnapshotPolicy>>(
                "statestore",
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(callInfo => (store.TryGetValue(callInfo.ArgAt<string>(1), out var env) ? env : null!, "etag"));
        _ = daprClient.TrySaveStateAsync(
                "statestore",
                Arg.Any<string>(),
                Arg.Any<ScopedStorageIndex<SnapshotPolicy>>(),
                Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                store[callInfo.ArgAt<string>(1)] = callInfo.ArgAt<ScopedStorageIndex<SnapshotPolicy>>(2);
                return true;
            });
        return daprClient;
    }

    private static void SetupReadByKey(DaprClient daprClient, IReadOnlyDictionary<string, ScopedStorageIndex<SnapshotPolicy>> policiesByKey)
        => _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
                "statestore",
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(callInfo => policiesByKey.TryGetValue(callInfo.ArgAt<string>(1), out var env)
                ? env
                : null!);

    private static void SetupEtagByKey(DaprClient daprClient, IReadOnlyDictionary<string, ScopedStorageIndex<SnapshotPolicy>> policiesByKey)
    {
        _ = daprClient.GetStateAndETagAsync<ScopedStorageIndex<SnapshotPolicy>>(
                "statestore",
                Arg.Any<string>(),
                consistencyMode: Arg.Any<ConsistencyMode?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(callInfo => (
                policiesByKey.TryGetValue(callInfo.ArgAt<string>(1), out var env) ? env : null!,
                "etag"));

        _ = daprClient.TrySaveStateAsync(
                "statestore",
                Arg.Any<string>(),
                Arg.Any<ScopedStorageIndex<SnapshotPolicy>>(),
                Arg.Any<string>(),
                stateOptions: Arg.Any<StateOptions?>(),
                metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(true);
    }
}
