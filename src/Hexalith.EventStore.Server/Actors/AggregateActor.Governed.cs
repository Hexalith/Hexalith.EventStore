using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Governed;

using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Server.Actors;

public partial class AggregateActor
{
    private bool IsGovernedStream()
        => serviceProvider?.GetService<GovernedCommandDomains>() is { HasDomains: true } domains
            && domains.Contains(GetAggregateIdentityFromActorId().Domain);

    private GovernedCommandOwner GovernedOwner => serviceProvider?.GetService<GovernedCommandOwner>()
        ?? throw new InvalidOperationException("The governed stream owner is unavailable.");

    private void RefuseGovernedStreamWriter()
    {
        if (IsGovernedStream())
            throw new InvalidOperationException("governed_command_required");
    }

    private async Task<EventEnvelope[]> ReadGovernedEventsAsync(long from, long? to, int count)
    {
        EventEnvelope[] stream = await GovernedOwner.ReadStreamAsync(GetAggregateIdentityFromActorId()).ConfigureAwait(false);
        return [.. stream.Where(item => item.SequenceNumber > from && item.SequenceNumber <= (to ?? long.MaxValue)).Take(count)];
    }

    private async Task<SourceEventRange> ReadGovernedMeasuredRangeAsync(long from, long to, int count, int maxBytes)
    {
        var events = await ReadGovernedEventsAsync(from, to, count).ConfigureAwait(false);
        long bytes = 2;
        var page = new List<EventEnvelope>(events.Length);
        foreach (var item in events)
        {
            long length = SourceEnvelopeResponseSize.Count(item, ActorStateJsonSerializerOptions);
            if (length > maxBytes - 2 && page.Count == 0)
                return EmptySourceRange("delivery_page_limit_exceeded");
            long next = bytes + length + (page.Count == 0 ? 0 : 1);
            if (next > maxBytes)
                break;
            bytes = next;
            page.Add(item);
        }

        return new([.. page], bytes);
    }
}
