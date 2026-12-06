using System.Security.Claims;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Tests.Shared;

using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

public class EventStoreClaimsTransformationTests
{
    private readonly EventStoreClaimsTransformation _sut = new(NullLogger<EventStoreClaimsTransformation>.Instance);

    [Fact]
    public async Task SharedShapesMatchAdminOnBothPasses()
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
            GlobalAdministratorHelper.IsGlobalAdministrator(principal).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task SharedMalformedShapesAreRejectedBeforeProjection()
    {
        foreach (string input in HumanClaimsFixtures.InvalidShapes)
        {
            var context = await HumanClaimsFixtures.ValidateShapeAsync(input);
            context.Result?.Failure.ShouldNotBeNull();
            ClaimsPrincipal principal = context.Principal.ShouldNotBeNull();
            _ = await _sut.TransformAsync(principal);
            _ = await _sut.TransformAsync(principal);
            HumanClaimsFixtures.Snapshot(principal.Identities.Single()).ShouldBeEmpty();
        }
    }

    [Fact]
    public async Task GatewayDoesNotCombineAuthenticatedIdentitiesOrReadUnauthenticatedClaimsForRbac()
    {
        var source = new ClaimsIdentity([new Claim("tenant_id", "TENANT-A")], "source");
        var unauthenticated = new ClaimsIdentity([new Claim("eventstore:permission", "query:read")]);
        var principal = new ClaimsPrincipal([source, unauthenticated]);
        _ = await _sut.TransformAsync(principal);

        HumanClaimsNormalization.ForPrincipal(principal).Tenants.ShouldBe(["tenant-a"]);
        HumanClaimsNormalization.ForPrincipal(principal).Permissions.ShouldBeEmpty();
        unauthenticated.FindAll("eventstore:permission").Single().Value.ShouldBe("query:read");

        principal.AddIdentity(new ClaimsIdentity([new Claim("permissions", "command:replay")], "another-source"));
        _ = await _sut.TransformAsync(principal);
        HumanClaimsNormalization.ForPrincipal(principal).IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task WorkloadIdentityRetainsItsDelegatedAttributionWithoutGainingHumanAuthority()
    {
        var workload = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "workload:eventstore"),
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
            new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "domain-service:query"),
        ], EventStoreWorkloadAuthenticationDefaults.WorkloadScheme);
        var principal = new ClaimsPrincipal(workload);

        _ = await _sut.TransformAsync(principal);
        _ = await _sut.TransformAsync(principal);

        workload.FindFirst(ClaimTypes.NameIdentifier)?.Value.ShouldBe("workload:eventstore");
        workload.FindFirst(EventStoreWorkloadAuthenticationDefaults.OperationClaimType)?.Value.ShouldBe("domain-service:query");
        GlobalAdministratorHelper.IsGlobalAdministrator(principal).ShouldBeFalse();
    }

    [Fact]
    public async Task ForwardedOwnerOnlyReceivesSignedDirectGrantsAndNeverGlobal()
    {
        var context = await HumanClaimsFixtures.ValidateShapeAsync(
            """{"sub":"user","eventstore:tenant":["DIRECT"],"tenants":["alias"],"global_admin":true}""",
            forwarded: true);
        context.Result.ShouldBeNull();
        ClaimsPrincipal principal = context.Principal.ShouldNotBeNull();
        _ = await _sut.TransformAsync(principal);
        _ = await _sut.TransformAsync(principal);

        HumanClaimsNormalization.ForPrincipal(principal).DirectTenants.ShouldBe(["direct"]);
        principal.FindAll("eventstore:tenant").ShouldBeEmpty();
        GlobalAdministratorHelper.IsGlobalAdministrator(principal).ShouldBeFalse();
    }
}
