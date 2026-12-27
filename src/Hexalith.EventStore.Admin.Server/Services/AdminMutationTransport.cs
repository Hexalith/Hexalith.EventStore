namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>Marks side-effecting calls for ServiceDefaults.PreserveGovernedSingleAttempt.</summary>
internal static class AdminMutationTransport {
    // Match the internal GovernedCommandRequest option used by the shared HTTP resilience pipeline.
    internal static readonly HttpRequestOptionsKey<bool> SingleAttempt = new("Hexalith.EventStore.GovernedCommand.SingleAttempt");
}
