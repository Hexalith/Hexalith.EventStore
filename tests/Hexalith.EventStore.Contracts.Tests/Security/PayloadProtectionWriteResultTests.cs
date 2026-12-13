using System.Reflection;
using System.Runtime.CompilerServices;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Contracts.Tests.Security;

/// <summary>
/// Verifies constructor invariants, clone safety, immutability, and value semantics for
/// <see cref="PayloadProtectionWriteResult"/> and <see cref="SnapshotProtectionWriteResult"/>.
/// </summary>
public class PayloadProtectionWriteResultTests
{
    private const string V2Format = "json+pdenc-v2";
    private const string V2Scheme = "hexalith-pdenc-v2";

    [Fact]
    public void PayloadWriteResult_ValidNonV2_ConstructsAndPreservesProperties()
    {
        PayloadProtectionResult protection = LegacyEventResult();

        var result = new PayloadProtectionWriteResult(ProtectionResult: protection, CompletionContext: null);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeNull();
    }

    [Fact]
    public void PayloadWriteResult_ValidV2ByFormat_ConstructsAndPreservesProperties()
    {
        var protection = new PayloadProtectionResult([1, 2, 3], V2Format, EventStorePayloadProtectionMetadata.Unprotected());
        PayloadProtectionCompletionContext completion = EventCompletion();

        var result = new PayloadProtectionWriteResult(protection, completion);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeSameAs(completion);
    }

    [Fact]
    public void PayloadWriteResult_ValidV2ByMetadataScheme_ConstructsAndPreservesProperties()
    {
        var protection = new PayloadProtectionResult([1, 2, 3], "json", V2Metadata());
        PayloadProtectionCompletionContext completion = EventCompletion();

        var result = new PayloadProtectionWriteResult(protection, completion);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeSameAs(completion);
    }

    [Fact]
    public void PayloadWriteResult_ValidV2ByFormatAndScheme_ConstructsAndPreservesProperties()
    {
        PayloadProtectionResult protection = V2EventResult();
        PayloadProtectionCompletionContext completion = EventCompletion();

        var result = new PayloadProtectionWriteResult(protection, completion);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeSameAs(completion);
    }

    [Fact]
    public void PayloadWriteResult_NullProtectionResult_ThrowsArgumentNullException()
    {
        ArgumentNullException nullWithNullContext = Should.Throw<ArgumentNullException>(
            () => new PayloadProtectionWriteResult(null!, null));
        ArgumentNullException nullWithContext = Should.Throw<ArgumentNullException>(
            () => new PayloadProtectionWriteResult(null!, EventCompletion()));

        nullWithNullContext.ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.ProtectionResult));
        nullWithContext.ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.ProtectionResult));
    }

    [Fact]
    public void PayloadWriteResult_InvalidV2AndContextPairs_ThrowArgumentException()
    {
        var v2ByFormatOnly = new PayloadProtectionResult([1], V2Format, EventStorePayloadProtectionMetadata.Unprotected());
        var v2BySchemeOnly = new PayloadProtectionResult([1], "json", V2Metadata());
        PayloadProtectionResult legacy = LegacyEventResult();
        PayloadProtectionCompletionContext completion = EventCompletion();

        Should.Throw<ArgumentException>(() => new PayloadProtectionWriteResult(v2ByFormatOnly, null))
            .ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.CompletionContext));
        Should.Throw<ArgumentException>(() => new PayloadProtectionWriteResult(v2BySchemeOnly, null))
            .ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.CompletionContext));
        Should.Throw<ArgumentException>(() => new PayloadProtectionWriteResult(legacy, completion))
            .ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.CompletionContext));
    }

    [Fact]
    public void SnapshotWriteResult_ValidNonV2_ConstructsAndPreservesProperties()
    {
        SnapshotProtectionResult protection = LegacySnapshotResult();

        var result = new SnapshotProtectionWriteResult(ProtectionResult: protection, CompletionContext: null);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeNull();
    }

    [Fact]
    public void SnapshotWriteResult_ValidV2ByCarrierState_ConstructsAndPreservesProperties()
    {
        var protection = new SnapshotProtectionResult(
            new ProtectedSnapshotPayloadV2(V2Format, "hx-snapshot-v1:party-state", "SFhQMg"),
            EventStorePayloadProtectionMetadata.Unprotected());
        PayloadProtectionCompletionContext completion = SnapshotCompletion();

        var result = new SnapshotProtectionWriteResult(protection, completion);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeSameAs(completion);
    }

    [Fact]
    public void SnapshotWriteResult_ValidV2ByMetadataScheme_ConstructsAndPreservesProperties()
    {
        var protection = new SnapshotProtectionResult("opaque-entries-state", V2Metadata());
        PayloadProtectionCompletionContext completion = SnapshotCompletion();

        var result = new SnapshotProtectionWriteResult(protection, completion);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeSameAs(completion);
    }

    [Fact]
    public void SnapshotWriteResult_ValidV2ByCarrierAndScheme_ConstructsAndPreservesProperties()
    {
        SnapshotProtectionResult protection = V2SnapshotResult();
        PayloadProtectionCompletionContext completion = SnapshotCompletion();

        var result = new SnapshotProtectionWriteResult(protection, completion);

        result.ProtectionResult.ShouldBeSameAs(protection);
        result.CompletionContext.ShouldBeSameAs(completion);
    }

    [Fact]
    public void SnapshotWriteResult_NullProtectionResult_ThrowsArgumentNullException()
    {
        ArgumentNullException nullWithNullContext = Should.Throw<ArgumentNullException>(
            () => new SnapshotProtectionWriteResult(null!, null));
        ArgumentNullException nullWithContext = Should.Throw<ArgumentNullException>(
            () => new SnapshotProtectionWriteResult(null!, SnapshotCompletion()));

        nullWithNullContext.ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.ProtectionResult));
        nullWithContext.ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.ProtectionResult));
    }

    [Fact]
    public void SnapshotWriteResult_InvalidV2AndContextPairs_ThrowArgumentException()
    {
        var v2ByCarrierOnly = new SnapshotProtectionResult(
            new ProtectedSnapshotPayloadV2(V2Format, "hx-snapshot-v1:party-state", "SFhQMg"),
            EventStorePayloadProtectionMetadata.Unprotected());
        var v2BySchemeOnly = new SnapshotProtectionResult("opaque-entries-state", V2Metadata());
        SnapshotProtectionResult legacy = LegacySnapshotResult();
        PayloadProtectionCompletionContext completion = SnapshotCompletion();

        Should.Throw<ArgumentException>(() => new SnapshotProtectionWriteResult(v2ByCarrierOnly, null))
            .ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.CompletionContext));
        Should.Throw<ArgumentException>(() => new SnapshotProtectionWriteResult(v2BySchemeOnly, null))
            .ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.CompletionContext));
        Should.Throw<ArgumentException>(() => new SnapshotProtectionWriteResult(legacy, completion))
            .ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.CompletionContext));
    }

    [Theory]
    [InlineData(typeof(PayloadProtectionWriteResult))]
    [InlineData(typeof(SnapshotProtectionWriteResult))]
    public void WriteResults_ExposeNoSetOrInitAccessors(Type writeResultType)
    {
        ArgumentNullException.ThrowIfNull(writeResultType);
        PropertyInfo[] publicProperties = writeResultType.GetProperties(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        publicProperties
            .Select(static property => property.Name)
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ShouldBe(["CompletionContext", "ProtectionResult"]);

        PropertyInfo[] allProperties = writeResultType.GetProperties(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        allProperties.ShouldNotBeEmpty();
        foreach (PropertyInfo property in allProperties)
        {
            property.CanRead.ShouldBeTrue();
            property.CanWrite.ShouldBeFalse();
            property.GetSetMethod(nonPublic: true).ShouldBeNull();
        }

        MethodInfo[] setters = writeResultType
            .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(static method => method.Name.StartsWith("set_", StringComparison.Ordinal))
            .ToArray();
        setters.ShouldBeEmpty();
    }

    [Fact]
    public void PayloadWriteResult_ClonePreservesValidStateAndRevalidatesCorruptedOriginals()
    {
        var validLegacy = new PayloadProtectionWriteResult(LegacyEventResult(), null);
        var validV2 = new PayloadProtectionWriteResult(V2EventResult(), EventCompletion());

        PayloadProtectionWriteResult clonedLegacy = validLegacy with { };
        PayloadProtectionWriteResult clonedV2 = validV2 with { };

        clonedLegacy.ShouldBe(validLegacy);
        clonedLegacy.ShouldNotBeSameAs(validLegacy);
        clonedV2.ShouldBe(validV2);
        clonedV2.ShouldNotBeSameAs(validV2);

        var uninitialized = (PayloadProtectionWriteResult)RuntimeHelpers.GetUninitializedObject(typeof(PayloadProtectionWriteResult));
        Should.Throw<ArgumentNullException>(() => uninitialized with { })
            .ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.ProtectionResult));

        PayloadProtectionWriteResult mismatchedV2 = FabricateInvalidPayloadWriteResult(V2EventResult(), null);
        Should.Throw<ArgumentException>(() => mismatchedV2 with { })
            .ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.CompletionContext));

        PayloadProtectionWriteResult mismatchedLegacy = FabricateInvalidPayloadWriteResult(LegacyEventResult(), EventCompletion());
        Should.Throw<ArgumentException>(() => mismatchedLegacy with { })
            .ParamName.ShouldBe(nameof(PayloadProtectionWriteResult.CompletionContext));

        ConstructorInfo copyConstructor = typeof(PayloadProtectionWriteResult)
            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(PayloadProtectionWriteResult)])
            .ShouldNotBeNull();
        TargetInvocationException nullOriginal = Should.Throw<TargetInvocationException>(
            () => copyConstructor.Invoke([null]));
        nullOriginal.InnerException.ShouldBeOfType<ArgumentNullException>();
    }

    [Fact]
    public void SnapshotWriteResult_ClonePreservesValidStateAndRevalidatesCorruptedOriginals()
    {
        var validLegacy = new SnapshotProtectionWriteResult(LegacySnapshotResult(), null);
        var validV2 = new SnapshotProtectionWriteResult(V2SnapshotResult(), SnapshotCompletion());

        SnapshotProtectionWriteResult clonedLegacy = validLegacy with { };
        SnapshotProtectionWriteResult clonedV2 = validV2 with { };

        clonedLegacy.ShouldBe(validLegacy);
        clonedLegacy.ShouldNotBeSameAs(validLegacy);
        clonedV2.ShouldBe(validV2);
        clonedV2.ShouldNotBeSameAs(validV2);

        var uninitialized = (SnapshotProtectionWriteResult)RuntimeHelpers.GetUninitializedObject(typeof(SnapshotProtectionWriteResult));
        Should.Throw<ArgumentNullException>(() => uninitialized with { })
            .ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.ProtectionResult));

        SnapshotProtectionWriteResult mismatchedV2 = FabricateInvalidSnapshotWriteResult(V2SnapshotResult(), null);
        Should.Throw<ArgumentException>(() => mismatchedV2 with { })
            .ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.CompletionContext));

        SnapshotProtectionWriteResult mismatchedLegacy = FabricateInvalidSnapshotWriteResult(LegacySnapshotResult(), SnapshotCompletion());
        Should.Throw<ArgumentException>(() => mismatchedLegacy with { })
            .ParamName.ShouldBe(nameof(SnapshotProtectionWriteResult.CompletionContext));

        ConstructorInfo copyConstructor = typeof(SnapshotProtectionWriteResult)
            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(SnapshotProtectionWriteResult)])
            .ShouldNotBeNull();
        TargetInvocationException nullOriginal = Should.Throw<TargetInvocationException>(
            () => copyConstructor.Invoke([null]));
        nullOriginal.InnerException.ShouldBeOfType<ArgumentNullException>();
    }

    [Fact]
    public void PayloadWriteResult_PreservesValueEqualityDeconstructAndToString()
    {
        PayloadProtectionResult protection = V2EventResult();
        PayloadProtectionCompletionContext completion = EventCompletion();
        var first = new PayloadProtectionWriteResult(protection, completion);
        var second = new PayloadProtectionWriteResult(protection, completion);
        var different = new PayloadProtectionWriteResult(LegacyEventResult(), null);

        first.Equals(second).ShouldBeTrue();
        first.Equals((object)second).ShouldBeTrue();
        (first == second).ShouldBeTrue();
        (first != second).ShouldBeFalse();
        first.GetHashCode().ShouldBe(second.GetHashCode());

        first.Equals(different).ShouldBeFalse();
        (first != different).ShouldBeTrue();

        (PayloadProtectionResult deconstructedResult, PayloadProtectionCompletionContext? deconstructedContext) = first;
        deconstructedResult.ShouldBeSameAs(protection);
        deconstructedContext.ShouldBeSameAs(completion);

        first.ToString().ShouldBe(nameof(PayloadProtectionWriteResult));
        different.ToString().ShouldBe(nameof(PayloadProtectionWriteResult));
    }

    [Fact]
    public void SnapshotWriteResult_PreservesValueEqualityDeconstructAndToString()
    {
        SnapshotProtectionResult protection = V2SnapshotResult();
        PayloadProtectionCompletionContext completion = SnapshotCompletion();
        var first = new SnapshotProtectionWriteResult(protection, completion);
        var second = new SnapshotProtectionWriteResult(protection, completion);
        var different = new SnapshotProtectionWriteResult(LegacySnapshotResult(), null);

        first.Equals(second).ShouldBeTrue();
        first.Equals((object)second).ShouldBeTrue();
        (first == second).ShouldBeTrue();
        (first != second).ShouldBeFalse();
        first.GetHashCode().ShouldBe(second.GetHashCode());

        first.Equals(different).ShouldBeFalse();
        (first != different).ShouldBeTrue();

        (SnapshotProtectionResult deconstructedResult, PayloadProtectionCompletionContext? deconstructedContext) = first;
        deconstructedResult.ShouldBeSameAs(protection);
        deconstructedContext.ShouldBeSameAs(completion);

        first.ToString().ShouldBe(nameof(SnapshotProtectionWriteResult));
        different.ToString().ShouldBe(nameof(SnapshotProtectionWriteResult));
    }

    private static PayloadProtectionWriteResult FabricateInvalidPayloadWriteResult(
        PayloadProtectionResult protectionResult,
        PayloadProtectionCompletionContext? completionContext)
    {
        var instance = (PayloadProtectionWriteResult)RuntimeHelpers.GetUninitializedObject(typeof(PayloadProtectionWriteResult));
        SetBackingField(instance, nameof(PayloadProtectionWriteResult.ProtectionResult), protectionResult);
        SetBackingField(instance, nameof(PayloadProtectionWriteResult.CompletionContext), completionContext);
        return instance;
    }

    private static SnapshotProtectionWriteResult FabricateInvalidSnapshotWriteResult(
        SnapshotProtectionResult protectionResult,
        PayloadProtectionCompletionContext? completionContext)
    {
        var instance = (SnapshotProtectionWriteResult)RuntimeHelpers.GetUninitializedObject(typeof(SnapshotProtectionWriteResult));
        SetBackingField(instance, nameof(SnapshotProtectionWriteResult.ProtectionResult), protectionResult);
        SetBackingField(instance, nameof(SnapshotProtectionWriteResult.CompletionContext), completionContext);
        return instance;
    }

    private static void SetBackingField(object instance, string propertyName, object? value)
    {
        FieldInfo field = instance.GetType().GetField(
                $"<{propertyName}>k__BackingField",
                BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Backing field for {propertyName} was not found.");
        field.SetValue(instance, value);
    }

    private static AggregateIdentity Identity() => new("tenant-a", "parties", "party-01");

    private static PayloadProtectionCompletionContext EventCompletion()
        => new(
            Identity(),
            new PayloadProtectionOccurrenceContext(1, PayloadProtectionPayloadKind.Event, "Hexalith.Parties.Contracts.Events.PartyCreated"),
            "01J00000000000000000000001",
            "01J00000000000000000000000",
            1,
            1);

    private static PayloadProtectionCompletionContext SnapshotCompletion()
        => new(
            Identity(),
            new PayloadProtectionOccurrenceContext(7, PayloadProtectionPayloadKind.Snapshot, "hx-snapshot-v1:party-state"),
            "01J00000000000000000000002",
            "01J00000000000000000000000",
            1,
            1);

    private static PayloadProtectionResult LegacyEventResult()
        => new([1, 2, 3], "json");

    private static PayloadProtectionResult V2EventResult()
        => new([1, 2, 3], V2Format, V2Metadata());

    private static SnapshotProtectionResult LegacySnapshotResult()
        => new("plain-snapshot-state", EventStorePayloadProtectionMetadata.Unprotected());

    private static SnapshotProtectionResult V2SnapshotResult()
        => new(
            new ProtectedSnapshotPayloadV2(V2Format, "hx-snapshot-v1:party-state", "SFhQMg"),
            V2Metadata());

    private static EventStorePayloadProtectionMetadata V2Metadata()
        => new(
            PayloadProtectionState.Protected,
            1,
            V2Scheme,
            null,
            "application/json",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["format"] = V2Format,
                ["envelope"] = "pdenc-v2",
            });
}
