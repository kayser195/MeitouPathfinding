using System.Runtime.InteropServices;
using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Far routes (3.1.0). The costs in the navmesh search reach only trips planned in one search; a long trip goes by the roads or the terrain grid,
/// which know no towns, and its searched legs are left alone so they do not fight that plan. So the plan itself is changed: where a planned route
/// runs through a counted town or acid water, that stretch is asked for again round it, and taken when it costs less at the layer's own factors.
/// Nothing is forbidden, and a route that touches neither stays the game's own, untouched.
/// </summary>
public static partial class HazardLayer
{
    /// <summary>How far apart a route is looked at, and the least stretch through a hazard that is worth a search.</summary>
    const float FarStep = 120, FarLeast = 240;

    /// <summary>How far before and after the hazard the way round may leave the route.</summary>
    const float FarLead = 1500;

    /// <summary>Stretches nearer to each other than this are gone round in one.</summary>
    const float FarJoin = 2000;

    /// <summary>A way round is taken when it costs less than this share of the way through: a near tie would flip when the route is planned again.</summary>
    const float FarGain = 0.9f;

    /// <summary>The stretches of one route looked at.</summary>
    const int FarTries = 4;

    /// <summary>The height under which water is deep (the game's surface at 100, deep from 15 under it).</summary>
    const float FarDeep = 85;

    delegate List<Vector3> FarRough(NavmeshWalkability nav, Vector3 from, Vector3 to, NavAgent agent, Func<Vector3, bool>? shut);

    static FarRough? s_farRough;
    [ThreadStatic] static bool t_far;
    static long s_farRoutes, s_farTouched, s_farRound, s_farFaults;

    /// <summary>Far routes looked at, those through a hazard, and the ways round taken.</summary>
    public static (long Routes, long Touched, long Round) FarCounters => (Read(ref s_farRoutes), Read(ref s_farTouched), Read(ref s_farRound));

    /// <summary>Patches the far planners; what is missing (null: nothing). The rest of the layer does not need it.</summary>
    static string? InstallFar(Harmony harmony)
    {
        if (Gate.MissingFrom(typeof(HazardLayer), [nameof(FarRoughPostfix), nameof(FarRoadPostfix), nameof(Round)]) is { } gone) return gone;

        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        MethodInfo? Named(string name, string parameters) => typeof(NavmeshWalkability).GetMethods(any)
            .FirstOrDefault(m => m.Name == name && string.Join(" ", m.GetParameters().Select(p => p.ParameterType.Name)) == parameters);
        if (Named("Rough", "Vector3 Vector3 NavAgent Func`2") is not { } rough || rough.ReturnType != typeof(List<Vector3>)) return "NavmeshWalkability.Rough no longer fits";

        s_farRough = rough.CreateDelegate<FarRough>();
        harmony.Patch(rough, postfix: Hook(nameof(FarRoughPostfix), Priority.Low));
        if (Named("BuildRoadWaypoints", "NavWorld Vector3 Vector3 List`1 NavAgent Boolean") is not { } roads || !IsPointAndWidth(roads.ReturnType.GetElementType()))
            return "NavmeshWalkability.BuildRoadWaypoints no longer fits (roads go through hazards)";

        harmony.Patch(roads, postfix: Hook(nameof(FarRoadPostfix)));
        return null;
    }

    /// <summary>Whether a road point is a place and a width and nothing else, so an array of them reads as one of four floats each.</summary>
    static bool IsPointAndWidth(Type? t)
    {
        if (t is not { IsValueType: true }) return false;
        var fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).OrderBy(f => f.MetadataToken).ToArray();
        return fields.Length == 2 && fields[0].FieldType == typeof(Vector3) && fields[1].FieldType == typeof(float) && !t.IsAutoLayout;
    }

    static void FarRoughPostfix(NavmeshWalkability __instance, NavAgent __2, Func<Vector3, bool>? __3, ref List<Vector3> __result)
    {
        if (t_far || !FarOn || __3 is not null || __2 is null || t_context is not { } c || __result.Count < 2) return;
        try
        {
            var route = new List<Vector4>(__result.Count);
            foreach (var p in __result) route.Add(new(p, 0));
            if (Round(c, route, WaterOf(__2), __instance.TerrainHeight, (a, b, bad) => s_farRough!(__instance, a, b, __2, bad)))
                __result = [.. route.Select(p => p.AsVector3())];
        }
        catch (Exception e)
        {
            FarFault("a far route", e);
        }
    }

    static void FarRoadPostfix(NavmeshWalkability __instance, Vector3 __1, NavAgent __4, ref Array __result)
    {
        if (t_far || !FarOn || __4 is null || t_context is not { } c || __result.Length < 1) return;
        try
        {
            // The array is the game's own of (place, width): read as four floats each, checked at the start.
            var points = Points(__result);
            var route = new List<Vector4>(points.Length + 1) { new(__1, 0) };
            foreach (var p in points) route.Add(p);
            if (!Round(c, route, WaterOf(__4), __instance.TerrainHeight, (a, b, bad) => s_farRough!(__instance, a, b, __4, bad))) return;

            var made = Array.CreateInstance(__result.GetType().GetElementType()!, route.Count - 1);
            var into = Points(made);
            for (int i = 1; i < route.Count; i++) into[i - 1] = route[i];
            __result = made;
        }
        catch (Exception e)
        {
            FarFault("a road route", e);
        }
    }

    /// <summary>The road points of an array <see cref="IsPointAndWidth"/> was asked about, as four floats each.</summary>
    internal static Span<Vector4> Points(Array points) =>
        MemoryMarshal.CreateSpan(ref Unsafe.As<byte, Vector4>(ref MemoryMarshal.GetArrayDataReference(points)), points.Length);

    /// <summary>A fault in this part: after three only this part is off, and far routes are the game's.</summary>
    internal static void FarFault(string where, Exception e)
    {
        long n = Interlocked.Increment(ref s_farFaults);
        if (n <= FaultLimit) s_log($"hazard layer: fault in {where}: {e}");
        if (n == FaultLimit) s_log($"hazard layer: far routes round towns and acid water turned off for the session after {n} faults, the rest runs on.");
    }

    static bool FarOn => s_on && Read(ref s_farFaults) < FaultLimit;

    static float WaterOf(NavAgent agent) => agent.Water.IsSet ? MathF.Max(1, agent.Water.Deep) : 7;

    /// <summary>
    /// Changes <paramref name="route"/> (from its first point; the fourth number of a point is the road's width) where it runs through a hazard
    /// that counts for <paramref name="c"/> and a way round costs less; whether it did. <paramref name="rough"/>: the terrain grid's route round
    /// the places the last argument names.
    /// </summary>
    internal static bool Round(HazardContext c, List<Vector4> route, float water, Func<float, float, float> ground,
        Func<Vector3, Vector3, Func<Vector3, bool>, List<Vector3>> rough)
    {
        Interlocked.Increment(ref s_farRoutes);
        var s = c.Snapshot;
        var sites = new List<HazardSite>();
        if (s.Settings.Towns && c.Faction >= 0 && c.Faction < s.Hostile.Length)
            foreach (int i in s.Hostile[c.Faction])
                if (Array.BinarySearch(c.Exempt, i) < 0) sites.Add(s.Geometry.Sites[i]);
        bool acid = s.Settings.AcidWater && !c.Immune && s.Geometry.AnyAcid;
        if (!sites.Exists(t => Near(route, t)) && !acid) return false;

        bool Town(float x, float z)
        {
            foreach (var t in sites)
                if ((x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z) <= t.Radius * t.Radius) return true;
            return false;
        }
        bool Acid(float x, float z) => acid && s.Geometry.AcidAt(x, z) > 0 && ground(x, z) < FarDeep;
        bool Bad(Vector3 p) => Town(p.X, p.Z) || Acid(p.X, p.Z);
        float Cost(List<Vector3> way)
        {
            float sum = 0;
            foreach (var (p, l) in Walk(way))
                sum += l * (ground(p.X, p.Z) < FarDeep ? water : 1) * (Town(p.X, p.Z) ? s.Settings.Town : 1) * (Acid(p.X, p.Z) ? s.Settings.Acid : 1);
            return sum;
        }

        bool changed = false, touched = false;
        float done = 0;
        for (int k = 0; k < FarTries; k++)
        {
            // The next stretch through a hazard after what was looked at already.
            float along = 0, first = -1, last = -1, inside = 0;
            foreach (var (p, l) in Walk(route.ConvertAll(q => q.AsVector3())))
            {
                float at = along + l / 2;
                along += l;
                if (at < done || !Bad(p)) continue;
                if (last >= 0 && at - last > FarJoin) break;
                if (first < 0) first = at;
                last = at;
                inside += l;
            }
            if (first < 0) break;
            float total = Length(route);
            float a = MathF.Max(done, first - FarLead), b = MathF.Min(total, last + FarLead);
            done = last + FarStep;
            if (inside < FarLeast) continue;
            touched = true;

            // Nothing to gain where the walker, or the goal, is in it already.
            while (a < first && Bad(At(route, a).Point)) a += FarStep;
            while (b > last && Bad(At(route, b).Point)) b -= FarStep;
            if (a >= first || b <= last) continue;

            var (from, i) = At(route, a);
            var (to, j) = At(route, b);
            var through = new List<Vector3> { from };
            for (int n = i; n < j; n++) through.Add(route[n].AsVector3());
            through.Add(to);

            // No way round leaves the places a way that cheap can touch; without this a search that finds none looks at the whole map (1.4 s).
            float most = Cost(through) * FarGain;
            if (Across(from, to) >= most) continue;

            bool Shut(Vector3 p) => Across(from, p) + Across(p, to) > most || Bad(p);
            List<Vector3> round;
            t_far = true;
            try
            {
                round = rough(from, to, Shut);
            }
            finally
            {
                t_far = false;
            }
            if (round.Count < 2 || Cost(round) >= most) continue;

            Vector3 before = route[i - 1].AsVector3(), after = route[j].AsVector3();
            // The points i to j - 1 lay on the stretch; what comes after it starts at b.
            route.RemoveRange(i, j - i);
            route.InsertRange(i, round.Where(p => Across(p, from) > 1 && Across(p, to) > 1).Prepend(from).Append(to)
                .Where(p => Across(p, before) > 1 && Across(p, after) > 1).Select(p => new Vector4(p, 0)));
            done = a + LengthOf(round);
            changed = true;
            Interlocked.Increment(ref s_farRound);
        }
        if (touched) Interlocked.Increment(ref s_farTouched);
        return changed;
    }

    static float LengthOf(List<Vector3> way)
    {
        float sum = 0;
        for (int i = 1; i < way.Count; i++) sum += Across(way[i - 1], way[i]);
        return sum;
    }

    static float Across(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    static float Length(List<Vector4> route) => LengthOf(route.ConvertAll(p => p.AsVector3()));

    /// <summary>The middles of steps of at most <see cref="FarStep"/> along <paramref name="way"/>, each with its length.</summary>
    static IEnumerable<(Vector3 Middle, float Length)> Walk(List<Vector3> way)
    {
        for (int i = 1; i < way.Count; i++)
        {
            float l = Across(way[i - 1], way[i]);
            int n = Math.Max(1, (int)MathF.Ceiling(l / FarStep));
            for (int k = 0; k < n; k++) yield return (Vector3.Lerp(way[i - 1], way[i], (k + 0.5f) / n), l / n);
        }
    }

    /// <summary>The place <paramref name="along"/> units along the route, and the index of the route's point after it.</summary>
    static (Vector3 Point, int Next) At(List<Vector4> route, float along)
    {
        for (int i = 1; i < route.Count; i++)
        {
            Vector3 a = route[i - 1].AsVector3(), b = route[i].AsVector3();
            float l = Across(a, b);
            if (along < l) return (Vector3.Lerp(a, b, along / l), i);
            along -= l;
        }
        return (route[^1].AsVector3(), route.Count - 1);
    }

    /// <summary>Whether the route comes into the site's disc.</summary>
    static bool Near(List<Vector4> route, HazardSite t)
    {
        var centre = new Vector2(t.X, t.Z);
        for (int i = 1; i < route.Count; i++)
        {
            Vector2 a = new(route[i - 1].X, route[i - 1].Z), d = new Vector2(route[i].X, route[i].Z) - a;
            float l2 = d.LengthSquared(), u = l2 < 1e-6f ? 0 : Math.Clamp(Vector2.Dot(centre - a, d) / l2, 0, 1);
            if (Vector2.DistanceSquared(a + d * u, centre) < t.Radius * t.Radius) return true;
        }
        return false;
    }
}
