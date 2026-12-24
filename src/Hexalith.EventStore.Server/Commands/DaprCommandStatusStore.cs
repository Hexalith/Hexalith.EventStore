using Dapr;
using Dapr.Client;

using Grpc.Core;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// DAPR state store implementation of <see cref="ICommandStatusStore"/>.
/// Status writes are advisory per enforcement rule #12 — failures are logged but never thrown.
/// </summary>
public class DaprCommandStatusStore(
    DaprClient daprClient,
    IOptions<CommandStatusOptions> options,
    ILogger<DaprCommandStatusStore> logger) : IConditionalCommandStatusStore
{
    private static readonly StateOptions s_conditionalWriteStateOptions = new()
    {
        Concurrency = ConcurrencyMode.FirstWrite,
    };

    /// <inheritdoc/>
    /// <remarks>
    /// This method propagates exceptions to the caller. Advisory error handling
    /// (rule #12) is the caller's responsibility — see <see cref="Hexalith.EventStore.Server.Pipeline.SubmitCommandHandler"/>.
    /// </remarks>
    public async Task WriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(status);

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        CommandStatusOptions opts = options.Value;
        Dictionary<string, string> metadata = BuildTtlMetadata(opts);

        await RouteCatalogRemoteCall.InvokeAsync(() => daprClient.SaveStateAsync(
            opts.StateStoreName,
            key,
            status,
            metadata: metadata,
            cancellationToken: cancellationToken), cancellationToken).ConfigureAwait(false);

        if (messageId.Contains(":version:", StringComparison.Ordinal)) return;
        logger.LogDebug(
            "Command status written: MessageId={MessageId}, TenantId={TenantId}, Status={Status}",
            messageId,
            tenantId,
            status.Status);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Propagates transient state-store exceptions and cancellation to the caller while returning
    /// <see langword="false"/> when the state store rejects the write due to an entity-tag or
    /// first-write precondition conflict.
    /// </remarks>
    public async Task<bool> TryWriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        string? expectedETag,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(status);
        if (expectedETag is not null && string.IsNullOrWhiteSpace(expectedETag))
        {
            throw new ArgumentException(
                "Expected ETag must be null for create-if-absent or a non-whitespace entity tag.",
                nameof(expectedETag));
        }

        cancellationToken.ThrowIfCancellationRequested();

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        CommandStatusOptions opts = options.Value;
        Dictionary<string, string> metadata = BuildTtlMetadata(opts);

        bool saved;
        try
        {
            saved = await RouteCatalogRemoteCall.InvokeAsync(() => daprClient.TrySaveStateAsync(
                opts.StateStoreName,
                key,
                status,
                expectedETag ?? string.Empty,
                s_conditionalWriteStateOptions,
                metadata,
                cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (DaprException ex) when (!cancellationToken.IsCancellationRequested
            && IsConditionalWriteConflict(ex, key, expectedETag))
        {
            saved = false;
        }

        if (messageId.Contains(":version:", StringComparison.Ordinal)) return saved;
        if (saved)
        {
            logger.LogDebug(
                "Command status conditionally written: MessageId={MessageId}, TenantId={TenantId}, Status={Status}",
                messageId,
                tenantId,
                status.Status);
        }
        else
        {
            logger.LogDebug(
                "Command status conditional write skipped due to concurrent update: MessageId={MessageId}, TenantId={TenantId}, Status={Status}",
                messageId,
                tenantId,
                status.Status);
        }

        return saved;
    }

    /// <inheritdoc/>
    public async Task<CommandStatusRecord?> ReadStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        CommandStatusObservation observation = await ObserveStatusAsync(tenantId, messageId, cancellationToken)
            .ConfigureAwait(false);
        return observation.Outcome == CommandStatusObservationOutcome.Found
            ? observation.Record
            : null;
    }

    /// <inheritdoc/>
    public async Task<CommandStatusObservation> ObserveOwnedStatusAsync(CommandStatusOwnership owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!options.Value.RestrictedArchives || !owner.Authorizes(owner.Enrollment, owner.Tenant, owner.MessageId))
            return CommandStatusObservation.ReadFailed();

        var observation = await ObserveStatusAsync(owner.Tenant, CommandStatusOwnership.StatusAddress(owner.MessageId, owner.Version),
            cancellationToken).ConfigureAwait(false);
        return observation.Record is not null && !owner.Matches(observation.Record)
            ? CommandStatusObservation.ReadFailed() : observation;
    }

    /// <inheritdoc/>
    public async Task<CommandStatusObservation> ObserveStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        cancellationToken.ThrowIfCancellationRequested();

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        CommandStatusOptions opts = options.Value;

        try
        {
            if (RestrictedGatewayCounters.Current is { } counters) Interlocked.Increment(ref counters.Status);
            (CommandStatusRecord? record, string? etag) = await daprClient.GetStateAndETagAsync<CommandStatusRecord>(
                opts.StateStoreName,
                key,
                consistencyMode: opts.RestrictedArchives ? ConsistencyMode.Strong : null,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            if (record is null)
            {
                if (!string.IsNullOrEmpty(etag))
                {
                    if (opts.RestrictedArchives) return CommandStatusObservation.ReadFailed();
                    logger.LogWarning(
                        "Inconsistent command status observation for {MessageId}: null record returned with non-empty ETag. Returning non-definitive observation.",
                        messageId);
                    return CommandStatusObservation.ReadFailed();
                }

                return CommandStatusObservation.NotFound();
            }

            return CommandStatusObservation.Found(record, string.IsNullOrWhiteSpace(etag) ? null : etag);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (opts.RestrictedArchives) return CommandStatusObservation.ReadFailed();
            logger.LogWarning(
                ex,
                "Failed to read command status for {MessageId}. Returning non-definitive observation.",
                messageId);
            return CommandStatusObservation.ReadFailed();
        }
    }

    private static Dictionary<string, string> BuildTtlMetadata(CommandStatusOptions opts) => new()
    {
        { "ttlInSeconds", opts.TtlSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture) },
    };

    private static bool IsConditionalWriteConflict(DaprException exception, string key, string? expectedETag)
    {
        if (exception.InnerException is not RpcException rpc)
        {
            return false;
        }

        if (rpc.StatusCode is StatusCode.Aborted or StatusCode.FailedPrecondition or StatusCode.AlreadyExists)
        {
            return true;
        }

        return expectedETag is null && IsRedisFirstWriteRejection(rpc, key);
    }

    private static bool IsRedisFirstWriteRejection(RpcException rpc, string key)
    {
        // Dapr 1.19.1 Redis surfaces a failed create-if-absent from its Lua script as Internal.
        if (rpc.StatusCode != StatusCode.Internal)
        {
            return false;
        }

        const string rejection = "user_script:14: failed to set key ";
        string detail = rpc.Status.Detail;
        int offset = detail.LastIndexOf(rejection, StringComparison.Ordinal);
        if (offset < 0)
        {
            return false;
        }

        ReadOnlySpan<char> rejectedKey = detail.AsSpan(offset + rejection.Length);
        const string scriptSeparator = " script: ";
        int scriptOffset = rejectedKey.IndexOf(scriptSeparator, StringComparison.Ordinal);
        if (scriptOffset >= 0)
        {
            ReadOnlySpan<char> script = rejectedKey[(scriptOffset + scriptSeparator.Length)..];
            const string scriptLocation = ", on @user_script:14.";
            if (script.Length != 40 + scriptLocation.Length
                || !script.EndsWith(scriptLocation, StringComparison.Ordinal))
            {
                return false;
            }

            foreach (char digit in script[..40])
            {
                if (!char.IsAsciiHexDigit(digit))
                {
                    return false;
                }
            }

            rejectedKey = rejectedKey[..scriptOffset];
        }

        return rejectedKey.SequenceEqual(key) || rejectedKey.EndsWith("||" + key, StringComparison.Ordinal);
    }
}
