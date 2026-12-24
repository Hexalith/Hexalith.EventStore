using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;

using Microsoft.AspNetCore.Mvc.Controllers;

namespace Hexalith.EventStore.Authorization;

/// <summary>Host-only, single-start observation. No HTTP endpoint or request selector is registered.</summary>
public sealed class RestrictedGatewayObservation
{
    private readonly RestrictedHumanGateway _gateway;
    private readonly RestrictedGatewayRun _run;
    private readonly int _start;
    private readonly RestrictedGatewayCase[] _cases;
    private readonly string[] _targets;
    private readonly IActorProxyFactory _actors;
    private readonly List<RestrictedGatewayEffects> _results = [];
    private readonly object _gate = new();
    private string? _submittedVersion;
    private string? _submittedTarget;
    private bool _failed;
    private bool _active;

    /// <summary>Captures the immutable operator selection before the first case.</summary>
    internal RestrictedGatewayObservation(RestrictedHumanGateway gateway, RestrictedGatewayRun run, int start,
        IEnumerable<RestrictedGatewayCase> cases, string[] targets, IActorProxyFactory actors)
    {
        _gateway = gateway;
        _run = run;
        _start = start;
        _cases = [.. cases.Take(257)];
        _targets = targets;
        _actors = actors;
        if (targets.Length is < 1 or > 16 || _cases.Length is < 3 or > 256
            || _cases.Any(c => !Enum.IsDefined(c))
            || _cases[0] != RestrictedGatewayCase.Submit
            || _cases[1] != RestrictedGatewayCase.Poll
            || _cases[2] != RestrictedGatewayCase.Page)
            throw new ArgumentException("Invalid gateway observation selection.");
    }

    /// <summary>Checks the protected selection against the completed first start.</summary>
    internal bool Matches(IEnumerable<RestrictedGatewayCase> cases) => _cases.SequenceEqual(cases);

    /// <summary>
    /// Surrounds the actual gateway pipeline, including authentication. The host supplies the
    /// next case number out of band. Missing, duplicate or concurrent requests invalidate the start.
    /// </summary>
    public async Task MeasureAsync(int caseNumber, HttpContext http, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(next);
        lock (_gate)
        {
            if (_failed || _active || caseNumber != _results.Count + 1 || caseNumber > _cases.Length)
            {
                _failed = true;
                _run.Fail();
                throw new InvalidOperationException("Gateway observation unavailable.");
            }
            _active = true;
        }

        RestrictedGatewayEffects? result = null;
        try
        {
            var original = http.RequestAborted;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(original);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var before = await SnapshotAsync(timeout.Token).ConfigureAwait(false);
            using var counters = new RestrictedGatewayCounters();
            http.RequestAborted = timeout.Token;
            try
            {
                await next(http).WaitAsync(timeout.Token).ConfigureAwait(false);
            }
            finally
            {
                http.RequestAborted = original;
            }
            var after = await SnapshotAsync(timeout.Token).ConfigureAwait(false);
            timeout.Token.ThrowIfCancellationRequested();

            var expected = _cases[caseNumber - 1];
            bool[] equal = new bool[_targets.Length];
            long appends = 0;
            bool targetAdvanced = false;
            for (int i = 0; i < _targets.Length; i++)
            {
                long change = after[i].CurrentSequence - before[i].CurrentSequence;
                equal[i] = after[i] == before[i];
                if (change < 0 || change == 0 && !equal[i]) return;
                appends = checked(appends + change);
                if (change > 0)
                {
                    if (counters.Target != _targets[i]) return;
                    targetAdvanced = true;
                }
            }

            bool sameGateway = ReferenceEquals(http.Features.Get<RestrictedHumanGateway>(), _gateway);
            int code = http.Response.StatusCode;
            bool noStream = counters.StreamMetadata == 0 && counters.StreamPages == 0;
            bool stable = appends == 0 && counters.Dispatches == 0;
            var action = http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>()?.MethodInfo;
            bool submit = sameGateway && noStream && code == 202 && counters.AdvertisedVersion is not null
                && counters is { Metadata: 5, Payload: 2, Status: 1 }
                && (action is null || action == typeof(CommandsController).GetMethod(nameof(CommandsController.Submit)));
            bool verified = expected switch
            {
                RestrictedGatewayCase.Submit => submit && counters.Dispatches == 1 && targetAdvanced,
                RestrictedGatewayCase.Replay => submit && stable && counters.AdvertisedVersion == _submittedVersion,
                RestrictedGatewayCase.Poll => sameGateway && noStream && code == 200 && stable
                    && (action is null || action == typeof(CommandStatusController).GetMethod(nameof(CommandStatusController.GetStatus)))
                    && counters is { Metadata: 3, Payload: 1, Status: 1 }
                    && _submittedVersion is not null && counters.PolledVersion == _submittedVersion,
                RestrictedGatewayCase.Page => sameGateway && code == 200 && stable
                    && (action is null || action == typeof(StreamsController).GetMethod(nameof(StreamsController.ReadStreamAsync)))
                    && counters is { StreamMetadata: 1, StreamPages: 1, Metadata: 0, Payload: 0, Status: 0 }
                    && _targets.Contains(counters.Target) && (caseNumber != 3 || counters.Target == _submittedTarget),
                RestrictedGatewayCase.Deny => code is 401 or 403 && stable && noStream
                    && counters is { Metadata: 0 or 1, Payload: 0, Status: 0 },
                _ => false,
            };
            if (counters.Unavailable) return;
            if (verified && expected == RestrictedGatewayCase.Submit)
            {
                _submittedVersion = counters.AdvertisedVersion;
                _submittedTarget = counters.Target;
            }
            if (verified)
                result = new(_run.Run, _start, caseNumber, expected, counters.Metadata, counters.Payload, counters.Status,
                    counters.StreamMetadata, counters.StreamPages, counters.Dispatches, appends, Array.AsReadOnly(equal));
        }
        catch (Exception)
        {
            // Do not leak provider, actor, identity or request diagnostics through this boundary.
            throw new InvalidOperationException("Gateway observation unavailable.");
        }
        finally
        {
            lock (_gate)
            {
                _active = false;
                if (result is null || _failed)
                {
                    _failed = true;
                    _run.Fail();
                }
                else
                {
                    _results.Add(result);
                    if (_results.Count == _cases.Length) _run.Complete([.. _results]);
                }
            }
        }
    }

    private async Task<AggregateStreamMetadata[]> SnapshotAsync(CancellationToken token)
    {
        var heads = new AggregateStreamMetadata[_targets.Length];
        for (int i = 0; i < _targets.Length; i++)
        {
            var actor = _actors.CreateActorProxy<IAggregateActor>(new ActorId(_targets[i]), "AggregateActor");
            var head = await actor.GetStreamMetadataAsync().WaitAsync(token).ConfigureAwait(false);
            if (head.Erased || head.ErasedPosition != 0 || head.CurrentSequence < 0 || !head.Exists && head.CurrentSequence != 0)
                throw new InvalidOperationException("Head unavailable.");
            heads[i] = head;
        }
        return heads;
    }
}
