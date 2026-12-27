using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

public sealed class DomainProjectionLegacyCoexistenceTests
{
    /// <summary>Checks the opt-ins required for a shared writer to coexist with a legacy response handler.</summary>
    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void SharedCoexistenceRequiresAnActiveVerifiedOwnerWithReconciliation(
        bool enabled, bool verified, bool reconciles, bool expected)
    {
        var legacy = Substitute.For<IDomainProjectionHandler>();
        legacy.Domain.Returns("widget");
        var owner = reconciles
            ? Substitute.For<IAsyncDomainSharedProjectionEpochHandler, IAsyncDomainProjectionReconciliationHandler>()
            : Substitute.For<IAsyncDomainSharedProjectionEpochHandler>();
        owner.Domain.Returns("widget");
        owner.ProjectionType.Returns("detail");
        owner.EpochEnabled.Returns(enabled);
        owner.RequireVerifiedDispatch.Returns(verified);
        var registration = new DomainProjectionOwnerProofRegistration("widget", "detail",
            new(1, 1, 1, "shared-epoch-v1", "projection-owner-proof/v1", "source-sequence-position/v1", "shared-applied/v1"),
            new("store", "detail"))
        {
            LegacyCoexistence = new(owner.GetType(), legacy.GetType()),
        };
        using var provider = new ServiceCollection().AddSingleton(legacy)
            .AddSingleton<IAsyncDomainProjectionHandler>(owner).BuildServiceProvider();
        DomainProjectionOwnerProof.SupportsEnrollment(provider, registration).ShouldBe(expected);
        DomainProjectionOwnerProof.SupportsEnrollment(provider, registration with { LegacyCoexistence = null }).ShouldBeFalse();
        DomainProjectionOwnerProof.SupportsEnrollment(provider, registration with
        {
            Capability = registration.Capability with { AppliedReceiptRecovery = null },
        }).ShouldBeFalse();
    }

    [Theory]
    [InlineData("exact", true)]
    [InlineData("exact-with-sibling", true)]
    [InlineData("missing-sibling", false)]
    [InlineData("wrong-sibling-type", false)]
    [InlineData("case-sibling", false)]
    [InlineData("duplicate-sibling", false)]
    [InlineData("duplicate-owner", false)]
    [InlineData("absent", false)]
    [InlineData("missing-legacy", false)]
    [InlineData("extra-legacy", false)]
    [InlineData("case-legacy", false)]
    [InlineData("wrong-legacy", false)]
    [InlineData("missing-named", false)]
    [InlineData("extra-named", false)]
    [InlineData("wrong-named", false)]
    [InlineData("wrong-route", false)]
    [InlineData("event-semantics", false)]
    [InlineData("incremental-rebuild", false)]
    public void OnlyTheCompleteExactSourceDeclarationEnablesCoexistence(string vector, bool expected)
    {
        IDomainProjectionHandler legacy = Substitute.For<IDomainProjectionHandler>();
        legacy.Domain.Returns(vector == "case-legacy" ? "Widget" : "widget");
        IAsyncDomainProjectionRebuildHandler named = Substitute.For<IAsyncDomainProjectionRebuildHandler, IAsyncDomainProjectionReconciliationHandler>();
        named.Domain.Returns("widget");
        named.ProjectionType.Returns(vector == "wrong-route" ? "other" : "detail");
        named.RebuildSemantics.Returns(vector == "incremental-rebuild" ? DomainProjectionRebuildSemantics.Incremental : DomainProjectionRebuildSemantics.FullReplay);
        ProjectionSourceGuardCapability capability = vector == "event-semantics"
            ? new(1, 1, 1, "single-event-v1", "projection-owner-proof/v1", "event-message-id/v1", "read-model-batch/v1")
            : new(1, 1, 1, "full-replay-v1", "projection-owner-proof/v1", null, null);
        IAsyncDomainProjectionHandler sibling = Substitute.For<IAsyncDomainProjectionHandler>();
        sibling.Domain.Returns("widget");
        sibling.ProjectionType.Returns(vector == "case-sibling" ? "Reads" : "reads");
        bool declaresSibling = vector is "exact-with-sibling" or "missing-sibling" or "wrong-sibling-type"
            or "case-sibling" or "duplicate-sibling" or "duplicate-owner";
        var registration = new DomainProjectionOwnerProofRegistration("widget", "detail", capability, new("store", "detail"))
        {
            LegacyCoexistence = vector == "absent" ? null : new(vector == "wrong-named" ? typeof(object) : named.GetType(),
                vector == "wrong-legacy" ? typeof(object) : legacy.GetType())
            {
                NamedSiblings = declaresSibling ? new Dictionary<string, Type>(StringComparer.Ordinal)
                {
                    ["reads"] = vector == "wrong-sibling-type" ? typeof(object) : sibling.GetType(),
                } : new Dictionary<string, Type>(StringComparer.Ordinal),
            },
        };
        IDomainProjectionHandler[] legacyHandlers = vector == "missing-legacy" ? []
            : vector == "extra-legacy" ? [legacy, legacy] : [legacy];
        IAsyncDomainProjectionHandler[] namedHandlers = vector switch
        {
            "missing-named" => [],
            "extra-named" => [named, sibling],
            "duplicate-owner" => [named, named, sibling],
            "duplicate-sibling" => [named, sibling, sibling],
            "missing-sibling" => [named],
            _ when declaresSibling => [named, sibling],
            _ => [named],
        };
        string[] projectionTypes = declaresSibling ? ["detail", "reads"] : ["detail"];
        var response = new AdminOperationalIndexMetadata.Response([
            new("widget", [], [], [], [], ["widget"], [])
            { NamedProjectionTypes = projectionTypes, OrdinaryProjectionTypes = projectionTypes },
        ]) { AppId = "source-fixture", ServiceVersion = "v1", CatalogFingerprint = new string('a', 64) };
        var bound = DomainProjectionOwnerProof.BindMetadata(response, [registration], legacyHandlers, namedHandlers);
        (bound.Domains[0].SourceGuardCapabilities?.ContainsKey("detail") ?? false).ShouldBe(expected);
        (bound.Domains[0].SourceGuardCapabilities?.ContainsKey("reads") ?? false).ShouldBeFalse();
        bound.Domains[0].OrdinaryProjectionTypes.ShouldBe(projectionTypes);
        var services = new ServiceCollection();
        foreach (var handler in legacyHandlers) services.AddSingleton(handler);
        foreach (var handler in namedHandlers) services.AddSingleton(handler);
        services.AddSingleton(registration);
        using var provider = services.BuildServiceProvider();
        DomainProjectionOwnerProof.SupportsEnrollment(provider, registration).ShouldBe(expected);
        var routes = DomainProjectionOwnerProof.BindRoutes(provider, projectionTypes.Select(type => new ProjectionDispatchRoute("widget", type))).ToArray();
        (routes[0].SourceGuard is not null).ShouldBe(expected);
        routes.Skip(1).ShouldAllBe(route => route.SourceGuard == null);
    }
}
