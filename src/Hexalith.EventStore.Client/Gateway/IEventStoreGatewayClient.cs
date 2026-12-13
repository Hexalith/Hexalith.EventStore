using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;

namespace Hexalith.EventStore.Client.Gateway;

/// <summary>
/// High-level HTTP client for the EventStore command and query gateway.
/// </summary>
public interface IEventStoreGatewayClient {
    /// <summary>Reads one purpose/page/resource-bound native scan page under a separately enrolled workload operation.</summary>
    Task<StreamReadPage> ReadNativeSourceScanPageAsync(StreamReadRequest request, CancellationToken cancellationToken = default)
        => Task.FromException<StreamReadPage>(new InvalidOperationException("Native source scan transport is unavailable."));

    /// <summary>Submits through the workload-only command channel.</summary>
    Task<SubmitCommandResponse> SubmitWorkloadCommandAsync(
        SubmitCommandRequest request, CancellationToken cancellationToken = default)
        => Task.FromException<SubmitCommandResponse>(new InvalidOperationException("Workload command transport is unavailable."));

    /// <summary>Submits an exact workload command with its signed represented principal and metadata.</summary>
    Task<SubmitCommandResponse> SubmitBoundWorkloadCommandAsync(
        BoundWorkloadCommandRequest request, string proof, CancellationToken cancellationToken = default)
        => Task.FromException<SubmitCommandResponse>(new InvalidOperationException("Bound workload command transport is unavailable."));

    /// <summary>Submits an exact signed governed command or performs a read-only receipt lookup.</summary>
    Task<GovernedCommandResponse> SendGovernedCommandAsync(GovernedCommandRequest request, string proof,
        bool lookup = false, CancellationToken cancellationToken = default)
        => Task.FromException<GovernedCommandResponse>(new InvalidOperationException("Governed command transport is unavailable."));

    /// <summary>Reads one message-primary status through the workload-only channel.</summary>
    Task<CommandStatusQueryResponse?> GetWorkloadCommandStatusAsync(
        string tenant, string messageId, CancellationToken cancellationToken = default)
        => Task.FromException<CommandStatusQueryResponse?>(new InvalidOperationException("Workload status transport is unavailable."));

    /// <summary>Reads one message-primary status through the workload-only channel using a signed status lookup proof.</summary>
    /// <param name="tenant">The tenant identifier for the command status.</param>
    /// <param name="messageId">The exact message identifier from the accepted command response.</param>
    /// <param name="proof">The signed bound workload status lookup proof.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The recorded status, or <see langword="null"/> when no status exists for the identifier.</returns>
    Task<CommandStatusQueryResponse?> GetBoundWorkloadCommandStatusAsync(
        string tenant, string messageId, string proof, CancellationToken cancellationToken = default)
        => Task.FromException<CommandStatusQueryResponse?>(new InvalidOperationException("Bound workload status transport is unavailable."));

    /// <summary>Reads one exact tenant-bound stream page through the workload-only channel.</summary>
    /// <remarks>Approved platform source scopes carry one explicit scope header and accept only their
    /// historical storage Tenant with unchanged Domain and AggregateId. Assertion and proof remain bound
    /// to the original public request. Unsupported platform/domain pairs and conflicting scope headers refuse.</remarks>
    Task<StreamReadPage> ReadWorkloadStreamAsync(
        StreamReadRequest request, CancellationToken cancellationToken = default)
        => Task.FromException<StreamReadPage>(new InvalidOperationException("Workload stream transport is unavailable."));
    /// <summary>
    /// Submits a command through <c>POST /api/v1/commands</c>.
    /// </summary>
    Task<SubmitCommandResponse> SubmitCommandAsync(
        SubmitCommandRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads a command's recorded status through <c>GET /api/v1/commands/status/{messageId}</c>.
    /// </summary>
    /// <param name="messageId">The exact message identifier from the accepted command response.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The recorded status, or <c>null</c> when no status exists for the identifier.</returns>
    /// <remarks>
    /// Configure the HTTP client or a delegating handler to send the original authorized scope on the status
    /// request: <c>X-Hexalith-Tenant</c> for tenant scope or <c>X-Hexalith-Scope</c> for platform scope, never both.
    /// Only older gateways that still support correlation lookup can resolve a tracing correlation identifier
    /// in place of the accepted message ID.
    ///
    /// The default preserves compatibility with gateway implementations created before status reads were added and
    /// fails closed by reporting no recorded status.
    /// </remarks>
    Task<CommandStatusQueryResponse?> GetCommandStatusAsync(
        string messageId,
        CancellationToken cancellationToken = default) {
        if (string.IsNullOrWhiteSpace(messageId)) {
            ArgumentException error = messageId is null
                ? new ArgumentNullException(nameof(messageId))
                : new ArgumentException("A command message identifier is required.", nameof(messageId));
            return Task.FromException<CommandStatusQueryResponse?>(error);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<CommandStatusQueryResponse?>(null);
    }

    /// <summary>
    /// Submits a query through <c>POST /api/v1/queries</c>.
    /// </summary>
    Task<EventStoreQueryResult> SubmitQueryAsync(
        SubmitQueryRequest request,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits a query and deserializes the returned payload.
    /// </summary>
    Task<EventStoreQueryResult<T>> SubmitQueryAsync<T>(
        SubmitQueryRequest request,
        string? ifNoneMatch = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads a public stream/replay page through <c>POST /api/v1/streams/read</c>.
    /// </summary>
    /// <remarks>
    /// On the human/authority transport, a platform-scope tenant (for example <c>platform:tenants</c>)
    /// is also sent as the explicit <c>X-Hexalith-Scope</c> header; the returned page carries the
    /// retained storage identity. With <see cref="EventStoreGatewayClientOptions.UseWorkloadTransport"/>,
    /// the client delegates to <see cref="ReadWorkloadStreamAsync"/>: only the approved
    /// platform:tenants/tenants and platform:global-administrators/global-administrators mappings may
    /// return the reserved storage Tenant, with exact Domain and AggregateId validation.
    /// </remarks>
    Task<StreamReadPage> ReadStreamAsync(
        StreamReadRequest request,
        CancellationToken cancellationToken = default);
}
