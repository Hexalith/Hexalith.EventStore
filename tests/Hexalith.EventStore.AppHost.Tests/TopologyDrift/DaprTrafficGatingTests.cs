using System.Net;

using Hexalith.EventStore.AppHost.Tests.Configuration;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>Exercises the real sidecar against an app that stays running during failed samples.</summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class DaprTrafficGatingTests
{
    /// <summary>One bad sample is tolerated. Three gate incoming service invocation until recovery.</summary>
    [Fact]
    public async Task ReceiverStopsAndResumesWithoutRestartAsync()
    {
        string binary = LiveDaprTopologyHarness.RequirePrerequisites();
        string id = "receiver-" + Guid.NewGuid().ToString("N");
        string channel = Guid.NewGuid().ToString("N");
        var token = TestContext.Current.CancellationToken;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(55));
        await using var receiver = new TopologyProbeHttpEndpoint(LiveDaprTopologyHarness.AllocateDistinctPorts(1)[0],
            expectedChannelToken: channel, allowedInvocations: new HashSet<(string, string, string)> { (id, "GET", "/work") });
        await using var sidecar = await LiveDaprTopologyHarness.StartSidecarAsync(binary, id, [], "default",
            appPort: receiver.Port, enableAppHealthCheck: true, appHealthCheckPath: "/alive",
            appApiToken: channel, cancellationToken: deadline.Token, useReceiverTiming: true);
        (await sidecar.ObserveAsync(receiver, deadline.Token)).AppHealthEndpointVerified.ShouldBeTrue();

        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        string url = $"{sidecar.HttpEndpoint}/v1.0/invoke/{id}/method/work";
        async Task<HttpStatusCode> InvokeAsync()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("x-caller-app-id", id);
            using var response = await client.SendAsync(request, deadline.Token);
            if (response.StatusCode == HttpStatusCode.InternalServerError)
            {
                string failure = await response.Content.ReadAsStringAsync(deadline.Token);
                using var error = System.Text.Json.JsonDocument.Parse(failure);
                error.RootElement.GetProperty("errorCode").GetString().ShouldBe("ERR_DIRECT_INVOKE");
            }
            return response.StatusCode;
        }
        async Task DeniedAsync()
        {
            using var response = await client.GetAsync($"http://127.0.0.1:{receiver.Port}/work", deadline.Token);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
        async Task WaitAsync(Func<bool> observed)
        {
            while (!observed()) await Task.Delay(100, deadline.Token);
        }

        await DeniedAsync();
        (await InvokeAsync()).ShouldBe(HttpStatusCode.OK);
        receiver.Alive = false;
        await WaitAsync(() => receiver.FailedSamples >= 1);
        (await InvokeAsync()).ShouldBe(HttpStatusCode.OK);
        receiver.FailedSamples.ShouldBe(1);
        await WaitAsync(() => receiver.FailedSamples >= 2);
        (await InvokeAsync()).ShouldBe(HttpStatusCode.OK);
        receiver.FailedSamples.ShouldBe(2);
        await WaitAsync(() => receiver.FailedSamples >= 3);
        await DeniedAsync();
        int preGateAccepted = 0;
        HttpStatusCode gated;
        while ((gated = await InvokeAsync()) == HttpStatusCode.OK)
        {
            preGateAccepted++;
            await Task.Delay(50, deadline.Token);
        }

        gated.ShouldBeOneOf(HttpStatusCode.InternalServerError, HttpStatusCode.ServiceUnavailable);
        int attempts = receiver.TotalProtectedAttempts;
        HttpStatusCode stillGated = await InvokeAsync();
        stillGated.ShouldBeOneOf(HttpStatusCode.InternalServerError, HttpStatusCode.ServiceUnavailable);
        receiver.TotalProtectedAttempts.ShouldBe(attempts);
        int healthy = receiver.AliveProbeCount;
        receiver.Alive = true;
        await WaitAsync(() => receiver.AliveProbeCount > healthy);
        await DeniedAsync();
        HttpStatusCode recovered;
        do
        {
            await Task.Delay(100, deadline.Token);
            recovered = await InvokeAsync();
        }
        while (recovered is HttpStatusCode.InternalServerError or HttpStatusCode.ServiceUnavailable);
        recovered.ShouldBe(HttpStatusCode.OK);
        receiver.AcceptedEntries.Count.ShouldBe(4 + preGateAccepted);
    }
}
