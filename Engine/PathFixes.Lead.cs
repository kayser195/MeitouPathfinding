using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Out of a jam (3.1.0), two fixes around one character's step.
/// <para><see cref="PathFix.Lead"/>: out of a fight everyone puts itself out of the bodies it overlaps. The leader of a herd of large animals that
/// turns round stands in the middle of it, and its followers' bodies pushed it about for a minute and more: it walks half a unit a tick and is
/// pushed up to ten. With this the leader on its way takes no push from its own squad; the others still put themselves out of it, so they make way.</para>
/// <para><see cref="PathFix.Free"/>: the game counts a walk as stalled when it stays within a step or two for five seconds; one thrown to and fro
/// a little wider, at a wall or in a crowd, was never counted and did so for minutes. One that got no nearer its goal for that long follows the
/// line of its path's searched part for a moment, past walls its footprint rubs at and bodies.</para>
/// </summary>
public static partial class PathFixes
{
    /// <summary>The squad of the leader that steps on this thread, plus one; 0: no leader on its way.</summary>
    [ThreadStatic] static int t_leadsPlusOne;

    /// <summary>The walker that steps on this thread follows its path's line.</summary>
    [ThreadStatic] static bool t_free;

    static void StepBodyPrefix(World __0, int __1, in CharacterHot __2, CharacterCold __4)
    {
        (t_leadsPlusOne, t_free) = (0, false);
        if (__4.InCombat || (__2.Flags & (ushort)MoveFlags.HasPath) == 0 || __2.Task == (byte)CharacterTask.Follow) return;

        var on = OnIn(__0);
        if ((on & PathFix.Free) != 0 && s_memos.TryGetValue(__4, out var m)) t_free = m.FreeUntil > __0.Tick;
        if ((on & PathFix.Lead) != 0 && __4.SquadId >= 0 && __0.Squads.Find(__4.SquadId) is { Members.Count: > 1 } squad
            && squad.Leader == __0.Characters.IdOf(__1)) t_leadsPlusOne = __4.SquadId + 1;
    }

    static void StepBodyPostfix(World __0, int __1, in CharacterHot __2, ref CharacterHot __3, CharacterCold __4)
    {
        if ((OnIn(__0) & PathFix.Free) == 0) return;
        try
        {
            if (s_memos.TryGetValue(__4, out var m) && m.Out is not null)
            {
                StepOut(__0.Tick, __0.StepTicks(__1) * __0.TickSeconds, __0.Walkability, __2, ref __3, __4, m);
                return;
            }
            if ((__3.Flags & (ushort)MoveFlags.HasPath) != 0 && __4.PathExact < __4.Path.Length)
                PocketPath(__0.Tick, __0.TickSeconds, __0.Walkability, __3, __4, m ?? MemoOf(__4, __2.Position));
            if (__2.Task == (byte)CharacterTask.Follow)
            {
                PocketAlong(__0, __1, __3, __4);
                return;
            }
            if (__4.InCombat || !OnPath(__3, __4)) return;
            if (Watch(__0.Tick, __0.TickSeconds, __0.StepTicks(__1), __2, __3, __4)) EndWalk(__0, __1);
        }
        catch (Exception e)
        {
            Fault(PathFix.Free, e);
        }
    }

    static void StepBodyFinalizer() => (t_leadsPlusOne, t_free) = (0, false);

    static bool NotePushPrefix(CharacterCold? __1) => !t_free && !Makes(__1);

    static bool InTheWayPrefix(CharacterCold __1, ref bool __result)
    {
        if (!t_free && !Makes(__1)) return true;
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

    /// <summary>The ticks between two looks at a walk.</summary>
    const int WatchEvery = 30;

    /// <summary>The seconds of walking without getting on after which a walker is freed, and for how long.</summary>
    const float WatchFor = 8, FreeFor = 4;

    /// <summary>The seconds without getting on at its goal after which a walk is over.</summary>
    const float EndFor = 15;

    /// <summary>The share of its speed that counts as getting on, and how far from where it was it has left the spot.</summary>
    const float WatchShare = 0.15f, WatchLeave = 120;

    /// <summary>A freed walker no farther than this (and its footprint) beside its path's line goes back onto it.</summary>
    const float FreeBeside = 15;

    /// <summary>Times one is freed on one spot.</summary>
    const int FreeTimes = 5;

    /// <returns>Whether its walk is over: it has stood at its goal for a while and cannot get onto it.</returns>
    static bool Watch(long tick, float second, int ticks, in CharacterHot p, in CharacterHot n, CharacterCold cold)
    {
        // Only steps it means to take count: one that waits is not stuck. Its velocity is the one it wants.
        float speed = new Vector2(p.Velocity.X, p.Velocity.Z).Length();
        if (speed < 3) return false;

        var m = MemoOf(cold, p.Position);
        m.WatchTicks += ticks;
        if (tick < m.LookAt) return false;

        m.LookAt = tick + WatchEvery;
        float left = Vector2.Distance(Flat(n.Position), Flat(cold.Path[n.PathCursor]));
        for (int i = n.PathCursor + 1; i < cold.Path.Length; i++) left += Vector2.Distance(Flat(cold.Path[i - 1]), Flat(cold.Path[i]));

        float walked = m.WatchTicks * second;
        bool away = m.WatchLeft < 0 || Vector2.Distance(n.Goal, m.WatchGoal) > 50 || Vector3.Distance(n.Position, m.WatchAt) > WatchLeave;
        if (away || walked > 2 && m.WatchLeft - left > WatchShare * speed * walked)
        {
            if (away) m.Frees = 0;
            (m.WatchGoal, m.WatchAt, m.WatchLeft, m.WatchTicks) = (n.Goal, n.Position, left, 0);
            return false;
        }

        // A place drawn without a height can lie on a roof or a wall top: the walker at its foot is as near as it gets.
        float near = 2 * cold.FootprintRadius + 10;
        if (walked >= EndFor && !cold.IsPlayer && n.Task == (byte)CharacterTask.GoTo && Vector2.Distance(Flat(n.Position), n.Goal) < near
            && (float.IsNaN(cold.GoalHeight) || cold.GoalHeightAt != n.Goal))
        {
            m.WatchLeft = -1;
            Act(PathFix.Free);
            return true;
        }
        if (walked < WatchFor || left < near) return false;

        m.WatchTicks = 0;
        if (m.Frees++ >= FreeTimes) return false;
        m.FreeUntil = tick + (long)(FreeFor / second);
        Act(PathFix.Free);
        return false;
    }

    /// <summary>Ends a walk as the end of its path does. In a method of its own: a client without it turns off this fix alone.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void EndWalk(World world, int slot) => MovementSystem.FinishWalk(world, slot);

    /// <summary>A freed walker's step at a wall: along its path's line, which lies on the walkable ground all along.</summary>
    static bool AlongOwnLine(IWalkability walk, Vector3 from, in CharacterHot n, CharacterCold cold, ref Vector2 step, float dt)
    {
        if (!t_free || !OnPath(n, cold)) return false;

        Vector2 me = Flat(from), b = Flat(cold.Path[n.PathCursor]), a = Flat(n.PathCursor > 0 ? cold.Path[n.PathCursor - 1] : cold.PathStart);
        float leg = Vector2.Distance(a, b), l = n.MaxSpeed * dt * 0.5f;
        var dir = leg < 1e-3f ? Vector2.Zero : (b - a) / leg;
        float on = Math.Clamp(Vector2.Dot(me - a, dir), 0, leg);
        float beside = Vector2.Distance(a + dir * on, me);
        if (beside > FreeBeside + cold.FootprintRadius) return false;

        var to = a + dir * MathF.Min(on + MathF.Max(l, 10 - beside), leg) - me;
        float d = to.Length();
        if (d < 1e-3f) return false;

        var own = to / d * MathF.Min(l, d);
        if (!walk.TryStand(from.X + own.X, from.Z + own.Y, from.Y, out _)) return false;
        step = own;
        return true;
    }
}
