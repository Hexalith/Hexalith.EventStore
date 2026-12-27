using System.Net;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Persists every outgoing command attempt in the sidecar's isolated state store.</summary>
internal sealed class ProvisioningReceiver(DaprClient state, bool loseResponse) : HttpMessageHandler
{
    private int _attempts;

    /// <summary>Gets the number of dispatches, including duplicate writes of the same command.</summary>
    internal int Attempts => Volatile.Read(ref _attempts);

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _attempts);
        if (!request.Options.TryGetValue(GovernedCommandRequest.SingleAttempt, out bool once) || !once)
        {
            throw new InvalidOperationException("Tenant command must disable automatic retries.");
        }

        using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
        await state.SaveStateAsync("statestore", "provisioning-receipt", body.RootElement, cancellationToken: cancellationToken);
        if (loseResponse)
        {
            throw new HttpRequestException("Simulated lost response after durable acceptance.");
        }

        return new HttpResponseMessage(HttpStatusCode.Accepted);
    }
}
