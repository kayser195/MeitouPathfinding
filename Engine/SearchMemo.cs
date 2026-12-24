using System.Collections.Concurrent;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Everything one navmesh search (NavQuery's FindCorridor) reads: the world (an immutable snapshot), the door table and its version (a door
/// flip raises it), the start and goal polygons and points, the walker's radius, water costs and door rule, whether a nearest point will do,
/// and the closed door the walker stands in. Points and numbers compare bit for bit.
/// </summary>
public readonly struct MemoKey : IEquatable<MemoKey>
{
    public readonly NavWorld World;
    public readonly NavDoors? Doors;
    public readonly int DoorVersion;
    public readonly NavRef Start, Goal;
    readonly int _sx, _sy, _sz, _gx, _gy, _gz, _radius, _shallow, _waist, _deep;
    public readonly bool Partial, DoorsClosed;
    public readonly string? StartDoor;

    /// <summary>
    /// The hazard state the search runs under (2.1.0, <see cref="HazardLayer.KeyNow"/>): null when the layer leaves the search alone, so such a
    /// key is 2.0.0's. Searches under different hazard states cost polygons differently and are never given each other's outcome.
    /// </summary>
    public readonly object? Hazard = HazardLayer.KeyNow;

    public MemoKey(NavWorld world, NavDoors? doors, int doorVersion, NavRef start, Vector3 startPoint, NavRef goal, Vector3 goalPoint, NavAgent agent,
        bool partial, string? startDoor)
    {
        (World, Doors, DoorVersion, Start, Goal, Partial, StartDoor, DoorsClosed) = (world, doors, doorVersion, start, goal, partial, startDoor, agent.DoorsClosed);
        (_sx, _sy, _sz) = (Bits(startPoint.X), Bits(startPoint.Y), Bits(startPoint.Z));
        (_gx, _gy, _gz) = (Bits(goalPoint.X), Bits(goalPoint.Y), Bits(goalPoint.Z));
        _radius = Bits(agent.Radius);
        (_shallow, _waist, _deep) = (Bits(agent.Water.Shallow), Bits(agent.Water.Waist), Bits(agent.Water.Deep));
    }

    static int Bits(float f) => BitConverter.SingleToInt32Bits(f);

    public bool Equals(MemoKey o) =>
        ReferenceEquals(World, o.World) && ReferenceEquals(Doors, o.Doors) && DoorVersion == o.DoorVersion && Start == o.Start && Goal == o.Goal
        && _sx == o._sx && _sy == o._sy && _sz == o._sz && _gx == o._gx && _gy == o._gy && _gz == o._gz && _radius == o._radius
        && _shallow == o._shallow && _waist == o._waist && _deep == o._deep && Partial == o.Partial && DoorsClosed == o.DoorsClosed
        && string.Equals(StartDoor, o.StartDoor, StringComparison.Ordinal) && Equals(Hazard, o.Hazard);

    public override bool Equals(object? obj) => obj is MemoKey k && Equals(k);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(World));
        h.Add(DoorVersion);
        h.Add(Start);
        h.Add(Goal);
        h.Add(_sx);
        h.Add(_sz);
        h.Add(_gx);
        h.Add(_gz);
        h.Add(_radius);
        h.Add(_shallow);
        h.Add(Partial);
        if (Hazard is not null) h.Add(Hazard);
        return h.ToHashCode();
    }
}

/// <summary>
/// A remembered search's outcome: the corridor's polygons (null: no corridor), its start and end points and iterations, and for a nearest-point
/// search the ground it closed (NavQuery.LastSearchReached's answer, read right after it by the caller; from MeitouClient 0.45.0 instead
/// LastSearchReachedRanges' answer, a NavKeyRange[]). From 0.45.0 also the scratch's flags the search left (<see cref="Flags"/>: Exhaustive and
/// HitLimit), given back with the remembered answer.
/// </summary>
public sealed class MemoEntry(NavRef[]? polygons, Vector3 start, Vector3 goal, int iterations, long[]? reached, Array? ranges = null,
    (bool Exhaustive, bool HitLimit)? flags = null)
{
    public readonly NavRef[]? Polygons = polygons;
    public readonly Vector3 Start = start, Goal = goal;
    public readonly int Iterations = iterations;
    public readonly long[]? Reached = reached;

    /// <summary>LastSearchReachedRanges' answer after the search (a NavKeyRange[]), or null.</summary>
    public readonly Array? Ranges = ranges;

    /// <summary>The scratch's Exhaustive and HitLimit flags after the search, or null when not kept.</summary>
    public readonly (bool Exhaustive, bool HitLimit)? Flags = flags;

    internal long Used;

    /// <summary>What the entry counts against <see cref="SearchMemo.MaxReached"/>: its ground's polygon keys, or its key ranges.</summary>
    internal long Weight => Reached?.Length ?? Ranges?.Length ?? 0;

    /// <summary>A new corridor equal to the one remembered (a new list each time: the caller owns it), or null.</summary>
    public NavQuery.Corridor? Corridor() => Polygons is null ? null : new NavQuery.Corridor([.. Polygons], Start, Goal, Iterations);
}

/// <summary>
/// The search memo: outcomes of costly searches (at least <see cref="MinIterations"/>) by everything they read (<see cref="MemoKey"/>), so an
/// identical search later gives the remembered outcome instead of searching again. Bounded (least recently used out past
/// <see cref="MaxEntries"/> entries or <see cref="MaxReached"/> polygon keys or key ranges of ground), thread-safe; everything is dropped when
/// a search comes on another world, door table or door version than the one remembered (an older world's or version's entry could never be
/// asked for again except by a search still running on it).
/// </summary>
public sealed class SearchMemo
{
    /// <summary>The least iterations a search must use to be remembered (lowered by the tests, whose meshes are small).</summary>
    public static int MinIterations { get; internal set; } = 1000;
    public int MaxEntries { get; init; } = 512;
    public long MaxReached { get; init; } = 1_000_000;

    readonly ConcurrentDictionary<MemoKey, MemoEntry> _entries = new();
    readonly object _lock = new();
    (NavWorld? World, NavDoors? Doors, int Version) _current;
    long _clock, _reached, _evicted, _cleared, _stored;

    public int Count => _entries.Count;
    public long ReachedHeld => Interlocked.Read(ref _reached);
    public long Evicted => Interlocked.Read(ref _evicted);
    public long Cleared => Interlocked.Read(ref _cleared);
    public long Stored => Interlocked.Read(ref _stored);

    /// <summary>The entry for <paramref name="key"/>, or null.</summary>
    public MemoEntry? Find(in MemoKey key)
    {
        if (!_entries.TryGetValue(key, out var e)) return null;

        Volatile.Write(ref e.Used, Interlocked.Increment(ref _clock));
        if (key.Hazard is not null) t_lastHit = e;
        return e;
    }

    /// <summary>
    /// The entry the last <see cref="Find"/> on this thread gave for a key with a hazard state, since <see cref="ClearLastHit"/> (2.1.0: the hazard
    /// layer reads a remembered search's iterations, to tell a search the limit cut short from one that failed outright).
    /// </summary>
    [ThreadStatic] static MemoEntry? t_lastHit;

    public static MemoEntry? LastHit => t_lastHit;

    public static void ClearLastHit() => t_lastHit = null;

    /// <summary>Remembers <paramref name="entry"/> under <paramref name="key"/>, dropping what is out of date or over the bounds.</summary>
    public void Store(in MemoKey key, MemoEntry entry)
    {
        lock (_lock)
        {
            if (!ReferenceEquals(_current.World, key.World) || !ReferenceEquals(_current.Doors, key.Doors) || _current.Version != key.DoorVersion)
            {
                if (!_entries.IsEmpty) _cleared++;
                ClearLocked();
                _current = (key.World, key.Doors, key.DoorVersion);
            }

            entry.Used = Interlocked.Increment(ref _clock);
            if (_entries.TryGetValue(key, out var old)) _reached -= old.Weight;
            _entries[key] = entry;
            _reached += entry.Weight;
            _stored++;
            while (_entries.Count > MaxEntries || _reached > MaxReached && _entries.Count > 1) EvictOldestLocked();
        }
    }

    /// <summary>Drops everything.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            ClearLocked();
            _current = default;
        }
    }

    void ClearLocked()
    {
        _entries.Clear();
        _reached = 0;
    }

    void EvictOldestLocked()
    {
        MemoKey oldest = default;
        long least = long.MaxValue;
        bool any = false;
        foreach (var (k, e) in _entries)
        {
            long used = Volatile.Read(ref e.Used);
            if (used >= least) continue;
            (oldest, least, any) = (k, used, true);
        }
        if (!any) return;

        if (_entries.TryRemove(oldest, out var gone)) _reached -= gone.Weight;
        _evicted++;
    }
}
