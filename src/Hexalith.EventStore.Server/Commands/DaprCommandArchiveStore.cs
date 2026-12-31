using System.Text.Json;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Identity;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Commands;
/// <summary>
/// DAPR state store implementation of <see cref="ICommandArchiveStore"/>.
/// The handler owns advisory failure handling. Restricted polls require a committed ownership record.
/// </summary>
public class DaprCommandArchiveStore(
    DaprClient daprClient,
    IOptions<CommandStatusOptions> options,
    ILogger<DaprCommandArchiveStore> logger) : ICommandArchiveStore {
    /// <inheritdoc/>
    /// <remarks>
    /// This method propagates exceptions to the caller. Advisory error handling
    /// (rule #12) is the caller's responsibility — see <see cref="Hexalith.EventStore.Server.Pipeline.SubmitCommandHandler"/>.
    /// </remarks>
    public async Task WriteCommandAsync(
        string tenantId,
        string messageId,
        ArchivedCommand command,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(command);
        CurrentBindingGuard.RefuseIfCurrent(command, messageId);

        string key = CommandArchiveConstants.BuildKey(tenantId, messageId);
        CommandStatusOptions opts = options.Value;

        var metadata = new Dictionary<string, string>
        {
            { "ttlInSeconds", opts.TtlSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) },
        };

        if (command.StatusEnrollment is not null)
        {
            if (command.Tenant != tenantId || command.MessageId != messageId)
                throw new InvalidOperationException("Invalid restricted command archive.");
            _ = await WriteOwnedCommandAsync(command, Guid.NewGuid(), cancellationToken).ConfigureAwait(false);
        }
        else if (opts.RestrictedArchives)
        {
            // In this isolated store, an ordinary replacement retires the receipt in the same commit.
            // A poll already in progress can only read the earlier enrolled version, never this payload.
            await RouteCatalogRemoteCall.InvokeAsync(() => daprClient.ExecuteStateTransactionAsync(
                opts.StateStoreName,
                [
                    new StateTransactionRequest(key, JsonSerializer.SerializeToUtf8Bytes(command, daprClient.JsonSerializerOptions),
                        StateOperationType.Upsert, metadata: metadata),
                    new StateTransactionRequest(key + ":status-owner", [], StateOperationType.Delete),
                ], cancellationToken: cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await RouteCatalogRemoteCall.InvokeAsync(() => daprClient.SaveStateAsync(
                opts.StateStoreName,
                key,
                command,
                metadata: metadata,
                cancellationToken: cancellationToken), cancellationToken).ConfigureAwait(false);
        }

        logger.LogDebug(
            "Command archived: MessageId={MessageId}, TenantId={TenantId}",
            messageId,
            tenantId);
    }

    /// <inheritdoc/>
    public async Task<CommandStatusOwnership?> ReadStatusOwnershipAsync(
        string tenantId, string messageId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        string key = CommandArchiveConstants.BuildKey(tenantId, messageId) + ":status-owner";
        if (RestrictedGatewayCounters.Current is { } counters) Interlocked.Increment(ref counters.Metadata);
        return await daprClient.GetStateAsync<CommandStatusOwnership>(
            options.Value.StateStoreName, key, ConsistencyMode.Strong, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<CommandStatusOwnership?> WriteOwnedCommandAsync(ArchivedCommand command, Guid archiveId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        string tenantId = command.Tenant;
        string messageId = command.MessageId ?? throw new InvalidOperationException("Missing execution.");
        CurrentBindingGuard.RefuseIfCurrent(command, messageId);
        var opts = options.Value;
        string key = CommandArchiveConstants.BuildKey(tenantId, messageId);
        var metadata = new Dictionary<string, string>
        {
            ["ttlInSeconds"] = opts.TtlSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        var owner = CommandStatusOwnership.Create(command, tenantId, messageId,
            DateTimeOffset.UtcNow.AddSeconds(opts.TtlSeconds), archiveId);
        if (!opts.RestrictedArchives || owner is null || !owner.Authorizes(owner.Enrollment, tenantId, messageId))
            throw new InvalidOperationException("Invalid restricted command archive.");

        // One commit and TTL for both values. A provider without transactions must not
        // produce a standalone receipt or fall back to a payload-only write.
        await RouteCatalogRemoteCall.InvokeAsync(() => daprClient.ExecuteStateTransactionAsync(
            opts.StateStoreName,
            [
                new StateTransactionRequest(VersionKey(owner), JsonSerializer.SerializeToUtf8Bytes(command, daprClient.JsonSerializerOptions),
                    StateOperationType.Upsert, metadata: metadata),
                new StateTransactionRequest(key + ":status-owner", JsonSerializer.SerializeToUtf8Bytes(owner, daprClient.JsonSerializerOptions),
                    StateOperationType.Upsert, metadata: metadata),
            ], cancellationToken: cancellationToken), cancellationToken).ConfigureAwait(false);
        return owner;
    }

    /// <summary>Returns the immutable payload address for the admitted execution.</summary>
    internal static string VersionKey(CommandStatusOwnership owner)
        => CommandArchiveConstants.BuildKey(owner.Tenant, owner.MessageId) + ":version:" + owner.Version;

    /// <inheritdoc/>
    public async Task<ArchivedCommand?> ReadOwnedCommandAsync(CommandStatusOwnership owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!options.Value.RestrictedArchives || !owner.Authorizes(owner.Enrollment, owner.Tenant, owner.MessageId))
            return null;
        if (RestrictedGatewayCounters.Current is { } counters) Interlocked.Increment(ref counters.Payload);
        var command = await daprClient.GetStateAsync<ArchivedCommand>(options.Value.StateStoreName,
            VersionKey(owner), ConsistencyMode.Strong, cancellationToken: cancellationToken).ConfigureAwait(false);
        CurrentBindingGuard.RefuseIfCurrent(command, owner.MessageId);
        return command is not null && owner == CommandStatusOwnership.Create(command, owner.Tenant, owner.MessageId,
            owner.ExpiresAt, owner.ArchiveId) ? command : null;
    }

    /// <inheritdoc/>
    public async Task<ArchivedCommand?> ReadCommandAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        string key = CommandArchiveConstants.BuildKey(tenantId, messageId);
        CommandStatusOptions opts = options.Value;

        if (opts.RestrictedArchives)
        {
            // Replay and duplicate detection resolve the current version. Never turn a failed
            // lookup into a definitely absent archive that a later submission could overwrite.
            var owner = await ReadStatusOwnershipAsync(tenantId, messageId, cancellationToken).ConfigureAwait(false);
            if (owner is null)
            {
                if (RestrictedGatewayCounters.Current is { } counters) Interlocked.Increment(ref counters.Payload);
                var legacy = await daprClient.GetStateAsync<ArchivedCommand>(opts.StateStoreName, key,
                    ConsistencyMode.Strong, cancellationToken: cancellationToken).ConfigureAwait(false);
                CurrentBindingGuard.RefuseIfCurrent(legacy, messageId);
                return legacy;
            }
            if (owner.Tenant != tenantId || owner.MessageId != messageId)
                throw new InvalidOperationException("Invalid restricted command archive.");
            var command = await ReadOwnedCommandAsync(owner, cancellationToken).ConfigureAwait(false);
            if (command is null || !await owner.IsCurrentAsync(this, cancellationToken).ConfigureAwait(false))
                throw new InvalidOperationException("Unavailable restricted command archive.");
            return command;
        }

        ArchivedCommand? archived;
        try {
            if (RestrictedGatewayCounters.Current is { } counters) Interlocked.Increment(ref counters.Payload);
            archived = await daprClient.GetStateAsync<ArchivedCommand>(
                opts.StateStoreName,
                key,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            logger.LogWarning(
                ex,
                "Failed to read archived command for {MessageId}, TenantId={TenantId}. Returning null.",
                messageId,
                tenantId);
            return null;
        }
        // A refusal must survive the advisory read error handling above.
        CurrentBindingGuard.RefuseIfCurrent(archived, messageId);
        return archived;
    }
}
