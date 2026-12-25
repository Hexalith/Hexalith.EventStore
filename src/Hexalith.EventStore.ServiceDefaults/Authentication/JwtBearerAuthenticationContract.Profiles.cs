using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

public static partial class JwtBearerAuthenticationContract
{
    /// <summary>Version of the validation rules shared by all receivers.</summary>
    public const string Version = "1";

    /// <summary>Public and forwarded human bearer credentials.</summary>
    public const string Human = "human-bearer";

    /// <summary>AD-36 receiver-specific credentials.</summary>
    public const string Workload = "workload-assertion";

    /// <summary>Delegations tied to an authenticated resource and operation.</summary>
    public const string Resource = "resource-bound-delegation";

    /// <summary>Audience of a trusted effect submitted to the gateway.</summary>
    public const string EffectAudience = "eventstore-gateway";

    /// <summary>Maximum trusted-effect delegation lifetime.</summary>
    public static readonly TimeSpan EffectLifetime = TimeSpan.FromMinutes(15);

    /// <summary>Maximum clock skew for a trusted-effect delegation.</summary>
    public static readonly TimeSpan EffectSkew = TimeSpan.FromSeconds(30);

    private static readonly ConditionalWeakTable<JwtBearerOptions, Binding> Bindings = new();

    /// <summary>Digest of the public policy, independent of host settings and credentials.</summary>
    public static string Fingerprint => Digest(new
    {
        Version,
        Algorithms = SupportedAsymmetricAlgorithms.Order(StringComparer.Ordinal),
        Symmetric = "HS256:development-or-explicit-nonproduction",
        Authority = "https-outside-development",
        Human = ProfileFingerprint(Human),
        Workload = ProfileFingerprint(Workload),
        Resource = ProfileFingerprint(Resource),
    });

    /// <summary>Computes the canonical profile digest used in startup and readiness reports.</summary>
    public static string ProfileFingerprint(string profile) => Digest(new
    {
        Version,
        Profile = profile,
        Validation = "signed,issuer,exact-audience,expiry,lifetime",
        Rules = profile switch
        {
            Human => "60s;sub-or-nameid;normalized-roles,tenant,domain,permission;no-workload-authority",
            Workload => "60s;receiver-audience;azp,iat,exp,operation;no-human-grants;max900s",
            Resource => "bindings-required;receiver-or-requestor;bound-issuance:0s,max120s;effect:30s,max900s",
            _ => throw new ArgumentOutOfRangeException(nameof(profile)),
        },
    });

    private static string Digest(object value)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));

    /// <summary>Explicitly denies every request to an optional, absent receiver.</summary>
    public static void DisableOptionalReceiver(JwtBearerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Events.OnMessageReceived = Deny;
    }

    internal static bool IsDisabled(JwtBearerOptions options)
        => options.EventsType is null && options.Events.OnMessageReceived == Deny;

    private static Task Deny(MessageReceivedContext context)
    {
        context.Fail("JWT receiver unavailable.");
        return Task.CompletedTask;
    }

    private static void Remember(JwtBearerOptions options, JwtBearerAuthenticationOptions source)
    {
        // Keep the original values private, including the key identity. Never serialize the options.
        Bindings.AddOrUpdate(options, new Binding(source with
        {
            ValidAudiences = [.. source.ValidAudiences],
            AllowedAlgorithms = [.. source.AllowedAlgorithms],
        }, options.TokenValidationParameters.IssuerSigningKey, options.TokenValidationParameters.IssuerValidator));
    }

    // Gateway receivers can narrow admission after the shared validation or use the forwarded-owner
    // events that capture signed direct authority. Preserve the final callback and policy in the binding.
    internal static void RegisterHumanPolicy(JwtBearerOptions options, string policy)
    {
        if (Bindings.TryGetValue(options, out Binding? binding))
        {
            Bindings.AddOrUpdate(options, binding with
            {
                Policy = policy,
                Handler = options.Events.OnTokenValidated,
                Events = options.Events.GetType(),
            });
        }
    }

    internal static string ConfigurationFingerprint(JwtBearerOptions options, IHostEnvironment environment,
        string scheme, string profile, WorkloadAuthenticationOptions? workload)
    {
        TokenValidationParameters parameters = options.TokenValidationParameters;
        if (!Bindings.TryGetValue(options, out Binding? binding)
            || Validate(binding.Source, environment, scheme).Failed
            || options.MapInboundClaims || options.UseSecurityTokenValidators
            || !parameters.ValidateIssuer || !parameters.ValidateAudience || !parameters.ValidateIssuerSigningKey
            || !parameters.ValidateLifetime || !parameters.RequireExpirationTime || !parameters.RequireSignedTokens
            || !parameters.RequireAudience || parameters.IgnoreTrailingSlashWhenValidatingAudience
            || parameters.ClockSkew != TimeSpan.FromSeconds(60)
            || parameters.ValidAudience is not null || parameters.ValidIssuers is not null
            || parameters.IssuerValidator != binding.IssuerValidator || parameters.IssuerValidatorUsingConfiguration is not null
            || parameters.SignatureValidator is not null || parameters.SignatureValidatorUsingConfiguration is not null
            || parameters.AudienceValidator is not null || parameters.AlgorithmValidator is not null || parameters.LifetimeValidator is not null
            || parameters.IssuerSigningKeyResolver is not null || parameters.IssuerSigningKeyResolverUsingConfiguration is not null
            || parameters.IssuerSigningKeys is not null || parameters.IssuerSigningKey != binding.Key
            || options.RequireHttpsMetadata != binding.Source.RequireHttpsMetadata
            || options.Authority != (binding.Key is null ? binding.Source.Authority!.Trim() : null)
            || parameters.ValidIssuer != binding.Source.Issuer.Trim()
            || parameters.ValidAudiences is null || !parameters.ValidAudiences.SequenceEqual(ResolveAudiences(binding.Source))
            || parameters.ValidAlgorithms is null || !parameters.ValidAlgorithms.SequenceEqual(binding.Key is null
                ? ResolveAuthorityAlgorithms(binding.Source) : [SecurityAlgorithms.HmacSha256])
            || (workload is not null && (options.EventsType != typeof(WorkloadJwtBearerEvents)
                || !ConfigureWorkloadJwtBearerOptions.IsConfigured(options)
                || workload.GetValidationFailure() is not null
                || !parameters.ValidAudiences.SequenceEqual([workload.Audience!.Trim()])))
            || (workload is null && (options.EventsType is not null || options.Events.GetType() != binding.Events
                || options.Events.OnTokenValidated != binding.Handler)))
        {
            throw new InvalidOperationException($"JWT scheme '{scheme}' does not match the shared validation contract.");
        }

        return Digest(new
        {
            Fingerprint,
            Profile = ProfileFingerprint(profile),
            environment.ApplicationName,
            environment.EnvironmentName,
            Scheme = scheme,
            binding.Policy,
            Resource = profile == Resource && workload is null
                ? new { Audience = EffectAudience, Skew = EffectSkew.TotalSeconds, Lifetime = EffectLifetime.TotalSeconds } : null,
            options.Authority,
            options.RequireHttpsMetadata,
            binding.Source.AllowInsecureSymmetricKey,
            parameters.ValidIssuer,
            Audiences = (profile == Resource && workload is null ? [EffectAudience] : parameters.ValidAudiences).Order(StringComparer.Ordinal),
            Algorithms = parameters.ValidAlgorithms.Order(StringComparer.Ordinal),
            Callers = workload?.AllowedCallers.Order(StringComparer.Ordinal),
            MaximumLifetimeSeconds = workload?.MaximumLifetimeSeconds,
        });
    }

    /// <summary>Workload resource bindings are distinct from human grants.</summary>
    public static bool IsHumanGrant(string type)
        => type is "global_admin" or "is_global_admin" or "tenant_id" or "tenants" or "tid" or "domains" or "permissions"
            or "role" or "roles" or System.Security.Claims.ClaimTypes.Role or HumanClaimsNormalization.AdminRoleClaimType
            or HumanClaimsNormalization.TenantClaimType or HumanClaimsNormalization.DomainClaimType or HumanPermissionClaimType;

    /// <summary>Applies the resource profile to an authority-issued delegation for one specific audience.</summary>
    public static TokenValidationParameters CreateResourceValidationParameters(
        JwtBearerOptions bearer, BaseConfiguration metadata, string audience, bool trustedEffect)
    {
        ArgumentNullException.ThrowIfNull(bearer);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        if (!Bindings.TryGetValue(bearer, out Binding? binding) || binding.Key is not null)
        {
            throw new InvalidOperationException("The resource receiver requires the shared authority profile.");
        }

        var receiver = new JwtBearerOptions();
        Configure(receiver, binding.Source);
        TokenValidationParameters parameters = receiver.TokenValidationParameters;
        if (string.IsNullOrWhiteSpace(metadata.Issuer) || metadata.Issuer != parameters.ValidIssuer
            || metadata.SigningKeys.Count == 0 || metadata.SigningKeys.Any(static key => key is SymmetricSecurityKey)
            || parameters.ValidAlgorithms is null || !parameters.ValidAlgorithms.Any()
            || !parameters.ValidAlgorithms.All(SupportedAsymmetricAlgorithms.Contains)
            || (trustedEffect && audience != EffectAudience))
        {
            throw new InvalidOperationException("The delegation authority does not match the shared JWT contract.");
        }

        parameters.ValidAudience = audience;
        parameters.ValidAudiences = null;
        parameters.IssuerSigningKeys = metadata.SigningKeys;
        parameters.IssuerSigningKey = null;
        parameters.ClockSkew = trustedEffect ? EffectSkew : TimeSpan.Zero;
        return parameters;
    }

    private sealed record Binding(JwtBearerAuthenticationOptions Source, SecurityKey? Key, IssuerValidator IssuerValidator)
    {
        internal Type Events { get; init; } = typeof(JwtBearerEvents);
        internal Func<TokenValidatedContext, Task> Handler { get; init; } = HumanClaimsNormalization.OnHumanTokenValidatedAsync;
        internal string? Policy { get; init; }
    }
}
