using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>Rechecks a gateway admission against live membership immediately before the actor commits.</summary>
public interface IRunTenantAdmission
{
    /// <summary>Returns false if this exact run, command or initiating grant is no longer authorized.</summary>
    bool IsCurrent(CommandEnvelope command);
}
