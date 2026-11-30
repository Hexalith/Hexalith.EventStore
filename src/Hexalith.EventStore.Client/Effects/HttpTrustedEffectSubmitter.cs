using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Effects;

namespace Hexalith.EventStore.Client.Effects;

/// <summary>HTTP implementation of the trusted effect submission contract.</summary>
/// <remarks>
/// The gateway admits a submission only from an authenticated internal workload: the request must cross the
/// gateway's Dapr app channel and carry the submitting domain service's own short-lived workload assertion granting
/// <c>eventstore:trusted-effect</c>. A domain service configures the client with
/// <c>AddEventStoreTrustedEffectWorkloadAssertion()</c> (Hexalith.EventStore.DomainService) before
/// <c>AddEventStoreDaprServiceInvocation("eventstore")</c>; without the assertion every submission is refused with
/// <c>401 Unauthorized</c> and nothing is admitted.
/// </remarks>
public sealed class HttpTrustedEffectSubmitter(HttpClient client) : ITrustedEffectSubmitter
{
    /// <summary>Gets the gateway route that receives trusted-effect submissions.</summary>
    public const string Route = "api/v1/trusted-effects";

    /// <inheritdoc/>
    public async Task<TrustedEffectResult> SubmitAsync(
        TrustedEffectSubmission submission,
        TrustedEffectContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        ArgumentNullException.ThrowIfNull(context);
        var request = new TrustedEffectSubmitRequest(
            submission,
            context.Purpose,
            context.CausationId,
            context.DelegationToken);
        using JsonContent content = JsonContent.Create(request);
        try
        {
            await content.LoadIntoBufferAsync(TrustedEffectSubmitRequest.MaximumBodyBytes, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException exception) when (exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            throw BodySizeRefusal(exception);
        }

        using HttpResponseMessage response = await client.PostAsync(
            Route,
            content,
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TrustedEffectResult>(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Trusted effect gateway returned no result.");
    }

    /// <summary>Refuses a submission that cannot fit even with the shortest nonempty delegation fields.</summary>
    internal static void EnsureMinimumBodyFits(TrustedEffectSubmission submission, string causationId)
    {
        var metadata = new TrustedEffectSubmitRequest(submission with { CommandPayload = [] }, "a", causationId, "a");
        int metadataBytes = JsonSerializer.SerializeToUtf8Bytes(metadata, JsonSerializerOptions.Web).Length;
        if (Base64.GetMaxEncodedToUtf8Length(submission.CommandPayload.Length) > TrustedEffectSubmitRequest.MaximumBodyBytes - metadataBytes)
        {
            throw BodySizeRefusal();
        }
    }

    /// <summary>Recognizes a refusal made by this client before invoking the transport.</summary>
    internal static bool IsLocalBodySizeRefusal(HttpRequestException exception)
        => exception.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded
            && exception.StatusCode == HttpStatusCode.RequestEntityTooLarge;

    private static HttpRequestException BodySizeRefusal(HttpRequestException? cause = null)
        => new(HttpRequestError.ConfigurationLimitExceeded, "Trusted effect request exceeds the gateway body limit.",
            cause, HttpStatusCode.RequestEntityTooLarge);
}
