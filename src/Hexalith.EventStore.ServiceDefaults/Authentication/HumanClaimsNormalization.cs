using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Normalizes authority per authenticated identity and retains bearer provenance outside of claims.</summary>
public static class HumanClaimsNormalization
{
    /// <summary>The canonical tenant claim type.</summary>
    public const string TenantClaimType = "eventstore:tenant";

    /// <summary>The canonical domain claim type.</summary>
    public const string DomainClaimType = "eventstore:domain";

    /// <summary>The derived Admin role claim, never trusted as input.</summary>
    public const string AdminRoleClaimType = "eventstore:admin-role";

    private const int MaxEntries = 64;
    private const int MaxValueLength = 512;
    private const int MaxScopeLength = 64;
    private const int MaxPayloadLength = 64 * 1024;
    private static readonly ConditionalWeakTable<ClaimsIdentity, HumanClaimsAuthority> Authority = new();
    private static readonly HumanClaimsAuthority Invalid = new(false, false, false, [], [], [], [], null);

    /// <summary>Records public human authority after successful JWT authentication.</summary>
    public static Task OnHumanTokenValidatedAsync(TokenValidatedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return CaptureAsync(context, humanBearer: true);
    }

    /// <summary>Records only signed direct authority for the separate forwarded-owner scheme.</summary>
    public static Task OnForwardedTokenValidatedAsync(TokenValidatedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return CaptureAsync(context, humanBearer: false);
    }

    /// <summary>Normalizes each authenticated identity without replacing it or changing unauthenticated identities.</summary>
    public static void Normalize(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        foreach (ClaimsIdentity identity in principal.Identities.Where(static identity => identity.IsAuthenticated))
        {
            _ = GetOrNormalize(identity);
        }
    }

    /// <summary>Gets the authority of exactly one authenticated identity, or an invalid result if ambiguous.</summary>
    public static HumanClaimsAuthority ForPrincipal(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return SingleAuthenticatedIdentity(principal) is { } identity ? GetOrNormalize(identity) : Invalid;
    }

    private static HumanClaimsAuthority GetOrNormalize(ClaimsIdentity identity)
    {
        lock (identity)
        {
            if (Authority.TryGetValue(identity, out HumanClaimsAuthority? existing))
            {
                return existing;
            }

            // Workload and sidecar principals are constructed by their own schemes.
            // Their NameIdentifier and operation claims are not human claims to project.
            if (identity.HasClaim(static claim => IsWorkloadMarker(claim.Type)))
            {
                return Invalid;
            }

            var inputs = identity.Claims.Where(static claim => IsRelevant(claim.Type))
                .Select(static claim => (claim.Type, (string?)claim.Value,
                    claim.ValueType == JsonClaimValueTypes.JsonArray ? JsonValueKind.Array
                    : claim.ValueType == ClaimValueTypes.String ? JsonValueKind.String : JsonValueKind.Undefined));
            HumanClaimsAuthority result = Parse(inputs, humanBearer: false, signed: false);
            Project(identity, result);
            Authority.Add(identity, result);
            return result;
        }
    }

    private static Task CaptureAsync(TokenValidatedContext context, bool humanBearer)
    {
        if (context.Principal is not { } principal
            || SingleAuthenticatedIdentity(principal) is not { } identity
            || context.SecurityToken is not JsonWebToken token
            || token.EncodedPayload.Length > MaxPayloadLength)
        {
            context.Fail("Invalid authority claims.");
            return Task.CompletedTask;
        }

        HumanClaimsAuthority result;
        try
        {
            using var payload = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.EncodedPayload), new JsonDocumentOptions { MaxDepth = 32 });
            // Reject ambiguous synthetic markers before JWT array expansion or duplicate-key normalization.
            if (humanBearer && payload.RootElement.ValueKind == JsonValueKind.Object)
            {
                bool marked = false;
                foreach (var field in payload.RootElement.EnumerateObject())
                {
                    if (!field.Name.Equals("eventstore:synthetic", StringComparison.OrdinalIgnoreCase)) continue;
                    if (marked || field.Name != "eventstore:synthetic" || field.Value.ValueKind != JsonValueKind.String
                        || field.Value.GetString() != "true")
                    {
                        context.Fail("Invalid authority claims.");
                        return Task.CompletedTask;
                    }
                    marked = true;
                }
            }

            if (humanBearer && payload.RootElement.ValueKind == JsonValueKind.Object
                && payload.RootElement.EnumerateObject().Any(static property => IsWorkloadMarker(property.Name))
                && identity.HasClaim(static claim => IsWorkloadMarker(claim.Type)))
            {
                // A verified signature does not make this a human credential. Keep the kind marker
                // for the existing human policy's 403, but never project or record human authority.
                lock (identity)
                {
                    Project(identity, Invalid);
                    _ = Authority.GetValue(identity, static _ => Invalid);
                }

                return Task.CompletedTask;
            }

            result = payload.RootElement.ValueKind == JsonValueKind.Object
                ? Parse(payload.RootElement.EnumerateObject().Where(static property => IsRelevant(property.Name))
                    .Select(static property => (property.Name,
                        property.Value.ValueKind switch
                        {
                            JsonValueKind.String => property.Value.GetString(),
                            JsonValueKind.Array => property.Value.GetRawText(),
                            _ => null,
                        }, property.Value.ValueKind)), humanBearer, signed: true)
                : Invalid;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            result = Invalid;
        }

        if (!result.IsValid || result.Subject is null)
        {
            context.Fail("Invalid authority claims.");
            return Task.CompletedTask;
        }

        lock (identity)
        {
            if (!Authority.TryGetValue(identity, out _))
            {
                if (humanBearer)
                {
                    Project(identity, result);
                }

                Authority.Add(identity, result);
            }
        }

        return Task.CompletedTask;
    }

    private static ClaimsIdentity? SingleAuthenticatedIdentity(ClaimsPrincipal principal)
    {
        ClaimsIdentity? source = null;
        foreach (ClaimsIdentity identity in principal.Identities)
        {
            if (!identity.IsAuthenticated)
            {
                continue;
            }

            if (source is not null)
            {
                return null;
            }

            source = identity;
        }

        return source;
    }

    private static bool IsRelevant(string name) => name is TenantClaimType or "tenants" or "tenant_id" or "tid"
        or DomainClaimType or "domains" or JwtBearerAuthenticationContract.HumanPermissionClaimType
        or "permissions" or "sub" or ClaimTypes.NameIdentifier or "role" or "roles" or ClaimTypes.Role
        or AdminRoleClaimType or "global_admin" || IsWorkloadMarker(name) || IsMisCasedAuthorityClaim(name);

    private static bool IsMisCasedAuthorityClaim(string name)
        => name is not (TenantClaimType or DomainClaimType or JwtBearerAuthenticationContract.HumanPermissionClaimType)
        && (string.Equals(name, TenantClaimType, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, DomainClaimType, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, JwtBearerAuthenticationContract.HumanPermissionClaimType, StringComparison.OrdinalIgnoreCase));

    private static bool IsWorkloadMarker(string name) => name is EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType
        or EventStoreWorkloadAuthenticationDefaults.OperationClaimType or EventStoreWorkloadAuthenticationDefaults.ChannelClaimType;

    private static HumanClaimsAuthority Parse(
        IEnumerable<(string Name, string? Value, JsonValueKind Kind)> inputs, bool humanBearer, bool signed)
    {
        var tenants = new HashSet<string>(StringComparer.Ordinal);
        var directTenants = new HashSet<string>(StringComparer.Ordinal);
        var domains = new HashSet<string>(StringComparer.Ordinal);
        var permissions = new HashSet<string>(StringComparer.Ordinal);
        int tenantCount = 0, domainCount = 0, permissionCount = 0, roleCount = 0, globalCount = 0;
        string? subject = null, nameIdentifier = null;
        bool global = false;
        bool hasDomainRestriction = false;
        bool hasPermissionRestriction = false;

        foreach ((string name, string? value, JsonValueKind kind) in inputs)
        {
            // A mis-cased canonical restriction is malformed, not an unrestricted credential.
            if (IsMisCasedAuthorityClaim(name))
            {
                return Invalid;
            }

            switch (name)
            {
                case EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType:
                case EventStoreWorkloadAuthenticationDefaults.OperationClaimType:
                case EventStoreWorkloadAuthenticationDefaults.ChannelClaimType:
                    return Invalid;
                case "global_admin":
                    if (signed)
                    {
                        if (++globalCount != 1 || kind is not (JsonValueKind.True or JsonValueKind.False))
                        {
                            return Invalid;
                        }

                        global = kind == JsonValueKind.True;
                    }

                    break;
                case "sub":
                case ClaimTypes.NameIdentifier:
                    ref string? identifier = ref (name == "sub" ? ref subject : ref nameIdentifier);
                    if (kind != JsonValueKind.String || value is null || !IsIdentifier(value) || identifier is not null)
                    {
                        return Invalid;
                    }

                    identifier = value;
                    break;
                case TenantClaimType:
                case "tenants":
                case "tenant_id":
                case "tid":
                    if (!AddValues(value, kind, name == "tenants", MaxScopeLength, ref tenantCount, item =>
                        TenantCanonicalizer.TryCanonicalize(item, out string canonical)
                        && (name != TenantClaimType || directTenants.Add(canonical)) && AddDistinct(tenants, canonical)))
                    {
                        return Invalid;
                    }

                    break;
                case DomainClaimType:
                case "domains":
                    hasDomainRestriction = true;
                    if (!AddValues(value, kind, name == "domains", MaxScopeLength, ref domainCount,
                        item => IsDomain(item) && AddDistinct(domains, item.ToLowerInvariant())))
                    {
                        return Invalid;
                    }

                    break;
                case JwtBearerAuthenticationContract.HumanPermissionClaimType:
                case "permissions":
                    hasPermissionRestriction = true;
                    if (!AddValues(value, kind, name == "permissions", MaxValueLength, ref permissionCount,
                        item => IsPermission(item) && AddDistinct(permissions, item)))
                    {
                        return Invalid;
                    }

                    break;
                default:
                    if (!AddValues(value, kind, name == "roles", MaxValueLength, ref roleCount, IsPermission))
                    {
                        return Invalid;
                    }

                    break;
            }
        }

        return subject is not null && nameIdentifier is not null && subject != nameIdentifier
            ? Invalid : new(true, humanBearer, global, tenants, domains, permissions, signed ? directTenants : [], subject ?? nameIdentifier,
                hasDomainRestriction, hasPermissionRestriction);
    }

    private static bool AddValues(string? value, JsonValueKind kind, bool allowList, int maxLength, ref int count, Func<string, bool> add)
    {
        // Bound each raw field before inspecting its contents, then count entries before deduplication.
        int maxRawLength = (maxLength * 6 + 4) * MaxEntries + 2;
        if (value is null || value.Length is 0 || value.Length > maxRawLength)
        {
            return false;
        }

        if (kind == JsonValueKind.Array || (kind == JsonValueKind.String && allowList && value.TrimStart(' ').StartsWith('[')))
        {
            try
            {
                using var array = JsonDocument.Parse(value, new JsonDocumentOptions { MaxDepth = 2 });
                if (array.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return false;
                }

                foreach (JsonElement element in array.RootElement.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.String || ++count > MaxEntries
                        || element.GetString() is not { } item || item.Length > maxLength || !add(item))
                    {
                        return false;
                    }
                }

                return true;
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
                return false;
            }
        }

        if (kind != JsonValueKind.String)
        {
            return false;
        }

        if (!allowList)
        {
            return value.Length <= maxLength && ++count <= MaxEntries && add(value);
        }

        string[] parts = value.Split(' ', MaxEntries + 1, StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
        {
            if (++count > MaxEntries || part.Length > maxLength || !add(part))
            {
                return false;
            }
        }

        return parts.Length != 0;
    }

    private static bool AddDistinct(HashSet<string> target, string value)
    {
        _ = target.Add(value);
        return true;
    }

    private static bool IsDomain(string value) => value.Length > 0
        && char.IsAsciiLetterOrDigit(value[0]) && char.IsAsciiLetterOrDigit(value[^1])
        && value.All(static character => char.IsAsciiLetterOrDigit(character) || character == '-');

    private static bool IsPermission(string value) => value.Length > 0
        && value[0] != ':' && value[^1] != ':' && !value.Contains("::", StringComparison.Ordinal)
        && value.All(static character => char.IsAsciiLetterOrDigit(character) || character is ':' or '.' or '-' or '_' or '*');

    private static bool IsIdentifier(string value) => value.Length is > 0 and <= MaxValueLength
        && value.All(static character => character is > ' ' and < (char)127);

    private static void Project(ClaimsIdentity identity, HumanClaimsAuthority result)
    {
        foreach (Claim claim in identity.Claims.Where(static claim =>
            IsProjected(claim.Type, TenantClaimType) || IsProjected(claim.Type, DomainClaimType)
            || IsProjected(claim.Type, JwtBearerAuthenticationContract.HumanPermissionClaimType)
            || IsProjected(claim.Type, AdminRoleClaimType) || IsProjected(claim.Type, ClaimTypes.NameIdentifier)).ToArray())
        {
            _ = identity.TryRemoveClaim(claim);
        }

        if (!result.IsValid)
        {
            return;
        }

        ProjectValues(TenantClaimType, result.Tenants);
        ProjectValues(DomainClaimType, result.Domains);
        ProjectValues(JwtBearerAuthenticationContract.HumanPermissionClaimType, result.Permissions);
        if (result.Subject is { } subject)
        {
            ProjectValues(ClaimTypes.NameIdentifier, [subject]);
        }

        void ProjectValues(string type, IEnumerable<string> values)
        {
            foreach (string item in values.Order(StringComparer.Ordinal))
            {
                identity.AddClaim(new Claim(type, item));
            }
        }

        static bool IsProjected(string actual, string expected) => string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }
}
