using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Meitou.Data;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Navigation;

namespace MeitouPathfinding.Engine;

/// <summary>
/// Far routes over the player's piers and bridges. The game's long-range grid knows the ground only, so a route planned from afar swims beside a
/// pier that is not loaded. Whenever the game reads the player's buildings for that grid, the tops of the walkable ones are read from their
/// collision here and joined into decks; a rough route that gets wet tries the decks near it.
/// </summary>
public static partial class PathFixes
{
    #region Decks

    /// <summary>A deck's grid cell.</summary>
    const float DeckCell = 12;

    /// <summary>The highest step between two cells of a deck.</summary>
    const float DeckStep = 10;

    /// <summary>The height between a deck and the shore, or a walker, on it.</summary>
    const float DeckAshore = 16;

    /// <summary>Ground under this lies in water (the water's height is 100).</summary>
    const float DryLine = 99;

    /// <summary>The least cells of a deck, and of those over water.</summary>
    const int DeckCells = 40, DeckWet = 20;

    /// <summary>BUILDING <c>path mode</c> of one that is walked on (the game's PathMode.Walkable; 2, an obstacle, when a record has none).</summary>
    const int WalkablePathMode = 3;

    /// <summary>Two ways off a deck nearer than this are one.</summary>
    const float EndsApart = 200;

    /// <summary>One deck: its cells by grid key, each with its height, and the ways off it with the walking distance from every cell.</summary>
    internal sealed class Deck
    {
        public readonly Dictionary<(int X, int Z), float> Top = [];
        public readonly List<((int X, int Z) At, Dictionary<(int X, int Z), float> Away)> Ends = [];
        public Vector2 Min = new(float.MaxValue), Max = new(float.MinValue);
    }

    /// <summary>The decks of one world's player buildings, and its ground.</summary>
    internal sealed record Decks(Deck[] All, Func<double, double, float> Ground);

    /// <summary>The decks by the game's building reader, and a navmesh's world of zones, which knows its reader.</summary>
    static readonly ConditionalWeakTable<BuildingFootprints, Decks> s_decks = new();
    static readonly ConditionalWeakTable<NavmeshWalkability, NavSystem> s_navSystems = new();
    static FieldInfo? s_footprints, s_database;

    /// <summary>Tests: decks for a navmesh without a world of zones.</summary>
    internal static readonly ConditionalWeakTable<NavmeshWalkability, Decks> DecksForTests = new();

    /// <summary>The player's buildings changed (or came with a world): the game reads them next. The system itself may be older than the mod's hooks.</summary>
    static void PlayerRoutePrefix(NavSystem __instance) => s_navSystems.AddOrUpdate(__instance.Walkability, __instance);

    static Decks? DecksOf(NavmeshWalkability nav)
    {
        if (s_navSystems.TryGetValue(nav, out var system))
            return s_footprints!.GetValue(system) is Lazy<BuildingFootprints> { IsValueCreated: true } lazy && s_decks.TryGetValue(lazy.Value, out var decks) ? decks : null;
        return DecksForTests.TryGetValue(nav, out var given) ? given : null;
    }

    /// <summary>Reads the player's walkable buildings when the game reads the player's buildings (a list; the map's own come as a lazy row).</summary>
    static void ObstaclesPostfix(BuildingFootprints __instance, IEnumerable<BuildingPlacement> __0, WorldLevelData __1, Func<double, double, float> __2)
    {
        if (__0 is not IReadOnlyCollection<BuildingPlacement> placed || (s_available & PathFix.Piers) == 0) return;
        try
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            var db = (GameDatabase)s_database!.GetValue(__instance)!;
            var tops = new Dictionary<(int X, int Z), float>();
            int pieces = 0;
            foreach (var b in placed)
            {
                // Pieces ashore too: the ramp up to a pier stands on dry ground.
                if (b.TargetsZoneRecord || BuildingPlacements.Resolve(b, db, __1, __2) is not { Destroyed: false } r || r.Position.Y > 400) continue;
                if (r.Record.GetInt("path mode", 2) != WalkablePathMode || __instance.Wait(r.Record.StringId) is not { } footprint) continue;

                pieces++;
                AddTops(tops, footprint.Triangles, Quaternion.Normalize(b.Rotation), r.Position);
            }
            var decks = Join(tops, __2);
            s_decks.AddOrUpdate(__instance, new Decks(decks, __2));
            if (pieces > 0)
                s_log($"path fixes: {pieces} walkable pieces of the player's, {decks.Length} over water with a way ashore, read in "
                    + $"{System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms.");
        }
        catch (Exception e)
        {
            Fault(PathFix.Piers, e);
        }
    }

    static Vector2 Middle((int X, int Z) c) => new((c.X + 0.5f) * DeckCell, (c.Z + 0.5f) * DeckCell);

    static int CellOf(float v) => (int)MathF.Floor(v / DeckCell);

    static IEnumerable<(int X, int Z)> Round((int X, int Z) c, int r)
    {
        for (int x = -r; x <= r; x++)
            for (int z = -r; z <= r; z++)
                if ((x, z) != (0, 0)) yield return (c.X + x, c.Z + z);
    }

    /// <summary>Adds the highest level surface over each cell's middle: rails and posts are narrower than a cell and mostly missed by its middle.</summary>
    internal static void AddTops(Dictionary<(int X, int Z), float> tops, Vector3[] triangles, Quaternion turn, Vector3 at)
    {
        for (int i = 0; i + 2 < triangles.Length; i += 3)
        {
            Vector3 a = Vector3.Transform(triangles[i], turn) + at, b = Vector3.Transform(triangles[i + 1], turn) + at, c = Vector3.Transform(triangles[i + 2], turn) + at;
            var normal = Vector3.Cross(b - a, c - a);
            float area = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
            if (normal.Length() < 1e-3f || MathF.Abs(normal.Y) < 0.75f * normal.Length() || MathF.Abs(area) < 1e-3f) continue;

            int x1 = CellOf(MathF.Max(a.X, MathF.Max(b.X, c.X))), z1 = CellOf(MathF.Max(a.Z, MathF.Max(b.Z, c.Z)));
            for (int x = CellOf(MathF.Min(a.X, MathF.Min(b.X, c.X))); x <= x1; x++)
                for (int z = CellOf(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))); z <= z1; z++)
                {
                    var p = Middle((x, z));
                    float u = ((b.Z - c.Z) * (p.X - c.X) + (c.X - b.X) * (p.Y - c.Z)) / area, v = ((c.Z - a.Z) * (p.X - c.X) + (a.X - c.X) * (p.Y - c.Z)) / area;
                    if (u < -1e-3f || v < -1e-3f || u + v > 1.001f) continue;
                    float y = u * a.Y + v * b.Y + (1 - u - v) * c.Y;
                    if (!tops.TryGetValue((x, z), out float had) || y > had) tops[(x, z)] = y;
                }
        }
    }

    /// <summary>The decks of <paramref name="tops"/>: cells joined by steps, enough of them over water, with at least one way ashore.</summary>
    internal static Deck[] Join(Dictionary<(int X, int Z), float> tops, Func<double, double, float> ground)
    {
        float GroundAt((int X, int Z) c)
        {
            var m = Middle(c);
            return ground(m.X, m.Y);
        }

        var decks = new List<Deck>();
        var seen = new HashSet<(int, int)>();
        foreach (var first in tops.Keys)
        {
            if (!seen.Add(first)) continue;

            var deck = new Deck();
            var open = new Queue<(int X, int Z)>([first]);
            while (open.TryDequeue(out var c))
            {
                deck.Top[c] = tops[c];
                deck.Min = Vector2.Min(deck.Min, Middle(c));
                deck.Max = Vector2.Max(deck.Max, Middle(c));
                foreach (var o in Round(c, 2))
                    if (tops.TryGetValue(o, out float y) && MathF.Abs(y - tops[c]) <= DeckStep && seen.Add(o)) open.Enqueue(o);
            }
            if (deck.Top.Count < DeckCells || deck.Top.Keys.Count(c => GroundAt(c) < DryLine) < DeckWet) continue;

            foreach (var (c, y) in deck.Top.OrderBy(p => p.Key))
            {
                if (deck.Ends.Any(e => Vector2.Distance(Middle(e.At), Middle(c)) < EndsApart)) continue;
                if (Round(c, 3).Any(o => !deck.Top.ContainsKey(o) && GroundAt(o) is var g && g >= DryLine && MathF.Abs(g - y) <= DeckAshore))
                    deck.Ends.Add((c, Away(deck, c)));
            }
            if (deck.Ends.Count > 0) decks.Add(deck);
        }
        return [.. decks];
    }

    static float StepCost((int X, int Z) a, (int X, int Z) b)
    {
        float l = Vector2.Distance(Middle(a), Middle(b));
        return l > DeckCell * 1.5f ? l * 1.5f : l;
    }

    /// <summary>The walking distance from every cell to <paramref name="end"/>; cells beside the deck's edge cost more, so the way keeps to its middle.</summary>
    static Dictionary<(int X, int Z), float> Away(Deck deck, (int X, int Z) end)
    {
        var edge = deck.Top.Keys.ToDictionary(c => c, c => 1 + 0.25f * Round(c, 1).Count(o => !deck.Top.ContainsKey(o)));
        var best = new Dictionary<(int X, int Z), float> { [end] = 0 };
        var done = new HashSet<(int, int)>();
        var open = new PriorityQueue<(int X, int Z), float>([(end, 0)]);
        while (open.TryDequeue(out var c, out float at))
        {
            if (!done.Add(c)) continue;
            foreach (var o in Round(c, 2))
            {
                if (!deck.Top.TryGetValue(o, out float y) || MathF.Abs(y - deck.Top[c]) > DeckStep) continue;
                float n = at + StepCost(c, o) * edge[o];
                if (best.TryGetValue(o, out float had) && n >= had) continue;
                best[o] = n;
                open.Enqueue(o, n);
            }
        }
        return best;
    }

    #endregion

    #region Routes over decks

    delegate List<Vector3> RoughRoute(NavmeshWalkability nav, Vector3 from, Vector3 to, NavAgent agent, Func<Vector3, bool>? shut);

    static RoughRoute? s_rough;

    /// <summary>The rough routes asked for here, to a deck and on from it, are the game's own.</summary>
    [ThreadStatic] static bool t_legs;

    /// <summary>How far from a route a deck is tried.</summary>
    const float DeckNear = 3000;

    /// <summary>A way over a deck is taken when it costs less than this share of the way through the water.</summary>
    const float DeckGain = 0.97f;

    /// <summary>The widest walker (its path radius; a garru has 7, a grown swamp turtle 30) that is sent over a deck.</summary>
    const float DeckWidest = 15;

    /// <summary>The ways over decks tried for one route, the likeliest first: each asks the game for up to two rough routes.</summary>
    const int DeckTries = 3;

    static void RoughPostfix(NavmeshWalkability __instance, Vector3 __0, Vector3 __1, NavAgent __2, Func<Vector3, bool>? __3, ref List<Vector3> __result)
    {
        if (t_legs || (OnIn(__instance) & PathFix.Piers) == 0 || DecksOf(__instance) is not { All.Length: > 0 } decks) return;
        // One who swims as gladly as it walks gains nothing from a deck, and a giant does not fit on one.
        float water = __2.Water.IsSet ? __2.Water.Deep : 7;
        if (water <= 1 || __2.Radius > DeckWidest) return;

        t_legs = true;
        try
        {
            if (OverDecks(decks, __0, __1, water, __result.Count > 1 ? __result : [__0, __1],
                    (a, b) => s_rough!(__instance, a, b, __2, __3)) is not { } over) return;
            __result = over;
            Act(PathFix.Piers);
        }
        catch (Exception e)
        {
            Fault(PathFix.Piers, e);
        }
        finally
        {
            t_legs = false;
        }
    }

    /// <summary>
    /// The cheapest way from <paramref name="from"/> to <paramref name="to"/> over a deck near the route <paramref name="direct"/>, or null when that
    /// one stays dry or is no dearer. <paramref name="water"/>: the walker's cost of deep water; <paramref name="rough"/>: the game's rough route.
    /// </summary>
    internal static List<Vector3>? OverDecks(Decks decks, Vector3 from, Vector3 to, float water, List<Vector3> direct, Func<Vector3, Vector3, List<Vector3>> rough)
    {
        float have = Cost(decks, direct, water, null, out bool wet);
        if (!wet) return null;

        // A way over a deck can at best be straight to one end, over it, and straight on from the other. And it saves no more than the swim beside
        // the deck costs: a short one on a long way is not worth the game's search to it and on from it.
        bool Worth(Vector2 a, Vector2 b, float over) => water * Vector2.Distance(a, b) - over > have * (1 - DeckGain);
        var tries = new List<(float Least, Deck Deck, (int X, int Z)? On, int A, int B)>();
        foreach (var deck in decks.All)
        {
            if (!NearRoute(direct, deck)) continue;

            var on = CellUnder(deck, from);
            for (int b = 0; b < deck.Ends.Count; b++)
            {
                var away = deck.Ends[b].Away;
                float off = Vector2.Distance(Middle(deck.Ends[b].At), Flat(to));
                if (on is { } here)
                {
                    if (away.TryGetValue(here, out float rest) && Worth(Flat(from), Middle(deck.Ends[b].At), rest)) tries.Add((rest + off, deck, on, -1, b));
                    continue;
                }
                for (int a = 0; a < deck.Ends.Count; a++)
                    if (a != b && away.TryGetValue(deck.Ends[a].At, out float over) && over > 100
                        && Worth(Middle(deck.Ends[a].At), Middle(deck.Ends[b].At), over))
                        tries.Add((Vector2.Distance(Middle(deck.Ends[a].At), Flat(from)) + over + off, deck, on, a, b));
            }
        }

        List<Vector3>? found = null;
        var legs = new Dictionary<(Vector3, Vector3), List<Vector3>>();
        List<Vector3> Way(Vector3 a, Vector3 b) => legs.TryGetValue((a, b), out var leg) ? leg : legs[(a, b)] = Leg(a, b, rough);
        foreach (var (least, deck, on, a, b) in tries.OrderBy(t => t.Least).Take(DeckTries))
        {
            if (least >= have) break;

            var start = a < 0 ? on!.Value : deck.Ends[a].At;
            var route = new List<Vector3> { from };
            if (a >= 0) Append(route, Way(from, OnDeck(deck, start)));
            Append(route, Along(deck, start, b));
            if (Cost(decks, route, water, deck, out _) + Vector2.Distance(Flat(route[^1]), Flat(to)) >= have * DeckGain) continue;

            Append(route, Way(route[^1], to));
            float cost = Cost(decks, route, water, deck, out _);
            if (cost < have * DeckGain) (have, found) = (cost, route);
        }
        return found;
    }

    static void Append(List<Vector3> route, List<Vector3> more)
    {
        foreach (var p in more)
            if (Vector2.Distance(Flat(p), Flat(route[^1])) > 2) route.Add(p);
    }

    static List<Vector3> Leg(Vector3 a, Vector3 b, Func<Vector3, Vector3, List<Vector3>> rough) =>
        Vector2.Distance(Flat(a), Flat(b)) >= 250 && rough(a, b) is { Count: > 1 } route ? route : [a, b];

    static Vector3 OnDeck(Deck deck, (int X, int Z) c) => new(Middle(c).X, deck.Top[c], Middle(c).Y);

    /// <summary>The deck's cell under (or just beside) a walker that stands on it, or null.</summary>
    static (int X, int Z)? CellUnder(Deck deck, Vector3 at)
    {
        var c = (CellOf(at.X), CellOf(at.Z));
        foreach (var o in Round(c, 1).Prepend(c))
            if (deck.Top.TryGetValue(o, out float y) && MathF.Abs(y - at.Y) <= DeckAshore) return o;
        return null;
    }

    /// <summary>From <paramref name="c"/> down the distances to end <paramref name="b"/>: one point where the way turns, or after 12 cells.</summary>
    static List<Vector3> Along(Deck deck, (int X, int Z) c, int b)
    {
        var away = deck.Ends[b].Away;
        var cells = new List<(int X, int Z)> { c };
        while (away[c] > 0)
        {
            var next = Round(c, 2).Where(o => away.ContainsKey(o) && MathF.Abs(deck.Top[o] - deck.Top[c]) <= DeckStep && away[o] < away[c])
                .OrderBy(o => away[o] + StepCost(c, o)).FirstOrDefault(c);
            if (next == c) break;
            cells.Add(c = next);
        }

        var way = new List<Vector3> { OnDeck(deck, cells[0]) };
        for (int i = 1, last = 0; i < cells.Count; i++)
            if (i == cells.Count - 1 || i - last >= 12 || Turns(cells, last, i + 1))
            {
                way.Add(OnDeck(deck, cells[i]));
                last = i;
            }
        return way;
    }

    static bool Turns(List<(int X, int Z)> cells, int a, int b)
    {
        Vector2 p = Middle(cells[a]), along = Vector2.Normalize(Middle(cells[b]) - p);
        for (int i = a + 1; i < b; i++)
        {
            var w = Middle(cells[i]) - p;
            if (MathF.Abs(w.X * along.Y - w.Y * along.X) > DeckCell * 1.2f) return true;
        }
        return false;
    }

    static bool NearRoute(List<Vector3> route, Deck deck)
    {
        Vector2 lo = deck.Min - new Vector2(DeckNear), hi = deck.Max + new Vector2(DeckNear);
        for (int i = 1; i < route.Count; i++)
        {
            Vector2 a = Flat(route[i - 1]), b = Flat(route[i]);
            int n = Math.Max(1, (int)(Vector2.Distance(a, b) / 1000));
            for (int k = 0; k <= n; k++)
            {
                var p = Vector2.Lerp(a, b, k / (float)n);
                if (p.X > lo.X && p.Y > lo.Y && p.X < hi.X && p.Y < hi.Y) return true;
            }
        }
        return false;
    }

    /// <summary>The route's length, the parts through water times <paramref name="water"/>, those over <paramref name="deck"/> dry.</summary>
    static float Cost(Decks decks, List<Vector3> route, float water, Deck? deck, out bool wet)
    {
        float sum = 0;
        wet = false;
        for (int i = 1; i < route.Count; i++)
        {
            Vector2 a = Flat(route[i - 1]), b = Flat(route[i]);
            float l = Vector2.Distance(a, b);
            int n = Math.Max(1, (int)(l / 60));
            for (int k = 0; k < n; k++)
            {
                var p = Vector2.Lerp(a, b, (k + 0.5f) / n);
                bool swims = decks.Ground(p.X, p.Y) < DryLine + 0.5f && deck?.Top.ContainsKey((CellOf(p.X), CellOf(p.Y))) != true;
                wet |= swims;
                sum += l / n * (swims ? water : 1);
            }
        }
        return sum;
    }

    #endregion
}
