namespace Hexalith.EventStore.Server.Commands;

/// <summary>Indicates that the EventStore owner refused a command before admitting execution.</summary>
public sealed class OwnerCommandRefusedException : InvalidOperationException
{
    /// <summary>Creates a refusal with only the configured code and the current request correlation.</summary>
    internal OwnerCommandRefusedException(string code, string correlationId)
        : base("This command is unavailable in the current configuration.")
    {
        Code = code;
        CorrelationId = correlationId;
    }

    /// <summary>Gets the configured public refusal code.</summary>
    public string Code { get; }

    /// <summary>Gets the correlation identifier of the refused attempt.</summary>
    public string CorrelationId { get; }
}
