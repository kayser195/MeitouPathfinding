using System.Numerics;
using System.Runtime.CompilerServices;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Far trips with no route (3.1.0, part of <see cref="PathFix.Hops"/>). A search over the terrain grid looks at 3,000,000 cells at most: a patrol sent
/// across the whole world met that limit, got no route, and asked again every few seconds, 0.85 s of work each time. Such a start and goal are
/// remembered: trips from and to close by get the same answer at once, and every <see cref="DeadAsks"/> asks the game looks again.
/// </summary>
public static partial class PathFixes
{
    /// <summary>The shortest trip remembered.</summary>
    const float DeadTrip = 50000;

    /// <summary>How near to a remembered start and goal a trip counts as the same one.</summary>
    const float DeadFrom = 500, DeadTo = 10000;

    /// <summary>The asks answered from memory before the game looks again, and the trips remembered.</summary>
    const int DeadAsks = 100, DeadMost = 32;

    sealed class DeadTripNote
    {
        public Vector2 From, To;
        public int Asks;
    }

    static readonly ConditionalWeakTable<NavmeshWalkability, List<DeadTripNote>> s_dead = new();

    /// <summary>The game searches a far trip on this thread, and its answer is to be looked at.</summary>
    [ThreadStatic] static bool t_farTrip;

    static bool IsFar(Vector3 from, Vector3 to) => Vector2.DistanceSquared(Flat(from), Flat(to)) >= DeadTrip * DeadTrip;

    static bool DeadPrefix(NavmeshWalkability __instance, Vector3 __0, Vector3 __1, Func<Vector3, bool>? __3, ref List<Vector3> __result)
    {
        t_farTrip = false;
        if (__3 is not null || !IsFar(__0, __1) || (OnIn(__instance) & PathFix.Hops) == 0) return true;

        if (s_dead.TryGetValue(__instance, out var notes))
        {
            lock (notes)
            {
                int i = notes.FindIndex(n => Vector2.Distance(n.From, Flat(__0)) < DeadFrom && Vector2.Distance(n.To, Flat(__1)) < DeadTo);
                if (i >= 0 && ++notes[i].Asks <= DeadAsks)
                {
                    __result = [];
                    Act(PathFix.Hops);
                    return false;
                }
                if (i >= 0) notes.RemoveAt(i);
            }
        }
        t_farTrip = true;
        return true;
    }

    static void DeadPostfix(NavmeshWalkability __instance, Vector3 __0, Vector3 __1, List<Vector3> __result)
    {
        bool looked = t_farTrip;
        t_farTrip = false;
        if (!looked || __result.Count > 0) return;

        var notes = s_dead.GetOrCreateValue(__instance);
        lock (notes)
        {
            if (notes.Count >= DeadMost) notes.RemoveAt(0);
            notes.Add(new() { From = Flat(__0), To = Flat(__1) });
        }
    }
}
