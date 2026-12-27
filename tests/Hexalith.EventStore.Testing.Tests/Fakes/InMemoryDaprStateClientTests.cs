using Dapr;
using Dapr.Client;

using Hexalith.EventStore.Testing.Fakes;

using Shouldly;

namespace Hexalith.EventStore.Testing.Tests.Fakes;

/// <summary>Checks atomic first-write behavior used by the Admin host fixture.</summary>
public sealed class InMemoryDaprStateClientTests
{
    /// <summary>A conflicting last operation must not leave the preceding receipt behind.</summary>
    [Fact]
    public async Task TransactionConflictPreservesAllValuesAndRevisionsAsync()
    {
        using var state = new InMemoryDaprStateClient();
        DaprClient client = state;
        var ct = TestContext.Current.CancellationToken;
        await client.SaveStateAsync("store", "row", 1, cancellationToken: ct);
        var original = await client.GetStateAndETagAsync<int>("store", "row", cancellationToken: ct);
        var options = new StateOptions { Concurrency = ConcurrencyMode.FirstWrite };
        StateTransactionRequest receipt = new("receipt", "2"u8.ToArray(), StateOperationType.Upsert, options: options);
        Task CommitAsync(string etag) => client.ExecuteStateTransactionAsync("store",
            [receipt, new("row", "2"u8.ToArray(), StateOperationType.Upsert, etag, options: options)], cancellationToken: ct);

        _ = await Should.ThrowAsync<DaprException>(() => CommitAsync("stale"));
        state.WrittenKeys.ShouldBe(["row"]);
        (await client.GetStateAndETagAsync<int>("store", "row", cancellationToken: ct)).ShouldBe(original);
        (await client.GetStateAsync<int?>("store", "receipt", cancellationToken: ct)).ShouldBeNull();

        await CommitAsync(original.Item2);
        (await client.GetStateAsync<int>("store", "row", cancellationToken: ct)).ShouldBe(2);
        (await client.GetStateAsync<int>("store", "receipt", cancellationToken: ct)).ShouldBe(2);
    }
}
