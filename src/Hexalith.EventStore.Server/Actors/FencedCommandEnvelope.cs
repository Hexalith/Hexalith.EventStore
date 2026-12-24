using System.Runtime.Serialization;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Internal aggregate request carrying a command and its signed current-fence capability.</summary>
/// <param name="Command">The public command envelope with no opaque idempotency key.</param>
/// <param name="ExecutionContext">The internal signed execution capability.</param>
[DataContract]
[method: JsonConstructor]
public sealed record FencedCommandEnvelope(
    [property: DataMember] CommandEnvelope Command,
    [property: DataMember] IdempotencyExecutionContext ExecutionContext)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FencedCommandEnvelope"/> record with an optional human authority receipt.
    /// </summary>
    /// <param name="Command">The public command envelope with no opaque idempotency key.</param>
    /// <param name="ExecutionContext">The internal signed execution capability.</param>
    /// <param name="HumanAuthorityReceipt">The optional ephemeral signed human authority receipt.</param>
    public FencedCommandEnvelope(
        CommandEnvelope Command,
        IdempotencyExecutionContext ExecutionContext,
        string? HumanAuthorityReceipt)
        : this(Command, ExecutionContext)
        => this.HumanAuthorityReceipt = HumanAuthorityReceipt;

    /// <summary>Restricts unknown-outcome inspection to the actor receipt, with no mutable status repair.</summary>
    [DataMember(EmitDefaultValue = false)]
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    internal bool ReceiptOnly { get; init; }

    /// <summary>Gets the optional ephemeral signed human authority receipt.</summary>
    [DataMember]
    public string? HumanAuthorityReceipt { get; init; }

    /// <summary>
    /// Deconstructs the envelope into its command, execution context, and optional human authority receipt.
    /// </summary>
    /// <param name="Command">The public command envelope with no opaque idempotency key.</param>
    /// <param name="ExecutionContext">The internal signed execution capability.</param>
    /// <param name="HumanAuthorityReceipt">The optional ephemeral signed human authority receipt.</param>
    public void Deconstruct(
        out CommandEnvelope Command,
        out IdempotencyExecutionContext ExecutionContext,
        out string? HumanAuthorityReceipt)
    {
        Command = this.Command;
        ExecutionContext = this.ExecutionContext;
        HumanAuthorityReceipt = this.HumanAuthorityReceipt;
    }
}
