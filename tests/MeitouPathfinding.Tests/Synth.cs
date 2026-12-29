using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Tests;

/// <summary>
/// A zone mesh made of axis-aligned rectangles (each a polygon, corners counter-clockwise seen from above: edge 0 faces -Z, 1 +X, 2 +Z, 3 -X)
/// with shared corners, so wall corners are found as the game finds them; rectangles that share a whole edge are neighbours.
/// </summary>
sealed class Synth(ZoneCoordinate zone)
{
    readonly List<Vector3> _vertices = [];
    readonly Dictionary<(float, float, float), int> _index = [];
    readonly List<int[]> _polygons = [];
    readonly List<byte> _areas = [];
    readonly List<string?> _doors = [];
    public readonly ZoneCoordinate Zone = zone;
    public readonly float Ox = (float)WorldLayout.ZoneOrigin(zone).X, Oz = (float)WorldLayout.ZoneOrigin(zone).Z;

    /// <summary>A rectangle (zone-relative), height <paramref name="y"/>; returns its polygon.</summary>
    public int Rect(float x0, float z0, float x1, float z1, float y = 0, byte area = NavArea.Ground, string? door = null)
    {
        _polygons.Add([V(x0, y, z0), V(x1, y, z0), V(x1, y, z1), V(x0, y, z1)]);
        _areas.Add(area);
        _doors.Add(door);
        return _polygons.Count - 1;
    }

    /// <summary>A room split at the given cuts (zone-relative); returns its polygons.</summary>
    public List<int> Room(float[] xs, float[] zs, float y = 0)
    {
        var cells = new List<int>();
        for (int j = 0; j + 1 < zs.Length; j++)
            for (int i = 0; i + 1 < xs.Length; i++) cells.Add(Rect(xs[i], zs[j], xs[i + 1], zs[j + 1], y));
        return cells;
    }

    int V(float x, float y, float z)
    {
        var key = (Ox + x, y, Oz + z);
        if (_index.TryGetValue(key, out int i)) return i;
        _vertices.Add(new(Ox + x, y, Oz + z));
        return _index[key] = _vertices.Count - 1;
    }

    /// <summary>The middle of polygon <paramref name="p"/> (world position).</summary>
    public Vector3 Middle(int p) => (_vertices[_polygons[p][0]] + _vertices[_polygons[p][2]]) / 2;

    /// <summary>The mesh: neighbours where two rectangles share a whole edge (same two corners).</summary>
    public ZoneNavMesh Build()
    {
        var edges = new Dictionary<(int, int), (int Polygon, int Edge)>();
        var neighbours = _polygons.Select(p => new[] { -1, -1, -1, -1 }).ToArray();
        for (int p = 0; p < _polygons.Count; p++)
            for (int k = 0; k < 4; k++)
            {
                int a = _polygons[p][k], b = _polygons[p][(k + 1) % 4];
                if (edges.TryGetValue((b, a), out var other))
                {
                    neighbours[p][k] = other.Polygon;
                    neighbours[other.Polygon][other.Edge] = p;
                }
                else edges[(a, b)] = (p, k);
            }

        var mesh = new ZoneNavMesh
        {
            ZoneX = Zone.X,
            ZoneZ = Zone.Y,
            Vertices = [.. _vertices],
            Polygons = [.. _polygons],
            Neighbours = neighbours,
            Areas = [.. _areas],
            Kept = Enumerable.Repeat(true, _polygons.Count).ToArray(),
            BoundsMin = new(Ox, Oz),
            BoundsMax = new(Ox + WorldLayout.ZoneSize, Oz + WorldLayout.ZoneSize),
        };
        var ids = _doors.Where(d => d is not null).Distinct().ToArray();
        if (ids.Length > 0)
        {
            Set(mesh, nameof(ZoneNavMesh.DoorIds), ids);
            Set(mesh, nameof(ZoneNavMesh.DoorOf), _doors.Select(d => d is null ? -1 : Array.IndexOf(ids, d)).ToArray());
        }
        return mesh;
    }

    static void Set(object o, string property, object value) => o.GetType().GetProperty(property)!.GetSetMethod(true)!.Invoke(o, [value]);
}
