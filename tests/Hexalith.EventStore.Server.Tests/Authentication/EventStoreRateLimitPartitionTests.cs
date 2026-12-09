using System.Security.Claims;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Extensions;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authentication;

public class EventStoreRateLimitPartitionTests {
    [Fact]
    public void VerifiedWorkload_HasOwnPartition() {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "workload:chatbot"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "chatbot"),
            ], DaprInternalAuthenticationOptions.SchemeName));

        EventStoreRateLimitPartition.TrustedInternalPartition(principal).ShouldBe("workload:chatbot");
    }

    [Fact]
    public void ClaimedWorkload_WithoutVerifiedSchemeOrMatchingSubject_StaysAnonymous() {
        var userJwt = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "workload:chatbot"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "chatbot"),
            ], "Bearer"));
        var mismatchedWorkload = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "workload:other"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "chatbot"),
            ], DaprInternalAuthenticationOptions.SchemeName));

        EventStoreRateLimitPartition.TrustedInternalPartition(userJwt).ShouldBeNull();
        EventStoreRateLimitPartition.TrustedInternalPartition(mismatchedWorkload).ShouldBeNull();
    }

    [Fact]
    public void OnlyVerifiedSidecar_HasOwnPartition() {
        static ClaimsPrincipal Channel(string value) => new(new ClaimsIdentity(
            [new Claim(EventStoreWorkloadAuthenticationDefaults.ChannelClaimType, value)],
            EventStoreWorkloadAuthenticationDefaults.SidecarChannelScheme));

        EventStoreRateLimitPartition.TrustedInternalPartition(Channel(DaprSidecarChannelAuthenticationHandler.VerifiedChannel))
            .ShouldBe("sidecar:verified");
        EventStoreRateLimitPartition.TrustedInternalPartition(Channel(DaprSidecarChannelAuthenticationHandler.DevelopmentUnverifiedChannel))
            .ShouldBeNull();
    }
}
