using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>The fixes of a found route: no loops, no small kinks. They run where the game searches, on its path threads.</summary>
public static partial class PathFixes
{
    #region Hooks

    static void RoadPostfix(NavmeshWalkability __instance, ref PathResult __result)
    {
        if ((OnIn(__instance) & PathFix.Loops) == 0) return;
        try
        {
            CutLoops(__instance, ref __result);
        }
        catch (Exception e)
        {
            Fault(PathFix.Loops, e);
        }
    }

    static void FindPathPostfix(NavmeshWalkability __instance, ref PathResult __result)
    {
        if ((OnIn(__instance) & PathFix.Straight) == 0) return;
        try
        {
            Straighten(__instance, ref __result);
        }
        catch (Exception e)
        {
            Fault(PathFix.Straight, e);
        }
    }

    #endregion

    #region Loops

    /// <summary>How near a route must come back to one of its points, and the height between, on its searched part.</summary>
    const float LoopNear = 60, LoopLevel = 6;

    /// <summary>The same on its rough part, whose points lie far apart.</summary>
    const float RoughNear = 120, RoughLevel = 40;

    /// <summary>The least walking worth cutting.</summary>
    const float LoopLeast = 80;

    /// <summary>How far along the route a way back is looked for.</summary>
    const float LoopReach = 9000;

    /// <summary>A route along road points that comes back to where it already was leaves the loop out: from each point it goes straight to the
    /// farthest place of the route near it that it can see.</summary>
    static void CutLoops(NavmeshWalkability nav, ref PathResult result)
    {
        if (!result.Found || result.Points.Count < 4) return;

        IReadOnlyList<Vector3> q = result.Points;
        List<Vector3>? cut = null;
        int[]? stops = null;
        int exact = Math.Min(result.Exact, q.Count);
        for (int i = 0; i < exact - 2; i++)
        {
            var (leg, to) = WayBack(nav, q, i, exact);
            if (leg < 0) continue;

            cut ??= [.. q];
            stops ??= s_stops!(result);
            // Points i+1 to leg-1 go; "to" stands in their place before point leg.
            int gone = leg - 1 - i;
            cut.RemoveRange(i + 1, gone);
            cut.Insert(i + 1, to);
            for (int s = 0; s < (stops?.Length ?? 0); s++)
            {
                int at = stops![s] + 1;
                stops[s] = at >= leg ? stops[s] - gone + 1 : at > i ? i : stops[s];
            }
            exact = leg < exact ? exact + 1 - gone : i + 2;
            q = cut;
            Act(PathFix.Loops);
        }
        if (cut is not null) result = result with { Points = cut, Exact = result.Exact >= result.Points.Count ? result.Exact : exact };
    }

    /// <summary>The leg (by its end point) where the route comes back to point <paramref name="i"/> with the most walking saved, and the place on it; -1: none.</summary>
    static (int Leg, Vector3 To) WayBack(NavmeshWalkability nav, IReadOnlyList<Vector3> q, int i, int exact)
    {
        float along = 0, best = LoopLeast;
        int leg = -1;
        Vector3 to = default;
        for (int k = i + 1; k < q.Count && along <= LoopReach; k++)
        {
            Vector3 a = q[k - 1], b = q[k];
            float l = Vector2.Distance(Flat(a), Flat(b));
            if (k > i + 1 && l > 0)
            {
                float t = Math.Clamp(Vector2.Dot(Flat(q[i]) - Flat(a), Flat(b) - Flat(a)) / (l * l), 0, 1);
                var c = Vector3.Lerp(a, b, t);
                float d = Vector2.Distance(Flat(q[i]), Flat(c)), saved = along + l * t - d;
                bool rough = k >= exact;
                if (d <= (rough ? RoughNear : LoopNear) && MathF.Abs(c.Y - q[i].Y) <= (rough ? RoughLevel : LoopLevel) && saved > best && saved > 3 * d
                    && (!rough || OnFloor(nav, ref c, q[i].Y)) && (d < 2 || nav.LineOfSight(q[i], c, 4)))
                    (best, leg, to) = (saved, k, c);
            }
            along += l;
        }
        return (leg, to);
    }

    /// <summary>The rough part's heights are the ground's at its own points only: the floor at the place counts.</summary>
    static bool OnFloor(NavmeshWalkability nav, ref Vector3 c, float near)
    {
        if (!nav.TryStand(c.X, c.Z, near, out float y) || MathF.Abs(y - near) > RoughLevel) return false;
        c.Y = y;
        return true;
    }

    #endregion

    #region Kinks

    /// <summary>How far a left-out point may lie beside the straight line, and above or below it.</summary>
    const float KinkWide = 14, KinkLevel = 3;

    /// <summary>The room kept to both sides of the straight line.</summary>
    const float KinkRoom = 2;

    /// <summary>Small kinks of a path (the pieces of a pier stand a little out of line) are walked straight where nothing stands between.</summary>
    static void Straighten(NavmeshWalkability nav, ref PathResult result)
    {
        if (!result.Found || result.Points.Count < 3) return;

        var q = result.Points;
        int exact = Math.Min(result.Exact, q.Count);
        var keep = new List<int>(q.Count) { 0 };
        for (int i = 1; i < exact - 1; i++)
            if (!InLine(q, keep[^1], i) || !nav.LineOfSight(q[keep[^1]], q[i + 1], KinkRoom)) keep.Add(i);
        int left = exact - 1 - keep.Count;
        if (left <= 0) return;

        for (int i = Math.Max(exact - 1, 1); i < q.Count; i++) keep.Add(i);
        // Where each old point's place is now: its own, or the next kept one's.
        var now = new int[q.Count];
        for (int i = 0, at = 0; i < q.Count; i++)
        {
            while (at < keep.Count && keep[at] < i) at++;
            now[i] = at;
        }
        if (s_stops!(result) is { } stops)
            for (int s = 0; s < stops.Length; s++)
                if (stops[s] >= 0 && stops[s] + 1 < now.Length) stops[s] = now[stops[s] + 1] - 1;

        result = result with { Points = [.. keep.Select(i => q[i])], Exact = result.Exact >= q.Count ? result.Exact : now[exact] };
        Interlocked.Add(ref s_acted[Index(PathFix.Straight)], left);
    }

    /// <summary>Whether every point after <paramref name="first"/> up to <paramref name="last"/> lies close to the straight line from
    /// <paramref name="first"/> to the point after <paramref name="last"/>, and the floor rises evenly along it.</summary>
    static bool InLine(IReadOnlyList<Vector3> q, int first, int last)
    {
        Vector3 a = q[first], c = q[last + 1];
        var line = Flat(c) - Flat(a);
        float l2 = line.LengthSquared();
        if (l2 < 1) return false;

        for (int k = first + 1; k <= last; k++)
        {
            float t = Vector2.Dot(Flat(q[k]) - Flat(a), line) / l2;
            if (t is <= 0 or >= 1) return false;
            var on = Vector3.Lerp(a, c, t);
            if (Vector2.Distance(Flat(on), Flat(q[k])) > KinkWide || MathF.Abs(on.Y - q[k].Y) > KinkLevel) return false;
        }
        return true;
    }

    #endregion
}
