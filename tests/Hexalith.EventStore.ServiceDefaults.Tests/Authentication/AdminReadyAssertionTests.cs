using System.Globalization;
using System.Security.Claims;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests.Authentication;

/// <summary>Confines the readiness credential to the single assertion-only operation.</summary>
public sealed class AdminReadyAssertionTests
{
    [Theory]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, null, true)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 121, null, false)]
    [InlineData("other", "eventstore", "admin:ready", 120, null, false)]
    [InlineData("eventstore-admin", "other", "admin:ready", 120, null, false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready other", 120, null, false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "global_admin", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "role", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "roles", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "eventstore:admin-role", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "authorization_details", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "eventstore:bound-tenant", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "eventstore:tenant", false)]
    [InlineData("eventstore-admin", "eventstore", "admin:ready", 120, "aud", false)]
    public void ChecksExactBinding(string caller, string audience, string operation, int lifetime, string? extra, bool allowed)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<Claim> claims =
        [
            new("iat", now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            new("exp", now.AddSeconds(lifetime).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
            new("azp", caller), new("aud", audience), new("eventstore:operation", operation),
        ];
        if (extra is not null) claims.Add(new(extra, "extra"));
        var result = WorkloadAssertionEvaluator.Evaluate(new ClaimsPrincipal(new ClaimsIdentity(claims)),
            EventStoreWorkloadAuthenticationDefaults.AdminReadyScheme, new WorkloadAuthenticationOptions
            {
                AllowedCallers = ["eventstore-admin"], Audience = "eventstore", MaximumLifetimeSeconds = 120,
            }, null, default, now, TimeSpan.Zero);
        result.Succeeded.ShouldBe(allowed);
    }
}
