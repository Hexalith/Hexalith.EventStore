using System.Net;
using System.Text.Json;

using Dapr.Client;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Persists every outgoing command attempt in the sidecar's isolated state store.</summary>
internal sealed class ProvisioningReceiver(DaprClient state) : HttpMessageHandler
{
    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
        await state.SaveStateAsync("statestore", "provisioning-receipt", body.RootElement, cancellationToken: cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.Accepted);
    }
}
