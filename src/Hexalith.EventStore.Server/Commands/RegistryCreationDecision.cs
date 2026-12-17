namespace Hexalith.EventStore.Server.Commands;

/// <summary>Result of the SDK's pre-invocation Registry evidence check.</summary>
internal enum RegistryCreationDecision
{
    /// <summary>The command is bound to the committed current creation authorization.</summary>
    Authorized,

    /// <summary>The command lacks current authority.</summary>
    Denied,

    /// <summary>The Registry could not supply readable committed evidence.</summary>
    Unavailable,
}
