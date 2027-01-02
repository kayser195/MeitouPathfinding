using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Short hops of large animals (3.1.0). A herd's follower asks for a way to its place beside the leader, 20 to 250 units off. Where a swamp turtle's
/// width has no way there the search looks at everything around it, up to the game's limit of 100,000 polygons and up to five times a request: 50 to
/// 240 ms each, half of all path polygons near swamps. A way that long is none for a hop, so such a search ends at <see cref="HopLimit"/> and the
/// animal goes to the nearest place found, as after the game's own limit.
/// </summary>
public static partial class PathFixes
{
    /// <summary>The footprint from which a walker is a large animal, the longest hop, and the polygons its search looks at.</summary>
    const float HopRadius = 10, HopReach = 600;

    /// <inheritdoc cref="HopRadius"/>
    const int HopLimit = 15000;

    /// <summary>The limit of the search that runs on this thread.</summary>
    [ThreadStatic] static int t_limit;

    static void SearchPrefix(Vector3 __1, Vector3 __3, NavAgent __4, long __6, object? __7)
    {
        bool hop = __7 is null && __6 == 0 && __4.Radius >= HopRadius && ((Applied ?? PathFix.None) & s_available & PathFix.Hops) != 0
            && Vector2.DistanceSquared(Flat(__1), Flat(__3)) < HopReach * HopReach;
        t_limit = hop ? HopLimit : NavQuery.MaxIterations;
    }

    static void SearchPostfix() => t_limit = NavQuery.MaxIterations;

    static bool IsLimit(CodeInstruction c) => c.opcode == OpCodes.Ldc_I4 && c.operand is NavQuery.MaxIterations or NavQuery.MaxIterations + 1;

    static IEnumerable<CodeInstruction> SearchTranspiler(IEnumerable<CodeInstruction> code)
    {
        foreach (var c in code)
        {
            if (IsLimit(c)) (c.opcode, c.operand) = (OpCodes.Call, (int)c.operand == NavQuery.MaxIterations ? s_limit : s_past);
            yield return c;
        }
    }

    static readonly MethodInfo s_limit = AccessTools.Method(typeof(PathFixes), nameof(SearchLimit)), s_past = AccessTools.Method(typeof(PathFixes), nameof(PastLimit));

    static int SearchLimit() => t_limit == 0 ? NavQuery.MaxIterations : t_limit;

    /// <summary>What a search that met its limit counts.</summary>
    static int PastLimit()
    {
        if (t_limit == HopLimit) Act(PathFix.Hops);
        return SearchLimit() + 1;
    }
}
