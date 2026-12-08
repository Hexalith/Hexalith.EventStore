using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Text;

using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>
/// Lightweight in-memory workload authority and one-time cached technical-HTTP surface template
/// for <see cref="TerminalRefusalHttpFixture"/>, replacing per-test Admin-API Kestrel startups.
/// </summary>
internal sealed class TerminalRefusalWorkloadCohort
{
    private static readonly Lazy<Task<(RouteCatalogReceiverSurface ReceiverSurface, IReadOnlyList<RouteCatalogDeclaredInvocation> DeclaredInvocations, byte[] AclBytes)>> _template = new(
        CaptureTemplateOnceAsync,
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly string _key = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    private readonly string _channel = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    public static async Task<RouteCatalogTestFixture> CreateCatalogAsync(bool compiledSchemaThree, CancellationToken token)
    {
        (RouteCatalogReceiverSurface receiverSurface, IReadOnlyList<RouteCatalogDeclaredInvocation> declaredInvocations, byte[] aclBytes) =
            await _template.Value.WaitAsync(token).ConfigureAwait(false);
        RouteCatalogTestFixture catalog = new(null, ["eventstore-admin-server"], compiledSchemaThree);
        var observed = catalog.Observations[0] with
        {
            ReceiverSurface = receiverSurface,
            DeclaredInvocations = declaredInvocations,
            SelectedAppIds = catalog.Hosts.Select(host => host.AppId)
                .Concat(declaredInvocations.Select(invocation => invocation.CallerAppId))
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
            TopologyDocuments = [catalog.Observations[0].TopologyDocuments[0], aclBytes],
        };
        catalog.UpdateObservation(0, observed);
        catalog.Recapture = actual => actual.HostId != catalog.Hosts[0].HostId
            ? actual
            : actual with { ReceiverSurface = receiverSurface };
        return catalog;
    }

    public void ConfigureWorkloadReceiver(IConfiguration configuration)
    {
        configuration["Authentication:JwtBearer:Issuer"] = "technical-fixture";
        configuration["Authentication:JwtBearer:Audience"] = "technical-fixture";
        configuration["Authentication:JwtBearer:SigningKey"] = _key;
        configuration["Authentication:JwtBearer:RequireHttpsMetadata"] = "false";
        configuration["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true";
        configuration[DaprAppChannelToken.ConfigurationKey] = _channel;
    }

    public void Workload(
        HttpClient client,
        string operation,
        string? surface = "service",
        bool duplicate = false,
        string caller = "eventstore",
        string? tenant = null,
        string? domain = null)
    {
        client.DefaultRequestHeaders.Clear();
        client.DefaultRequestHeaders.Add(DaprAppChannelToken.HeaderName, _channel);
        List<Claim> claims = [new("azp", caller), new("eventstore:operation", operation)];
        if (tenant is not null)
        {
            claims.Add(new(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, tenant));
        }

        if (domain is not null)
        {
            claims.Add(new(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, domain));
        }

        if (surface is not null)
        {
            claims.Add(new("eventstore:surface", surface));
        }

        if (duplicate)
        {
            claims.Add(new("eventstore:surface", surface!));
        }

        var jwt = new JwtSecurityToken(
            "technical-fixture",
            "technical-fixture",
            claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddMinutes(2),
            signingCredentials: new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_key)), SecurityAlgorithms.HmacSha256));
        jwt.Payload["iat"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        client.DefaultRequestHeaders.Add(
            EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
            new JwtSecurityTokenHandler().WriteToken(jwt));
    }

    private static async Task<(RouteCatalogReceiverSurface ReceiverSurface, IReadOnlyList<RouteCatalogDeclaredInvocation> DeclaredInvocations, byte[] AclBytes)> CaptureTemplateOnceAsync()
    {
        await using var fixture = new TechnicalHttpCatalogFixture();
        await fixture.StartAsync(CancellationToken.None, activate: false).ConfigureAwait(false);
        var observed = fixture.Catalog.Observations[0];
        return (
            observed.ReceiverSurface!,
            observed.DeclaredInvocations!,
            observed.TopologyDocuments[1].ToArray());
    }
}
