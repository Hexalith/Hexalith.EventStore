using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Pipeline;

/// <summary>Refuses gateway commands before execution, including when a host replaces the command handler.</summary>
internal sealed class OwnerCommandRefusalBehavior(IOptionsMonitor<OwnerCommandRefusalOptions> options, GovernedCommandDomains? governedDomains = null)
    : IPipelineBehavior<SubmitCommand, SubmitCommandResult>
{
    /// <inheritdoc />
    public async Task<SubmitCommandResult> Handle(
        SubmitCommand request,
        RequestHandlerDelegate<SubmitCommandResult> next,
        CancellationToken cancellationToken)
    {
        CurrentBindingGuard.RefuseIfCurrent(request);
        if (governedDomains?.Contains(request.Domain) == true)
            throw new OwnerCommandRefusedException("governed_command_required", request.CorrelationId);
        if (!options.CurrentValue.Domains.TryGetValue(request.Domain, out string? code))
            return await next(cancellationToken).ConfigureAwait(false);

        // Use the generation already held by the gateway eligibility behavior.
        // No new catalog lease, protected-key admission, or dispatch is needed.
        cancellationToken.ThrowIfCancellationRequested();
        var snapshot = RouteCatalogRemoteCall.Current.LastOrDefault()?.Snapshot
            ?? throw new RouteCatalogUnavailableException("The owner command refusal requires a committed route catalog.");
        var selected = snapshot.Resolve("command", request.Tenant, request.Domain, request.CommandType);
        _ = snapshot.Admission(selected.Declaration);
        throw new OwnerCommandRefusedException(code, request.CorrelationId);
    }
}
