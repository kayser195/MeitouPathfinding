using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Navigation;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding.Tests;

/// <summary>A made-up zone of square cells (zone-relative cell indices), as the lab's hazard checks build theirs.</summary>
sealed class HzGrid(float cell = 50)
{
    readonly Synth _s = new(new ZoneCoordinate(3, 3));
    public readonly float Cell = cell;

    public float Ox => _s.Ox;
    public float Oz => _s.Oz;

    public void Add(int i, int j, byte area = NavArea.Ground) => _s.Rect(i * Cell, j * Cell, (i + 1) * Cell, (j + 1) * Cell, 0, area);

    public Vector3 At(float x, float z) => new(_s.Ox + x, 0, _s.Oz + z);

    public NavWorld Build() => NavWorld.Empty.With(_s.Build());
}

/// <summary>
/// The hazard layer (2.1.0): its install and refusal per version, the lab's synthetic checks (detour round a hostile town, only way through, exempt
/// start and goal sites, acid water for immune and non-immune walkers, the cap), who is left alone (player characters, their squads and faction,
/// animals) through PathService's own answer, the hostile rule, the nearest point the game reads from a failed search, the limit-cut detection against the game's own
/// count (and the HitLimit flag), the fallback against the false Unreachable the game's memory would keep, faults, the command,
/// the settings layout 5 migration, and that every installed patch runs.
/// </summary>
static class HazardTests
{
    public static IEnumerable<(string, Action<Checks>)> All =>
    [
        ("hazard: only something gone turns the layer off, with the notice; changed code does not", Refused),
        ("hazard: installs on this version", Installs),
        ("hazard: the lab's synthetic checks (towns, exemptions, only way through, acid, immune walkers, the cap)", Synthetic),
        ("hazard: the hostile rule (either side at or below -30) and player towns", HostileRule),
        ("hazard: player characters, their squads and faction, and animals are left alone (through PathService.Answer)", Classes),
        ("hazard: equal hazard states compare equal", Keys),
        ("hazard: the nearest point after a failed search (the game answers it from that search's tree)", Nearest),
        ("hazard: a client's proposal, the gate pass and closed doors are left alone", LeftAlone),
        ("hazard: the limit-cut detection matches the game's own count (and HitLimit)", LimitCut),
        ("hazard: the fallback: a costed search the limit cuts short never becomes a false Unreachable", Fallback),
        ("hazard: faults turn the layer off for the session", Faults),
        ("hazard: the hazard-tuning command and the settings' tuning", Command),
        ("hazard: settings layout 5 migration from 2.0.0", Migration),
        ("hazard: a far route goes round a hostile town or acid water when that costs less", Far),
        ("hazard: every installed patch runs (fails if one is installed but never executed)", HooksRun),
    ];

    static void Far(Checks c)
    {
        // The game's own array of road points, read and made again as four floats each (the first build took it for a Vector4[], which Array.Copy refuses).
        var point = typeof(NavmeshWalkability).Assembly.GetType("Meitou.Simulation.RoadWaypoint") ?? typeof(NavmeshWalkability).Assembly.GetTypes().Single(t => t.Name == "RoadWaypoint");
        var road = Array.CreateInstance(point, 2);
        HazardLayer.Points(road)[1] = new(1, 2, 3, 40);
        c.That(Equals(road.GetValue(1), Activator.CreateInstance(point, new Vector3(1, 2, 3), 40f)), "a road point written as four floats is the game's", $"{road.GetValue(1)}");
        c.That(HazardLayer.Points(road)[1] == new Vector4(1, 2, 3, 40), "and read back");

        var none = new Dictionary<CharacterId, HazardWalker>();
        var (from, to) = (new Vector3(-10000, 100, 0), new Vector3(10000, 100, 0));
        // The terrain grid's stand-in: round the disc by a square corner; `far`: how far out it must go.
        static Func<Vector3, Vector3, Func<Vector3, bool>, List<Vector3>> Rough(float far) => (a, b, bad) => [a, a with { Z = far }, b with { Z = far }, b];
        (bool Changed, List<Vector4> Route) Go(HazardContext x, float far, List<Vector4>? route = null, float floor = 200, float water = 7)
        {
            route ??= [new(from, 0), new(-9000, 100, 0, 30), new(0, 100, 0, 30), new(9000, 100, 0, 30), new(to, 0)];
            bool changed = HazardLayer.Round(x, route, water, (_, _) => floor, Rough(far));
            return (changed, route);
        }
        HazardSnapshot Snap(HazardSite[] sites, float acid = 0, HazardSettings? s = null)
        {
            var cells = NoAcid;
            Array.Fill(cells, acid);
            return new(HazardGeometry.Synthetic(sites, cells), s ?? Settings, [[.. Enumerable.Range(0, sites.Length)], []], none);
        }
        var town = new HazardSite(0, 0, 0, 2000, TownType.Town);
        var one = Snap([town]);

        var (round, way) = Go(HazardContext.For(one, 0, false, from, to), 2500);
        c.That(round && way[0].X == -10000 && way[1].W == 30 && way[^1].X == 10000 && way[^2].W == 30, "round the town, the road before and after it kept", string.Join(" ", way));
        c.That(way.All(p => p.X * p.X + p.Z * p.Z > 2000 * 2000), "no point in the town", string.Join(" ", way));
        c.That(way.Zip(way.Skip(1)).All(p => Vector4.Distance(p.First, p.Second) > 1), "no point twice", string.Join(" ", way));
        c.That(!Go(HazardContext.For(one, 0, false, from, to), 6000).Changed, "too far round: through, as the game goes");
        c.That(!Go(HazardContext.For(one, 1, false, from, to), 2500).Changed, "a faction that is no enemy: as the game goes");
        c.That(!Go(HazardContext.For(one, 0, false, from, default), 2500).Changed, "a goal in the town: as the game goes");
        c.That(!Go(HazardContext.For(Snap([town with { Z = 5000 }]), 0, false, from, to), 2500).Changed, "a town beside the way: as the game goes");
        c.That(!Go(HazardContext.For(Snap([town], s: Settings with { Towns = false }), 0, false, from, to), 2500).Changed, "towns switched off: as the game goes");
        var (two, both) = Go(HazardContext.For(Snap([town with { X = -5000, Radius = 1500 }, town with { Index = 1, X = 5000, Radius = 1500 }]), 0, false, from, to), 1800);
        c.That(two && both.Count(p => p.Z == 1800) == 4, "two towns on the way: round each", string.Join(" ", both));
        c.That(!Go(HazardContext.For(Snap([], acid: 1), 0, false, from, to), 100).Changed, "dry ground in an acidic region: as the game goes");
        c.That(!Go(HazardContext.For(Snap([], acid: 1), 0, true, from, to), 100, floor: 0).Changed, "immune to acid: as the game goes");
    }

    static readonly Harmony s_harmony = new("tests.hazard");
    static readonly HazardSettings Settings = new();
    static float[] NoAcid => new float[WeatherAreas.Cells * WeatherAreas.Cells];

    static string Short(PathResult p) => Key(p) is var k && k.Length > 24 ? k[..24] : Key(p);

    static string Key(PathResult p) =>
        $"{p.Found}|{p.Unreachable}|{(p.Found ? p.Exact : -1)}|" + string.Join(";", p.Points.Select(v =>
            $"{BitConverter.SingleToInt32Bits(v.X)},{BitConverter.SingleToInt32Bits(v.Y)},{BitConverter.SingleToInt32Bits(v.Z)}"));

    static void Ensure()
    {
        HazardLayer.ResetInstallForTests();
        HazardLayer.Install(s_harmony, _ => { });
        HazardLayer.ResetForTests();
    }

    static void Refused(Checks c)
    {
        if (HazardLayer.Set is not null)
        {
            c.Fail("the layer is installed already: this test must be the first");
            return;
        }
        var current = HazardTargets.Current;
        foreach (var (what, set, why) in new[]
        {
            ("Answer gone", current with { Answer = current.Answer with { Name = "AnswerRenamed" } }, "PathService.AnswerRenamed is gone"),
            ("a search the hook might not run in", current with { Search = current.Search with { Name = "FindCorridor", Type = "Meitou.Simulation.Navigation.Gone" } }, "Gone.FindCorridor is gone"),
        })
        {
            var log = new List<string>();
            HazardLayer.Install(new Harmony("tests.hazard.refused"), log.Add, set);
            c.That(HazardLayer.State.State == LayerState.Refused && !HazardLayer.Running && HazardLayer.Set is null, $"{what}: off", HazardLayer.State.ToString());
            c.That(log.Count == 1 && log[0].Contains("hazard layer left out") && log[0].Contains(why), $"{what}: logged once, by name", string.Join(" / ", log));
            string? notice = InForce.HazardNotice(new HazardTuning(true, 3, true, 3, 25, 1000, false), HazardLayer.State);
            c.That(GateTests.DoesNotFit(notice, "hostile towns and acid water"), $"{what}: the notice", notice);
            c.That(InForce.HazardNotice(HazardTuning.Vanilla, HazardLayer.State) is null, "no notice when the settings want the layer off");
            var shown = InForce.Hazards(null, HazardLayer.State, HazardLayer.Counters);
            c.That(shown.StartsWith("off: does not fit this MeitouClient (see the log); ") && shown.Length <= 300 && shown.EndsWith(" faults"), "the row", shown);
            HazardLayer.ResetInstallForTests();
        }
        c.That(Harmony.GetPatchInfo(Targets.Check(current.Expand).Method!)?.Transpilers.Any(p => p.owner == "tests.hazard.refused") != true, "nothing patched");

        // The search's own steps under other names (0.55.0 renamed and split them): found by what they do.
        foreach (var (name, spec, fits) in new[]
        {
            ("search", current.Search, "RunSearch"), ("step", current.Relax, "RelaxPortal"), ("expansion", current.Expand, "Expand"),
        })
        {
            var renamed = new List<string>();
            var other = spec with { Name = spec.Name + "Renamed" };
            HazardLayer.Install(s_harmony, renamed.Add, name switch { "search" => current with { Search = other }, "step" => current with { Relax = other }, _ => current with { Expand = other } });
            c.That(HazardLayer.Running && Harmony.GetPatchInfo(Targets.Check(spec).Method!)?.Owners.Contains(s_harmony.Id) == true, $"the {name} renamed: {fits} found, the layer runs", string.Join(" / ", renamed));
            HazardLayer.UninstallForTests(s_harmony);
        }

        // Every target's code changed: the layer installs and runs, no notice (and stays installed for the tests after this one).
        var said = new List<string>();
        HazardLayer.Install(s_harmony, said.Add, current with { Prints = new Dictionary<string, string>() });
        c.That(HazardLayer.Running && HazardLayer.Changed.Count == current.All.Count() && said.Count == 1 && said[0].Contains("the layer stays on"), "all the code changed: on",
            string.Join(" / ", said));
        c.That(InForce.HazardNotice(new HazardTuning(true, 3, true, 3, 25, 1000, false), HazardLayer.State) is null, "no notice");
    }

    static void Installs(Checks c)
    {
        Ensure();
        c.That(HazardLayer.State.State == LayerState.Active && HazardLayer.Running, "active", HazardLayer.State.ToString());
        c.That(Gate.GameVersion != KnownPrints.Version || Targets.Changed(HazardTargets.Current.All, HazardTargets.Current.Prints).Count == 0, "the layer's targets are the known code",
            string.Join(", ", Targets.Changed(HazardTargets.Current.All, HazardTargets.Current.Prints)));
    }

    /// <summary>
    /// The made-up zone: a corridor x 0..1200, z 250..350 from start to goal; with <paramref name="detour"/> a way round it (about 1,600 against
    /// the corridor's 1,100); <paramref name="deepAt"/>: one 50-wide strip of deep water across the corridor at that cell.
    /// </summary>
    static (NavWorld World, HzGrid G) World(bool detour, int deepAt = -1)
    {
        var g = new HzGrid();
        for (int i = 0; i < 24; i++)
            for (int j = 5; j <= 6; j++) g.Add(i, j, i == deepAt ? NavArea.WaterDeep : NavArea.Ground);
        if (detour)
        {
            for (int j = 7; j <= 11; j++)
                foreach (int i in new[] { 0, 1, 22, 23 }) g.Add(i, j);
            for (int i = 2; i < 22; i++)
                for (int j = 10; j <= 11; j++) g.Add(i, j);
        }
        return (g.Build(), g);
    }

    static IEnumerable<Vector3> Sample(PathResult p)
    {
        for (int i = 1; i < p.Points.Count; i++)
        {
            float len = Vector3.Distance(p.Points[i - 1], p.Points[i]);
            for (float d = 0; d <= len; d += 5) yield return Vector3.Lerp(p.Points[i - 1], p.Points[i], d / MathF.Max(len, 1e-3f));
        }
    }

    static float Len(PathResult p) => p.Found ? Enumerable.Range(1, p.Points.Count - 1).Sum(i => Vector3.Distance(p.Points[i - 1], p.Points[i])) : 0;

    static bool Enters(PathResult p, Vector3 centre, float r) => Sample(p).Any(q => Vector2.Distance(new(q.X, q.Z), new(centre.X, centre.Z)) < r);

    static readonly NavAgent Greenlander = NavAgent.Human with { Water = WaterCost.Uniform(7) };

    static PathResult Ask(NavWorld world, HazardContext? context, Vector3 a, Vector3 b, NavAgent? agent = null) =>
        HazardLayer.With(context, () => new NavQuery(world).FindPath(a, b, agent ?? Greenlander));

    static void Synthetic(Checks c)
    {
        Ensure();
        var (w, g) = World(detour: true);
        var (through, _) = World(detour: false);
        var centre = g.At(600, 300);
        // One counted site: a disc of radius 150 over the corridor's middle. Faction 0 is hostile to it, faction 1 is not.
        var geo = HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid);
        var snap = new HazardSnapshot(geo, Settings, [[0], [], []], []);
        var from = g.At(50, 300);
        var to = g.At(1150, 300);

        var off = Ask(w, null, from, to);
        var hostile = Ask(w, HazardContext.For(snap, 0, false, from, to), from, to);
        var friendly = Ask(w, HazardContext.For(snap, 1, false, from, to), from, to);
        c.That(off.Found && Enters(off, centre, 150), "1 layer off: the corridor goes straight through the disc", Len(off).ToString());
        c.That(hostile.Found && !Enters(hostile, centre, 150) && Len(hostile) > Len(off), "2 hostile walker: the corridor goes round the disc",
            $"{Len(hostile):0} against {Len(off):0}");
        c.That(Key(friendly) == Key(off), "3 walker not hostile to the site: the game's own answer, bit for bit");
        c.That(Key(Ask(w, null, from, to)) == Key(off), "4 no context (gate pass, combat steering, players): the game's own answer");

        var inside = g.At(600, 300);
        c.That(Key(Ask(w, HazardContext.For(snap, 0, false, inside, to), inside, to)) == Key(Ask(w, null, inside, to)),
            "5 start inside the hostile site: the site is exempt, the game's own answer");
        c.That(Key(Ask(w, HazardContext.For(snap, 0, false, from, inside), from, inside)) == Key(Ask(w, null, from, inside)),
            "6 goal inside the hostile site: exempt, the game's own answer");

        var only = Ask(through, HazardContext.For(snap, 0, false, from, to), from, to);
        var onlyOff = Ask(through, null, from, to);
        c.That(only.Found && Enters(only, centre, 150), "7 only way through the hostile site: found, through it (never forbidden)");
        c.That(Key(only) == Key(onlyOff), "8 only way through: the same corridor as off, at the higher cost");

        // Acid: one 50-wide strip of deep water across the corridor at x 600, in an acidic cell.
        var (wa, ga) = World(detour: true, deepAt: 12);
        var acid = NoAcid;
        var (cx, cz) = WeatherAreas.CellOf(ga.At(600, 300).X, ga.At(600, 300).Z);
        acid[cz * WeatherAreas.Cells + cx] = 1;
        var snapA = new HazardSnapshot(HazardGeometry.Synthetic([], acid), Settings, [[], [], []], []);
        var strip = ga.At(625, 300);
        var aOff = Ask(wa, null, from, to);
        var aOn = Ask(wa, HazardContext.For(snapA, 1, false, from, to), from, to);
        var aImmune = Ask(wa, HazardContext.For(snapA, 1, true, from, to), from, to);
        var fish = NavAgent.Human with { Water = WaterCost.Uniform(0.25f) };
        c.That(Enters(aOff, strip, 30), "9 acid strip, layer off, water cost 7: the corridor swims the strip");
        c.That(!Enters(aOn, strip, 30), "10 acid strip, not immune: x3 the water cost, the corridor goes round");
        c.That(Key(aImmune) == Key(aOff), "11 acid strip, acid-immune walker (hive drone): the game's own answer");
        c.That(Key(Ask(wa, HazardContext.For(snapA, 1, true, from, to), from, to, fish)) == Key(Ask(wa, null, from, to, fish)),
            "12 acid strip, fishman (immune, water 0.25): the game's own answer");

        // The cap: water 11, x3 = 33 per unit, capped at 25: still above the detour's cost, so still round; the factor itself is 25.
        var shy = NavAgent.Human with { Water = WaterCost.Uniform(11) };
        c.That(!Enters(Ask(wa, HazardContext.For(snapA, 1, false, from, to), from, to, shy), strip, 30), "13 acid strip, water 11 (x3 = 33, capped at 25): still round");
        var key = HazardLayer.Decide(HazardContext.For(snapA, 1, false, from, to), from, to)!;
        var mesh = wa.Mesh(0);
        int deep = Enumerable.Range(0, mesh.PolygonCount).First(p => mesh.Areas[p] == NavArea.WaterDeep);
        int ground = Enumerable.Range(0, mesh.PolygonCount).First(p => mesh.Areas[p] == NavArea.Ground);
        c.That(HazardLayer.Final(key, 11, mesh, deep) == 25 && HazardLayer.Final(key, 7, mesh, deep) == 21 && HazardLayer.Final(key, 30, mesh, deep) == 30
            && HazardLayer.Final(key, 7, mesh, ground) == 7,
            "14 the factor: 7 x 3 = 21; 11 x 3 capped at 25; a factor above the cap stays its own (30); ground unchanged",
            $"{HazardLayer.Final(key, 11, mesh, deep)} {HazardLayer.Final(key, 7, mesh, deep)} {HazardLayer.Final(key, 30, mesh, deep)}");

        // The pre-test: a walk far from the disc and the acid (the segment more than radius + margin away) has no hazard state.
        var far = new HazardSnapshot(HazardGeometry.Synthetic([new HazardSite(0, centre.X + 20000, centre.Z, 150, TownType.Town)], NoAcid), Settings, [[0]], []);
        c.That(HazardLayer.Decide(HazardContext.For(far, 0, false, from, to), from, to) is null, "15 pre-test: a hostile site 20,000 away does not touch the search");
        c.That(HazardLayer.Decide(HazardContext.For(new HazardSnapshot(geo, HazardSettings.Off, [[0]], []), 0, false, from, to), from, to) is null,
            "16 the layer off: no search has a hazard state");
    }

    static void HostileRule(Checks c)
    {
        // Factions 0..3; relations one-sided: 0 views 1 as hostile, 1 does not mind 0; 2 views 0 as hostile; 3 is a player faction.
        bool Hostile(int a, int b) => (a, b) is (0, 1) or (2, 0) or (1, 3);
        int[] owners = [1, 0, 2, 3, -1];
        bool[] player = [false, false, false, true, false];
        var rows = HazardSnapshot.HostileRows(4, owners, player, Hostile, playerOutposts: false);
        c.That(rows[0].SequenceEqual([0, 2]), "faction 0: site of 1 (its own view) and of 2 (2's view of it): either side", string.Join(",", rows[0]));
        c.That(rows[1].SequenceEqual([1]), "faction 1: the site of 0, whose view of 1 is hostile (the owner's side)", string.Join(",", rows[1]));
        c.That(rows[2].SequenceEqual([1]), "faction 2: the site of 0", string.Join(",", rows[2]));
        c.That(rows[3].SequenceEqual([0]), "faction 3: the site of 1, whose view of 3 is hostile", string.Join(",", rows[3]));
        c.That(!rows.Any(r => r.Contains(3)) && !rows.Any(r => r.Contains(4)), "a player faction's site and a site without owner: never, by default");
        var withPlayer = HazardSnapshot.HostileRows(4, owners, player, Hostile, playerOutposts: true);
        c.That(withPlayer[1].SequenceEqual([1, 3]), "player towns count (setting on): faction 1, hostile to the player faction, counts its town",
            string.Join(",", withPlayer[1]));
    }

    /// <summary>
    /// A world on the detour mesh with a synchronous path service, the snapshot's walker classes from its characters (one of each class), and the
    /// paths PathService.Answer gives each through the hostile disc.
    /// </summary>
    static void Classes(Checks c)
    {
        Ensure();
        var (navWorld, g) = World(detour: true);
        var nav = new NavmeshWalkability((_, _) => 0f);
        typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav, [navWorld]);
        var paths = new PathService(nav, true);
        using var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, nav, [new MovementSystem(paths)]);
        world.TellReady(false);
        var from = g.At(50, 300);
        var to = g.At(1150, 300);
        CharacterId Spawn(CharacterCold cold) => world.Characters.Spawn(new CharacterHot { Position = from, Alive = true }, cold, world.Tick);
        var npc = Spawn(new CharacterCold { Name = "npc", Faction = 0, SquadId = 7 });
        var player = Spawn(new CharacterCold { Name = "player", Faction = 2, IsPlayer = true, SquadId = 9 });
        var squadmate = Spawn(new CharacterCold { Name = "follower", Faction = 0, SquadId = 9 });
        var playerFaction = Spawn(new CharacterCold { Name = "player faction", Faction = 2, SquadId = 11 });
        var animal = Spawn(new CharacterCold { Name = "animal", Faction = 0, SquadId = 12, Fighter = new Fighter(null) { IsAnimal = true } });
        var walkers = HazardSnapshot.Classify(world, f => f == 2);
        c.That(walkers[npc] is { Excluded: false, Faction: 0 }, "an NPC of faction 0: touched", walkers[npc].ToString());
        c.That(walkers[player].Why == ExclusionReason.Player, "a player character: left alone", walkers[player].ToString());
        c.That(walkers[squadmate].Why == ExclusionReason.PlayerSquadOrFaction, "an NPC in a player's squad (a follower): left alone", walkers[squadmate].ToString());
        c.That(walkers[playerFaction].Why == ExclusionReason.PlayerSquadOrFaction, "a character of a player faction: left alone", walkers[playerFaction].ToString());
        c.That(walkers[animal].Why == ExclusionReason.Animal, "an animal: left alone", walkers[animal].ToString());

        var centre = g.At(600, 300);
        var geo = HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid);
        var snap = new HazardSnapshot(geo, Settings, [[0], [], [0]], walkers);
        HazardLayer.Publish(paths, snap);
        PathResult Answer(CharacterId who)
        {
            long id = paths.Submit(who, from, to, 0, WaterCost.Uniform(7));
            return paths.Drain().Single(a => a.Id == id).Path;
        }
        var before = HazardLayer.Counters;
        var plain = Key(HazardLayer.With(null, () => nav.FindPath(from, to, Greenlander)));
        var npcPath = Answer(npc);
        c.That(npcPath.Found && !Enters(npcPath, centre, 150), "the NPC's answer goes round the hostile town");
        foreach (var (name, who) in new[] { ("player", player), ("follower", squadmate), ("player faction", playerFaction), ("animal", animal) })
            c.That(Key(Answer(who)) == plain, $"the {name}'s answer: the game's own, bit for bit (faction 0 or 2, both hostile to the site)");
        var after = HazardLayer.Counters;
        c.That(after.RequestsWithContext - before.RequestsWithContext == 1 && after.LeftPlayer - before.LeftPlayer == 1
            && after.LeftSquad - before.LeftSquad == 2 && after.LeftAnimal - before.LeftAnimal == 1, "counted: 1 with a context, 1 player, 2 squad or faction, 1 animal",
            $"{after.RequestsWithContext - before.RequestsWithContext} {after.LeftPlayer - before.LeftPlayer} {after.LeftSquad - before.LeftSquad} {after.LeftAnimal - before.LeftAnimal}");
        var stranger = new CharacterId(999, 1);
        c.That(HazardLayer.ContextFor(snap, stranger, from, to) is null, "a character the snapshot does not know: left alone");
        HazardLayer.Publish(paths, null);
        c.That(Key(Answer(npc)) == plain, "no snapshot published (layer off): the NPC's answer is the game's own");
    }

    static void Keys(Checks c)
    {
        Ensure();
        var (_, g) = World(detour: true);
        var centre = g.At(600, 300);
        var snap = new HazardSnapshot(HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid), Settings, [[0], []], []);
        var from = g.At(50, 300);
        var to = g.At(1150, 300);
        var k1 = HazardLayer.Decide(HazardContext.For(snap, 0, false, from, to), from, to);
        var k2 = HazardLayer.Decide(HazardContext.For(snap, 0, false, from, to), from, to);
        c.That(k1 is not null && k1.Equals(k2) && k1.GetHashCode() == k2!.GetHashCode(), "the same sites and acid: equal, whoever asks");
        c.That(HazardLayer.Decide(HazardContext.For(snap, 1, false, from, to), from, to) is null, "a faction not hostile to the site: no state");
    }

    /// <summary>
    /// The nearest point after a failed exact search, asked as the game asks it (the same query and walker): a costed search that explored all it
    /// could reach gives the game's own point from its tree, without a second search and by the way round; one the limit cut short was run
    /// again at the game's own costs, so the nearest point is read from the game's own tree.
    /// </summary>
    static void Nearest(Checks c)
    {
        Ensure();
        (PathResult Near, long Searches) Toward(NavWorld w, HazardContext? ctx, Vector3 a, Vector3 b, NavAgent agent) => HazardLayer.With(ctx, () =>
        {
            var query = new NavQuery(w);
            c.That(!query.FindPath(a, b, agent).Found, "the exact search finds nothing");
            long s0 = NavQuery.Stats.Searches;
            var near = query.FindPathToward(a, b, agent);
            return (near, NavQuery.Stats.Searches - s0);
        });

        // The detour mesh with an island east of it: the nearest point is at the corridor's east end, the hostile disc on the straight way.
        var g = new HzGrid();
        for (int i = 0; i < 24; i++)
            for (int j = 5; j <= 6; j++) g.Add(i, j);
        for (int j = 7; j <= 11; j++)
            foreach (int i in new[] { 0, 1, 22, 23 }) g.Add(i, j);
        for (int i = 2; i < 22; i++)
            for (int j = 10; j <= 11; j++) g.Add(i, j);
        for (int i = 30; i < 32; i++)
            for (int j = 5; j <= 6; j++) g.Add(i, j);
        // A mesh of its own for each: since 0.60/0.61 the game reuses a search that just failed between the same points on the same mesh.
        var small = g.Build();
        var from = g.At(50, 300);
        var island = g.At(1550, 300);
        var centre = g.At(600, 300);
        var snap = new HazardSnapshot(HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid), Settings, [[0]], []);
        var (plain, _) = Toward(small, null, from, island, Greenlander);
        var (round, more) = Toward(g.Build(), HazardContext.For(snap, 0, false, from, island), from, island, Greenlander);
        c.That(plain.Found && round.Found && Vector3.Distance(plain.Points[^1], round.Points[^1]) < 0.01f, "explored to the end: the game's own nearest point",
            $"{plain.Points[^1]} {round.Points[^1]}");
        c.That(more == 0 && Enters(plain, centre, 150) && !Enters(round, centre, 150), "from the costed tree: no second search, and the way goes round the town", more.ToString());

        // An island past the large mesh: both searches stop at the limit, the costed one on other ground; the game reads its own.
        var (large, a, _, far) = Large();
        var (own, _) = Toward(large, null, a, far, Plain);
        var (cut, again) = Toward(large, HazardContext.For(AcidEverywhere(25), 0, false, a, far), a, far, Plain);
        c.That(again == 0 && Key(cut) == Key(own), "cut at the limit: the game's own search ran in its place, its nearest point bit for bit", $"{again} searches, {Short(cut)}");
    }

    static void LeftAlone(Checks c)
    {
        Ensure();
        var (w, g) = World(detour: true);
        var centre = g.At(600, 300);
        var from = g.At(50, 300);
        var to = g.At(1150, 300);
        var snap = new HazardSnapshot(HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid), Settings, [[0]], []);
        var search = Targets.Method(Targets.Check(HazardTargets.Current.Search));
        bool ends = w.TryFindPolygon(from, 10, out var start, out _) & w.TryFindPolygon(to, 10, out var goal, out _);
        c.That(ends, "both ends on the mesh");
        object Cache()
        {
            var type = search.GetParameters().Single(p => p.Name == "cache").ParameterType;
            var made = type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).OrderBy(k => k.GetParameters().Length).First();
            return made.Invoke([.. made.GetParameters().Select(p => p.ParameterType == typeof(NavWorld) ? w : p.ParameterType == typeof(NavQuery) ? new NavQuery(w)
                : p.ParameterType == typeof(NavAgent) ? (object)Greenlander : p.ParameterType == typeof(float) ? Greenlander.Radius : null!)]);
        }
        long Touched(NavAgent agent, long deadline, object? cache)
        {
            long t0 = HazardLayer.Counters.SearchesTouched;
            HazardLayer.With(HazardContext.For(snap, 0, false, from, to), () =>
            {
                search.Invoke(new NavQuery(w), [start, from, goal, to, agent, null, deadline, cache, null]);
                return 0;
            });
            return HazardLayer.Counters.SearchesTouched - t0;
        }
        c.That(Touched(Greenlander, 0, null) == 1, "an ordinary search: touched");
        c.That(Touched(Greenlander with { DoorsClosed = true }, 0, null) == 0, "a walker with every door shut (the gate pass): left alone");
        c.That(Touched(Greenlander, long.MaxValue, null) == 0, "a search with a deadline (a client's proposal): left alone");
        c.That(Touched(Greenlander, 0, Cache()) == 0, "a search with a portal cache (the gate pass): left alone");
    }

    /// <summary>
    /// The large made-up mesh: 600 x 300 cells of 5 (180,000 polygons) with a band of deep water across its whole width at rows 200..219, start
    /// at the bottom, goal at the top. At water cost 1 the game goes straight through (a few thousand polygons); with acid water x25 every polygon
    /// before the band costs less than the crossing, so the costed search runs to the 100,000 limit.
    /// </summary>
    static (NavWorld World, Vector3 From, Vector3 To, Vector3 Island) Large()
    {
        if (s_large is { } done) return done;
        var g = new HzGrid(5);
        for (int j = 0; j < 300; j++)
            for (int i = 0; i < 600; i++) g.Add(i, j, j is >= 200 and < 220 ? NavArea.WaterDeep : NavArea.Ground);
        // An island apart: unreachable at any cost (the search from the big mesh runs to the limit before it can tell).
        for (int j = 0; j < 4; j++)
            for (int i = 0; i < 4; i++) g.Add(650 + i, j);
        return (s_large = (g.Build(), g.At(1500, 50), g.At(1500, 1450), g.At(3260, 10))).Value;
    }

    static (NavWorld, Vector3, Vector3, Vector3)? s_large;

    /// <summary>The detour mesh with an island apart: a goal unreachable at any cost, proven by an exhaustive search (a few hundred polygons).</summary>
    static (NavWorld World, Vector3 From, Vector3 Island) SmallIsland()
    {
        var g = new HzGrid();
        for (int i = 0; i < 24; i++)
            for (int j = 5; j <= 6; j++) g.Add(i, j);
        for (int i = 30; i < 32; i++)
            for (int j = 0; j < 2; j++) g.Add(i, j);
        return (g.Build(), g.At(50, 300), g.At(1550, 50));
    }

    static readonly NavAgent Plain = NavAgent.Human with { Water = WaterCost.Uniform(1) };

    static HazardSnapshot AcidEverywhere(float factor)
    {
        var acid = NoAcid;
        Array.Fill(acid, 1f);
        return new HazardSnapshot(HazardGeometry.Synthetic([], acid), Settings with { Acid = factor, Cap = factor }, [[]], []);
    }

    static long Exhausted() => NavQuery.Stats.Exhausted;

    static void LimitCut(Checks c)
    {
        Ensure();
        c.That(WorldLayout.ZoneSize >= 3300, "the zone holds the large mesh", WorldLayout.ZoneSize.ToString());
        var (world, from, to, island) = Large();
        var snap = AcidEverywhere(25);
        var hitLimit = typeof(NavQuery).GetNestedType("SearchScratch", BindingFlags.NonPublic)!.GetField("HitLimit")!;
        var scratch = typeof(NavQuery).GetField("s_searchScratch", BindingFlags.NonPublic | BindingFlags.Static)!;
        bool HitLimit() => (bool)hitLimit.GetValue(scratch.GetValue(null))!;

        (PathResult Result, bool Cut, long Exhausted, bool HitLimit) Run(HazardContext? ctx, Vector3 a, Vector3 b)
        {
            bool cut = false;
            long e0 = Exhausted();
            var r = HazardLayer.With(ctx, () =>
            {
                var query = new NavQuery(world);
                var result = query.FindPath(a, b, Plain);
                cut = HazardLayer.LastCut;
                return result;
            });
            return (r, cut, Exhausted() - e0, HitLimit());
        }

        HazardLayer.NoFallback = true; // The cut search alone; the fallback has its own test.
        var plain = Run(null, from, to);
        c.That(plain.Result.Found && plain.Exhausted == 0 && !plain.Cut, "the game's costs: found straight through, no limit", Short(plain.Result));
        var ctx = HazardContext.For(snap, 0, false, from, to);
        var costed = Run(ctx, from, to);
        c.That(!costed.Result.Found, "acid x25: the costed search finds nothing (cut at the limit)", Short(costed.Result));
        c.That(costed.Cut && costed.Exhausted == 1, "the layer's detection says cut; the game's own count of searches run to the limit agrees (1)",
            $"cut {costed.Cut}, game {costed.Exhausted}");
        c.That(costed.HitLimit, "the scratch's HitLimit flag agrees");

        var bigIsland = Run(HazardContext.For(snap, 0, false, from, island), from, island);
        c.That(!bigIsland.Result.Found && bigIsland.Cut && bigIsland.Exhausted == 1,
            "an island past 180,000 reachable polygons: the search runs to the limit first (a cut, and the game counts it so)", $"cut {bigIsland.Cut}, game {bigIsland.Exhausted}");
        var (small, sFrom, sIsland) = SmallIsland();
        bool smallCut = true;
        long s0 = Exhausted();
        var smallResult = HazardLayer.With(HazardContext.For(snap, 0, false, sFrom, sIsland), () =>
        {
            var r = new NavQuery(small).FindPath(sFrom, sIsland, Plain);
            smallCut = HazardLayer.LastCut;
            return r;
        });
        bool smallHit = HitLimit();
        c.That(!smallResult.Found && !smallCut && Exhausted() == s0 && HazardLayer.LastKey is null,
            "an island on a small mesh (unreachable at any cost): an exhaustive failure, not a cut", $"cut {smallCut}, game {Exhausted() - s0}");
        c.That(!smallHit, "HitLimit agrees (false)");
        HazardLayer.NoFallback = false;

    }

    static void Fallback(Checks c)
    {
        Ensure();
        var (navWorld, from, to, _) = Large();
        var snap = AcidEverywhere(25);
        var ctx = HazardContext.For(snap, 0, false, from, to);
        NavmeshWalkability Nav()
        {
            var nav = new NavmeshWalkability((_, _) => 0f);
            typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav, [navWorld]);
            return nav;
        }
        string Outcome(PathResult p) => p.Found ? "found" : p.Unreachable ? "Unreachable" : "not found";

        var off = Nav().FindPath(from, to, Plain);
        c.That(off.Found, "layer off: the game finds the way", Outcome(off));

        // Without the fallback (tests' switch): the case of Stobe's Gamble in the lab, made up. The costed exact search is cut at the limit, the
        // game's nearest-point search answers, and its unreachable memory (keyed by ground, not by who asked) then turns the goal Unreachable for
        // a walker the layer never touched.
        HazardLayer.NoFallback = true;
        var bad = Nav();
        var costed = HazardLayer.With(ctx, () => bad.FindPath(from, to, Plain));
        var next = HazardLayer.With(null, () => bad.FindPath(from, to, Plain));
        HazardLayer.NoFallback = false;
        c.That(!costed.Found, "no fallback: the costed walker gets no path (the false Unreachable)", Outcome(costed));
        c.That(!next.Found, "no fallback: an untouched walker asking next is refused from the game's memory", Outcome(next));

        var before = HazardLayer.Counters;
        var good = Nav();
        var fixedRun = HazardLayer.With(ctx, () => good.FindPath(from, to, Plain));
        var after = HazardLayer.Counters;
        var nextGood = HazardLayer.With(null, () => good.FindPath(from, to, Plain));
        c.That(fixedRun.Found && Key(fixedRun) == Key(off), "with the fallback: found, the game's own path (the exact search run again at the game's costs)",
            Outcome(fixedRun));
        c.That(after.FallbackRuns - before.FallbackRuns == 1 && after.FallbackFound - before.FallbackFound == 1 && after.LimitCuts > before.LimitCuts,
            "counted: 1 rerun, 1 false Unreachable prevented", $"{after.FallbackRuns - before.FallbackRuns} {after.FallbackFound - before.FallbackFound}");
        c.That(nextGood.Found, "the next walker: found (nothing false in the game's memory)", Outcome(nextGood));

        // A touched search that fails outright (an exhaustive failure) is not run again: it proves the goal out of reach at any cost.
        var (small, sFrom, sIsland) = SmallIsland();
        var nav2 = new NavmeshWalkability((_, _) => 0f);
        typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav2, [small]);
        var before2 = HazardLayer.Counters;
        var none = HazardLayer.With(HazardContext.For(snap, 0, false, sFrom, sIsland), () => nav2.FindPath(sFrom, sIsland, Plain));
        var after2 = HazardLayer.Counters;
        c.That(!none.Found && after2.FallbackRuns == before2.FallbackRuns && after2.SearchesTouched > before2.SearchesTouched,
            "an exhaustive failure (a touched search): no rerun", Outcome(none));
    }

    static void Faults(Checks c)
    {
        Ensure();
        var log = new List<string>();
        HazardLayer.Install(s_harmony, log.Add);
        for (int i = 0; i < HazardLayer.FaultLimit; i++) HazardLayer.Fault("tests", new InvalidOperationException("made up"));
        c.That(!HazardLayer.Running && HazardLayer.State.State == LayerState.Faulted, "3 faults: off for the session", HazardLayer.State.ToString());
        c.That(InForce.HazardNotice(new HazardTuning(true, 3, true, 3, 25, 1000, false), HazardLayer.State)?.Contains("3 faults") == true, "the notice says why");
        var (w, g) = World(detour: true);
        var centre = g.At(600, 300);
        var snap = new HazardSnapshot(HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid), Settings, [[0]], []);
        var from = g.At(50, 300);
        var to = g.At(1150, 300);
        c.That(Key(Ask(w, HazardContext.For(snap, 0, false, from, to), from, to)) == Key(Ask(w, null, from, to)), "a faulted layer gives the game's own answer");
        HazardLayer.ResetForTests();
        c.That(HazardLayer.Running, "the tests put it back");
    }

    static void Command(Checks c)
    {
        var settings = new PathfindingSettings();
        var t = HazardTuning.From(settings);
        c.That(t == new HazardTuning(true, 3, true, 3, 25, 1000, false) && t.On, "Balanced's tuning: towns x3, acid x3, cap 25, margin 1000", t.Describe());
        c.That(t.Settings == new HazardSettings(true, true, true, 3, 3, 25, 1000, false), "its engine settings");
        c.That(HazardTuning.Vanilla.Settings == HazardSettings.Off && !HazardTuning.Vanilla.On, "vanilla: off");
        var codec = new HazardTuningCodec();
        var command = new HazardTuningCommand(new HazardTuning(true, 5, false, 3.5f, 0, 2500, true)) { Tick = 42 };
        using var bytes = new MemoryStream();
        using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) codec.Write(w, command);
        bytes.Position = 0;
        using var r = new BinaryReader(bytes);
        var back = codec.Read(r, 42);
        c.That(back.Tuning == command.Tuning && back.Tick == 42, "the codec round trip");
        var sent = new List<SimCommand>();
        var worlds = new WorldCounter();
        var link = new HazardLink(settings, worlds, sent.Add, () => 7);
        worlds.Next();
        c.That(link.Frame(false) && !link.Frame(false) && sent.Count == 1, "sent once per world and change");
        settings.HostileTownFactor = 5;
        c.That(link.Frame(false) && sent.Count == 2 && ((HazardTuningCommand)sent[^1]).Tuning.Town == 5, "sent again when changed");
        c.That(!link.Frame(true) && link.Sent is null, "nothing on the title screen");
        c.That(HazardLink.Allow(null!, new HazardTuningCommand(t) { Tick = 0, Seat = 0 }) && !HazardLink.Allow(null!, new HazardTuningCommand(t) { Tick = 0, Seat = 1 }),
            "only the host's command is taken");
    }

    static void Migration(Checks c)
    {
        // A 2.0.0 file (layout 4) of each profile.
        foreach (var profile in new[] { PathProfile.VanillaSafe, PathProfile.Balanced, PathProfile.Aggressive })
        {
            var saved = new Dictionary<string, string> { ["SettingsLayout"] = "4", ["Profile"] = profile.ToString() };
            foreach (string key in Ui.ProfileSync.Governed.Except(SavedSettings.HazardKeys))
                saved[key] = Convert.ToString(Ui.ProfileSync.PresetValue(key, profile), System.Globalization.CultureInfo.InvariantCulture)!;
            var loaded = SavedSettings.FromJson(SettingsTests.Json(saved), "MeitouPathfinding");
            string what = $"2.0.0 {profile}";
            c.That(loaded.Profile == profile && loaded.SettingsLayout == PathfindingSettings.CurrentLayout, what + ": profile kept, layout 5", $"{loaded.Profile} {loaded.SettingsLayout}");
            foreach (string key in SavedSettings.HazardKeys)
                c.That(Equals(typeof(PathfindingSettings).GetProperty(key)!.GetValue(loaded), Ui.ProfileSync.PresetValue(key, profile)),
                    $"{what}: {key} takes the profile's value", typeof(PathfindingSettings).GetProperty(key)!.GetValue(loaded)?.ToString());

            // Through the game's own settings group: still the profile after the carry-over and the reconcile.
            var (group, settings, refused) = SettingsTests.Game(saved);
            var profiles = new Ui.ProfileSync(group, settings);
            var plan = SavedSettings.Plan(settings);
            profiles.Upgrade(plan.Changes);
            profiles.Reconcile();
            c.That(refused.Count == 0 && settings.Profile == profile && settings.SettingsLayout == PathfindingSettings.CurrentLayout && !plan.Notice,
                what + " (game's group): still the profile, layout 5, no notice", $"{settings.Profile} {settings.SettingsLayout} {plan.Notice}");
            c.That(settings.AvoidHostileTowns == (profile != PathProfile.VanillaSafe) && settings.AvoidAcidWater == (profile != PathProfile.VanillaSafe)
                && settings.HostileTownFactor == (profile == PathProfile.Aggressive ? 5f : 3f), what + ": VanillaSafe off, Balanced x3, Aggressive x5");
        }

        // A 2.0.0 Custom file keeps every value and gets the hazard settings at Balanced's.
        var custom = new Dictionary<string, string>
        {
            ["SettingsLayout"] = "4", ["Profile"] = "Custom", ["WaterAvoidance"] = "13", ["Acceleration"] = "27", ["BackOffUnreachable"] = "false",
        };
        var (g2, s2, _) = SettingsTests.Game(custom);
        var p2 = new Ui.ProfileSync(g2, s2);
        var plan2 = SavedSettings.Plan(s2);
        p2.Upgrade(plan2.Changes);
        p2.Reconcile();
        c.That(s2.Profile == PathProfile.Custom && s2.WaterAvoidance == 13 && s2.Acceleration == 27 && s2.BackOffUnreachable && s2.SettingsLayout == PathfindingSettings.CurrentLayout,
            "2.0.0 Custom: Custom, its values kept");
        c.That(s2.AvoidHostileTowns && s2.HostileTownFactor == 3 && s2.AvoidAcidWater && s2.AcidWaterFactor == 3 && s2.HazardCostCap == 25
            && s2.HazardMargin == 1000 && !s2.PlayerOutpostsHostile, "2.0.0 Custom: the hazard settings at Balanced's");

        // A 1.x preset file: straight to the 2.1.0 preset (VanillaSafe stays off).
        var vs = SavedSettings.FromJson(SettingsTests.Json(new() { ["SettingsLayout"] = "3", ["Profile"] = "VanillaSafe", ["TuneBodies"] = "false",
            ["WideFootprintScale"] = "1", ["Acceleration"] = "20", ["AvoidHazards"] = "false", ["HazardAvoidance"] = "6", ["BackOffUnreachable"] = "false",
            ["RecoverOffMesh"] = "false", ["LongStepsInPieces"] = "false", ["WallFloorBand"] = "false" }), "MeitouPathfinding");
        c.That(vs.Profile == PathProfile.VanillaSafe && !vs.AvoidHostileTowns && !vs.AvoidAcidWater && vs.SettingsLayout == PathfindingSettings.CurrentLayout, "a 1.3.x VanillaSafe file: the layer off");
        var current = new PathfindingSettings { SettingsLayout = PathfindingSettings.CurrentLayout, Profile = PathProfile.Aggressive, HostileTownFactor = 5 };
        c.That(SavedSettings.Plan(current) == SavedSettings.Migration.None, "a current file: nothing to do");

        // The presets and the profile cycle.
        c.That(SavedSettings.HazardKeys.All(k => Ui.ProfileSync.Governed.Contains(k)), "every hazard setting is governed by the profile");
        c.That(!PathfindingSettings.RestartOnly.Overlaps(SavedSettings.HazardKeys), "none waits for a restart (live)");
    }

    /// <summary>
    /// Runs each of the layer's patched methods once (a request through PathService.Answer, an exact path through NavmeshWalkability, the
    /// long route and road walks by reflection, TryCross directly) with the hook counter on, and fails for every patch of the layer's Harmony id
    /// whose hook did not run: an installed patch that never executes (an inlined target, a wrong overload) fails here.
    /// </summary>
    static void HooksRun(Checks c)
    {
        Ensure();
        var set = HazardLayer.Set!;
        lock (HazardLayer.HookRuns) HazardLayer.HookRuns.Clear();
        HazardLayer.CountHooks = true;
        try
        {
            var (navWorld, g) = World(detour: true);
            var nav = new NavmeshWalkability((_, _) => 0f);
            typeof(NavmeshWalkability).GetMethod("SetWorld", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(nav, [navWorld]);
            var paths = new PathService(nav, true);
            using var world = new World(new WorldSettings { Seed = 1, Threads = 1 }, nav, [new MovementSystem(paths)]);
            world.TellReady(false);
            var from = g.At(50, 300);
            var to = g.At(1150, 300);
            var npc = world.Characters.Spawn(new CharacterHot { Position = from, Alive = true }, new CharacterCold { Name = "npc", Faction = 0 }, world.Tick);
            var centre = g.At(600, 300);
            var snap = new HazardSnapshot(HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid), Settings, [[0]],
                HazardSnapshot.Classify(world, _ => false));
            HazardLayer.Publish(paths, snap);
            long id = paths.Submit(npc, from, to, 0, WaterCost.Uniform(7));
            var answer = paths.Drain().Single(a => a.Id == id).Path;
            c.That(answer.Found && !Enters(answer, centre, 150), "the request through Answer went round (the layer acted)");
            HazardLayer.Publish(paths, null);

            // TryCross (ClientCorridor's step across a polygon edge: only a client route proposal reaches it in play).
            var query = new NavQuery(navWorld);
            var mesh = navWorld.Mesh(0);
            int p0 = Enumerable.Range(0, mesh.PolygonCount).First(p => mesh.Neighbours[p].Any(n => n >= 0));
            int p1 = mesh.Neighbours[p0].First(n => n >= 0);
            var cross = typeof(NavQuery).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single(m => m.Name == "TryCross");
            object[] args = [new NavRef(0, p0), new NavRef(0, p1), Greenlander, mesh.Centre(p1), mesh.Centre(p0), 0f];
            cross.Invoke(query, args);

            // The long route and the road walks: run with what the call needs (made-up roads may throw inside; the hooks run first).
            foreach (var spec in new[] { set.LongRoute }.Concat(set.Roads))
            {
                var m = Targets.Method(Targets.Check(spec));
                var call = m.GetParameters().Select(p => Arg(p.ParameterType, navWorld, from, to)).ToArray();
                try
                {
                    m.Invoke(m.IsStatic ? null : nav, call);
                }
                catch (TargetInvocationException)
                {
                }
            }
        }
        finally
        {
            HazardLayer.CountHooks = false;
        }

        var expected = new List<string>();
        foreach (var spec in set.All.Where(s => s.Patched))
        {
            var m = Targets.Method(Targets.Check(spec));
            var info = Harmony.GetPatchInfo(m);
            if (info is null)
            {
                c.Fail($"{spec}: no patches at all");
                continue;
            }
            foreach (var p in info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers).Where(p => p.owner == s_harmony.Id))
                expected.Add(m.Name + ":" + p.PatchMethod.Name);
            if (info.Transpilers.Any(p => p.owner == s_harmony.Id)) expected.Add(m.Name + ":Scale");
        }
        Dictionary<string, long> runs;
        lock (HazardLayer.HookRuns) runs = new(HazardLayer.HookRuns);
        foreach (string key in expected) c.That(runs.GetValueOrDefault(key) > 0, $"hook {key} ran", runs.GetValueOrDefault(key).ToString());
        int patched = set.All.Count(s => s.Patched);
        c.That(expected.Select(k => k.Split(':')[0]).Distinct().Count() == set.All.Where(s => s.Patched).Select(s => s.Name).Distinct().Count(),
            $"every one of the {patched} patched targets has a patch of the layer", string.Join(", ", expected));
    }

    static object? Arg(Type t, NavWorld world, Vector3 from, Vector3 to)
    {
        var e = t.IsByRef ? t.GetElementType()! : t;
        if (e == typeof(NavWorld)) return world;
        if (e == typeof(Vector3)) return to;
        if (e == typeof(NavAgent)) return Greenlander;
        if (e == typeof(NavQuery)) return new NavQuery(world);
        if (e.IsArray) return Array.CreateInstance(e.GetElementType()!, 0);
        if (e.IsGenericType && e.GetGenericTypeDefinition() == typeof(List<>)) return Activator.CreateInstance(e);
        if (e == typeof(string)) return null;
        return e.IsValueType ? Activator.CreateInstance(e) : null;
    }
}
