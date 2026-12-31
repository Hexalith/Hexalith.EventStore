
using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.ServiceDefaults.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Commands;
/// <summary>
/// Routes commands to the correct aggregate actor based on canonical identity derivation.
/// SECURITY: Always derive actor ID from AggregateIdentity.ActorId. Never construct actor IDs
/// via manual string concatenation. The chain of custody from CommandEnvelope through
/// AggregateIdentity to actor ID must be unbroken. See FR15, FR28.
/// </summary>
public partial class CommandRouter : ICommandRouter {
    private IActorProxyFactory actorProxyFactory { get; }
    private IOptions<EventStoreActorOptions> actorOptions { get; }
    private ILogger<CommandRouter> logger { get; }
    private IEnumerable<ICoordinatedCommandPolicy>? coordinationPolicies { get; }
    private Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority { get; }

    /// <summary>Creates a catalog-enforced runtime entry point.</summary>
    public CommandRouter(
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority authority,
        IActorProxyFactory actorProxyFactory,
        IOptions<EventStoreActorOptions> actorOptions,
        ILogger<CommandRouter> logger,
        IEnumerable<ICoordinatedCommandPolicy>? coordinationPolicies = null)
        : this(actorProxyFactory, actorOptions, logger, coordinationPolicies, authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
    }

    /// <summary>Explicit friend-only composition seam for existing isolated protocol tests.</summary>
    internal CommandRouter(
        IActorProxyFactory actorProxyFactory,
        IOptions<EventStoreActorOptions> actorOptions,
        ILogger<CommandRouter> logger,
        IEnumerable<ICoordinatedCommandPolicy>? coordinationPolicies = null,
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority = null)
    {
        this.actorProxyFactory = actorProxyFactory;
        this.actorOptions = actorOptions;
        this.logger = logger;
        this.coordinationPolicies = coordinationPolicies;
        this.catalogAuthority = catalogAuthority;

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandRouter"/> class with the default actor type name.
    /// </summary>
    /// <param name="actorProxyFactory">The DAPR actor proxy factory.</param>
    /// <param name="logger">The logger.</param>
    internal CommandRouter(IActorProxyFactory actorProxyFactory, ILogger<CommandRouter> logger)
        : this(actorProxyFactory, Options.Create(new EventStoreActorOptions()), logger) {
    }

    /// <inheritdoc/>
    public async Task<CommandProcessingResult> RouteCommandAsync(
        SubmitCommand command,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(command);
        CurrentBindingGuard.RefuseIfCurrent(command);
        cancellationToken.ThrowIfCancellationRequested();
        DispatchDiagnostics? diagnostics = DispatchDiagnostics.Create(logger, cancellationToken);
        RouteCatalogDispatchLease? catalogLease;
        using (var stage = diagnostics?.Start(DispatchStageName.RouterAcquire))
        {
            catalogLease = catalogAuthority is null ? null : await RouteCatalogAuthority.AcquireOrBorrowScopeAsync(catalogAuthority, cancellationToken).ConfigureAwait(false);
            stage?.Complete();
        }
        var catalogRelease = new RouteCatalogLeaseReleaser(catalogLease);
        try
        {
            if (catalogLease is not null) _ = catalogLease.Snapshot.Resolve("command", command.Tenant, command.Domain, command.CommandType);

            var identity = new AggregateIdentity(command.Tenant, command.Domain, command.AggregateId);
            string actorId = identity.ActorId;
            string causationId = command.MessageId;

            Log.CommandRouting(logger, command.CorrelationId, causationId, command.Tenant, command.Domain, command.AggregateId, command.CommandType, actorId);

            var envelope = command.ToCommandEnvelope();
            string? coordinationActorId = GetCoordinationActorId(envelope);

            try {
                using var stage = diagnostics?.Start(DispatchStageName.ActorRpc, CancellationToken.None);
                if (envelope.Extensions?.ContainsKey(WorkloadRetry.ExtensionKey) == true)
                {
                    if (coordinationActorId is not null || command.HumanAuthorityReceipt is not null
                        || command.IdempotencyKey is not null || command.StatusEnrollment is not null)
                        return new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);

                    var owner = actorProxyFactory.CreateActorProxy<IWorkloadRetryActor>(
                        new ActorId(actorId), actorOptions.Value.AggregateActorTypeName);
                    CommandProcessingResult retry = await RouteCatalogRemoteCall.InvokeAsync(
                        () => owner.RetryWorkloadCommandAsync(envelope)).ConfigureAwait(false);
                    stage?.Complete();
                    return retry;
                }

                if (coordinationActorId is not null) {
                    ICoordinatedCommandActor coordinator = actorProxyFactory.CreateActorProxy<ICoordinatedCommandActor>(
                        new ActorId(coordinationActorId), CoordinatedCommandActor.ActorTypeName);
                    CommandProcessingResult result = command.HumanAuthorityReceipt is null
                        ? await RouteCatalogRemoteCall.InvokeAsync(() => { RestrictedGatewayCounters.Dispatch(identity); return coordinator.ProcessCommandAsync(envelope); }).ConfigureAwait(false)
                        : await RouteCatalogRemoteCall.InvokeAsync(() => { RestrictedGatewayCounters.Dispatch(identity); return coordinator.ProcessAuthorizedCommandAsync(new AuthorizedCommandEnvelope(envelope, command.HumanAuthorityReceipt)); }).ConfigureAwait(false);
                    stage?.Complete();
                    return result;
                }

                IAggregateActor proxy = actorProxyFactory.CreateActorProxy<IAggregateActor>(
                    new ActorId(actorId),
                    actorOptions.Value.AggregateActorTypeName);

                CommandProcessingResult processingResult = command.HumanAuthorityReceipt is null
                    ? await RouteCatalogRemoteCall.InvokeAsync(() => { RestrictedGatewayCounters.Dispatch(identity); return proxy.ProcessCommandAsync(envelope); }).ConfigureAwait(false)
                    : await RouteCatalogRemoteCall.InvokeAsync(() => { RestrictedGatewayCounters.Dispatch(identity); return proxy.ProcessAuthorizedCommandAsync(new AuthorizedCommandEnvelope(envelope, command.HumanAuthorityReceipt)); }).ConfigureAwait(false);
                stage?.Complete();
                return processingResult;
            }
            catch (Exception ex) {
                Log.ActorInvocationFailed(logger, ex, command.CorrelationId, causationId, command.Tenant, command.Domain, command.AggregateId, command.CommandType, actorId);
                throw;
            }
        }
        finally
        {
            using var stage = diagnostics?.Start(DispatchStageName.RouterRelease, CancellationToken.None);
            await catalogRelease.DisposeAsync().ConfigureAwait(false);
            stage?.Complete();
        }
    }

    /// <inheritdoc/>
    public async Task<CommandProcessingResult> RouteFencedCommandAsync(
        SubmitCommand command,
        IdempotencyExecutionContext executionContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        CurrentBindingGuard.RefuseIfCurrent(command);
        ArgumentNullException.ThrowIfNull(executionContext);
        cancellationToken.ThrowIfCancellationRequested();
        DispatchDiagnostics? diagnostics = DispatchDiagnostics.Create(logger, cancellationToken);
        RouteCatalogDispatchLease? catalogLease;
        using (var stage = diagnostics?.Start(DispatchStageName.RouterAcquire))
        {
            catalogLease = catalogAuthority is null ? null : await RouteCatalogAuthority.AcquireOrBorrowScopeAsync(catalogAuthority, cancellationToken).ConfigureAwait(false);
            stage?.Complete();
        }
        var catalogRelease = new RouteCatalogLeaseReleaser(catalogLease);
        try
        {
            if (catalogLease is not null) _ = catalogLease.Snapshot.Resolve("command", command.Tenant, command.Domain, command.CommandType);
            if (executionContext.FencingToken <= 0
                || !string.Equals(executionContext.MessageId, command.MessageId, StringComparison.Ordinal)
                || !string.Equals(executionContext.CorrelationId, command.CorrelationId, StringComparison.Ordinal)
                || !string.Equals(executionContext.Tenant, command.Tenant, StringComparison.Ordinal)
                || !string.Equals(executionContext.Domain, command.Domain, StringComparison.Ordinal)
                || !string.Equals(executionContext.AggregateId, command.AggregateId, StringComparison.Ordinal)
                || !string.Equals(executionContext.CommandType, command.CommandType, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The idempotency execution fence is missing, stale, or invalid.");
            }

            var identity = new AggregateIdentity(command.Tenant, command.Domain, command.AggregateId);
            string actorId = identity.ActorId;
            Log.CommandRouting(
                logger,
                "protected",
                "protected",
                command.Tenant,
                command.Domain,
                command.AggregateId,
                command.CommandType,
                actorId);
            var request = new FencedCommandEnvelope(command.ToCommandEnvelope(), executionContext, command.HumanAuthorityReceipt);
            string? coordinationActorId = GetCoordinationActorId(request.Command);
            try
            {
                using var rpcStage = diagnostics?.Start(DispatchStageName.FencedActorRpc, CancellationToken.None);
                if (coordinationActorId is not null)
                {
                    ICoordinatedCommandActor coordinator = actorProxyFactory.CreateActorProxy<ICoordinatedCommandActor>(
                        new ActorId(coordinationActorId), CoordinatedCommandActor.ActorTypeName);
                    CommandProcessingResult result = await RouteCatalogRemoteCall.InvokeAsync(() => { RestrictedGatewayCounters.Dispatch(identity); return coordinator.ProcessFencedCommandAsync(request); }).ConfigureAwait(false);
                    rpcStage?.Complete();
                    return result;
                }

                IAggregateActor proxy = actorProxyFactory.CreateActorProxy<IAggregateActor>(
                    new ActorId(actorId),
                    actorOptions.Value.AggregateActorTypeName);
                CommandProcessingResult processingResult = await RouteCatalogRemoteCall.InvokeAsync(() => { RestrictedGatewayCounters.Dispatch(identity); return proxy.ProcessFencedCommandAsync(request); }).ConfigureAwait(false);
                rpcStage?.Complete();
                return processingResult;
            }
            catch (Exception)
            {
                Log.ProtectedActorInvocationFailed(
                    logger,
                    command.Tenant,
                    command.Domain,
                    command.AggregateId,
                    command.CommandType,
                    actorId);
                throw;
            }
        }
        finally
        {
            using var stage = diagnostics?.Start(DispatchStageName.RouterRelease, CancellationToken.None);
            await catalogRelease.DisposeAsync().ConfigureAwait(false);
            stage?.Complete();
        }
    }

    /// <inheritdoc/>
    public async Task<IdempotencyCheckResult> ReconcileFencedCommandAsync(
        SubmitCommand command,
        IdempotencyExecutionContext executionContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        CurrentBindingGuard.RefuseIfCurrent(command);
        ArgumentNullException.ThrowIfNull(executionContext);
        cancellationToken.ThrowIfCancellationRequested();
        DispatchDiagnostics? diagnostics = DispatchDiagnostics.Create(logger, cancellationToken);
        RouteCatalogDispatchLease? catalogLease;
        using (var stage = diagnostics?.Start(DispatchStageName.RouterAcquire))
        {
            catalogLease = catalogAuthority is null ? null : await RouteCatalogAuthority.AcquireOrBorrowScopeAsync(catalogAuthority, cancellationToken).ConfigureAwait(false);
            stage?.Complete();
        }
        var catalogRelease = new RouteCatalogLeaseReleaser(catalogLease);
        try
        {
            if (catalogLease is not null) _ = catalogLease.Snapshot.Resolve("command", command.Tenant, command.Domain, command.CommandType);
            if (executionContext.FencingToken <= 0
                || !string.Equals(executionContext.MessageId, command.MessageId, StringComparison.Ordinal)
                || !string.Equals(executionContext.CorrelationId, command.CorrelationId, StringComparison.Ordinal)
                || !string.Equals(executionContext.Tenant, command.Tenant, StringComparison.Ordinal)
                || !string.Equals(executionContext.Domain, command.Domain, StringComparison.Ordinal)
                || !string.Equals(executionContext.AggregateId, command.AggregateId, StringComparison.Ordinal)
                || !string.Equals(executionContext.CommandType, command.CommandType, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The idempotency execution fence is missing, stale, or invalid.");
            }

            var identity = new AggregateIdentity(command.Tenant, command.Domain, command.AggregateId);
            IAggregateActor proxy = actorProxyFactory.CreateActorProxy<IAggregateActor>(
                new ActorId(identity.ActorId),
                actorOptions.Value.AggregateActorTypeName);
            var request = new FencedCommandEnvelope(command.ToCommandEnvelope(), executionContext)
            {
                ReceiptOnly = command.StatusEnrollment is not null,
            };
            using var rpcStage = diagnostics?.Start(DispatchStageName.ReconciliationRpc, CancellationToken.None);
            IdempotencyCheckResult result = await RouteCatalogRemoteCall.InvokeAsync(() => proxy.ReconcileFencedCommandAsync(request)).ConfigureAwait(false);
            rpcStage?.Complete();
            return result;
        }
        finally
        {
            using var stage = diagnostics?.Start(DispatchStageName.RouterRelease, CancellationToken.None);
            await catalogRelease.DisposeAsync().ConfigureAwait(false);
            stage?.Complete();
        }
    }

    private string? GetCoordinationActorId(CommandEnvelope command)
    {
        ICoordinatedCommandPolicy[] claiming = [.. (coordinationPolicies ?? [])
            .Where(policy => policy.Claims(command.Domain, command.CommandType)).Take(2)];
        if (claiming.Length == 0)
        {
            return null;
        }

        if (claiming.Length != 1)
        {
            throw new InvalidOperationException("Multiple policies claim one coordinated command.");
        }

        return claiming[0].GetScope(command).Source.ActorId;
    }

    private static partial class Log {
        [LoggerMessage(
            EventId = 1102,
            Level = LogLevel.Error,
            Message = "Protected actor invocation failed: CorrelationId=protected, CausationId=protected, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, ActorId={ActorId}, Stage=ActorInvocationFailed")]
        public static partial void ProtectedActorInvocationFailed(
            ILogger logger,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            string actorId);

        [LoggerMessage(
            EventId = 1100,
            Level = LogLevel.Debug,
            Message = "Routing command to actor: CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, ActorId={ActorId}, Stage=CommandRouting")]
        public static partial void CommandRouting(
            ILogger logger,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            string actorId);

        [LoggerMessage(
            EventId = 1101,
            Level = LogLevel.Error,
            Message = "Actor invocation failed: CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, ActorId={ActorId}, Stage=ActorInvocationFailed")]
        public static partial void ActorInvocationFailed(
            ILogger logger,
            Exception ex,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            string actorId);
    }
}
