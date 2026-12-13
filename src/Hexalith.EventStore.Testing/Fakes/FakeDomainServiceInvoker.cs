
using System.Collections.Concurrent;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.DomainServices;

namespace Hexalith.EventStore.Testing.Fakes;
/// <summary>
/// Fake implementation of <see cref="IDomainServiceInvoker"/> for unit testing.
/// Allows configuring canned responses for specific command types or tenant+domain combinations.
/// Tracks all invocations for test assertions.
/// </summary>
public sealed class FakeDomainServiceInvoker : IDomainServiceInvoker {
    /// <summary>Records a synthetic trusted invocation while preserving configured fake aggregate behavior.</summary>
    public Task<DomainResult> InvokeTrustedEffectAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, Hexalith.EventStore.Contracts.Effects.TrustedEffectOrigin origin,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(origin);
        return InvokeAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, cancellationToken);
    }

    private readonly ConcurrentQueue<(CommandEnvelope Command, object? CurrentState, string? HumanAuthorityReceipt)> _invocations = new();
    private readonly ConcurrentQueue<string> _receivedHumanAuthorityReceipts = new();
    private readonly ConcurrentDictionary<string, Func<CommandEnvelope, object?, Task<DomainResult>>> _aggregateHandlers = new();
    private readonly ConcurrentDictionary<string, Func<CommandEnvelope, object?, bool, string?, Task<DomainResult>>> _aggregateSnapshotHandlers = new();
    private readonly ConcurrentDictionary<string, DomainResult> _commandTypeResponses = new();
    private readonly ConcurrentDictionary<string, Func<CommandEnvelope, object?, Task<DomainResult>>> _commandTypeHandlers = new();
    private readonly ConcurrentDictionary<string, DomainResult> _tenantDomainResponses = new();
    private DomainResult? _defaultResponse;

    /// <summary>Gets the list of all commands that were passed to <see cref="InvokeAsync(CommandEnvelope, object?, CancellationToken)"/> or its overloads.</summary>
    public IReadOnlyList<CommandEnvelope> Invocations => [.. _invocations.Select(i => i.Command)];

    /// <summary>Gets the list of all (command, currentState) pairs passed to <see cref="InvokeAsync(CommandEnvelope, object?, CancellationToken)"/> or its overloads.
    /// Use this to inspect the exact state the AggregateActor passes to the domain service.</summary>
    public IReadOnlyList<(CommandEnvelope Command, object? CurrentState)> InvocationsWithState
        => [.. _invocations.Select(i => (i.Command, i.CurrentState))];

    /// <summary>Gets the list of all (command, currentState, humanAuthorityReceipt) tuples passed to this invoker.</summary>
    public IReadOnlyList<(CommandEnvelope Command, object? CurrentState, string? HumanAuthorityReceipt)> InvocationsWithHumanAuthority
        => [.. _invocations];

    /// <summary>Gets the non-null ephemeral human-authority receipts passed to this invoker.</summary>
    public IReadOnlyList<string> ReceivedHumanAuthorityReceipts => [.. _receivedHumanAuthorityReceipts];

    /// <summary>
    /// Configures a canned response for a specific command type.
    /// </summary>
    /// <remarks>
    /// Per ADR R1A7-01, this surface and <see cref="SetupHandler"/> are mutually exclusive per
    /// <paramref name="commandType"/>: registering a static response for a command type that already
    /// has a handler — or vice versa — throws <see cref="InvalidOperationException"/>.
    /// </remarks>
    /// <param name="commandType">The command type to match.</param>
    /// <param name="result">The result to return.</param>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">A handler is already registered for <paramref name="commandType"/> via <see cref="SetupHandler"/>.</exception>
    public void SetupResponse(string commandType, DomainResult result) {
        ArgumentNullException.ThrowIfNull(commandType);
        ArgumentNullException.ThrowIfNull(result);
        if (_commandTypeHandlers.ContainsKey(commandType)) {
            throw new InvalidOperationException(
                $"A handler is already registered for command type '{commandType}'. " +
                $"SetupResponse and SetupHandler are mutually exclusive per command type — clear one before registering the other.");
        }

        _commandTypeResponses[commandType] = result;
    }

    /// <summary>
    /// Configures a delegating handler for a specific command type. Unlike <see cref="SetupResponse(string, DomainResult)"/>,
    /// the handler computes its <see cref="DomainResult"/> from the live <c>(command, currentState)</c> pair —
    /// enabling tests to drive the actor pipeline with a real aggregate (e.g.
    /// <c>(cmd, state) =&gt; new CounterAggregate().ProcessAsync(cmd, state)</c>).
    /// </summary>
    /// <remarks>
    /// Per ADR R1A7-01, this surface and <see cref="SetupResponse(string, DomainResult)"/> are mutually
    /// exclusive per <paramref name="commandType"/>. Registering a handler for a command type that already
    /// has a static response — or vice versa — throws <see cref="InvalidOperationException"/>. Use
    /// <see cref="ClearAll"/> to reset both surfaces between test classes.
    /// </remarks>
    /// <param name="commandType">The command type to match.</param>
    /// <param name="handler">The asynchronous handler invoked with the command and the current state passed to <see cref="InvokeAsync"/>.</param>
    /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">A static response is already registered for <paramref name="commandType"/> via <see cref="SetupResponse(string, DomainResult)"/>.</exception>
    public void SetupHandler(string commandType, Func<CommandEnvelope, object?, Task<DomainResult>> handler) {
        ArgumentNullException.ThrowIfNull(commandType);
        ArgumentNullException.ThrowIfNull(handler);
        if (_commandTypeResponses.ContainsKey(commandType)) {
            throw new InvalidOperationException(
                $"A static SetupResponse is already registered for command type '{commandType}'. " +
                $"SetupResponse and SetupHandler are mutually exclusive per command type — clear one before registering the other.");
        }

        _commandTypeHandlers[commandType] = handler;
    }

    /// <summary>
    /// Configures a delegating handler for a specific aggregate identity.
    /// </summary>
    /// <remarks>
    /// Aggregate-scoped handlers take precedence over command-type and tenant-domain registrations.
    /// This lets shared live-sidecar fixtures run scenarios that need a real aggregate dispatcher
    /// without replacing the global canned responses used by sibling tests.
    /// </remarks>
    /// <param name="identity">The aggregate identity to match.</param>
    /// <param name="handler">The asynchronous handler invoked with the command and current state.</param>
    public void SetupAggregateHandler(
        AggregateIdentity identity,
        Func<CommandEnvelope, object?, Task<DomainResult>> handler) {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(handler);

        _aggregateHandlers[identity.ActorId] = handler;
    }

    /// <summary>Configures a scoped handler that observes the optional folded-state request.</summary>
    public void SetupAggregateSnapshotHandler(
        AggregateIdentity identity,
        Func<CommandEnvelope, object?, bool, string?, Task<DomainResult>> handler) {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(handler);
        _aggregateSnapshotHandlers[identity.ActorId] = handler;
    }

    /// <summary>
    /// Configures a canned response for a specific tenant and domain combination.
    /// </summary>
    /// <param name="tenantId">The tenant identifier to match.</param>
    /// <param name="domain">The domain name to match.</param>
    /// <param name="result">The result to return.</param>
    public void SetupResponse(string tenantId, string domain, DomainResult result) {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(result);
        _tenantDomainResponses[$"{tenantId}:{domain}"] = result;
    }

    /// <summary>
    /// Configures a default response for any command that does not match a specific setup.
    /// </summary>
    /// <param name="result">The default result to return.</param>
    public void SetupDefaultResponse(DomainResult result) {
        ArgumentNullException.ThrowIfNull(result);
        _defaultResponse = result;
    }

    /// <summary>
    /// Resets every registry to its initial empty state: per-command-type responses, per-command-type
    /// handlers, per-tenant+domain responses, the default response, AND the captured invocations queue.
    /// </summary>
    /// <remarks>
    /// Required by ADR R1A7-01 because <see cref="DaprTestContainerFixture"/> shares one
    /// <see cref="FakeDomainServiceInvoker"/> instance across the entire <c>[Collection("DaprTestContainer")]</c>
    /// suite. Test classes that register handlers must call <see cref="ClearAll"/> in their constructor
    /// AND on disposal so sibling test classes see a clean fixture.
    /// </remarks>
    public void ClearAll() {
        _commandTypeResponses.Clear();
        _commandTypeHandlers.Clear();
        _aggregateHandlers.Clear();
        _aggregateSnapshotHandlers.Clear();
        _tenantDomainResponses.Clear();
        _invocations.Clear();
        _receivedHumanAuthorityReceipts.Clear();
        _defaultResponse = null;
    }

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, CancellationToken cancellationToken = default)
        => InvokeCoreAsync(command, currentState, includePostCommandState: false, snapshotCaptureProfileId: null, humanAuthorityReceipt: null, cancellationToken);

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState,
        bool includePostCommandState, string? snapshotCaptureProfileId, CancellationToken cancellationToken = default)
        => InvokeCoreAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, humanAuthorityReceipt: null, cancellationToken);

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState,
        bool includePostCommandState, string? snapshotCaptureProfileId, string? humanAuthorityReceipt, CancellationToken cancellationToken = default)
        => InvokeCoreAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, humanAuthorityReceipt, cancellationToken);

    private async Task<DomainResult> InvokeCoreAsync(
        CommandEnvelope command,
        object? currentState,
        bool includePostCommandState,
        string? snapshotCaptureProfileId,
        string? humanAuthorityReceipt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        _ = cancellationToken;
        _invocations.Enqueue((command, currentState, humanAuthorityReceipt));
        if (humanAuthorityReceipt is not null)
        {
            _receivedHumanAuthorityReceipts.Enqueue(humanAuthorityReceipt);
        }

        if (_aggregateSnapshotHandlers.TryGetValue(command.AggregateIdentity.ActorId,
            out Func<CommandEnvelope, object?, bool, string?, Task<DomainResult>>? snapshotHandler))
        {
            return await snapshotHandler(command, currentState, includePostCommandState, snapshotCaptureProfileId).ConfigureAwait(false);
        }

        if (_aggregateHandlers.TryGetValue(command.AggregateIdentity.ActorId, out Func<CommandEnvelope, object?, Task<DomainResult>>? aggregateHandler))
        {
            return await aggregateHandler(command, currentState).ConfigureAwait(false);
        }

        if (_commandTypeHandlers.TryGetValue(command.CommandType, out Func<CommandEnvelope, object?, Task<DomainResult>>? handler))
        {
            return await handler(command, currentState).ConfigureAwait(false);
        }

        if (_commandTypeResponses.TryGetValue(command.CommandType, out DomainResult? commandTypeResult))
        {
            return commandTypeResult;
        }

        string tenantDomainKey = $"{command.TenantId}:{command.Domain}";
        if (_tenantDomainResponses.TryGetValue(tenantDomainKey, out DomainResult? tenantDomainResult))
        {
            return tenantDomainResult;
        }

        if (_defaultResponse is not null)
        {
            return _defaultResponse;
        }

        throw new InvalidOperationException(
            $"No response configured for command type '{command.CommandType}'. " +
            $"Use SetupResponse or SetupDefaultResponse to configure a response.");
    }
}
