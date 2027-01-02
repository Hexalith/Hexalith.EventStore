using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Shouldly;

namespace Hexalith.EventStore.Testing.Tests.Fakes;

/// <summary>Verifies <see cref="InMemoryReadModelStore.GetStoreProfile"/> visibility for transaction-qualified and resumable stores.</summary>
public sealed class InMemoryReadModelStoreProfileTests
{
    /// <summary>Defaults to Resumable and reports TransactionQualified when configured for the exact store name.</summary>
    [Fact]
    public void GetStoreProfile_ReflectsConfiguredStoreProfile()
    {
        var store = new InMemoryReadModelStore();
        IReadModelBatchStore batchStore = store;

        batchStore.GetStoreProfile("default-store").ShouldBe(ReadModelBatchStoreProfile.Resumable);

        store.BatchOptions.StoreProfiles["qualified-store"] = ReadModelBatchStoreProfile.TransactionQualified;

        batchStore.GetStoreProfile("qualified-store").ShouldBe(ReadModelBatchStoreProfile.TransactionQualified);
        batchStore.GetStoreProfile("default-store").ShouldBe(ReadModelBatchStoreProfile.Resumable);
    }
}
