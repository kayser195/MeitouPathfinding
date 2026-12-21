using System.Diagnostics;
using System.Runtime.CompilerServices;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// The radius classes regions are labelled for. A walker uses the largest class at or below its radius (none below the first): a portal its
/// radius clears, a smaller radius clears too (each wall end takes the radius off the width), so its region at the class holds every polygon it
/// can reach.
/// </summary>
public static class RadiusClasses
{
    /// <summary>The classes, ascending: human 4, the squeeze retry 4.5, then wider bodies.</summary>
    public static readonly float[] All = [2, 3, 4, 4.5f, 6, 8, 10, 12, 15, 18, 22, 26, 30, 36];

    /// <summary>The index of the largest class at or below <paramref name="radius"/>; -1 below the first (or not a number).</summary>
    public static int For(float radius)
    {
        int at = -1;
        for (int i = 0; i < All.Length && All[i] <= radius; i++) at = i;
        return at;
    }
}

/// <summary>
/// One zone mesh's regions for one radius class: polygons joined by an edge or tile link whose portal clears the radius by the search's own
/// rule (NavQuery.Fits) in either direction, between kept polygons, every door open. Depends on the mesh alone, so it is reused by every world
/// the mesh is part of.
/// </summary>
sealed class MeshLabels(int[] local, int count)
{
    /// <summary>Per polygon, its region in the mesh; -1 for a polygon not kept.</summary>
    public readonly int[] Local = local;

    /// <summary>How many regions.</summary>
    public readonly int Count = count;
}

/// <summary>
/// A world's regions for one radius class: the zones' regions (<see cref="MeshLabels"/>) joined across the world's links (zone borders) whose
/// portal clears the radius either way. Immutable once made; read by the path threads.
/// </summary>
public sealed class WorldLabels
{
    readonly MeshLabels[] _meshes;
    readonly int[][] _global;
    readonly int[] _size;

    internal WorldLabels(NavWorld world, int radiusClass, MeshLabels[] meshes, int[][] global, int[] size)
    {
        World = world;
        RadiusClass = radiusClass;
        _meshes = meshes;
        _global = global;
        _size = size;
    }

    /// <summary>The world labelled.</summary>
    public NavWorld World { get; }

    /// <summary>The index of the radius class (<see cref="RadiusClasses.All"/>).</summary>
    public int RadiusClass { get; }

    /// <summary>How many regions the world has.</summary>
    public int Count => _size.Length;

    /// <summary>The region of polygon <paramref name="p"/>; -1 when it is not kept or not in this world.</summary>
    public int Of(NavRef p)
    {
        if ((uint)p.Zone >= (uint)_meshes.Length) return -1;
        var local = _meshes[p.Zone].Local;
        if ((uint)p.Polygon >= (uint)local.Length) return -1;
        int l = local[p.Polygon];
        return l < 0 ? -1 : _global[p.Zone][l];
    }

    /// <summary>How many polygons region <paramref name="region"/> holds (0 for -1).</summary>
    public int SizeOf(int region) => region < 0 ? 0 : _size[region];

    /// <summary>Whether both polygons are kept and in one region.</summary>
    public bool Same(NavRef a, NavRef b) => Of(a) is var r and >= 0 && r == Of(b);

    /// <summary>Bytes held by this world's join (the zones' own labels are counted where they are made).</summary>
    public long Bytes => _size.Length * 4L + _global.Sum(g => g.Length * 4L);
}

/// <summary>
/// The region labels of the worlds the search runs on, made off the path threads: a path thread asks for a world's labels and gets them when
/// they are ready, or null and the labelling is queued (the search then runs as normal). One label set per world (NavWorld instance: the game
/// publishes a new one for every navmesh change, so labels never go stale) and radius class, kept only as long as the world is (a weak table),
/// and per zone mesh, so a new world relabels only its new zones and joins the rest again. One background thread, below normal priority, works
/// the queue, newest world first; a world no longer the newest asked for is passed over.
/// </summary>
public sealed class LabelStore : IDisposable
{
    sealed class WorldSlot
    {
        public readonly WorldLabels?[] Classes = new WorldLabels?[RadiusClasses.All.Length];
        public int Requested;
    }

    sealed class MeshSlot
    {
        public readonly MeshLabels?[] Classes = new MeshLabels?[RadiusClasses.All.Length];
    }

    readonly Func<NavQuery, NavRef, int, NavRef, float, bool> _fits;
    readonly ConditionalWeakTable<NavWorld, WorldSlot> _worlds = [];
    readonly ConditionalWeakTable<ZoneNavMesh, MeshSlot> _meshes = [];
    readonly Queue<(WeakReference<NavWorld> World, int Class)> _queue = new();
    readonly object _lock = new();
    WeakReference<NavWorld>? _newest;
    Thread? _worker;
    bool _stopping;
    int _busy;

    long _zonesLabelled, _worldsJoined, _labelTicks, _joinTicks, _bytes, _passedOver;

    internal LabelStore(Func<NavQuery, NavRef, int, NavRef, float, bool> fits) => _fits = fits;

    /// <summary>Zone meshes labelled (one per mesh and class).</summary>
    public long ZonesLabelled => Interlocked.Read(ref _zonesLabelled);

    /// <summary>Worlds joined (one per world and class).</summary>
    public long WorldsJoined => Interlocked.Read(ref _worldsJoined);

    /// <summary>Milliseconds spent labelling zone meshes.</summary>
    public double LabelMs => Interlocked.Read(ref _labelTicks) * 1000.0 / Stopwatch.Frequency;

    /// <summary>Milliseconds spent joining zones into worlds.</summary>
    public double JoinMs => Interlocked.Read(ref _joinTicks) * 1000.0 / Stopwatch.Frequency;

    /// <summary>Bytes of labels made so far (what is still held is less: a dropped world's and zone's go with them).</summary>
    public long BytesMade => Interlocked.Read(ref _bytes);

    /// <summary>Requests passed over because a newer world was asked for first.</summary>
    public long PassedOver => Interlocked.Read(ref _passedOver);

    /// <summary>
    /// The labels of <paramref name="world"/> for <paramref name="radiusClass"/> when ready; otherwise null, and they are queued (once).
    /// Any thread; never blocks.
    /// </summary>
    public WorldLabels? Get(NavWorld world, int radiusClass)
    {
        var slot = _worlds.GetValue(world, _ => new WorldSlot());
        if (Volatile.Read(ref slot.Classes[radiusClass]) is { } ready) return ready;

        int bit = 1 << radiusClass;
        if ((Interlocked.Or(ref slot.Requested, bit) & bit) == 0) Enqueue(world, radiusClass);
        return null;
    }

    /// <summary>The labels if they are ready, without queueing them.</summary>
    public WorldLabels? Peek(NavWorld world, int radiusClass) =>
        _worlds.TryGetValue(world, out var slot) ? Volatile.Read(ref slot.Classes[radiusClass]) : null;

    /// <summary>Makes the labels now on this thread (tests, the lab); returns them.</summary>
    public WorldLabels BuildNow(NavWorld world, int radiusClass)
    {
        var slot = _worlds.GetValue(world, _ => new WorldSlot());
        if (Volatile.Read(ref slot.Classes[radiusClass]) is { } ready) return ready;

        var labels = Join(world, radiusClass);
        Volatile.Write(ref slot.Classes[radiusClass], labels);
        Interlocked.Or(ref slot.Requested, 1 << radiusClass);
        return labels;
    }

    /// <summary>Waits until the queue is empty and the worker idle (tests, the lab); false on timeout.</summary>
    public bool WaitIdle(TimeSpan timeout)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < timeout)
        {
            lock (_lock)
                if (_queue.Count == 0 && _busy == 0) return true;
            Thread.Sleep(2);
        }
        return false;
    }

    void Enqueue(NavWorld world, int radiusClass)
    {
        lock (_lock)
        {
            if (_stopping) return;

            var weak = new WeakReference<NavWorld>(world);
            if (_newest is null || !_newest.TryGetTarget(out var newest) || !ReferenceEquals(newest, world)) _newest = weak;
            _queue.Enqueue((weak, radiusClass));
            if (_worker is null)
            {
                _worker = new Thread(Work) { Name = "MeitouPathfinding labels", IsBackground = true, Priority = ThreadPriority.BelowNormal };
                _worker.Start();
            }
            Monitor.PulseAll(_lock);
        }
    }

    void Work()
    {
        while (true)
        {
            (WeakReference<NavWorld> World, int Class) job;
            lock (_lock)
            {
                while (_queue.Count == 0 && !_stopping) Monitor.Wait(_lock);
                if (_stopping) return;

                job = _queue.Dequeue();
                _busy++;
            }

            try
            {
                if (!job.World.TryGetTarget(out var world)) continue;

                bool newest;
                lock (_lock) newest = _newest is not null && _newest.TryGetTarget(out var n) && ReferenceEquals(n, world);
                var slot = _worlds.GetValue(world, _ => new WorldSlot());
                if (!newest)
                {
                    // Asked again when a search runs on it once more.
                    Interlocked.And(ref slot.Requested, ~(1 << job.Class));
                    Interlocked.Increment(ref _passedOver);
                    continue;
                }

                Volatile.Write(ref slot.Classes[job.Class], Join(world, job.Class));
            }
            catch (Exception e)
            {
                EngineGuards.Fault("labels", e);
            }
            finally
            {
                lock (_lock) _busy--;
            }
        }
    }

    /// <summary>Stops the worker (tests).</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _stopping = true;
            _queue.Clear();
            Monitor.PulseAll(_lock);
        }
    }

    /// <summary>The world's labels: each zone's own (made once per mesh), then joined across the world's links.</summary>
    WorldLabels Join(NavWorld world, int radiusClass)
    {
        float radius = RadiusClasses.All[radiusClass];
        var query = new NavQuery(world);
        int zones = world.ZoneCount;
        var meshes = new MeshLabels[zones];
        var offset = new int[zones + 1];
        for (int z = 0; z < zones; z++)
        {
            meshes[z] = OfMesh(query, z, radiusClass, radius);
            offset[z + 1] = offset[z] + meshes[z].Count;
        }

        long start = Stopwatch.GetTimestamp();
        var parent = new int[offset[zones]];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        for (int z = 0; z < zones; z++)
        {
            var mesh = world.Mesh(z);
            var local = meshes[z].Local;
            for (int p = 0; p < local.Length; p++)
            {
                if (local[p] < 0) continue;

                var from = new NavRef(z, p);
                foreach (var link in world.LinksOf(from))
                {
                    var to = link.To;
                    if ((uint)to.Zone >= (uint)zones) continue;
                    int lt = meshes[to.Zone].Local is var tl && (uint)to.Polygon < (uint)tl.Length ? tl[to.Polygon] : -1;
                    if (lt < 0) continue;
                    if (_fits(query, from, link.Edge, to, radius)) Union(parent, offset[z] + local[p], offset[to.Zone] + lt);
                }
            }
        }

        var dense = new int[parent.Length];
        Array.Fill(dense, -1);
        var sizes = new List<int>();
        var global = new int[zones][];
        for (int z = 0; z < zones; z++) global[z] = new int[meshes[z].Count];
        for (int i = 0; i < parent.Length; i++)
        {
            int root = Find(parent, i);
            if (dense[root] < 0)
            {
                dense[root] = sizes.Count;
                sizes.Add(0);
            }
        }
        for (int z = 0; z < zones; z++)
        {
            var local = meshes[z].Local;
            for (int l = 0; l < meshes[z].Count; l++) global[z][l] = dense[Find(parent, offset[z] + l)];
            for (int p = 0; p < local.Length; p++)
                if (local[p] >= 0) sizes[global[z][local[p]]]++;
        }

        var labels = new WorldLabels(world, radiusClass, meshes, global, [.. sizes]);
        Interlocked.Add(ref _joinTicks, Stopwatch.GetTimestamp() - start);
        Interlocked.Increment(ref _worldsJoined);
        Interlocked.Add(ref _bytes, labels.Bytes);
        return labels;
    }

    /// <summary>Zone slot <paramref name="z"/>'s mesh's labels for the class: made once per mesh instance.</summary>
    MeshLabels OfMesh(NavQuery query, int z, int radiusClass, float radius)
    {
        var mesh = query.World.Mesh(z);
        var slot = _meshes.GetValue(mesh, _ => new MeshSlot());
        if (Volatile.Read(ref slot.Classes[radiusClass]) is { } ready) return ready;

        long start = Stopwatch.GetTimestamp();
        int n = mesh.PolygonCount;
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;
        for (int p = 0; p < n; p++)
        {
            if (!mesh.Kept[p]) continue;

            var from = new NavRef(z, p);
            var neighbours = mesh.Neighbours[p];
            for (int e = 0; e < neighbours.Length; e++)
            {
                int q = neighbours[e];
                if (q >= 0 && mesh.Kept[q] && Find(parent, p) != Find(parent, q) && _fits(query, from, e, new NavRef(z, q), radius)) Union(parent, p, q);
            }
            var tl = mesh.LinksOf(p);
            for (int i = 0; i + 1 < tl.Length; i += 2)
            {
                int q = tl[i + 1];
                if ((uint)q < (uint)n && mesh.Kept[q] && Find(parent, p) != Find(parent, q) && _fits(query, from, tl[i], new NavRef(z, q), radius))
                    Union(parent, p, q);
            }
        }

        var local = new int[n];
        var ids = new int[n];
        Array.Fill(ids, -1);
        int count = 0;
        for (int p = 0; p < n; p++)
        {
            if (!mesh.Kept[p])
            {
                local[p] = -1;
                continue;
            }
            int root = Find(parent, p);
            if (ids[root] < 0) ids[root] = count++;
            local[p] = ids[root];
        }

        var labels = new MeshLabels(local, count);
        // Two threads may make the same mesh's labels at once (BuildNow and the worker); both are the same, either is kept.
        labels = Interlocked.CompareExchange(ref slot.Classes[radiusClass], labels, null) ?? labels;
        Interlocked.Add(ref _labelTicks, Stopwatch.GetTimestamp() - start);
        Interlocked.Increment(ref _zonesLabelled);
        Interlocked.Add(ref _bytes, n * 4L);
        return labels;
    }

    static int Find(int[] parent, int i)
    {
        while (parent[i] != i)
        {
            parent[i] = parent[parent[i]];
            i = parent[i];
        }
        return i;
    }

    static void Union(int[] parent, int a, int b)
    {
        a = Find(parent, a);
        b = Find(parent, b);
        if (a == b) return;
        if (a < b) parent[b] = a;
        else parent[a] = b;
    }
}
