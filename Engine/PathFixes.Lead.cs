using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Leaders get through (3.1.0). Out of a fight everyone puts itself out of the bodies it overlaps. The leader of a herd of large animals that turns
/// round stands in the middle of it, and its followers' bodies pushed it about for a minute and more: it walks half a unit a tick and is pushed up
/// to ten. With this the leader on its way takes no push from its own squad; the others still put themselves out of it, so they make way.
/// </summary>
public static partial class PathFixes
{
    /// <summary>The squad of the leader that steps on this thread plus one; 0: no leader on its way.</summary>
    [ThreadStatic] static int t_leadsPlusOne;

    static void StepBodyPrefix(World __0, int __1, in CharacterHot __2, CharacterCold __4)
    {
        t_leadsPlusOne = 0;
        if (__4.SquadId < 0 || __4.InCombat || (__2.Flags & (ushort)MoveFlags.HasPath) == 0 || (OnIn(__0) & PathFix.Lead) == 0) return;
        if (__2.Task == (byte)CharacterTask.Follow || __0.Squads.Find(__4.SquadId) is not { } squad || squad.Members.Count < 2) return;
        if (squad.Leader == __0.Characters.IdOf(__1)) t_leadsPlusOne = __4.SquadId + 1;
    }

    static void StepBodyFinalizer() => t_leadsPlusOne = 0;

    static bool NotePushPrefix(CharacterCold? __1) => !Makes(__1);

    static bool InTheWayPrefix(CharacterCold __1, ref bool __result)
    {
        if (!Makes(__1)) return true;
        __result = false;
        return false;
    }

    /// <summary>Whether <paramref name="them"/> makes way: one of the stepping leader's own squad, not lying down.</summary>
    static bool Makes(CharacterCold? them)
    {
        if (t_leadsPlusOne == 0 || them is null || them.SquadId != t_leadsPlusOne - 1 || them.InCombat || them.Medical is { Prone: true }) return false;
        Act(PathFix.Lead);
        return true;
    }
}
