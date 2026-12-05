using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Client.Conventions;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Projections;

/// <summary>
/// In-process DAPR implementation of <see cref="IProjectionChangeNotifier"/>.
/// Calls <see cref="IETagActor.RegenerateAsync"/> via actor proxy and then broadcasts through SignalR.
/// Dapr projection notification pub/sub is retired.
/// Used by <c>EventStoreProjection</c> auto-notify within the EventStore server process.
/// </summary>
public partial class DaprProjectionChangeNotifier : IProjectionChangeNotifier
{
    private const int MaxGroupScopeLength = 64;
    private readonly IActorProxyFactory _actorProxyFactory;
    private readonly IProjectionChangedBroadcaster _broadcaster;
    private readonly IOptions<ProjectionChangeNotifierOptions> _options;
    private readonly ILogger<DaprProjectionChangeNotifier> _logger;

    /// <summary>Initializes the Direct projection change notifier.</summary>
    /// <param name="daprClient">The former pub/sub publisher, retained for compatibility.</param>
    /// <param name="actorProxyFactory">The Dapr actor proxy factory.</param>
    /// <param name="broadcaster">The SignalR broadcaster.</param>
    /// <param name="options">The notifier options.</param>
    /// <param name="logger">The notifier logger.</param>
    /// <param name="provenanceIssuer">The former notification issuer, retained for compatibility.</param>
    public DaprProjectionChangeNotifier(
        DaprClient daprClient,
        IActorProxyFactory actorProxyFactory,
        IProjectionChangedBroadcaster broadcaster,
        IOptions<ProjectionChangeNotifierOptions> options,
        ILogger<DaprProjectionChangeNotifier> logger,
        IWorkloadAssertionIssuer? provenanceIssuer = null)
    {
        _ = daprClient;
        _ = provenanceIssuer;
        _actorProxyFactory = actorProxyFactory;
        _broadcaster = broadcaster;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task NotifyProjectionChangedAsync(
        string projectionType,
        string tenantId,
        string? entityId = null,
        CancellationToken cancellationToken = default) {
        _ = RequireDirectTransport(_options.Value);
        NamingConventionEngine.ValidateKebabCase(projectionType, nameof(projectionType));
        string canonicalTenant = CanonicalizeTenant(tenantId, nameof(tenantId));

        Log.NotificationReceived(_logger, projectionType, canonicalTenant, entityId, nameof(ProjectionChangeTransport.Direct));

        string actorId = $"{projectionType}:{canonicalTenant}";

        IETagActor proxy = _actorProxyFactory.CreateActorProxy<IETagActor>(
            new ActorId(actorId),
            ETagActor.ETagActorTypeName);

        _ = await RouteCatalogRemoteCall.InvokeAsync(() => proxy.RegenerateAsync(), cancellationToken).ConfigureAwait(false);

        // Broadcast to SignalR clients (fail-open — ADR-18.5a)
        try {
            await _broadcaster.BroadcastChangedAsync(projectionType, canonicalTenant, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) {
            Log.BroadcastFailed(_logger, projectionType, canonicalTenant, ex.GetType().Name);
        }
    }

    /// <inheritdoc/>
    public async Task NotifyProjectionChangedAsync(
        ProjectionChangedDetail detail,
        CancellationToken cancellationToken = default) {
        ProjectionChangeNotifierOptions currentOptions = RequireDirectTransport(_options.Value);
        ArgumentNullException.ThrowIfNull(detail);
        NamingConventionEngine.ValidateKebabCase(detail.ProjectionType, nameof(detail.ProjectionType));
        string canonicalTenant = CanonicalizeTenant(detail.TenantId, nameof(detail));

        string? groupScope = string.IsNullOrWhiteSpace(detail.GroupScope) ? null : detail.GroupScope;
        if (groupScope is not null && groupScope.Contains(':', StringComparison.Ordinal)) {
            throw new ArgumentException("Group scope must not contain colons.", nameof(detail));
        }

        if (groupScope is not null && groupScope.Length > MaxGroupScopeLength) {
            throw new ArgumentException($"Group scope must not exceed {MaxGroupScopeLength} characters.", nameof(detail));
        }

        (IReadOnlyDictionary<string, string> metadata, bool clipped, int originalCount) =
            BoundMetadata(detail.Metadata, currentOptions);
        ProjectionChangedDetail normalizedDetail = detail with {
            TenantId = canonicalTenant,
            GroupScope = groupScope,
            Metadata = metadata,
        };

        if (clipped) {
            Log.DetailMetadataClipped(
                _logger,
                detail.ProjectionType,
                canonicalTenant,
                groupScope,
                originalCount,
                metadata.Count);
        }

        Log.DetailNotificationReceived(
            _logger,
            detail.ProjectionType,
            canonicalTenant,
            groupScope,
            normalizedDetail.Metadata.Count,
            nameof(ProjectionChangeTransport.Direct));

        string actorId = $"{detail.ProjectionType}:{canonicalTenant}";

        IETagActor proxy = _actorProxyFactory.CreateActorProxy<IETagActor>(
            new ActorId(actorId),
            ETagActor.ETagActorTypeName);

        _ = await RouteCatalogRemoteCall.InvokeAsync(() => proxy.RegenerateAsync(), cancellationToken).ConfigureAwait(false);

        // Broadcast to SignalR clients (fail-open — ADR-18.5a)
        try {
            await _broadcaster.BroadcastChangedAsync(normalizedDetail, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) {
            Log.DetailBroadcastFailed(_logger, detail.ProjectionType, canonicalTenant, groupScope, ex.GetType().Name);
        }
    }

    private static string CanonicalizeTenant(string tenantId, string parameterName) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId, parameterName);
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out string canonicalTenant)) {
            throw new ArgumentException("Tenant must be a valid, non-reserved tenant identifier.", parameterName);
        }

        return canonicalTenant;
    }

    private static ProjectionChangeNotifierOptions RequireDirectTransport(ProjectionChangeNotifierOptions options)
    {
        if (options.Transport != ProjectionChangeTransport.Direct)
        {
            throw new InvalidOperationException(options.Transport == ProjectionChangeTransport.PubSub
                ? ValidateProjectionChangeNotifierOptions.PubSubRetiredMessage
                : "Projection change transport must be a defined value.");
        }

        return options;
    }

    private static (IReadOnlyDictionary<string, string> Bounded, bool Clipped, int OriginalCount) BoundMetadata(
        IReadOnlyDictionary<string, string>? metadata,
        ProjectionChangeNotifierOptions options) {
        IReadOnlyDictionary<string, string> bounded = ProjectionChangedMetadataLimits.Bound(
            metadata, options.MaxDetailMetadataEntries, options.MaxDetailMetadataBytes);
        int originalCount = metadata?.Count ?? 0;
        return (bounded, bounded.Count != originalCount, originalCount);
    }

    private static partial class Log {
        [LoggerMessage(
            EventId = 1051,
            Level = LogLevel.Debug,
            Message = "Projection change notification received. ProjectionType: {ProjectionType}, TenantId: {TenantId}, EntityId: {EntityId}, Transport: {Transport}")]
        public static partial void NotificationReceived(ILogger logger, string projectionType, string tenantId, string? entityId, string transport);

        [LoggerMessage(
            EventId = 1088,
            Level = LogLevel.Warning,
            Message = "SignalR broadcast failed after ETag regeneration (fail-open). ProjectionType: {ProjectionType}, TenantId: {TenantId}, ExceptionType: {ExceptionType}")]
        public static partial void BroadcastFailed(ILogger logger, string projectionType, string tenantId, string exceptionType);

        [LoggerMessage(
            EventId = 1089,
            Level = LogLevel.Debug,
            Message = "Projection detail change notification received. ProjectionType: {ProjectionType}, TenantId: {TenantId}, GroupScope: {GroupScope}, MetadataCount: {MetadataCount}, Transport: {Transport}")]
        public static partial void DetailNotificationReceived(ILogger logger, string projectionType, string tenantId, string? groupScope, int metadataCount, string transport);

        [LoggerMessage(
            EventId = 1090,
            Level = LogLevel.Warning,
            Message = "SignalR detail broadcast failed after ETag regeneration (fail-open). ProjectionType: {ProjectionType}, TenantId: {TenantId}, GroupScope: {GroupScope}, ExceptionType: {ExceptionType}")]
        public static partial void DetailBroadcastFailed(ILogger logger, string projectionType, string tenantId, string? groupScope, string exceptionType);

        [LoggerMessage(
            EventId = 1091,
            Level = LogLevel.Warning,
            Message = "Projection detail metadata clipped to configured bounds before broadcast. ProjectionType: {ProjectionType}, TenantId: {TenantId}, GroupScope: {GroupScope}, OriginalCount: {OriginalCount}, BoundedCount: {BoundedCount}")]
        public static partial void DetailMetadataClipped(ILogger logger, string projectionType, string tenantId, string? groupScope, int originalCount, int boundedCount);
    }
}
