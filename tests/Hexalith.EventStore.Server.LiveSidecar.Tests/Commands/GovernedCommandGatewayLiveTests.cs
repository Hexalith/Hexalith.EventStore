extern alias eventstore;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Commands;

/// <summary>Exercises the signed ingress, real gateway authorization, and PostgreSQL owner together.</summary>
[Collection("PathC1PostgresqlLive")]
[Trait("Category", "LiveSidecar")]
public sealed class GovernedCommandGatewayLiveTests(PathC1PostgresqlLiveFixture fixture)
{
    [Fact]
    public async Task OnlyCurrentBoundSubmitCanMutateAndOnlyCurrentBoundLookupCanDisclose()
    {
        const string origin = "owner-workload";
        const string workloadAudience = "a13-workload-gateway";
        const string issuer = "a13-gateway-fixture";
        const string path = "api/v1/commands/bound/workload/governed";
        CancellationToken token = TestContext.Current.CancellationToken;
        var installation = await fixture.ProvisionGovernedAsync(token);
        var target = new AggregateIdentity(installation.Tenant, "governed-counter", "gateway-counter");
        var command = new SubmitCommandRequest("gateway-message", target.TenantId, target.Domain, target.AggregateId,
            fixture.GovernedContract.CommandType, JsonSerializer.SerializeToElement(new { amount = 5 }), "gateway-correlation");
        var request = new GovernedCommandRequest(command, "operator-1", "human", fixture.GovernedContract.Id, "bound-gateway-key", 0,
            JsonSerializer.SerializeToElement(new { caseId = "case-live-a13" }));
        using var key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        string channelToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using var entryPoint = new WebApplicationFactory<eventstore::Program>();
        await using var gateway = entryPoint.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:JwtBearer:Issuer"] = issuer,
                ["Authentication:JwtBearer:Audience"] = "unused-human-audience",
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                ["Authentication:JwtBearer:SigningKey"] = signingKey,
                ["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true",
                ["Authentication:DaprInternal:Audience"] = workloadAudience,
                ["Authentication:DaprInternal:AllowedCallers:0"] = origin,
                ["Authentication:BoundCommand:AllowedDomains:" + origin] = target.Domain,
                ["Authentication:BoundStreamRead:PublicKeys:" + origin] = publicKey,
                ["APP_API_TOKEN"] = channelToken,
                ["EventStore:GovernedCommandDomains:0"] = target.Domain,
                ["EventStore:Projections:WorkersEnabled"] = "false",
            }));
            builder.ConfigureTestServices(services =>
            {
                services.AddLiveAdmissionCatalog(new(fixture.AppId, "governed-gateway", fixture.AppId,
                    "no-ordinary-admission", fixture.AppId, [installation.Tenant], "live-v1", []) { GovernedRoute = true });
                services.Replace(ServiceDescriptor.Singleton(fixture.Services.GetRequiredService<DaprClient>()));
                services.AddSingleton<IGovernedCommandAuthority>(fixture.GovernedAuthority);
                services.AddSingleton<IGovernedCommandContract>(fixture.GovernedContract);
                services.AddEventStoreGovernedCommands();
            });
        });
        using var http = gateway.CreateClient();
        var owner = gateway.Services.GetRequiredService<GovernedCommandOwner>();
        using var scope = new LiveAdmissionCatalogScope(target.TenantId);

        async Task<HttpResponseMessage> SendAsync(string route, object body, string? proof, string? boundTenant = null, bool hasChannel = true)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, route) { Content = JsonContent.Create(body) };
            if (hasChannel)
                message.Headers.Add(DaprAppChannelToken.HeaderName, channelToken);
            if (proof is not null)
                message.Headers.Add(BoundGovernedCommandProof.HeaderName, proof);
            var utc = DateTime.UtcNow;
            message.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
                new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
                {
                    Issuer = issuer, Audience = workloadAudience, IssuedAt = utc, NotBefore = utc, Expires = utc.AddSeconds(25),
                    Claims = new Dictionary<string, object>
                    {
                        ["azp"] = origin,
                        [EventStoreWorkloadAuthenticationDefaults.OperationClaimType] = EventStoreWorkloadOperations.GatewayCommandSubmit,
                        [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = boundTenant ?? target.TenantId,
                        [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = target.Domain,
                        [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = request.PrincipalId,
                        [RouteCatalogSurfacePolicy.ClaimType] = "service",
                    },
                    SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
                }));
            return await http.SendAsync(message, token);
        }

        string Proof(bool lookup = false, DateTimeOffset? now = null)
            => BoundGovernedCommandProof.Issue(request, origin, privateKey, now ?? DateTimeOffset.UtcNow, lookup);

        using var missingChannel = await SendAsync(path, request, Proof(), hasChannel: false);
        missingChannel.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var wrongTenant = await SendAsync(path, request, Proof(), "other-tenant");
        wrongTenant.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var stale = await SendAsync(path, request, Proof(now: DateTimeOffset.UtcNow.AddMinutes(-1)));
        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var changedEvidence = await SendAsync(path, request with { Evidence = JsonSerializer.SerializeToElement(new { caseId = "changed" }) }, Proof());
        changedEvidence.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var lookupProofOnSubmit = await SendAsync(path, request, Proof(lookup: true));
        lookupProofOnSubmit.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var ordinary = await SendAsync("api/v1/commands/workload", command, null);
        ordinary.IsSuccessStatusCode.ShouldBeFalse();
        (await owner.ReadStreamAsync(target, token)).ShouldBeEmpty();

        using var committed = await SendAsync(path, request, Proof());
        committed.StatusCode.ShouldBe(HttpStatusCode.OK, await committed.Content.ReadAsStringAsync(token));
        var receipt = (await committed.Content.ReadFromJsonAsync<GovernedCommandResponse>(token)).ShouldNotBeNull().Receipt.ShouldNotBeNull();

        using var submitProofOnLookup = await SendAsync(path + "/receipt", request, Proof());
        submitProofOnLookup.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var lookup = await SendAsync(path + "/receipt", request, Proof(lookup: true));
        lookup.StatusCode.ShouldBe(HttpStatusCode.OK, await lookup.Content.ReadAsStringAsync(token));
        JsonSerializer.Serialize((await lookup.Content.ReadFromJsonAsync<GovernedCommandResponse>(token))!.Receipt)
            .ShouldBe(JsonSerializer.Serialize(receipt));

        fixture.GovernedAuthority.DeniedPhase = GovernedCommandPhase.Receipt;
        using var forbiddenReceipt = await SendAsync(path + "/receipt", request, Proof(lookup: true));
        forbiddenReceipt.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await forbiddenReceipt.Content.ReadFromJsonAsync<GovernedCommandResponse>(token))!.Receipt.ShouldBeNull();
        (await owner.ReadStreamAsync(target, token)).Length.ShouldBe(2);
    }
}
