using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Movement;

namespace MeitouPathfinding.Engine;

/// <summary>The fixes of a walker's own step: its path's floor, corners and walls, steep ground.</summary>
public static partial class PathFixes
{
    #region Hooks

    static void PlacePostfix(World __0, in CharacterHot __2, ref CharacterHot __3, CharacterCold __4)
    {
        var on = OnIn(__0);
        if ((on & PathFix.Floors) != 0 && OnPath(__3, __4))
            try
            {
                KeepFromEdge(__0.Walkability, __2, ref __3, __4);
                KeepToFloor(__0.Walkability, __2, ref __3, __4);
            }
            catch (Exception e)
            {
                Fault(PathFix.Floors, e);
            }
        if ((on & PathFix.Corners) != 0) TurnBack(ref __3, __4);
    }

    static void WallPostfix(IWalkability __0, Vector3 __1, in CharacterHot __2, CharacterCold __3, ref Vector2 __5, float __6, ref bool __result)
    {
        var on = OnIn(__0);
        if (t_free && AlongOwnLine(__0, __1, __2, __3, ref __5, __6))
        {
            __result = true;
            return;
        }
        if ((on & PathFix.Corners) != 0)
            try
            {
                AtWall(__0, __1, __2, __3, ref __5, __6, ref __result);
            }
            catch (Exception e)
            {
                Fault(PathFix.Corners, e);
            }
        if ((on & PathFix.Floors) != 0)
            try
            {
                PastOtherFloorsWalls(__0, __1, __2, __3, ref __5, __6, ref __result);
            }
            catch (Exception e)
            {
                Fault(PathFix.Floors, e);
            }
    }

    static void HoldPostfix(World __0, ref CharacterHot __2, CharacterCold __3)
    {
        if ((OnIn(__0) & PathFix.Corners) != 0) TurnBack(ref __2, __3);
    }

    static bool HoldPrefix(World __0, int __1, ref CharacterHot __2, CharacterCold __3)
    {
        if ((OnIn(__0) & PathFix.Free) != 0)
            try
            {
                // On its way out of a pocket the path's own steps do not count.
                if (s_memos.TryGetValue(__3, out var m) && m.Out is not null) return false;
            }
            catch (Exception e)
            {
                Fault(PathFix.Free, e);
            }

        // Off the navmesh the whole path is the rough one, whose blocks the game counts apart (until 3.1.0 those walkers stood for minutes).
        if (Math.Max(__3.BlockedRepaths, __3.ProvisionalBlocked) < HeldRepaths || (OnIn(__0) & PathFix.Slopes) == 0) return true;
        try
        {
            return !WalkTheGround(__0, __1, ref __2, __3);
        }
        catch (Exception e)
        {
            Fault(PathFix.Slopes, e);
            return true;
        }
    }

    /// <summary>Whether the walker is on the searched part of a path.</summary>
    static bool OnPath(in CharacterHot n, CharacterCold cold) =>
        (n.Flags & (ushort)MoveFlags.HasPath) != 0 && n.PathCursor < cold.Path.Length && n.PathCursor < cold.PathExact;

    static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    #endregion

    #region Ledges

    /// <summary>The drop in one step that counts as a ledge.</summary>
    const float LedgeDrop = 10;

    /// <summary>How level the step along the path must stay instead.</summary>
    const float LedgeLevel = 6;

    /// <summary>How far ahead on its path the walker aims at first; then straight across to it.</summary>
    const float LedgeAhead = 25;

    /// <summary>The farthest from its path it is led back.</summary>
    const float LedgeFar = 90;

    /// <summary>A walker whose step takes it off a ledge, while the way along its own path stays level there, steps along its path instead.</summary>
    static void KeepFromEdge(IWalkability walk, in CharacterHot p, ref CharacterHot n, CharacterCold cold)
    {
        var was = p.Position;
        if (was.Y - n.Position.Y < LedgeDrop || cold.InCombat) return;

        Vector2 me = Flat(was), b = Flat(cold.Path[n.PathCursor]), a = n.PathCursor > 0 ? Flat(cold.Path[n.PathCursor - 1]) : me;
        float step = Vector2.Distance(Flat(n.Position), me), leg = Vector2.Distance(a, b);
        if (step is < 0.05f or > 12 || leg < 1e-3f) return;

        var dir = (b - a) / leg;
        float on = Math.Clamp(Vector2.Dot(me - a, dir), 0, leg);
        if (Vector2.Distance(a + dir * on, me) > LedgeFar) return;

        for (float ahead = LedgeAhead; ahead >= 0; ahead -= LedgeAhead)
        {
            var aim = a + dir * MathF.Min(on + ahead, leg) - me;
            float d = aim.Length();
            if (d < 1e-3f) continue;

            var to = me + aim / d * MathF.Min(step, d);
            if (!walk.TryStand(to.X, to.Y, was.Y, out float y) || MathF.Abs(y - was.Y) > LedgeLevel) continue;
            // Back from the very edge the floor itself may begin only a little further on.
            if (!Level(walk, to, was.Y) && !Level(walk, me + aim / d * MathF.Min(MathF.Max(step, 12), d), was.Y)) continue;

            n.Position = new(to.X, y, to.Y);
            Act(PathFix.Floors);
            return;
        }
    }

    static bool Level(IWalkability walk, Vector2 to, float height) =>
        walk.TryStand(to.X, to.Y, height, out float y) && MathF.Abs(y - height) <= LedgeLevel && walk.IsOnSurface(to.X, to.Y, y);

    #endregion

    #region Floors

    /// <summary>How far to the side of its path a walker is looked at.</summary>
    const float FloorBeside = 12;

    /// <summary>How far above or below its path it must be, and how near the path's height the other floor.</summary>
    const float FloorNear = 8;

    /// <summary>The highest step onto that floor.</summary>
    const float FloorStep = 24;

    /// <summary>Where the path's floor is looked for, from the path's height: a floor just above the stairs can be in reach of that height itself.</summary>
    static readonly float[] s_floorFrom = [0, -8, 8];

    /// <summary>A walker on its path that was put on a floor above or below the path's is set on the path's own.</summary>
    static void KeepToFloor(IWalkability walk, in CharacterHot p, ref CharacterHot n, CharacterCold cold)
    {
        var (at, was, k) = (n.Position, p.Position, n.PathCursor);
        if (at == was) return;

        var b = cold.Path[k];
        var a = k > 0 ? cold.Path[k - 1] : MemoOf(cold, was).Began;
        Vector2 leg = Flat(b) - Flat(a);
        float l2 = leg.LengthSquared(), t = l2 < 1e-6f ? 1 : Math.Clamp(Vector2.Dot(Flat(at) - Flat(a), leg) / l2, 0, 1);
        var on = Vector3.Lerp(a, b, t);
        if (MathF.Abs(on.Y - at.Y) <= FloorNear) return;
        if (MathF.Abs(on.Y - was.Y) > FloorStep + FloorNear)
        {
            BackToOwnFloor(walk, ref n, cold, on.Y);
            return;
        }
        if (Vector2.DistanceSquared(Flat(on), Flat(at)) > FloorBeside * FloorBeside) return;

        // Its own floor leads straight on to the path's next point: it is on the right one, whatever height the path's straight line has here.
        bool jumped = MathF.Abs(at.Y - was.Y) > 6;
        if (walk.LineOfSight(at, b) && (!jumped || walk.LineOfSight(was, b))) return;

        foreach (float from in s_floorFrom)
        {
            if (!walk.TryStand(at.X, at.Z, on.Y + from, out float y) || MathF.Abs(y - on.Y) > FloorNear || !walk.IsOnSurface(at.X, at.Z, y)) continue;
            if (MathF.Abs(y - on.Y) >= MathF.Abs(at.Y - on.Y) - 4 || MathF.Abs(y - was.Y) > FloorStep) return;
            if (!jumped && !walk.LineOfSight(at with { Y = y }, b)) return;

            n.Position = at with { Y = y };
            Act(PathFix.Floors);
            return;
        }
    }

    /// <summary>Too far above or below its path to step onto it, with the path's own floor there: back to the path's last point at its own height.</summary>
    static void BackToOwnFloor(IWalkability walk, ref CharacterHot n, CharacterCold cold, float pathY)
    {
        var at = n.Position;
        var m = MemoOf(cold, at);
        if (m.Backs >= 3 || n.PathCursor < 1 || MathF.Abs(pathY - at.Y) < 28) return;
        if (!walk.TryStand(at.X, at.Z, pathY - 4, out float y) || MathF.Abs(y - pathY) > FloorNear) return;

        float walked = 0;
        for (int j = n.PathCursor - 1; j >= 0 && walked < 250; j--)
        {
            var q = cold.Path[j];
            walked += Vector3.Distance(q, cold.Path[j + 1]);
            if (MathF.Abs(q.Y - at.Y) > FloorNear || Vector2.Distance(Flat(q), Flat(at)) > 200) continue;

            n.PathCursor = j;
            m.Backs++;
            Act(PathFix.Floors);
            return;
        }
    }

    /// <summary>A walker with a clear way on its own floor to its path's next point does not slide along the walls of a floor above or below it.</summary>
    static void PastOtherFloorsWalls(IWalkability walk, Vector3 from, in CharacterHot n, CharacterCold cold, ref Vector2 step, float dt, ref bool moves)
    {
        if (cold.InCombat || !OnPath(n, cold)) return;

        var next = cold.Path[n.PathCursor];
        var to = Flat(next) - Flat(from);
        float d = to.Length();
        if (d < 1) return;

        to /= d;
        float l = moves ? step.Length() : n.MaxSpeed * dt * 0.5f;
        if (l is < 1e-3f or > 12 || moves && Vector2.Dot(step / l, to) > 0.97f) return;

        var own = to * MathF.Min(l, d);
        if (!walk.TryStand(from.X + own.X, from.Z + own.Y, from.Y, out float y) || MathF.Abs(y - from.Y) > 4) return;
        if (!walk.IsOnSurface(from.X, from.Z, from.Y) || !walk.LineOfSight(from, next)) return;

        step = own;
        moves = true;
        Act(PathFix.Floors);
    }

    #endregion

    #region Corners

    /// <summary>The share of its speed under which a walker at a wall gets nowhere.</summary>
    const float RubShare = 0.3f;

    /// <summary>Steps of that in a row before it goes back.</summary>
    const int RubSteps = 8;

    /// <summary>How far back the corner may be.</summary>
    const float CornerFar = 80;

    /// <summary>How near the corner it must come.</summary>
    const float CornerTouch = 1.5f;

    /// <summary>How far it may step over onto the start of its path, the height between when that start is near, and how near that is.</summary>
    const float OverAcross = 30, OverRise = 12, OverNear = 45;

    /// <summary>
    /// A walker that gets nowhere at a wall: on its way to its path's first point (on a surface beside it, as a pier's edge from the water) it
    /// steps over onto it; further on it goes back to the corner it cut (<see cref="TurnBack"/>).
    /// </summary>
    static void AtWall(IWalkability walk, Vector3 from, in CharacterHot n, CharacterCold cold, ref Vector2 step, float dt, ref bool moves)
    {
        int k = n.PathCursor;
        if (cold.InCombat || k >= cold.Path.Length || k >= cold.PathExact) return;

        var m = MemoOf(cold, from);
        if (Vector2.Distance(Flat(m.OverFrom), Flat(from)) > 150) m.Over = 0;
        var to = Flat(cold.Path[k]) - Flat(from);
        float d = to.Length(), gain = moves && d > 1e-3f ? Vector2.Dot(step, to / d) : 0;
        if (gain > RubShare * n.MaxSpeed * dt)
        {
            m.Rubs = 0;
            return;
        }
        if (++m.Rubs < RubSteps) return;

        if (k > 0)
        {
            float back = Vector2.Distance(Flat(cold.Path[k - 1]), Flat(from));
            if (m.Corner < 0 && m.Tries <= 3 && back is >= CornerTouch and <= CornerFar) (m.Back, m.Rubs) = (true, 0);
            return;
        }

        if (d < 1e-3f || m.Over >= OverAcross || d <= OverNear && MathF.Abs(cold.Path[0].Y - from.Y) > OverRise) return;

        float l = MathF.Min(d, n.MaxSpeed * dt * 0.5f);
        var over = to / d * l;
        // Not into a hillside: it would go on level, under the ground.
        if (walk.TerrainHeight(from.X + over.X, from.Z + over.Y) > from.Y + OverRise) return;

        if (m.Over == 0) m.OverFrom = from;
        m.Over += l;
        step = over;
        moves = true;
        Act(PathFix.Corners);
    }

    /// <summary>At the end of the step: back to the corner before, which it must touch now.</summary>
    static void TurnBack(ref CharacterHot n, CharacterCold cold)
    {
        if (!s_memos.TryGetValue(cold, out var m) || !m.Back) return;

        m.Back = false;
        if (!ReferenceEquals(m.Path, cold.Path) || n.PathCursor < 1) return;

        m.Corner = --n.PathCursor;
        m.Tries++;
        m.Waited = 0;
        m.Nearest = float.MaxValue;
        Act(PathFix.Corners);
    }

    /// <summary>A corner gone back to counts as passed only once it was touched, or when others keep the walker off it.</summary>
    static void CornerPostfix(IWalkability __0, in CharacterHot __2, CharacterCold __3, float __5, ref bool __result)
    {
        if (!s_memos.TryGetValue(__3, out var m) || m.Corner < 0) return;
        if ((OnIn(__0) & PathFix.Corners) == 0 || !ReferenceEquals(m.Path, __3.Path) || __2.PathCursor != m.Corner)
        {
            m.Corner = -1;
            return;
        }

        if (__5 < m.Nearest - 0.5f) (m.Nearest, m.Waited) = (__5, 0);
        else if (++m.Waited > 30)
        {
            (m.Corner, m.Tries) = (-1, 99);
            return;
        }
        __result = __5 <= CornerTouch;
        if (__result) m.Corner = -1;
    }

    #endregion

    #region Steep ground

    /// <summary>Blocked repaths after which a held walker counts as held for good.</summary>
    const int HeldRepaths = 2;

    /// <summary>How far firm ground is looked for.</summary>
    const float FirmReach = 120;

    /// <summary>How near the ground's height a walker stands on it.</summary>
    const float OnGround = 3;

    /// <summary>
    /// A walker held for good on ground too steep for the navmesh follows the ground to the start of its path, or to the nearest firm ground.
    /// True when it took the step.
    /// </summary>
    static bool WalkTheGround(World world, int slot, ref CharacterHot n, CharacterCold cold)
    {
        if (cold.InCombat || (n.Flags & (ushort)MoveFlags.HasPath) == 0 || n.PathCursor >= cold.Path.Length) return false;

        var walk = world.Walkability;
        var p = n.Position;
        if (walk.IsOnSurface(p.X, p.Z, p.Y) || MathF.Abs(walk.TerrainHeight(p.X, p.Z) - p.Y) > OnGround) return false;

        var q = cold.Path[n.PathCursor];
        float d = Vector2.Distance(Flat(q), Flat(p));
        if (n.PathCursor != 0 || d is < 3 or > FirmReach || !walk.TryStand(q.X, q.Z, q.Y, out float there) || MathF.Abs(there - q.Y) > 12
            || !walk.IsOnSurface(q.X, q.Z, there))
        {
            // Its path starts where it stands, or far off: to the nearest firm ground instead, rather on the side it is heading for.
            var m = MemoOf(cold, p);
            if (m.FirmAt == long.MinValue || world.Tick - m.FirmAt > 150) (m.FirmAt, m.Firm) = (world.Tick, FirmGround(walk, p, cold.Path[^1]));
            if (m.Firm is not { } firm) return false;
            q = firm;
            d = Vector2.Distance(Flat(q), Flat(p));
            if (d < 1e-2f) return false;
        }

        float l = MathF.Min(d, world.StepTicks(slot));
        var to = (Flat(q) - Flat(p)) / d;
        var at = Flat(p) + to * l;
        float y = walk.TryStand(at.X, at.Y, p.Y, out float s) && walk.IsOnSurface(at.X, at.Y, s) ? s : walk.TerrainHeight(at.X, at.Y);
        if (MathF.Abs(y - p.Y) > 3 * l + 2) return false;

        n.Position = new(at.X, y, at.Y);
        n.Yaw = MathF.Atan2(to.X, to.Y);
        Act(PathFix.Slopes);
        return true;
    }

    /// <summary>The nearest ground with navmesh on it, a way toward <paramref name="goal"/> counting as up to 30 percent shorter.</summary>
    static Vector3? FirmGround(IWalkability walk, Vector3 p, Vector3 goal)
    {
        var ahead = Vector2.Normalize(new Vector2(goal.X - p.X + 1e-3f, goal.Z - p.Z));
        Vector3? best = null;
        float least = float.MaxValue;
        for (float r = 8; r <= FirmReach && r * 0.7f < least; r += 8)
            for (int k = 0; k < 16; k++)
            {
                var v = new Vector2(MathF.Cos(k * MathF.PI / 8), MathF.Sin(k * MathF.PI / 8));
                float x = p.X + v.X * r, z = p.Z + v.Y * r, ground = walk.TerrainHeight(x, z), cost = r * (1 - 0.3f * Vector2.Dot(v, ahead));
                if (cost < least && walk.TryStand(x, z, ground, out float y) && MathF.Abs(y - ground) < 6 && walk.IsOnSurface(x, z, y))
                    (least, best) = (cost, new Vector3(x, y, z));
            }
        return best;
    }

    #endregion
}
