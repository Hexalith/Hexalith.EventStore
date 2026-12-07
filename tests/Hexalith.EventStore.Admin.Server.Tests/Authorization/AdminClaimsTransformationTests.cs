using System.Security.Claims;

using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Tests.Shared;

using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.Admin.Server.Tests.Authorization;

public class AdminClaimsTransformationTests
{
    private readonly AdminClaimsTransformation _sut = new(NullLogger<AdminClaimsTransformation>.Instance);

    [Fact]
    public async Task SharedShapesMatchGatewayOnBothPasses()
    {
        var context = await HumanClaimsFixtures.ValidateShapeAsync(HumanClaimsFixtures.MixedShapes);
        context.Result.ShouldBeNull();
        ClaimsPrincipal principal = context.Principal.ShouldNotBeNull();
        ClaimsIdentity source = principal.Identities.Single();

        for (int pass = 0; pass < 2; pass++)
        {
            (await _sut.TransformAsync(principal)).ShouldBeSameAs(principal);
            principal.Identities.Single().ShouldBeSameAs(source);
            HumanClaimsFixtures.Snapshot(source).ShouldBe(HumanClaimsFixtures.ExpectedSnapshot());
            source.FindAll(AdminClaimTypes.AdminRole).Select(claim => claim.Value).ShouldBe(["Operator"]);
        }
    }

    [Fact]
    public async Task SharedMalformedShapesAreRejectedBeforeRoleProjection()
    {
        foreach (string input in HumanClaimsFixtures.InvalidShapes)
        {
            var context = await HumanClaimsFixtures.ValidateShapeAsync(input);
            context.Result?.Failure.ShouldNotBeNull();
            ClaimsPrincipal principal = context.Principal.ShouldNotBeNull();
            _ = await _sut.TransformAsync(principal);
            _ = await _sut.TransformAsync(principal);
            principal.FindAll(AdminClaimTypes.AdminRole).ShouldBeEmpty();
        }
    }

    [Theory]
    [InlineData("""{"sub":"user","global_admin":true}""", "Admin")]
    [InlineData("""{"sub":"user","global_admin":false,"tenants":["tenant-a"],"permissions":["command:replay","admin:read"]}""", "Operator")]
    [InlineData("""{"sub":"user","tenants":["tenant-a"],"permissions":["Command:Replay","admin:read"]}""", "ReadOnly")]
    [InlineData("""{"sub":"user","tenants":["tenant-a"],"permissions":["command:submit"]}""", null)]
    [InlineData("""{"sub":"user","permissions":["command:replay","admin:read"]}""", null)]
    [InlineData("""{"sub":"user","tenants":["tenant-a"]}""", null)]
    [InlineData("""{"sub":"user","roles":["GlobalAdministrator"],"is_global_admin":true,"eventstore:admin-role":"Admin"}""", null)]
    public async Task RoleRequiresExactAuthority(string payload, string? role)
    {
        var validated = await HumanClaimsFixtures.ValidateShapeAsync(payload);
        validated.Result.ShouldBeNull();
        ClaimsPrincipal principal = validated.Principal.ShouldNotBeNull();

        _ = await _sut.TransformAsync(principal);
        _ = await _sut.TransformAsync(principal);

        principal.FindAll(AdminClaimTypes.AdminRole).Select(c => c.Value).ShouldBe(role is null ? [] : [role]);
    }

    [Fact]
    public async Task UntrustedAndDistinctIdentitiesCannotSupplyRoleOrTenantAuthority()
    {
        var validated = await HumanClaimsFixtures.ValidateShapeAsync("""{"sub":"user","permissions":"admin:read"}""");
        ClaimsPrincipal principal = validated.Principal.ShouldNotBeNull();
        var second = new ClaimsIdentity([new Claim("tenants", "tenant-a"), new Claim(AdminClaimTypes.AdminRole, "Admin")], "other");
        var unauthenticated = new ClaimsIdentity([new Claim(AdminClaimTypes.AdminRole, "Admin")]);
        principal.AddIdentity(second);
        principal.AddIdentity(unauthenticated);

        _ = await _sut.TransformAsync(principal);
        _ = await _sut.TransformAsync(principal);

        HumanAdminPolicyRequirement.GetRole(principal).ShouldBeNull();
        second.FindAll(AdminClaimTypes.AdminRole).ShouldBeEmpty();
        unauthenticated.FindAll(AdminClaimTypes.AdminRole).Single().Value.ShouldBe("Admin");
    }
}
