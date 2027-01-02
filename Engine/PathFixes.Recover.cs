using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>An NPC that stands off the walkable ground and cannot walk on is put back on it (<see cref="PathFix.Recover"/>).</summary>
public static partial class PathFixes
{
    /// <summary>The game's blocked-repath limits (MovementSystem.AsksAgainBlocked), on a path's searched part and on its rough one.</summary>
    const int BlockedLimit = 3, ProvisionalLimit = 5;

    /// <summary>The seconds between two recoveries of one walker.</summary>
    const float RecoverEvery = 60f;

    /// <summary>A walker with no walkable ground within this of its height is off it; a point of its path is on it within the second.</summary>
    const float OffMeshHeight = 6f, WaypointHeight = 3f;

    /// <summary>The farthest a recovery moves a walker along its path.</summary>
    const float RecoverReach = 30f;

    /// <summary>A walker this near beside the walkable ground is put just inside its edge.</summary>
    const float BesideReach = 5f, BesideInset = 0.5f;

    [ThreadStatic] static List<float>? t_heights;

    /// <summary>
    /// AsksAgainBlocked's prefix: an NPC whose blocked tries are used up, before the game gives its walk up. Off the walkable ground it goes back
    /// to the last point it passed that is on it, or just inside the edge it stands beside; the game then asks for a path again from there.
    /// </summary>
    static void BlockedPrefix(World __0, ref CharacterHot __1, CharacterCold __2)
    {
        if ((OnIn(__0) & PathFix.Recover) == 0 || __2.IsPlayer || __2.OrderMove) return;
        try
        {
            bool rough = __1.PathCursor >= __2.PathExact;
            if (rough ? __2.ProvisionalBlocked < ProvisionalLimit : __2.BlockedRepaths < BlockedLimit) return;

            var memo = MemoOf(__2, __1.Position);
            if (memo.RecoveredAt != long.MinValue && __0.Tick - memo.RecoveredAt < (long)MathF.Ceiling(RecoverEvery / __0.TickSeconds)) return;
            if (s_navOf?.Invoke(__0.Walkability) is not { } nav) return;

            var at = __1.Position;
            bool off = Layer(nav, at, OffMeshHeight, 2f) is null;
            if (((off ? LastGood(nav, in __1, __2) : null) ?? Beside(nav, __0.Walkability, at)) is not { } back) return;

            __1.Position = back;
            if (rough) __2.ProvisionalBlocked = 0;
            else __2.BlockedRepaths = 0;
            memo.RecoveredAt = __0.Tick;
            Act(PathFix.Recover);
        }
        catch (Exception e)
        {
            Fault(PathFix.Recover, e);
        }
    }

    /// <summary>The walkable height nearest <paramref name="at"/>'s within <paramref name="within"/> (an edge this near counts), or null.</summary>
    static float? Layer(NavmeshWalkability nav, Vector3 at, float within, float edge)
    {
        var heights = t_heights ??= [];
        heights.Clear();
        if (edge > 0) nav.World.HeightsAt(at.X, at.Z, heights, at.Y, edge);
        else nav.World.HeightsAt(at.X, at.Z, heights);
        float? best = null;
        foreach (float h in heights)
            if (MathF.Abs(h - at.Y) <= within && (best is not { } b || MathF.Abs(h - at.Y) < MathF.Abs(b - at.Y))) best = h;
        return best;
    }

    /// <summary>The last point passed (newest first, then the path's start) that is on the walkable ground and within reach, or null.</summary>
    static Vector3? LastGood(NavmeshWalkability nav, in CharacterHot n, CharacterCold cold)
    {
        for (int k = Math.Min(n.PathCursor, cold.Path.Length) - 1; k >= -1; k--)
        {
            var p = k >= 0 ? cold.Path[k] : cold.PathStart;
            if (Vector2.DistanceSquared(new Vector2(p.X, p.Z), new Vector2(n.Position.X, n.Position.Z)) > RecoverReach * RecoverReach) return null;
            if (Layer(nav, p, WaypointHeight, 2f) is { } y) return p with { Y = y };
        }
        return null;
    }

    /// <summary>For a walker with no walkable ground under its point: the point just inside the nearest edge within <see cref="BesideReach"/>, or null.</summary>
    static Vector3? Beside(NavmeshWalkability nav, IWalkability walk, Vector3 at)
    {
        if (Layer(nav, at, OffMeshHeight, 0) is not null || !nav.World.TryFindPolygon(at, BesideReach, out _, out var edge, null, OffMeshHeight)) return null;

        var inward = new Vector2(edge.X - at.X, edge.Z - at.Z);
        float length = inward.Length();
        if (length > BesideReach || MathF.Abs(edge.Y - at.Y) > OffMeshHeight) return null;

        Vector3? On(float x, float z) => walk.TryStand(x, z, edge.Y, out float y) && MathF.Abs(y - edge.Y) <= WaypointHeight ? new Vector3(x, y, z) : null;
        var inset = length > 1e-4f ? inward / length * BesideInset : Vector2.Zero;
        return On(edge.X + inset.X, edge.Z + inset.Y) ?? On(edge.X, edge.Z);
    }
}
