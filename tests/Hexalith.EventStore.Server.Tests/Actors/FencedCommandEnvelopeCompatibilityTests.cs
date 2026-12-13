using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Linq;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Regression tests verifying that <see cref="FencedCommandEnvelope"/> preserves the original
/// two-argument positional constructor and two-output <c>Deconstruct</c> signature alongside the
/// three-argument receipt overloads, record equality, <see cref="DataContractSerializer"/>, and
/// <see cref="JsonSerializer"/> behavior.
/// </summary>
public sealed class FencedCommandEnvelopeCompatibilityTests
{
    /// <summary>
    /// Verifies that the exact original two-argument public CLR constructor signature exists,
    /// has no optional third parameter, carries <see cref="JsonConstructorAttribute"/>, and
    /// initializes <see cref="FencedCommandEnvelope.HumanAuthorityReceipt"/> to <see langword="null"/>.
    /// </summary>
    [Fact]
    public void OriginalTwoArgumentClrConstructorExistsAndIsInvocable()
    {
        ConstructorInfo? constructor = typeof(FencedCommandEnvelope).GetConstructor(
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            [typeof(CommandEnvelope), typeof(IdempotencyExecutionContext)],
            modifiers: null);

        constructor.ShouldNotBeNull();
        constructor.IsPublic.ShouldBeTrue();
        constructor.GetCustomAttribute<JsonConstructorAttribute>().ShouldNotBeNull();

        ParameterInfo[] parameters = constructor.GetParameters();
        parameters.Length.ShouldBe(2);
        parameters[0].Name.ShouldBe("Command");
        parameters[0].HasDefaultValue.ShouldBeFalse();
        parameters[1].Name.ShouldBe("ExecutionContext");
        parameters[1].HasDefaultValue.ShouldBeFalse();

        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);

        object instance = constructor.Invoke([command, executionContext]);
        FencedCommandEnvelope envelope = instance.ShouldBeOfType<FencedCommandEnvelope>();
        envelope.Command.ShouldBeSameAs(command);
        envelope.ExecutionContext.ShouldBeSameAs(executionContext);
        envelope.HumanAuthorityReceipt.ShouldBeNull();
    }

    /// <summary>
    /// Verifies that the exact three-argument public CLR constructor signature exists without
    /// replacing the two-argument constructor and populates <see cref="FencedCommandEnvelope.HumanAuthorityReceipt"/>.
    /// </summary>
    [Fact]
    public void ThreeArgumentClrConstructorExistsAndIsInvocable()
    {
        ConstructorInfo? constructor = typeof(FencedCommandEnvelope).GetConstructor(
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            [typeof(CommandEnvelope), typeof(IdempotencyExecutionContext), typeof(string)],
            modifiers: null);

        constructor.ShouldNotBeNull();
        constructor.IsPublic.ShouldBeTrue();

        ParameterInfo[] parameters = constructor.GetParameters();
        parameters.Length.ShouldBe(3);
        parameters[0].Name.ShouldBe("Command");
        parameters[0].HasDefaultValue.ShouldBeFalse();
        parameters[1].Name.ShouldBe("ExecutionContext");
        parameters[1].HasDefaultValue.ShouldBeFalse();
        parameters[2].Name.ShouldBe("HumanAuthorityReceipt");
        parameters[2].HasDefaultValue.ShouldBeFalse();

        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);

        object withReceiptInstance = constructor.Invoke([command, executionContext, "signed-receipt-token"]);
        FencedCommandEnvelope withReceipt = withReceiptInstance.ShouldBeOfType<FencedCommandEnvelope>();
        withReceipt.Command.ShouldBeSameAs(command);
        withReceipt.ExecutionContext.ShouldBeSameAs(executionContext);
        withReceipt.HumanAuthorityReceipt.ShouldBe("signed-receipt-token");

        object nullReceiptInstance = constructor.Invoke([command, executionContext, null]);
        FencedCommandEnvelope nullReceipt = nullReceiptInstance.ShouldBeOfType<FencedCommandEnvelope>();
        nullReceipt.Command.ShouldBeSameAs(command);
        nullReceipt.ExecutionContext.ShouldBeSameAs(executionContext);
        nullReceipt.HumanAuthorityReceipt.ShouldBeNull();
    }

    /// <summary>
    /// Verifies that both the original two-output and the three-output <c>Deconstruct</c> CLR methods
    /// exist and return the expected property values when invoked via reflection.
    /// </summary>
    [Fact]
    public void TwoOutputAndThreeOutputDeconstructClrMethodsExistAndAreInvocable()
    {
        MethodInfo? twoOut = typeof(FencedCommandEnvelope).GetMethod(
            "Deconstruct",
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            [typeof(CommandEnvelope).MakeByRefType(), typeof(IdempotencyExecutionContext).MakeByRefType()],
            modifiers: null);

        twoOut.ShouldNotBeNull();
        twoOut.IsPublic.ShouldBeTrue();
        ParameterInfo[] twoOutParameters = twoOut.GetParameters();
        twoOutParameters.Length.ShouldBe(2);
        twoOutParameters[0].IsOut.ShouldBeTrue();
        twoOutParameters[0].Name.ShouldBe("Command");
        twoOutParameters[1].IsOut.ShouldBeTrue();
        twoOutParameters[1].Name.ShouldBe("ExecutionContext");

        MethodInfo? threeOut = typeof(FencedCommandEnvelope).GetMethod(
            "Deconstruct",
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            [
                typeof(CommandEnvelope).MakeByRefType(),
                typeof(IdempotencyExecutionContext).MakeByRefType(),
                typeof(string).MakeByRefType(),
            ],
            modifiers: null);

        threeOut.ShouldNotBeNull();
        threeOut.IsPublic.ShouldBeTrue();
        ParameterInfo[] threeOutParameters = threeOut.GetParameters();
        threeOutParameters.Length.ShouldBe(3);
        threeOutParameters[0].IsOut.ShouldBeTrue();
        threeOutParameters[0].Name.ShouldBe("Command");
        threeOutParameters[1].IsOut.ShouldBeTrue();
        threeOutParameters[1].Name.ShouldBe("ExecutionContext");
        threeOutParameters[2].IsOut.ShouldBeTrue();
        threeOutParameters[2].Name.ShouldBe("HumanAuthorityReceipt");

        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);
        var envelope = new FencedCommandEnvelope(command, executionContext, "signed-receipt-token");

        object?[] twoArgs = [null, null];
        _ = twoOut.Invoke(envelope, twoArgs);
        twoArgs[0].ShouldBeSameAs(command);
        twoArgs[1].ShouldBeSameAs(executionContext);

        object?[] threeArgs = [null, null, null];
        _ = threeOut.Invoke(envelope, threeArgs);
        threeArgs[0].ShouldBeSameAs(command);
        threeArgs[1].ShouldBeSameAs(executionContext);
        threeArgs[2].ShouldBe("signed-receipt-token");
    }

    /// <summary>
    /// Verifies that positional, named, initializer, deconstruction, and <c>with</c> source expressions
    /// compile unambiguously and preserve expected values.
    /// </summary>
    [Fact]
    public void SourceConstructionDeconstructionAndWithExpressionsWorkCleanly()
    {
        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);

        // 2-arg positional and named
        var twoPositional = new FencedCommandEnvelope(command, executionContext);
        twoPositional.Command.ShouldBeSameAs(command);
        twoPositional.ExecutionContext.ShouldBeSameAs(executionContext);
        twoPositional.HumanAuthorityReceipt.ShouldBeNull();

        var twoNamed = new FencedCommandEnvelope(Command: command, ExecutionContext: executionContext);
        twoNamed.ShouldBe(twoPositional);

        // 3-arg positional (null and non-null), named, mixed, and initializer
        var threeNull = new FencedCommandEnvelope(command, executionContext, null);
        threeNull.HumanAuthorityReceipt.ShouldBeNull();

        var threePositional = new FencedCommandEnvelope(command, executionContext, "receipt-a");
        threePositional.HumanAuthorityReceipt.ShouldBe("receipt-a");

        var threeNamed = new FencedCommandEnvelope(
            Command: command,
            ExecutionContext: executionContext,
            HumanAuthorityReceipt: "receipt-a");
        threeNamed.ShouldBe(threePositional);

        var threeMixed = new FencedCommandEnvelope(command, executionContext, HumanAuthorityReceipt: "receipt-a");
        threeMixed.ShouldBe(threePositional);

        var withInitializer = new FencedCommandEnvelope(command, executionContext)
        {
            HumanAuthorityReceipt = "receipt-a",
        };
        withInitializer.ShouldBe(threePositional);

        // 2-out deconstruction works on both 2-arg and 3-arg constructed instances
        (CommandEnvelope c2FromTwo, IdempotencyExecutionContext e2FromTwo) = twoPositional;
        c2FromTwo.ShouldBeSameAs(command);
        e2FromTwo.ShouldBeSameAs(executionContext);

        (CommandEnvelope c2FromThree, IdempotencyExecutionContext e2FromThree) = threePositional;
        c2FromThree.ShouldBeSameAs(command);
        e2FromThree.ShouldBeSameAs(executionContext);

        // 3-out deconstruction works on both null and non-null receipt instances
        (CommandEnvelope c3Null, IdempotencyExecutionContext e3Null, string? r3Null) = twoPositional;
        c3Null.ShouldBeSameAs(command);
        e3Null.ShouldBeSameAs(executionContext);
        r3Null.ShouldBeNull();

        (CommandEnvelope c3Receipt, IdempotencyExecutionContext e3Receipt, string? r3Receipt) = threePositional;
        c3Receipt.ShouldBeSameAs(command);
        e3Receipt.ShouldBeSameAs(executionContext);
        r3Receipt.ShouldBe("receipt-a");

        // with expressions update and preserve HumanAuthorityReceipt
        FencedCommandEnvelope addedReceipt = twoPositional with { HumanAuthorityReceipt = "receipt-b" };
        addedReceipt.Command.ShouldBeSameAs(command);
        addedReceipt.ExecutionContext.ShouldBeSameAs(executionContext);
        addedReceipt.HumanAuthorityReceipt.ShouldBe("receipt-b");

        CommandEnvelope otherCommand = command with { MessageId = "01J00000000000000000000002" };
        FencedCommandEnvelope preservedReceipt = addedReceipt with { Command = otherCommand };
        preservedReceipt.Command.ShouldBeSameAs(otherCommand);
        preservedReceipt.ExecutionContext.ShouldBeSameAs(executionContext);
        preservedReceipt.HumanAuthorityReceipt.ShouldBe("receipt-b");

        FencedCommandEnvelope clearedReceipt = addedReceipt with { HumanAuthorityReceipt = null };
        clearedReceipt.HumanAuthorityReceipt.ShouldBeNull();
        clearedReceipt.ShouldBe(twoPositional);
    }

    /// <summary>
    /// Verifies that synthesized record value equality and <see cref="object.GetHashCode"/> include
    /// <see cref="FencedCommandEnvelope.HumanAuthorityReceipt"/>.
    /// </summary>
    [Fact]
    public void RecordEqualityAndHashCodeIncludeHumanAuthorityReceipt()
    {
        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);

        var twoArg = new FencedCommandEnvelope(command, executionContext);
        var threeArgNull = new FencedCommandEnvelope(command, executionContext, null);
        var receiptA1 = new FencedCommandEnvelope(command, executionContext, "receipt-a");
        var receiptA2 = new FencedCommandEnvelope(command, executionContext, "receipt-a");
        var receiptB = new FencedCommandEnvelope(command, executionContext, "receipt-b");

        (twoArg == threeArgNull).ShouldBeTrue();
        twoArg.Equals(threeArgNull).ShouldBeTrue();
        twoArg.GetHashCode().ShouldBe(threeArgNull.GetHashCode());

        (receiptA1 == receiptA2).ShouldBeTrue();
        receiptA1.Equals(receiptA2).ShouldBeTrue();
        receiptA1.GetHashCode().ShouldBe(receiptA2.GetHashCode());

        (twoArg != receiptA1).ShouldBeTrue();
        twoArg.Equals(receiptA1).ShouldBeFalse();

        (receiptA1 != receiptB).ShouldBeTrue();
        receiptA1.Equals(receiptB).ShouldBeFalse();
    }

    /// <summary>
    /// Verifies <see cref="DataContractSerializer"/> round-trips null receipts, non-null receipts,
    /// and legacy two-member XML payloads omitting <c>HumanAuthorityReceipt</c>.
    /// </summary>
    [Fact]
    public void DataContractSerializerRoundTripsNullNonNullAndLegacyTwoMemberPayloads()
    {
        typeof(FencedCommandEnvelope).GetCustomAttribute<DataContractAttribute>().ShouldNotBeNull();
        typeof(FencedCommandEnvelope).GetProperty(nameof(FencedCommandEnvelope.Command))!
            .GetCustomAttribute<DataMemberAttribute>().ShouldNotBeNull();
        typeof(FencedCommandEnvelope).GetProperty(nameof(FencedCommandEnvelope.ExecutionContext))!
            .GetCustomAttribute<DataMemberAttribute>().ShouldNotBeNull();
        typeof(FencedCommandEnvelope).GetProperty(nameof(FencedCommandEnvelope.HumanAuthorityReceipt))!
            .GetCustomAttribute<DataMemberAttribute>().ShouldNotBeNull();

        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);
        var serializer = new DataContractSerializer(typeof(FencedCommandEnvelope));

        // 1. Null receipt round-trip
        var nullReceiptEnvelope = new FencedCommandEnvelope(command, executionContext);
        string nullReceiptXml = SerializeDataContract(serializer, nullReceiptEnvelope);
        FencedCommandEnvelope deserializedNull = DeserializeDataContract(serializer, nullReceiptXml);
        AssertEnvelopeEquivalent(deserializedNull, command, executionContext, expectedReceipt: null);

        // 2. Non-null receipt round-trip
        var withReceiptEnvelope = new FencedCommandEnvelope(command, executionContext, "signed-receipt-dc");
        string withReceiptXml = SerializeDataContract(serializer, withReceiptEnvelope);
        FencedCommandEnvelope deserializedWithReceipt = DeserializeDataContract(serializer, withReceiptXml);
        AssertEnvelopeEquivalent(deserializedWithReceipt, command, executionContext, expectedReceipt: "signed-receipt-dc");

        // 3. Legacy 2-member XML payload (HumanAuthorityReceipt element removed completely)
        XDocument legacyDocument = XDocument.Parse(withReceiptXml);
        XElement root = legacyDocument.Root.ShouldNotBeNull();
        XElement? receiptElement = root.Elements().SingleOrDefault(e => e.Name.LocalName == "HumanAuthorityReceipt");
        receiptElement.ShouldNotBeNull();
        receiptElement.Remove();

        string legacyXml = legacyDocument.ToString(SaveOptions.DisableFormatting);
        legacyXml.ShouldNotContain("HumanAuthorityReceipt");

        FencedCommandEnvelope deserializedLegacy = DeserializeDataContract(serializer, legacyXml);
        AssertEnvelopeEquivalent(deserializedLegacy, command, executionContext, expectedReceipt: null);
    }

    /// <summary>
    /// Verifies <see cref="JsonSerializer"/> round-trips null receipts, non-null receipts, and
    /// legacy two-field JSON payloads under default, web, and strict required-constructor-parameter options.
    /// </summary>
    [Fact]
    public void SystemTextJsonRoundTripsNullNonNullAndLegacyTwoFieldPayloads()
    {
        CommandEnvelope command = CreateCommand();
        IdempotencyExecutionContext executionContext = CreateExecutionContext(command);

        JsonSerializerOptions[] optionSets =
        [
            new JsonSerializerOptions(),
            new JsonSerializerOptions(JsonSerializerDefaults.Web),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                RespectRequiredConstructorParameters = true,
            },
        ];

        foreach (JsonSerializerOptions options in optionSets)
        {
            // 1. Null receipt round-trip
            var nullReceiptEnvelope = new FencedCommandEnvelope(command, executionContext);
            string nullJson = JsonSerializer.Serialize(nullReceiptEnvelope, options);
            FencedCommandEnvelope? deserializedNull = JsonSerializer.Deserialize<FencedCommandEnvelope>(nullJson, options);
            deserializedNull.ShouldNotBeNull();
            AssertEnvelopeEquivalent(deserializedNull, command, executionContext, expectedReceipt: null);

            // 2. Non-null receipt round-trip
            var withReceiptEnvelope = new FencedCommandEnvelope(command, executionContext, "signed-receipt-json");
            string withReceiptJson = JsonSerializer.Serialize(withReceiptEnvelope, options);
            FencedCommandEnvelope? deserializedWithReceipt = JsonSerializer.Deserialize<FencedCommandEnvelope>(withReceiptJson, options);
            deserializedWithReceipt.ShouldNotBeNull();
            AssertEnvelopeEquivalent(deserializedWithReceipt, command, executionContext, expectedReceipt: "signed-receipt-json");

            // 3. Legacy 2-field JSON payload (omits HumanAuthorityReceipt / humanAuthorityReceipt)
            string legacyJson = JsonSerializer.Serialize(
                new { Command = command, ExecutionContext = executionContext },
                options);
            legacyJson.ShouldNotContain("HumanAuthorityReceipt", Case.Insensitive);

            FencedCommandEnvelope? deserializedLegacy = JsonSerializer.Deserialize<FencedCommandEnvelope>(legacyJson, options);
            deserializedLegacy.ShouldNotBeNull();
            AssertEnvelopeEquivalent(deserializedLegacy, command, executionContext, expectedReceipt: null);
        }
    }

    private static CommandEnvelope CreateCommand()
        => new(
            MessageId: "01J00000000000000000000001",
            TenantId: "tenant-a",
            Domain: "orders",
            AggregateId: "order-1",
            CommandType: "CreateOrder",
            Payload: Encoding.UTF8.GetBytes("{\"amount\":42}"),
            CorrelationId: "01J00000000000000000000099",
            CausationId: "01J00000000000000000000098",
            UserId: "user-1",
            Extensions: new Dictionary<string, string> { ["trace"] = "v1" });

    private static IdempotencyExecutionContext CreateExecutionContext(CommandEnvelope command)
        => new(
            SchemaVersion: IdempotencyExecutionContext.CurrentSchemaVersion,
            AdmissionActorId: "admission-1",
            FencingToken: 7L,
            DigestKeyVersion: "key-v1",
            MessageId: command.MessageId,
            CorrelationId: command.CorrelationId,
            Tenant: command.TenantId,
            Domain: command.Domain,
            AggregateId: command.AggregateId,
            CommandType: command.CommandType,
            Proof: "proof-abc");

    private static string SerializeDataContract(DataContractSerializer serializer, FencedCommandEnvelope envelope)
    {
        using var buffer = new MemoryStream();
        serializer.WriteObject(buffer, envelope);
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static FencedCommandEnvelope DeserializeDataContract(DataContractSerializer serializer, string xml)
    {
        using var buffer = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        using var reader = XmlDictionaryReader.CreateTextReader(buffer, XmlDictionaryReaderQuotas.Max);
        object? result = serializer.ReadObject(reader);
        return result.ShouldBeOfType<FencedCommandEnvelope>();
    }

    private static void AssertEnvelopeEquivalent(
        FencedCommandEnvelope actual,
        CommandEnvelope expectedCommand,
        IdempotencyExecutionContext expectedExecutionContext,
        string? expectedReceipt)
    {
        actual.Command.MessageId.ShouldBe(expectedCommand.MessageId);
        actual.Command.TenantId.ShouldBe(expectedCommand.TenantId);
        actual.Command.Domain.ShouldBe(expectedCommand.Domain);
        actual.Command.AggregateId.ShouldBe(expectedCommand.AggregateId);
        actual.Command.CommandType.ShouldBe(expectedCommand.CommandType);
        actual.Command.Payload.ShouldBe(expectedCommand.Payload);
        actual.Command.CorrelationId.ShouldBe(expectedCommand.CorrelationId);
        actual.Command.CausationId.ShouldBe(expectedCommand.CausationId);
        actual.Command.UserId.ShouldBe(expectedCommand.UserId);
        actual.Command.Extensions.ShouldBe(expectedCommand.Extensions);
        actual.ExecutionContext.ShouldBe(expectedExecutionContext);
        actual.HumanAuthorityReceipt.ShouldBe(expectedReceipt);
    }
}
