using System.Globalization;
using System.Security.Claims;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Primitives;

using Shouldly;

namespace Hexalith.EventStore.ServiceDefaults.Tests.Authentication;

/// <summary>Verifies physical claim cardinality and evaluation behavior for <see cref="WorkloadAssertionEvaluator"/>.</summary>
public sealed class WorkloadAssertionEvaluatorTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
    private static readonly string ValidIssuedAt = FixedNow.AddSeconds(-1).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
    private static readonly string AlternateValidIssuedAt = FixedNow.AddSeconds(-2).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
    private static readonly string ValidExpiresAt = FixedNow.AddSeconds(59).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
    private static readonly string AlternateValidExpiresAt = FixedNow.AddSeconds(58).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    /// <summary>Accepts a validated assertion with single valid <c>iat</c> and <c>exp</c> claims.</summary>
    [Fact]
    public void Evaluate_AcceptsSingleValidIssuedAtAndExpirationClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeTrue();
        result.Caller.ShouldBe("trusted-workload");
        ClaimsPrincipal principal = result.Principal.ShouldNotBeNull();
        principal.FindFirst(EventStoreWorkloadAuthenticationDefaults.VerifiedExpirationClaimType)
            .ShouldNotBeNull()
            .Value
            .ShouldBe(ValidExpiresAt);
    }

    /// <summary>Rejects assertions carrying duplicate identical <c>iat</c> claims as stale/ambiguous.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateIdenticalIssuedAtClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AssertionStale);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions carrying duplicate differing <c>iat</c> claims as stale/ambiguous.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateDifferingIssuedAtClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("iat", AlternateValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AssertionStale);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions carrying duplicate identical <c>exp</c> claims as stale/ambiguous.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateIdenticalExpirationClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AssertionStale);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions carrying duplicate differing <c>exp</c> claims as stale/ambiguous.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateDifferingExpirationClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new("exp", AlternateValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AssertionStale);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects duplicate identical <c>iat</c> or <c>exp</c> claims split across separate identities on the same principal.</summary>
    /// <param name="claimType">The duplicated numeric-date claim type.</param>
    [Theory]
    [InlineData("iat")]
    [InlineData("exp")]
    public void Evaluate_RejectsDuplicateIdenticalNumericDateAcrossSeparateIdentities(string claimType)
    {
        string duplicateValue = string.Equals(claimType, "iat", StringComparison.Ordinal)
            ? ValidIssuedAt
            : ValidExpiresAt;

        var primaryIdentity = new ClaimsIdentity(
            [
                new("iat", ValidIssuedAt),
                new("exp", ValidExpiresAt),
                new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
                new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
            ],
            "validated-assertion");
        var secondaryIdentity = new ClaimsIdentity(
            [
                new(claimType, duplicateValue),
            ],
            "secondary-identity");
        var validated = new ClaimsPrincipal([primaryIdentity, secondaryIdentity]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AssertionStale);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions missing a required <c>iat</c> or <c>exp</c> claim.</summary>
    /// <param name="omittedClaimType">The omitted numeric-date claim type.</param>
    [Theory]
    [InlineData("iat")]
    [InlineData("exp")]
    public void Evaluate_RejectsMissingNumericDateClaim(string omittedClaimType)
    {
        List<Claim> claims =
        [
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ];

        if (!string.Equals(omittedClaimType, "iat", StringComparison.Ordinal))
        {
            claims.Add(new("iat", ValidIssuedAt));
        }

        if (!string.Equals(omittedClaimType, "exp", StringComparison.Ordinal))
        {
            claims.Add(new("exp", ValidExpiresAt));
        }

        WorkloadAssertionEvaluation result = Evaluate(CreatePrincipal(claims));

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AssertionStale);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Accepts an assertion carrying a single valid caller claim.</summary>
    [Fact]
    public void Evaluate_AcceptsSingleValidCallerClaim()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeTrue();
        result.Caller.ShouldBe("trusted-workload");
        ClaimsPrincipal principal = result.Principal.ShouldNotBeNull();
        principal.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)
            .ShouldNotBeNull()
            .Value
            .ShouldBe("trusted-workload");
    }

    /// <summary>Rejects assertions carrying duplicate identical caller claims in a single identity as ambiguous.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateIdenticalCallerClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerAmbiguous);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects duplicate identical caller claims split across separate identities on the same principal.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateIdenticalCallerClaimsAcrossSeparateIdentities()
    {
        var primaryIdentity = new ClaimsIdentity(
            [
                new("iat", ValidIssuedAt),
                new("exp", ValidExpiresAt),
                new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
                new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
            ],
            "validated-assertion");
        var secondaryIdentity = new ClaimsIdentity(
            [
                new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            ],
            "secondary-identity");
        var validated = new ClaimsPrincipal([primaryIdentity, secondaryIdentity]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerAmbiguous);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions carrying duplicate differing caller claims as ambiguous.</summary>
    [Fact]
    public void Evaluate_RejectsDuplicateDifferingCallerClaims()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "trusted-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, "other-workload"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerAmbiguous);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions carrying multiple caller claims when one or both values are blank or whitespace.</summary>
    /// <param name="firstCaller">The first caller claim value.</param>
    /// <param name="secondCaller">The second caller claim value.</param>
    [Theory]
    [InlineData("trusted-workload", "")]
    [InlineData("trusted-workload", "   ")]
    [InlineData("", "trusted-workload")]
    [InlineData("   ", "trusted-workload")]
    [InlineData("", "")]
    [InlineData("   ", "   ")]
    public void Evaluate_RejectsDuplicateCallerClaimsWhenBlankOrWhitespacePresent(string firstCaller, string secondCaller)
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, firstCaller),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, secondCaller),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerAmbiguous);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions missing a caller claim as caller-missing.</summary>
    [Fact]
    public void Evaluate_RejectsMissingCallerClaim()
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerMissing);
        result.Principal.ShouldBeNull();
    }

    /// <summary>Rejects assertions carrying a single empty or whitespace caller claim as caller-missing.</summary>
    /// <param name="callerValue">The blank caller claim value.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Evaluate_RejectsSingleBlankOrWhitespaceCallerClaim(string callerValue)
    {
        ClaimsPrincipal validated = CreatePrincipal(
        [
            new("iat", ValidIssuedAt),
            new("exp", ValidExpiresAt),
            new(EventStoreWorkloadAuthenticationDefaults.CallerClaimType, callerValue),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, "test-operation"),
        ]);

        WorkloadAssertionEvaluation result = Evaluate(validated);

        result.Succeeded.ShouldBeFalse();
        result.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.CallerMissing);
        result.Principal.ShouldBeNull();
    }

    private static ClaimsPrincipal CreatePrincipal(IEnumerable<Claim> claims)
        => new(new ClaimsIdentity(claims, "validated-assertion"));

    private static WorkloadAssertionEvaluation Evaluate(ClaimsPrincipal validated)
    {
        var options = new WorkloadAuthenticationOptions
        {
            Audience = "receiver",
            AllowedCallers = ["trusted-workload"],
        };

        return WorkloadAssertionEvaluator.Evaluate(
            validated,
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            options,
            allowedCallersOverride: null,
            StringValues.Empty,
            FixedNow,
            TimeSpan.Zero);
    }
}
