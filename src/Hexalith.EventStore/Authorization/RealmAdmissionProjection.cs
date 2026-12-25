using Hexalith.Commons.UniqueIds;

namespace Hexalith.EventStore.Authorization;

/// <summary>In-memory membership of one realm, rebuilt from live authority after startup or restore.</summary>
/// <remarks>Only the trusted realm observer supplies contiguous admin events and high-water marks.
/// A gap, clock regression or unavailable feed requires a new authoritative snapshot.</remarks>
public sealed class RealmAdmissionProjection(TimeProvider clock)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Actor, string Group), string> _members = [];
    private long _position = -1;
    private long _highWater = -1;
    private DateTimeOffset _observed;
    private DateTimeOffset _invalidated;

    /// <summary>Invalidates all grants before restore or on loss of source authority.</summary>
    public void Invalidate()
    {
        lock (_gate)
        {
            _invalidated = clock.GetUtcNow();
            _members.Clear();
            _position = -1;
        }
    }

    /// <summary>Installs a complete live snapshot and its admin-event cursor. Old observations cannot restore access.</summary>
    public void Rebuild(long position, DateTimeOffset observed, IEnumerable<(string Actor, string Group)> memberships)
    {
        lock (_gate)
        {
            _members.Clear();
            _position = -1;
            ArgumentNullException.ThrowIfNull(memberships);
            if (position < 0 || position < _highWater || observed < _invalidated || observed < _observed || observed > clock.GetUtcNow())
                throw new InvalidOperationException("Invalid realm snapshot.");
            foreach (var member in memberships)
            {
                if (string.IsNullOrWhiteSpace(member.Actor) || !KnownGroup(member.Group)
                    || !_members.TryAdd(member, UniqueIdHelper.GenerateSortableUniqueStringId()))
                    throw new InvalidOperationException("Invalid realm membership.");
            }
            _observed = observed;
            _position = _highWater = position;
        }
    }

    /// <summary>Consumes one ordered group mutation. A null actor and group denote a source heartbeat.</summary>
    public void Apply(long position, DateTimeOffset observed, string? actor, string? group, bool granted)
    {
        lock (_gate)
        {
            if (_position < 0 || position <= _position || position - _position != 1
                || observed < _observed || observed > clock.GetUtcNow()
                || (actor is null && group is null ? granted : string.IsNullOrWhiteSpace(actor) || !KnownGroup(group)))
            {
                _highWater = Math.Max(_highWater, position);
                Invalidate();
                throw new InvalidOperationException("Realm admission feed requires rebuild.");
            }
            if (actor is not null && group is not null)
            {
                if (granted) _members[(actor, group)] = UniqueIdHelper.GenerateSortableUniqueStringId();
                else _members.Remove((actor, group));
            }
            _observed = observed;
            _position = _highWater = position;
        }
    }

    /// <summary>Returns the current grant generation only for a fresh, complete source.</summary>
    internal string? Current(string actor, string group, TimeSpan maximumAge)
    {
        lock (_gate)
        {
            TimeSpan age = clock.GetUtcNow() - _observed;
            if (age < TimeSpan.Zero) Invalidate();
            return _position >= 0 && age < maximumAge
                && _members.TryGetValue((actor, group), out string? grant) ? grant : null;
        }
    }

    private static bool KnownGroup(string? group) => group is "hexalith-admission" or "hexalith-synthetic-admission";
}
