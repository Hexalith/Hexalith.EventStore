using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

public sealed partial class JwtWorkloadAssertionIssuer
{
    private async Task<string?> AcquireBoundAssertionAsync(JwtBearerAuthenticationOptions contract,
        WorkloadAssertionIssuerOptions issuer, WorkloadAssertionRequest request, CancellationToken cancellationToken)
    {
        string encoded = WorkloadAuthorizationDetails.Encode(request);
        if (WorkloadAuthorizationDetails.Decode(encoded) is null) return null;
        cancellationToken.ThrowIfCancellationRequested();
        HttpClient client = httpClientFactory.CreateClient(HttpClientName);
        using var deadline = new WorkloadIssuanceDeadline(client, clock, cancellationToken);
        try
        {
            (string ClientId, string ClientSecret, string Generation)? resolvedCredentials = await ResolveClientCredentialsAsync(issuer, deadline.Token).ConfigureAwait(false);
            if (resolvedCredentials is null) return null;
            (string clientId, string clientSecret, _) = resolvedCredentials.Value;
            string? endpoint = await ResolveTokenEndpointAsync(contract, issuer, client, deadline.Token).ConfigureAwait(false);
            if (endpoint is null) return null;
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["grant_type"] = "client_credentials", ["client_id"] = clientId, ["client_secret"] = clientSecret,
                ["scope"] = issuer.BuildScope(request.Audience, request.Operation), ["authorization_details"] = encoded,
            });
            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint)) { Content = form };
            using HttpResponseMessage response = await client.SendAsync(tokenRequest, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) { LogTokenRequestFailed(logger, (int)response.StatusCode); return null; }
            using JsonDocument document = await ReadBoundedTokenResponseAsync(response.Content, deadline.Token).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("access_token", out JsonElement accessToken) || accessToken.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(accessToken.GetString())) return null;
            string token = accessToken.GetString()!;
            if (token.Length > EventStoreWorkloadAuthenticationDefaults.MaximumAssertionLength
                || GetTokenScopeFailure(token, request.Audience, request.Operation) is not null) return null;

            // Bound assertions are validated before use. The receiver independently validates them again.
            OpenIdConnectConfiguration? metadata = await GetAuthorityMetadataAsync(contract, client, deadline.Token, requireSigningKeys: true).ConfigureAwait(false);
            if (metadata is null || metadata.SigningKeys.Count == 0) return null;
            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = contract.Issuer.Trim(), ValidateAudience = true, ValidAudience = request.Audience.Trim(),
                ValidateIssuerSigningKey = true, IssuerSigningKeys = metadata.SigningKeys,
                ValidAlgorithms = JwtBearerAuthenticationContract.ResolveAuthorityAlgorithms(contract),
                ValidateLifetime = true, RequireExpirationTime = true, RequireSignedTokens = true, ClockSkew = TimeSpan.Zero,
            };
            var handler = new JsonWebTokenHandler { MapInboundClaims = false };
            TokenValidationResult validated = await handler.ValidateTokenAsync(token, parameters).ConfigureAwait(false);
            if (!validated.IsValid) return null;
            var parsed = new JsonWebToken(token);
            DateTimeOffset now = clock.GetUtcNow();
            if (parsed.IssuedAt > now.UtcDateTime || parsed.ValidFrom > now.UtcDateTime || parsed.ValidTo <= now.UtcDateTime
                || parsed.ValidTo - parsed.IssuedAt > TimeSpan.FromSeconds(WorkloadAuthorityOptions.MaximumLifetimeSeconds)) return null;
            string[] callers = [.. parsed.Claims.Where(claim => claim.Type == EventStoreWorkloadAuthenticationDefaults.CallerClaimType).Select(claim => claim.Value)];
            if (callers.Length != 1 || callers[0] != issuer.Workload) return null;
            var bindings = parsed.Claims.Where(claim => claim.Type.StartsWith(EventStoreWorkloadAuthenticationDefaults.BindingClaimPrefix, StringComparison.Ordinal)).ToArray();
            IReadOnlyDictionary<string, string> requestedBindings = request.Bindings ?? new Dictionary<string, string>();
            if (bindings.Length != requestedBindings.Count || bindings.Select(claim => claim.Type).Distinct(StringComparer.Ordinal).Count() != bindings.Length
                || bindings.Any(claim => !requestedBindings.TryGetValue(claim.Type, out string? value) || claim.Value != value)) return null;
            return token;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or IOException or InvalidDataException or InvalidOperationException
            or OperationCanceledException or ArgumentException or SecurityTokenException)
        {
            LogIssuerUnavailable(logger, "bound-authority-unavailable");
            return null;
        }
    }
}
