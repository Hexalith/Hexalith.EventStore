using System.Text;

using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Routing;

namespace Hexalith.EventStore.Contracts.Tests.Routing;

/// <summary>
/// Verifies canonical encoding, validation, and ABI compatibility of
/// <see cref="RouteExecutionDeclaration.SupportsSafeDenial"/>.
/// </summary>
public sealed class RouteCatalogSafeDenialCapabilityTests
{
    /// <summary>Verifies that adding SupportsSafeDenial preserves the original 8-parameter constructor and Deconstruct signature.</summary>
    [Fact]
    public void SupportsSafeDenial_PreservesOriginalConstructorAndDeconstructSignatures()
    {
        Type[] signature =
        [
            typeof(string), typeof(string), typeof(IReadOnlyList<string>), typeof(string),
            typeof(string), typeof(IReadOnlyList<string>), typeof(string), typeof(bool),
        ];
        typeof(RouteExecutionDeclaration).GetConstructor(signature).ShouldNotBeNull();
        typeof(RouteExecutionDeclaration)
            .GetMethod("Deconstruct", signature.Select(static type => type.MakeByRefType()).ToArray())
            .ShouldNotBeNull();
        typeof(RouteExecutionDeclaration).GetConstructors().ShouldHaveSingleItem().GetParameters().Length.ShouldBe(8);
        CommandDeclaration(supportsSafeDenial: null).Execution!.SupportsSafeDenial.ShouldBeNull();
    }

    /// <summary>Verifies that absent SupportsSafeDenial preserves existing canonical golden catalogs verbatim.</summary>
    [Fact]
    public void AbsentSupportsSafeDenial_PreservesExistingCanonicalGoldens()
    {
        foreach (string fixture in new[] { "CanonicalCatalog.json", "V2CanonicalCatalog.json" })
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Routing", "Fixtures", fixture));
            RouteCatalogEnvelope catalog = RouteCatalogCodec.Decode(bytes);
            RouteCatalogCodec.Encode(catalog).ShouldBe(bytes);
            Encoding.UTF8.GetString(bytes).ShouldNotContain("supportsSafeDenial");
            foreach (RouteContractDeclaration declaration in catalog.Declarations)
            {
                declaration.Execution?.SupportsSafeDenial.ShouldBeNull();
            }
        }
    }

    /// <summary>Verifies that SupportsSafeDenial = true round-trips canonically and cryptographically binds declaration, facet, and root digests.</summary>
    [Fact]
    public void DeclaredSupportsSafeDenial_RoundTripsCanonicallyAndBindsDigests()
    {
        RouteContractDeclaration optedIn = CommandDeclaration(supportsSafeDenial: true);
        RouteContractDeclaration absent = CommandDeclaration(supportsSafeDenial: null);
        RouteCatalogEnvelope optedInCatalog = Catalog(optedIn);
        RouteCatalogEnvelope absentCatalog = Catalog(absent);

        byte[] encoded = RouteCatalogCodec.Encode(optedInCatalog);
        Encoding.UTF8.GetString(encoded).ShouldContain("\"supportsSafeDenial\":true");
        RouteCatalogEnvelope decoded = RouteCatalogCodec.Decode(encoded);
        decoded.Declarations[0].Execution!.SupportsSafeDenial.ShouldBe(true);

        RouteCatalogCodec.ComputeDeclarationDigest(optedIn)
            .ShouldNotBe(RouteCatalogCodec.ComputeDeclarationDigest(absent));
        optedInCatalog.RouteFacetDigest.ShouldNotBe(absentCatalog.RouteFacetDigest);
        RouteCatalogCodec.ComputeRootDigest(optedInCatalog)
            .ShouldNotBe(RouteCatalogCodec.ComputeRootDigest(absentCatalog));

        Should.Throw<RouteCatalogValidationException>(() => RouteCatalogCodec.Seal(optedInCatalog with { Declarations = [absent] }))
            .Diagnostics.Single().Code.ShouldBe("declaration-digest-mismatch");
        Should.Throw<RouteCatalogValidationException>(() => RouteCatalogCodec.Decode(encoded, RouteCatalogCodec.ComputeRootDigest(absentCatalog)))
            .Diagnostics.Single().Code.ShouldBe("root-digest-mismatch");
    }

    /// <summary>Verifies that explicit false and explicit null JSON are rejected to enforce a single fail-closed canonical form.</summary>
    [Fact]
    public void ExplicitFalseAndExplicitNullAreRejected()
    {
        Should.Throw<RouteCatalogValidationException>(() => RouteCatalogValidator.ValidateDeclaration(CommandDeclaration(supportsSafeDenial: false)))
            .Diagnostics.Single().Code.ShouldBe("invalid-safe-denial-value");

        string absentJson = Encoding.UTF8.GetString(RouteCatalogCodec.Encode(Catalog(CommandDeclaration(supportsSafeDenial: null))));
        Should.Throw<RouteCatalogValidationException>(() => RouteCatalogCodec.Decode(Encoding.UTF8.GetBytes(
                absentJson.Replace("\"actorType\":null", "\"actorType\":null,\"supportsSafeDenial\":null", StringComparison.Ordinal))))
            .Diagnostics.Single().Code.ShouldBe("noncanonical-encoding");
    }

    /// <summary>Verifies that non-command and actor routes cannot declare command safe-denial capability.</summary>
    /// <param name="scenario">The invalid target kind.</param>
    [Theory]
    [InlineData("query")]
    [InlineData("computed-query")]
    [InlineData("projection")]
    [InlineData("projection-actor")]
    public void NonCommandRoutesCannotDeclareSupportsSafeDenial(string scenario)
    {
        RouteContractDeclaration invalid = scenario switch
        {
            "query" => new(
                "orders-get-order",
                "query",
                "orders",
                "get-order",
                "orders-read",
                "v1",
                null,
                "workload",
                EventStoreOperationIdentifiers.DomainServiceQuery,
                null,
                [],
                new("Sample.GetOrderQuery", "exact", ["get-order"], "domain-service", "projection", [])
                {
                    SupportsSafeDenial = true,
                }),
            "computed-query" => new(
                "orders-summary",
                "query",
                "orders",
                "get-summary",
                null,
                "v1",
                null,
                "workload",
                EventStoreOperationIdentifiers.DomainServiceQuery,
                null,
                [],
                new("Sample.GetSummaryQuery", "exact", ["get-summary"], "domain-service", "computed", [])
                {
                    SupportsSafeDenial = true,
                }),
            "projection" => new(
                "orders-projection",
                "projection",
                "orders",
                null,
                "orders-read",
                "v1",
                null,
                "workload",
                EventStoreOperationIdentifiers.DomainServiceProject,
                null,
                [],
                new("Sample.OrdersProjection", "exact", ["orders-read"], "domain-service", null, ["orders-read"])
                {
                    SupportsSafeDenial = true,
                }),
            _ => new(
                "orders-actor-query",
                "query",
                "orders",
                "get-order",
                "orders-read",
                "v1",
                null,
                "workload",
                EventStoreOperationIdentifiers.ProjectionQuery,
                null,
                [],
                new("Sample.GetOrderQuery", "exact", ["get-order"], "projection-actor", "projection", [], ActorType: "ProjectionActor")
                {
                    SupportsSafeDenial = true,
                }),
        };

        Should.Throw<RouteCatalogValidationException>(() => RouteCatalogValidator.ValidateDeclaration(invalid))
            .Diagnostics.Single().Code.ShouldBe("invalid-safe-denial-target");
    }

    private static RouteContractDeclaration CommandDeclaration(bool? supportsSafeDenial) => new(
        "orders-place-order",
        "command",
        "orders",
        "place-order",
        null,
        "v1",
        1,
        "workload",
        EventStoreOperationIdentifiers.DomainServiceProcess,
        null,
        [],
        new("Sample.PlaceOrder", "exact", ["place-order"], "domain-service", null, [])
        {
            SupportsSafeDenial = supportsSafeDenial,
        });

    private static RouteCatalogEnvelope Catalog(RouteContractDeclaration command)
    {
        var descriptor = new IdempotencyDescriptorSchema("orders-place-order", 1, [new("order-id", "string")]);
        string descriptorDigest = RouteCatalogCodec.ComputeDescriptorDigest(descriptor);
        var entryWithoutDigest = new IdempotencyCatalogEntry(
            command.RouteId,
            1,
            command.Domain,
            command.MessageType!,
            "orders-place-order-adapter",
            "orders:place-order",
            "v1",
            descriptor,
            descriptorDigest,
            "mutation",
            "v1",
            ["v1"],
            "secretstore",
            "idempotency-key",
            "v1",
            [new("v1", "idempotency-key-v1")],
            "eventstore",
            string.Empty);
        IdempotencyCatalogEntry idempotencyEntry = entryWithoutDigest with
        {
            ContentDigest = RouteCatalogCodec.ComputeIdempotencyEntryDigest(entryWithoutDigest),
        };

        return RouteCatalogCodec.Seal(new(
            2,
            1,
            "Development",
            false,
            [command],
            [new(command.RouteId, 1, RouteCatalogCodec.ComputeDeclarationDigest(command), "orders-app", "process", "v1", command.CredentialKind, command.Operation, false, "*")],
            [idempotencyEntry],
            string.Empty,
            string.Empty));
    }
}
