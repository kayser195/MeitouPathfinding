using System.Reflection;
using HarmonyLib;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Room at edges (3.1.0). A path's corners keep the walker's footprint from a wall or a drop, never past the middle of the way between: on stairs 18
/// wide a human's line runs 4 from the side, at the very edge. With this they keep more where there is room, still never past the middle.
/// Which ways are wide enough is the search's, unchanged.
/// </summary>
public static partial class PathFixes
{
    /// <summary>How much more room a corner keeps than the walker's footprint, and the most it is.</summary>
    const float RoomShare = 1.75f, RoomMost = 4;

    static bool ReadsRadius(CodeInstruction c) => c.operand is MethodInfo { Name: "get_Radius" } m && m.DeclaringType == typeof(NavAgent);

    static IEnumerable<CodeInstruction> PortalsTranspiler(IEnumerable<CodeInstruction> code)
    {
        foreach (var c in code)
        {
            yield return c;
            if (ReadsRadius(c)) yield return CodeInstruction.Call(typeof(PathFixes), nameof(RoomOf));
        }
    }

    /// <summary>The room a corner keeps for a footprint of <paramref name="radius"/>. A search knows no world: the switches of the one that runs count.</summary>
    static float RoomOf(float radius) => ((Applied ?? PathFix.None) & s_available & PathFix.Room) == 0 ? radius : MathF.Min(radius * RoomShare, radius + RoomMost);
}
