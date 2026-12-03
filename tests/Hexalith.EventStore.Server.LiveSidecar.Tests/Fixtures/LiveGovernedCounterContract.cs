using System.Text.Json;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Governed;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>An exact disposable contract with two events per command and revision increments of three.</summary>
internal sealed class LiveGovernedCounterContract : IGovernedCommandContract
{
    internal Func<AggregateIdentity, Task>? BeforeEvaluate { get; set; }

    public string Id => "governed-counter.increment.v1";
    public string Domain => "governed-counter";
    public string CommandType => "IncrementGovernedCounter";

    public JsonElement Normalize(JsonElement input)
    {
        if (input.EnumerateObject().Count() != 1 || !input.TryGetProperty("amount", out JsonElement amount)
            || !amount.TryGetInt32(out int value) || value is < 1 or > 100)
            throw new ArgumentException("Invalid counter input.", nameof(input));
        return JsonSerializer.SerializeToElement(new { amount = value });
    }

    public async ValueTask<GovernedCommandEffect?> EvaluateAsync(AggregateIdentity target, JsonElement normalizedInput,
        long currentDomainRevision, IReadOnlyList<EventEnvelope> stream, CancellationToken cancellationToken)
    {
        if (BeforeEvaluate is not null)
            await BeforeEvaluate(target).WaitAsync(cancellationToken).ConfigureAwait(false);
        int amount = normalizedInput.GetProperty("amount").GetInt32();
        int total = stream.Where(item => item.EventTypeName == "governed-counter-incremented").Sum(item =>
            JsonSerializer.Deserialize<JsonElement>(item.Payload).GetProperty("amount").GetInt32()) + amount;
        return new(currentDomainRevision + 3,
            [new("governed-counter-incremented", normalizedInput),
             new("governed-counter-confirmed", JsonSerializer.SerializeToElement(new { total }))],
            JsonSerializer.SerializeToElement(new { total }));
    }

    public bool VerifyEffect(GovernedCommandEffect effect, long currentDomainRevision)
        => effect.NewDomainRevision == currentDomainRevision + 3 && effect.Events.Length == 2
            && effect.Events[0].Type == "governed-counter-incremented" && effect.Events[1].Type == "governed-counter-confirmed"
            && effect.Result.GetProperty("total").GetInt32() > 0;
}
