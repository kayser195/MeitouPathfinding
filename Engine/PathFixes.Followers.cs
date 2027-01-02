using System.Numerics;
using Meitou.Simulation;

namespace MeitouPathfinding.Engine;

/// <summary>The fixes between a leader and those that follow it.</summary>
public static partial class PathFixes
{
    #region Fewer asks

    /// <summary>The share of the way left that a follower's place must have moved before it asks for a new path.</summary>
    const float AskShare = 0.15f;

    /// <summary>The fixes of the world whose follower is thinking on this thread (AskFollowPath is not given the world).</summary>
    [ThreadStatic] static PathFix t_following;

    static void ThinkFollowPrefix(World __0) => t_following = OnIn(__0);

    /// <summary>A follower on its way, far from its place, asks for a new path only when that place moved by a share of the way left, not at every 20.</summary>
    static bool AskFollowPrefix(ref CharacterHot __0, bool __3, Vector2 __4, float __5)
    {
        if (!__3 || (t_following & PathFix.Followers) == 0 || Vector2.Distance(__4, __0.Goal) >= AskShare * __5) return true;
        Act(PathFix.Followers);
        return false;
    }

    #endregion

    #region Waiting

    /// <summary>The gap from which a leader slows down to the last follower's speed.</summary>
    public const float WaitFrom = 120;

    /// <summary>The gap at which it is slowest.</summary>
    public const float WaitFull = 500;

    /// <summary>How much slower than that follower it then is.</summary>
    const float WaitShare = 0.4f;

    /// <summary>A follower farther off than this is not waited for.</summary>
    public const float WaitLost = 4000;

    /// <summary>The slowest a leader goes.</summary>
    const float WaitLeast = 10;

    /// <summary>In one tick: by a leader's slot, the gap to the last of those told to follow it and that one's top speed.</summary>
    sealed record Behind(long Tick, Dictionary<int, (float Gap, float Speed)> Of);

    /// <summary>One of the player's characters that others are told to follow goes slower while the last of them falls behind.</summary>
    static void SpeedPostfix(World __0, int __1, CharacterCold __4, ref float __result)
    {
        if (!__4.IsPlayer || __4.InCombat || StateOf(__0) is not { } state || (state.On & s_available & PathFix.Wait) == 0) return;
        try
        {
            // Looked up anew every tick from the last tick's places, so every machine has the same.
            var behind = state.Behind;
            if (behind is null || behind.Tick != __0.Tick)
                lock (state.Gate)
                    if ((behind = state.Behind) is null || behind.Tick != __0.Tick) state.Behind = behind = Look(__0);
            if (behind.Of.TryGetValue(__1, out var last) && Eased(__result, last.Gap, last.Speed) is var eased && eased < __result)
            {
                __result = eased;
                Act(PathFix.Wait);
            }
        }
        catch (Exception e)
        {
            Fault(PathFix.Wait, e);
        }
    }

    /// <summary>The speed of a leader that wants <paramref name="speed"/>, with its last follower <paramref name="gap"/> behind and as fast as <paramref name="follower"/>.</summary>
    public static float Eased(float speed, float gap, float follower)
    {
        if (gap is < WaitFrom or > WaitLost) return speed;
        float part = Math.Clamp((gap - WaitFrom) / (WaitFull - WaitFrom), 0, 1);
        return MathF.Min(speed, MathF.Max(follower * (1 - WaitShare * part), WaitLeast));
    }

    static Behind Look(World world)
    {
        var table = world.Characters;
        var previous = table.Previous;
        var of = new Dictionary<int, (float Gap, float Speed)>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { IsPlayer: true } cold || cold.FollowOrder.IsNone || !table.IsAlive(cold.FollowOrder)) continue;

            int leader = cold.FollowOrder.Slot;
            float gap = Vector2.Distance(Flat(previous[slot].Position), Flat(previous[leader].Position));
            if (gap <= WaitLost && (!of.TryGetValue(leader, out var was) || gap > was.Gap)) of[leader] = (gap, previous[slot].MaxSpeed);
        }
        return new Behind(world.Tick, of);
    }

    #endregion
}
