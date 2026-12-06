using System.Net.Http.Headers;

using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.Authentication;

/// <summary>Isolates external Tenants history credentials from the gateway's human bearer contract.</summary>
internal static class TenantHistoryBearer
{
    /// <summary>The optional, gateway-local history issuer settings.</summary>
    internal const string Section = "Authentication:TenantHistoryJwtBearer";

    /// <summary>The private bearer scheme selected only for scoped Tenants stream reads.</summary>
    internal const string Scheme = "EventStoreTenantHistory";

    private static readonly JsonWebTokenHandler TokenReader = new();

    /// <summary>Chooses a verifier without trusting any unvalidated token claims.</summary>
    internal static string? Select(HttpContext context)
    {
        var headers = context.Request.Headers;
        if (context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not { } action
            || action.ControllerTypeInfo.AsType() != typeof(StreamsController)
            || action.MethodInfo.Name != nameof(StreamsController.ReadStreamAsync)
            || !HttpMethods.IsPost(context.Request.Method)
            || !headers.TryGetValue("X-Hexalith-Scope", out var scope)
            || scope.Count != 1 || scope[0] != "platform:tenants"
            || headers.ContainsKey("X-Hexalith-Tenant")
            || headers.ContainsKey(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName)
            || headers.Authorization.Count != 1
            || !AuthenticationHeaderValue.TryParse(headers.Authorization[0], out var authorization)
            || !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is not { } token || !TokenReader.CanReadToken(token))
        {
            return null;
        }

        try
        {
            return TokenReader.ReadJsonWebToken(token).Alg == SecurityAlgorithms.RsaSha256 ? Scheme : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Requires HTTPS discovery and an exact issuer, audience and authorized client.</summary>
    internal static void Configure(JwtBearerOptions options, IConfigurationSection section)
    {
        string? authority = section["Authority"];
        string? audience = section["Audience"];
        string? client = section["ClientId"];
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0
            || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(client))
        {
            throw new InvalidOperationException($"{Section} requires an HTTPS authority, audience and client ID.");
        }

        JwtBearerAuthenticationContract.Configure(options, new JwtBearerAuthenticationOptions
        {
            Authority = authority,
            Issuer = authority,
            Audience = audience,
            AllowedAlgorithms = [SecurityAlgorithms.RsaSha256],
        });
        string issuer = options.TokenValidationParameters.ValidIssuer;
        // Do not accept a different issuer advertised by a misconfigured discovery document.
        options.TokenValidationParameters.IssuerValidator = (value, _, _) =>
            string.Equals(value, issuer, StringComparison.Ordinal) ? value : throw new SecurityTokenInvalidIssuerException();
        options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience = false;
        options.SaveToken = false;
        options.IncludeErrorDetails = false;
        options.Events.OnTokenValidated = context =>
        {
            if (context.Principal is not { } principal
                || !principal.FindAll("azp").Select(claim => claim.Value).SequenceEqual([client], StringComparer.Ordinal)
                || principal.FindAll(JwtBearerAuthenticationContract.HumanPermissionClaimType)
                    .Count(claim => claim.Value == "tenants:read") != 1)
            {
                context.Fail("Tenants history requires the configured client and its exact read permission.");
            }

            return Task.CompletedTask;
        };
    }
}
