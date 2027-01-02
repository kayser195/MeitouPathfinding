using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Out of a pocket (3.1.0, part of <see cref="PathFix.Free"/>). On a ledge the walkable ground can be an island: the searched part of a long path ends
/// at its edge and the rough part leads on over ground the game refuses. The walker asks again there, is led to the island's other end, is stopped
/// there as well, and so on for good: the game's count of blocked tries starts again at each long enough way. One stopped <see cref="PocketStopsMost"/>
/// times in one area walks the ground along its rough path to the next walkable ground, where the slope allows it and no wall is in the way.
/// </summary>
public static partial class PathFixes
{
    /// <summary>The stops in one area before a walker leaves it, the ticks between two that count, and how wide the area is.</summary>
    const int PocketStopsMost = 6, PocketEvery = 60;

    /// <inheritdoc cref="PocketStopsMost"/>
    const float PocketReach = 600;

    /// <summary>How far on walkable ground is looked for along the path, in what steps, and how much the ground may rise or fall per unit.</summary>
    const float OutFar = 500, OutStep = 4, OutSlope = 2;

    /// <summary>The most units a second one walks out with.</summary>
    const float OutSpeed = 30;

    /// <summary>A walker stopped on the rough part of its path: counted, and sent out when it was stopped here too often. True while it walks out.</summary>
    static bool PocketStop(long tick, IWalkability walk, in CharacterHot n, CharacterCold cold)
    {
        if (cold.InCombat || (n.Flags & (ushort)MoveFlags.HasPath) == 0 || n.PathCursor >= cold.Path.Length || n.PathCursor < cold.PathExact) return false;

        var m = MemoOf(cold, n.Position);
        if (m.Out is not null) return true;
        if (tick < m.PocketNext) return false;

        m.PocketNext = tick + PocketEvery;
        var me = Flat(n.Position);
        if (m.PocketStops == 0 || Vector2.Distance(me, m.PocketAt) > PocketReach) (m.PocketAt, m.PocketStops) = (me, 0);
        if (++m.PocketStops < PocketStopsMost || WayOut(walk, n, cold) is not { } to) return false;

        (m.Out, m.OutGoal, m.PocketStops) = (to, n.Goal, 0);
        m.OutUntil = tick + 150 + (long)(60 * Vector2.Distance(Flat(to), me) / MathF.Max(MathF.Min(OutSpeed, n.MaxSpeed * 0.5f), 1));
        Act(PathFix.Free);
        return true;
    }

    /// <summary>The first walkable ground past the gap its path leads over, when the ground to it can be walked; else null.</summary>
    static Vector3? WayOut(IWalkability walk, in CharacterHot n, CharacterCold cold)
    {
        Vector2 me = Flat(n.Position), a = me;
        bool gap = false;
        float gone = 0;
        for (int i = n.PathCursor; i < cold.Path.Length && gone < OutFar; i++)
        {
            var b = Flat(cold.Path[i]);
            float leg = Vector2.Distance(a, b);
            for (float d = OutStep; d < leg && gone < OutFar; d += OutStep, gone += OutStep)
            {
                var at = Vector2.Lerp(a, b, d / leg);
                float ground = walk.TerrainHeight(at.X, at.Y);
                if (!walk.TryStand(at.X, at.Y, ground, out float y) || MathF.Abs(y - ground) > 6 || !walk.IsOnSurface(at.X, at.Y, y)) gap = true;
                else if (gap) return Walkable(walk, n.Position, at, cold.FootprintRadius) ? new Vector3(at.X, y, at.Y) : null;
            }
            a = b;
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
        if (cold.InCombat || !n.Alive || (n.Flags & (ushort)MoveFlags.HasPath) == 0 || tick > m.OutUntil || Vector2.Distance(n.Goal, m.OutGoal) > 50)
        {
            m.Out = null;
            return;
        }

        var way = Flat(to) - Flat(p.Position);
        float d = way.Length(), speed = MathF.Min(OutSpeed, n.MaxSpeed * 0.5f), l = MathF.Min(d, speed * dt);
        if (d < 1)
        {
            m.Out = null;
            n.Position = to;
            n.Flags |= (ushort)MoveFlags.NeedPath;
            return;
        }

        way /= d;
        var at = Flat(p.Position) + way * l;
        n.Position = new(at.X, l >= d ? to.Y : walk.TerrainHeight(at.X, at.Y), at.Y);
        n.Yaw = MathF.Atan2(way.X, way.Y);
        n.Velocity = new(way.X * speed, 0, way.Y * speed);
    }
}
