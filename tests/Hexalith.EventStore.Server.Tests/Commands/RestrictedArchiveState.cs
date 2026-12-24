using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

namespace Hexalith.EventStore.Server.Tests.Commands;

/// <summary>Inert transactional Dapr boundary with deterministic interruptions and version lookup tracing.</summary>
internal sealed class RestrictedArchiveState
{
    private Dictionary<string, (byte[] Bytes, int Expiry)> _state = [];

    /// <summary>Connects the actual Dapr stores to isolated serialized state.</summary>
    internal RestrictedArchiveState()
    {
        var client = Substitute.For<DaprClient>();
        var options = Options.Create(new CommandStatusOptions { RestrictedArchives = true, TtlSeconds = 20 });
        Archive = new(client, options, NullLogger<DaprCommandArchiveStore>.Instance);
        Status = new(client, options, NullLogger<DaprCommandStatusStore>.Instance);
        client.ExecuteStateTransactionAsync("statestore", Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
            cancellationToken: Arg.Any<CancellationToken>()).Returns(call =>
        {
            var pending = new Dictionary<string, (byte[], int)>(_state);
            int step = 0;
            foreach (var op in call.Arg<IReadOnlyList<StateTransactionRequest>>())
            {
                if (op.OperationType == StateOperationType.Delete) pending.Remove(op.Key);
                else pending[op.Key] = (op.Value!, Now + int.Parse(op.Metadata!["ttlInSeconds"], System.Globalization.CultureInfo.InvariantCulture));
                if (++step == InterruptAt) throw new IOException("interrupted");
            }
            _state = pending;
            if (InterruptAt == 3) throw new IOException("unconfirmed");
            return Task.CompletedTask;
        });
        client.GetStateAsync<CommandStatusOwnership>("statestore", Arg.Any<string>(), ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>()).Returns(call => Fetch<CommandStatusOwnership>(call.ArgAt<string>(1))!);
        client.GetStateAsync<ArchivedCommand>("statestore", Arg.Any<string>(), ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>()).Returns(call => Fetch<ArchivedCommand>(call.ArgAt<string>(1))!);
        client.GetStateAndETagAsync<CommandStatusRecord>("statestore", Arg.Any<string>(), ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>()).Returns(call =>
            {
                var record = Fetch<CommandStatusRecord>(call.ArgAt<string>(1));
                return (record!, record is null ? string.Empty : "etag");
            });
        client.SaveStateAsync("statestore", Arg.Any<string>(), Arg.Any<CommandStatusRecord>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(), cancellationToken: Arg.Any<CancellationToken>()).Returns(call =>
        {
            var ttl = int.Parse(call.Arg<IReadOnlyDictionary<string, string>>()["ttlInSeconds"], System.Globalization.CultureInfo.InvariantCulture);
            _state[call.ArgAt<string>(1)] = (JsonSerializer.SerializeToUtf8Bytes(call.Arg<CommandStatusRecord>()), Now + ttl);
            return Task.CompletedTask;
        });
    }

    /// <summary>Gets the archive backed by this state.</summary>
    internal DaprCommandArchiveStore Archive { get; }

    /// <summary>Gets the status store backed by this state.</summary>
    internal DaprCommandStatusStore Status { get; }

    /// <summary>Gets the exact strong fetch addresses.</summary>
    internal List<string> Reads { get; } = [];

    /// <summary>Gets or sets the callback immediately before a fetch.</summary>
    internal Action<int>? BeforeFetch { get; set; }

    /// <summary>Gets or sets the simulated transaction interruption step.</summary>
    internal int InterruptAt { get; set; }

    /// <summary>Gets or sets elapsed provider seconds.</summary>
    internal int Now { get; set; }

    /// <summary>Gets all still-visible keys.</summary>
    internal string[] Keys => [.. _state.Where(p => p.Value.Expiry > Now).Select(p => p.Key)];

    /// <summary>Installs a previously serialized replacement commit between two protected reads.</summary>
    internal void ReplaceAt(int step, RestrictedArchiveState replacement)
        => BeforeFetch = current =>
        {
            if (current != step) return;
            _state.Remove("tenant:id:command:status-owner");
            foreach (var row in replacement._state) _state[row.Key] = row.Value;
        };

    private T? Fetch<T>(string key)
    {
        Reads.Add(key);
        BeforeFetch?.Invoke(Reads.Count);
        return _state.TryGetValue(key, out var item) && item.Expiry > Now ? JsonSerializer.Deserialize<T>(item.Bytes) : default;
    }
}
