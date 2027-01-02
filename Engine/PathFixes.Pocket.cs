using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Out of a pocket (3.1.0, part of <see cref="PathFix.Free"/>). On a ledge the walkable ground can be an island: the searched part of a long path ends
/// at its edge, and the rough part leads on over a cliff. There the walker asks again and is led to the island's other end, asks again, and so on
/// for good; no step is ever refused, so the game never counts it. One given <see cref="PocketPlans"/> such paths in one small area looks round for
/// walkable ground across a short gap, and walks there over the ground when the game's own path from there gets it clearly nearer its goal.
/// </summary>
public static partial class PathFixes
{
    /// <summary>The paths with a rough part a walker is given in one area, over how many seconds, and how wide the area is.</summary>
    const int PocketPlans = 8;

    /// <inheritdoc cref="PocketPlans"/>
    const float PocketSeconds = 50, PocketReach = 300;

    /// <summary>How far off walkable ground is looked for, in what steps, how much the ground may rise or fall per unit, and how much nearer it must lead.</summary>
    const float OutFar = 320, OutStep = 4, OutSlope = 2, OutGain = 150;

    /// <summary>The places the game's path search is asked from.</summary>
    const int OutTries = 4, OutWays = 24;

    /// <summary>How long after its leader a follower may still go along.</summary>
    const float AlongSeconds = 60;

    /// <summary>The most units a second one walks out with.</summary>
    const float OutSpeed = 30;

    static long s_pockets;

    /// <summary>A walker at its step: a new path is counted, and it is sent out when it was given too many here.</summary>
    static void PocketPath(long tick, float second, IWalkability walk, in CharacterHot n, CharacterCold cold, Memo m)
    {
        if (ReferenceEquals(cold.Path, m.PocketPath)) return;
        m.PocketPath = cold.Path;
        if (cold.InCombat || cold.IsPlayer || (n.Flags & (ushort)MoveFlags.HasPath) == 0 || cold.PathExact >= cold.Path.Length || cold.FootprintRadius >= HopRadius) return;

        // One that follows something has its path's end moved all the time, which is no new path: at most one counts each second.
        if (tick < m.PocketNext) return;
        m.PocketNext = tick + (long)(1 / second);

        var me = Flat(n.Position);
        if (m.PocketSince == 0 || Vector2.Distance(me, m.PocketAt) > PocketReach) (m.PocketAt, m.Pockets, m.PocketSince, m.PocketFails) = (me, 0, tick, 0);
        if (++m.Pockets < PocketPlans || (tick - m.PocketSince) * second < PocketSeconds) return;

        // Looked for again every few paths, as its paths start at each of the island's ends in turn.
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        var way = WayOut(walk, n, cold);
        if (Interlocked.Increment(ref s_pockets) <= 5)
            s_log($"path fixes: {cold.Name} was given {m.Pockets} paths in one place at {n.Position.X:0} {n.Position.Y:0} {n.Position.Z:0}: "
                + (way is { } w ? $"crosses to {w.X:0} {w.Y:0} {w.Z:0}" : "no way across found")
                + $" ({System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:0.0} ms)");
        if (way is not { } to)
        {
            m.Pockets -= 3 << Math.Min(m.PocketFails++, 4);
            return;
        }

        (m.OutGoal, m.PocketSince, m.Along) = (n.Goal, 0, false);
        (m.SentAt, m.SentFrom, m.SentTo) = (tick, n.Position, to);
        Send(tick, second, [to], n, m);
        Act(PathFix.Free);
    }

    /// <summary>Has one walk from point to point, straight and over the ground.</summary>
    static void Send(long tick, float second, Vector3[] way, in CharacterHot n, Memo m)
    {
        float far = Vector2.Distance(Flat(n.Position), Flat(way[0]));
        for (int i = 1; i < way.Length; i++) far += Vector2.Distance(Flat(way[i - 1]), Flat(way[i]));
        m.OutUntil = tick + (long)((5 + 2 * far / MathF.Max(MathF.Min(OutSpeed, n.MaxSpeed * 0.5f), 1)) / second);
        (m.Out, m.OutWay, m.OutAt) = (way[0], way, 0);
    }

    /// <summary>A follower whose leader was sent across from close by in the last minute goes the same way: on its own it is left behind for good.</summary>
    static void PocketAlong(World world, int slot, in CharacterHot n, CharacterCold cold)
    {
        long tick = world.Tick;
        if ((tick + slot) % 30 != 0 || cold.InCombat || cold.IsPlayer || cold.SquadId < 0 || world.Squads.Find(cold.SquadId) is not { } squad
            || !world.Characters.TryResolveNext(squad.Leader, out int lead) || lead == slot || world.Characters.Cold(lead) is not { } leader
            || !s_memos.TryGetValue(leader, out var sent)) return;

        // What the leader's step wrote this very tick is not read: the steps of one tick run side by side.
        long since = tick - sent.SentAt;
        if (sent.SentAt == 0 || since < 2 || since * world.TickSeconds > AlongSeconds || Vector2.Distance(Flat(n.Position), Flat(sent.SentFrom)) > PocketReach) return;

        var m = MemoOf(cold, n.Position);
        if (m.AlongAt == sent.SentAt) return;

        m.AlongAt = sent.SentAt;
        var walk = world.Walkability;
        Vector3[]? way = Walkable(walk, n.Position, Flat(sent.SentTo), cold.FootprintRadius) ? [sent.SentTo] : WayAlong(walk, n.Position, sent.SentFrom, sent.SentTo);
        if (way is null) return;

        m.Along = true;
        Send(tick, world.TickSeconds, way, n, m);
    }

    /// <summary>The way over the island to where the leader left it and on after it; null when there is none, or it leaves the ground.</summary>
    static Vector3[]? WayAlong(IWalkability walk, Vector3 at, Vector3 from, Vector3 to)
    {
        var path = walk.FindPath(at, from);
        if (!path.Found || path.Exact < path.Points.Count || Vector2.Distance(Flat(path.Points[^1]), Flat(from)) > 15) return null;

        float far = 0;
        var last = at;
        foreach (var point in path.Points)
        {
            far += Vector2.Distance(Flat(last), Flat(point));
            last = point;
            if (far > 3 * PocketReach || MathF.Abs(walk.TerrainHeight(point.X, point.Z) - point.Y) > 6) return null;
        }
        return [.. path.Points, to];
    }

    /// <summary>Walkable ground past a short gap from which the game's path leads clearly nearer the goal than from here; else null.</summary>
    static Vector3? WayOut(IWalkability walk, in CharacterHot n, CharacterCold cold)
    {
        var me = Flat(n.Position);
        var found = new List<(float Far, Vector3 At)>();
        for (int k = 0; k < OutWays; k++)
        {
            var v = new Vector2(MathF.Cos(k * MathF.Tau / OutWays), MathF.Sin(k * MathF.Tau / OutWays));
            bool gap = false;
            for (float d = OutStep; d <= OutFar; d += OutStep)
            {
                var at = me + v * d;
                float ground = walk.TerrainHeight(at.X, at.Y);
                if (!walk.TryStand(at.X, at.Y, ground, out float y) || MathF.Abs(y - ground) > 6 || !walk.IsOnSurface(at.X, at.Y, y)) gap = true;
                else if (gap)
                {
                    // A little past the edge, so its next path starts on that ground and not on this one.
                    var on = at + v * OutStep;
                    if (walk.TryStand(on.X, on.Y, y, out float y2) && walk.IsOnSurface(on.X, on.Y, y2)) (at, y) = (on, y2);
                    if (Walkable(walk, n.Position, at, cold.FootprintRadius)) found.Add((d, new(at.X, y, at.Y)));
                    gap = false;
                }
            }
        }
        if (found.Count == 0) return null;

        // Where its path's searched part ends is as near as this ground gets it.
        float least = Vector2.Distance(Flat(n.Position), n.Goal);
        for (int i = 0; i < cold.PathExact && i < cold.Path.Length; i++) least = MathF.Min(least, Vector2.Distance(Flat(cold.Path[i]), n.Goal));
        var goal = new Vector3(n.Goal.X, cold.Path[^1].Y, n.Goal.Y);
        int tries = 0;
        foreach (var (_, at) in found.OrderBy(f => f.Far).Take(3 * OutTries))
        {
            // The island itself again, past a crack in it.
            var back = walk.FindPath(n.Position, at);
            if (back.Found && back.Exact >= back.Points.Count && Vector2.Distance(Flat(back.Points[^1]), Flat(at)) < 8) continue;
            if (++tries > OutTries) break;

            var path = walk.FindPath(at, goal);
            for (int i = 0; i < path.Points.Count && i < path.Exact; i++)
                if (Vector2.Distance(Flat(path.Points[i]), n.Goal) < least - OutGain) return at;
        }
        return null;
    }

    /// <summary>Whether the ground straight from <paramref name="from"/> to <paramref name="to"/> is nowhere too steep, under water or behind a wall.</summary>
    static bool Walkable(IWalkability walk, Vector3 from, Vector2 to, float radius)
    {
        var at = from;
        float far = Vector2.Distance(Flat(from), to);
        int steps = Math.Max((int)MathF.Ceiling(far / OutStep), 1);
        var step = (to - Flat(from)) / steps;
        if (MathF.Abs(walk.TerrainHeight(from.X, from.Z) - from.Y) > 6) return false;

        for (int i = 0; i < steps; i++)
        {
            if (walk.Slide(at, step, MathF.Min(radius, OutStep)) != step) return false;
            float x = at.X + step.X, z = at.Z + step.Y, y = walk.TerrainHeight(x, z);
            if (MathF.Abs(y - at.Y) > OutSlope * OutStep + (i == 0 ? 6 : 0) || y < MathF.Min(WorldWater.Height, from.Y - 2)) return false;
            at = new(x, y, z);
        }
        return true;
    }

    /// <summary>The step of a walker on its way out of a pocket, in place of the game's.</summary>
    static void StepOut(long tick, float dt, IWalkability walk, in CharacterHot p, ref CharacterHot n, CharacterCold cold, Memo m)
    {
        if (m.Out is not { } to) return;
        if (cold.InCombat || !n.Alive || tick > m.OutUntil
            || !m.Along && ((n.Flags & (ushort)MoveFlags.HasPath) == 0 || Vector2.Distance(n.Goal, m.OutGoal) > 50))
        {
            m.Out = null;
            return;
        }

        var way = Flat(to) - Flat(p.Position);
        float d = way.Length(), speed = MathF.Min(OutSpeed, n.MaxSpeed * 0.5f), l = MathF.Min(d, speed * dt);
        if (d < 1 && m.OutAt + 1 < m.OutWay.Length)
        {
            m.Out = m.OutWay[++m.OutAt];
            return;
        }
        if (d < 1)
        {
            m.Out = null;
            n.Position = to;
            if ((n.Flags & (ushort)MoveFlags.HasPath) != 0) n.Flags |= (ushort)MoveFlags.NeedPath;
            return;
        }

        way /= d;
        var at = Flat(p.Position) + way * l;
        n.Position = new(at.X, l >= d ? to.Y : walk.TerrainHeight(at.X, at.Y), at.Y);
        n.Yaw = MathF.Atan2(way.X, way.Y);
        n.Velocity = new(way.X * speed, 0, way.Y * speed);
    }
}
