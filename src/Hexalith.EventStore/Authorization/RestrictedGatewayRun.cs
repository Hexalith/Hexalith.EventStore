using System.Security.Claims;

namespace Hexalith.EventStore.Authorization;

/// <summary>Operator-owned collector for two isolated starts. Never registered as a public HTTP service.</summary>
public sealed class RestrictedGatewayRun
{
    private readonly string _observer;
    private readonly Func<ClaimsPrincipal, Guid, bool> _authorized;
    private readonly object _gate = new();
    private readonly List<RestrictedGatewayEffects[]> _starts = [];
    private Guid _firstEnrollment;
    private bool _active;
    private bool _failed;

    /// <summary>Captures the approved run reference and independent observer authorization check.</summary>
    public RestrictedGatewayRun(Guid run, string observer, Func<ClaimsPrincipal, Guid, bool> authorized)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observer);
        ArgumentNullException.ThrowIfNull(authorized);
        if (run == Guid.Empty) throw new ArgumentException("Missing observation run.", nameof(run));
        Run = run;
        _observer = observer;
        _authorized = authorized;
    }

    /// <summary>Opaque run reference from the protected selection.</summary>
    internal Guid Run { get; }

    /// <summary>Reserves one start without retaining the gateway or its authorization callbacks.</summary>
    internal void Begin(int start, Guid enrollment, string human, RestrictedGatewayObservation selection)
    {
        lock (_gate)
        {
            if (_failed || _active || _observer == human || enrollment == _firstEnrollment
                || start is not (1 or 2) || start != _starts.Count + 1
                || start == 2 && !selection.Matches(_starts[0].Select(row => row.Decision)))
            {
                _failed = true;
                throw new InvalidOperationException("Gateway observation unavailable.");
            }
            if (start == 1) _firstEnrollment = enrollment;
            _active = true;
        }
    }

    /// <summary>Retains only bounded, verified case observations on completion.</summary>
    internal void Complete(RestrictedGatewayEffects[] effects)
    {
        lock (_gate)
        {
            if (!_failed) _starts.Add(effects);
            _active = false;
        }
    }

    /// <summary>Invalidates all observations if any case lacks evidence.</summary>
    internal void Fail()
    {
        lock (_gate) _failed = true;
    }

    /// <summary>Reads one complete start before teardown. This alone cannot establish whole-run success.</summary>
    public IReadOnlyList<RestrictedGatewayEffects>? ReadStart(ClaimsPrincipal principal, int start)
    {
        if (principal is null || !Authorized(principal)) return null;
        lock (_gate)
            return _failed || start < 1 || start > _starts.Count ? null : Array.AsReadOnly(_starts[start - 1]);
    }

    /// <summary>Returns only a complete pair. The operator must remain authorized on every read.</summary>
    public IReadOnlyList<RestrictedGatewayEffects>? Read(ClaimsPrincipal principal)
    {
        if (principal is null || !Authorized(principal)) return null;
        lock (_gate)
            return !_failed && _starts.Count == 2 ? [.. _starts[0], .. _starts[1]] : null;
    }

    private bool Authorized(ClaimsPrincipal principal)
    {
        try
        {
            return principal.Identities.ToArray() is [{ IsAuthenticated: true }]
                && !principal.HasClaim(c => c.Type == "eventstore:surface")
                && principal.FindAll("sub").Select(c => c.Value).ToArray() is [var subject]
                && subject == _observer && _authorized(principal, Run);
        }
        catch (Exception) { return false; }
    }
}
