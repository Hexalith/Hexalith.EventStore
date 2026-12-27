using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

public sealed partial class DaprTestContainerFixture
{
    private const string RegistryIssuer = "https://registry-qualification.example.test";
    internal const string RegistryWorkload = "synthetic-works-reactor";
    private readonly RsaSecurityKey _registrySigningKey = CreateRegistryKey();
    private bool _qualifyRegistryEffects;
    private int _registryAdapterCount;
    private bool _useRegistryVectors;

    /// <summary>Restarts the isolated host with the synthetic child matrix or the seven pinned wire vectors.</summary>
    internal async Task ConfigureRegistryEffectsAsync(bool enabled, int adapterCount = 1, bool useRegistryVectors = false)
    {
        _qualifyRegistryEffects = enabled;
        _registryAdapterCount = adapterCount;
        _useRegistryVectors = useRegistryVectors;
        await RestartHostAndSidecarAsync();
    }

    internal string SignRegistryDelegation(
        TrustedEffectSubmission submission,
        string causation,
        string workload,
        string purpose,
        string? receiptKey = null)
    {
        EffectIdentity identity = submission.Identity;
        DateTime now = DateTime.UtcNow;
        var claims = new List<Claim>
        {
            new("effect_id", EffectIdentityCodec.ComputeEffectId(identity)),
            new("tenant", identity.Tenant),
            new("source_domain", identity.SourceDomain),
            new("source_aggregate", identity.SourceAggregate),
            new("source_envelope_sequence", identity.SourceEnvelopeSequence.ToString(CultureInfo.InvariantCulture)),
            new("effect_kind", identity.EffectKind),
            new("target_domain", identity.TargetDomain),
            new("target_aggregate", identity.TargetAggregate),
            new("effect_ordinal", identity.Ordinal.ToString(CultureInfo.InvariantCulture)),
            new("command_type", submission.CommandType),
            new("command_digest", LiveRegistryIntentAdapter.ComputeDigest(submission,
                _useRegistryVectors ? RegistryContractVector.All.Single(v => v.CommandType == submission.CommandType) : null)),
            new("command_payload_digest", EffectIdentityCodec.RenderDigest(SHA256.HashData(submission.CommandPayload))),
            new("workload", workload),
            new("purpose", purpose),
            new("causation", causation),
            new("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
        };
        if (receiptKey is not null)
        {
            claims.Add(new Claim("receipt_key", receiptKey));
        }

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            RegistryIssuer, JwtTrustedEffectDelegationVerifier.Audience, claims, now, now.AddMinutes(5),
            new SigningCredentials(_registrySigningKey, SecurityAlgorithms.RsaSha256)));
    }

    internal async Task<string?> ReadRegistryProofStateAsync(string actorId, string name)
    {
        var database = (await RedisConnection.Value).GetDatabase();
        var data = await database.HashGetAsync($"{AppId}||{AggregateActorTypeName}||{actorId}||{name}", "data");
        return data.IsNull ? null : data.ToString();
    }

    internal async Task WriteRegistryProofStateAsync(string actorId, string name, string? json)
    {
        var database = (await RedisConnection.Value).GetDatabase();
        string key = $"{AppId}||{AggregateActorTypeName}||{actorId}||{name}";
        if (json is null)
        {
            _ = await database.HashDeleteAsync(key, "data");
        }
        else
        {
            _ = await database.HashSetAsync(key, "data", json);
        }
    }

    private void ConfigureRegistryEffectQualification(IServiceCollection services)
    {
        var metadata = new OpenIdConnectConfiguration { Issuer = RegistryIssuer };
        metadata.SigningKeys.Add(_registrySigningKey);
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
            JwtBearerAuthenticationContract.Configure(options, new JwtBearerAuthenticationOptions
            {
                Authority = RegistryIssuer,
                Issuer = RegistryIssuer,
                Audience = "hexalith-eventstore",
                AllowedAlgorithms = [SecurityAlgorithms.RsaSha256],
            });
        });
        services.Configure<TrustedEffectAuthorityOptions>(options =>
            options.Rules = _useRegistryVectors
                ? [
                    new("works", "works.registry-admit", "work", "AdmitChild"),
                    new("works", "works.registry-reserve", "work-tree", "ReserveWorkTreeEdge"),
                    new("works", "works.registry-authorize", "work-tree", "AuthorizeChildCreation"),
                    new("works", TrustedRegistryCreationPolicy.Purpose, "work", "CreateWorkItem"),
                    new("works", "works.registry-attach", "work-tree", "AttachWorkTreeEdge"),
                    new("works", "works.registry-bookkeeping", "work", "SpawnChild"),
                    new("works", "works.registry-conflict", "work", "RecordChildConflict"),
                ]
                : [new(RegistryWorkload, TrustedRegistryCreationPolicy.Purpose, "work", "CreateWorkItem")]);
        services.AddSingleton<ITrustedEffectDelegationVerifier, JwtTrustedEffectDelegationVerifier>();
        services.AddSingleton(Substitute.For<ITrustedEffectAuditSink>());
        services.AddSingleton<ITrustedEffectSourceFloorProvider, ActorTrustedEffectSourceFloorProvider>();
        services.AddSingleton<ITrustedEffectJointRetentionPolicy, ActorTrustedEffectJointRetentionPolicy>();
        services.AddEventStoreTrustedEffectRetention();
        services.AddSingleton<IIdempotencyIntentAdapterRegistry>(_ =>
            new IdempotencyIntentAdapterRegistry(
                _useRegistryVectors ? RegistryContractVector.All : [new LiveRegistryIntentAdapter()],
                new CanonicalIdempotencyIntentEncoder()));
        for (int i = 0; i < _registryAdapterCount; i++)
        {
            services.AddSingleton<IRegistryChildCreationEvidenceAdapter, LiveRegistryCreationEvidenceAdapter>();
        }
    }

    private static RsaSecurityKey CreateRegistryKey()
    {
        using RSA rsa = RSA.Create(2048);
        return new RsaSecurityKey(rsa.ExportParameters(includePrivateParameters: true)) { KeyId = "registry-live-proof" };
    }
}
