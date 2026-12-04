using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Sample.Counter.Events;

namespace Hexalith.EventStore.TestSubscriber;

/// <summary>Records effects without deduplicating, so the test cannot hide a duplicated SDK dispatch.</summary>
internal sealed class ProofCounterHandler(DaprClient dapr, IConfiguration configuration) : IEventStoreDomainEventHandler<CounterIncremented>
{
    /// <summary>The private Redis-backed Dapr component used by the proof subscriber.</summary>
    internal const string EffectStore = "subscriber-proof-state";

    /// <inheritdoc />
    public async Task HandleAsync(CounterIncremented @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default)
    {
        string? failurePrefix = configuration["EVENTSTORE_TEST_SUBSCRIBER_NO_EFFECT_CORRELATION_PREFIX"];
        if (!string.IsNullOrWhiteSpace(failurePrefix) && context.CorrelationId.StartsWith(failurePrefix, StringComparison.Ordinal))
        {
            throw new ProofNoEffectException();
        }

        string key = BuildEffectKey($"hexalith-eventstore/{context.TenantId}/{context.Domain}", context.MessageId);
        (PersistedSubscriberEffect? existing, string etag) = await dapr.GetStateAndETagAsync<PersistedSubscriberEffect?>(
            EffectStore, key, ConsistencyMode.Strong, cancellationToken: cancellationToken).ConfigureAwait(false);
        var effect = new PersistedSubscriberEffect(context.AggregateId, (existing?.HandlerCalls ?? 0) + 1, DateTimeOffset.UtcNow);
        bool applied = await dapr.TrySaveStateAsync(EffectStore, key, effect, etag,
            new StateOptions { Concurrency = ConcurrencyMode.FirstWrite, Consistency = ConsistencyMode.Strong },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        if (!applied)
        {
            throw new InvalidOperationException("The proof handler effect was not persisted.");
        }
    }

    /// <summary>Addresses an effect by the subscriber's received CloudEvent identity.</summary>
    internal static string BuildEffectKey(string source, string id)
        => "effect:" + Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { source, id })));
}
