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
/// animals) through PathService's own answer, the hostile rule, the memo key with two factions, the limit-cut detection against the game's own
/// count (and the HitLimit flag from 0.41.0), the fallback against the false Unreachable the game's memory would keep, faults, the command,
/// the settings layout 5 migration, and that every installed patch runs.
/// </summary>
static class HazardTests
{
    public static IEnumerable<(string, Action<Checks>)> All =>
    [
        ("hazard: an unknown version: nothing patched, the layer off, the notice", Refused),
        ("hazard: installs on this version (the IL set expected for it)", Installs),
        ("hazard: the lab's synthetic checks (towns, exemptions, only way through, acid, immune walkers, the cap)", Synthetic),
        ("hazard: the hostile rule (either side at or below -30) and player towns", HostileRule),
        ("hazard: player characters, their squads and faction, and animals are left alone (through PathService.Answer)", Classes),
        ("hazard: the memo key keeps two factions' searches apart", MemoKey),
        ("hazard: the limit-cut detection matches the game's own count (and HitLimit from 0.41.0)", LimitCut),
        ("hazard: the fallback: a costed search the limit cuts short never becomes a false Unreachable", Fallback),
        ("hazard: faults turn the layer off for the session", Faults),
        ("hazard: the hazard-tuning command and the settings' tuning", Command),
        ("hazard: settings layout 5 migration from 2.0.0", Migration),
        ("hazard: every installed patch runs (fails if one is installed but never executed)", HooksRun),
    ];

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

    static void GuardsOff()
    {
        if (EngineGuards.Guard.State != GuardState.Active || EngineGuards.Remember.State != GuardState.Active)
        {
            EngineGuards.ResetForTests();
            EngineGuards.Install(new Harmony("tests.engine"), new EngineOptions(), _ => { });
        }
        EngineGuards.Switch(false, false);
    }

    /// <summary>The set a known game version must take (null for a version the tests do not know).</summary>
    static string? Expected(string game) => game switch
    {
        "0.33.0" or "0.34.0" or "0.35.0" or "0.37.0" => "0.33.0-0.37.0",
        "0.38.1" or "0.40.0" => "0.38.1, 0.40.0",
        "0.41.0" or "0.42.0" => "0.41.0, 0.42.0",
        "0.45.0" => "0.45.0",
        "0.46.1" or "0.46.2" or "0.47.1" => "0.46.1, 0.46.2, 0.47.1",
        _ => null,
    };

    static string Game => Path.GetFileName(Environment.CurrentDirectory.TrimEnd('/'));

    static void Refused(Checks c)
    {
        var current = HazardTargets.Resolve().Set;
        c.That(current is not null, "this version has a set", HazardTargets.Resolve().Problem);
        if (current is null) return;
        // Every target with another fingerprint in turn: no set matches.
        int refused = 0;
        var all = current.All.ToList();
        foreach (var target in all)
        {
            var changed = Mutate(current, target);
            var (set, _, problem) = HazardTargets.Resolve([.. HazardTargets.Sets.Select(x => x == current ? changed : x)]);
            // The problem names the closest set's first difference: on a tie with another set that is not always this target.
            if (set is null && problem?.Contains("fingerprint") == true) refused++;
            else c.Fail($"{target} with another fingerprint: still {set?.Versions} ({problem})");
        }
        c.That(refused == all.Count, $"all {all.Count} targets of {current.Versions}: another fingerprint refuses the version", refused.ToString());

        // The install itself on an unknown version: nothing patched, the state and the notice.
        if (HazardLayer.Set is null)
        {
            var log = new List<string>();
            var wrong = Mutate(current, current.Expand);
            HazardLayer.Install(new Harmony("tests.hazard.refused"), log.Add, [wrong]);
            c.That(HazardLayer.State.State == GuardState.Refused && !HazardLayer.Running && HazardLayer.Set is null, "refused, not running",
                HazardLayer.State.ToString());
            c.That(log.Count(l => l.Contains("hazard layer left out")) == 1, "logged once", string.Join(" / ", log));
            var expand = Targets.Method(Targets.Check(current.Expand));
            c.That(Harmony.GetPatchInfo(expand)?.Transpilers.Any(p => p.owner == "tests.hazard.refused") != true, "nothing patched");
            string? notice = InForce.HazardNotice(new HazardTuning(true, 3, true, 3, 25, 1000, false), HazardLayer.State);
            c.That(GateTests.NamesBothVersions(notice, "hostile towns and acid water off") && !notice!.Contains("fingerprint")
                && HazardLayer.UnknownVersion, "the notice: both versions, not checked, an update needed", notice);
            c.That(log.Single(l => l.Contains("hazard layer left out")).Contains("fingerprint"), "the detail in the log", string.Join(" / ", log));
            c.That(InForce.HazardNotice(HazardTuning.Vanilla, HazardLayer.State) is null, "no notice when the settings want the layer off");
            var shown = InForce.Hazards(null, HazardLayer.State, HazardLayer.Counters);
            c.That(shown.StartsWith("off: this MeitouClient version is not checked; ") && shown.Length <= 300 && shown.EndsWith(" faults"),
                "the row says so, whole within 300", shown);
            HazardLayer.ResetInstallForTests();
        }
    }

    /// <summary>The set with <paramref name="target"/>'s fingerprint changed (as on a version whose method differs).</summary>
    static HazardTargetSet Mutate(HazardTargetSet set, TargetSpec target) =>
        set with { Prints = new Dictionary<string, string>(set.Prints) { [target.ToString()] = "0000000000000000" } };

    static void Installs(Checks c)
    {
        Ensure();
        c.That(HazardLayer.State.State == GuardState.Active && HazardLayer.Running, "active", HazardLayer.State.ToString());
        foreach (var check in HazardLayer.Checks) c.That(check.Ok, $"{check.Spec} as expected", check.Problem);
        c.That(HazardLayer.Set?.Versions == (Expected(Game) ?? HazardLayer.Set?.Versions), $"the set for this game ({Game})", HazardLayer.Set?.Versions);
        foreach (var other in HazardTargets.Sets.Where(x => x != HazardLayer.Set))
            c.That(HazardTargets.Checks(other).Any(x => !x.Ok), $"the set for {other.Versions} does not match this game");
        // The searching Exact is the larger overload (the 24-byte wrapper from 0.38.1 is inlined, never patched).
        var exacts = typeof(NavmeshWalkability).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.Name == "Exact").ToList();
        var largest = exacts.MaxBy(m => m.GetMethodBody()!.GetILAsByteArray()!.Length)!;
        c.That(HazardLayer.Set?.Exact.IlSize == largest.GetMethodBody()!.GetILAsByteArray()!.Length && HazardLayer.Set.Exact.IlSize > Targets.MaxInlineIl,
            $"Exact: the searching overload ({exacts.Count} overloads)", HazardLayer.Set?.Exact.ToString());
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
        GuardsOff();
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
        GuardsOff();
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

    static void MemoKey(Checks c)
    {
        Ensure();
        GuardsOff();
        var (w, g) = World(detour: true);
        var centre = g.At(600, 300);
        var geo = HazardGeometry.Synthetic([new HazardSite(0, centre.X, centre.Z, 150, TownType.Town)], NoAcid);
        var snap = new HazardSnapshot(geo, Settings, [[0], []], []);
        var from = g.At(50, 300);
        var to = g.At(1150, 300);
        var fresh = new[] { Key(Ask(w, HazardContext.For(snap, 0, false, from, to), from, to)), Key(Ask(w, HazardContext.For(snap, 1, false, from, to), from, to)) };
        c.That(fresh[0] != fresh[1], "the two factions' fresh answers differ (one goes round)");
        int min = SearchMemo.MinIterations;
        SearchMemo.MinIterations = 1;
        foreach (bool disabled in new[] { false, true })
        {
            HazardLayer.KeyDisabled = disabled;
            EngineGuards.Memo!.Clear();
            EngineGuards.Switch(false, true);
            long hits = EngineGuards.Counters.MemoHits;
            int wrong = 0;
            for (int round = 0; round < 6; round++)
                for (int f = 0; f < 2; f++)
                    if (Key(Ask(w, HazardContext.For(snap, f, false, from, to), from, to)) != fresh[f]) wrong++;
            hits = EngineGuards.Counters.MemoHits - hits;
            EngineGuards.Switch(false, false);
            if (!disabled) c.That(wrong == 0 && hits >= 10, "with the hazard state in the key: every remembered answer is the faction's own", $"{hits} hits, {wrong} wrong");
            else c.That(wrong > 0, "without it (tests' switch): the memo hands one faction's corridor to the other, what the key prevents", $"{hits} hits, {wrong} wrong");
        }
        HazardLayer.KeyDisabled = false;
        SearchMemo.MinIterations = min;
        // Equal states give equal keys: the same sites and acid compare equal whoever asks; the layer off leaves the key 2.0.0's (null).
        var k1 = HazardLayer.Decide(HazardContext.For(snap, 0, false, from, to), from, to);
        var k2 = HazardLayer.Decide(HazardContext.For(snap, 0, false, from, to), from, to);
        c.That(k1 is not null && k1.Equals(k2) && k1.GetHashCode() == k2!.GetHashCode(), "equal hazard states: equal keys");
        c.That(HazardLayer.With(null, () => HazardLayer.KeyNow) is null, "no context: no hazard part");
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
        GuardsOff();
        c.That(WorldLayout.ZoneSize >= 3300, "the zone holds the large mesh", WorldLayout.ZoneSize.ToString());
        var (world, from, to, island) = Large();
        var snap = AcidEverywhere(25);
        var hitLimit = typeof(NavQuery).GetNestedType("SearchScratch", BindingFlags.NonPublic)?.GetField("HitLimit");
        var scratch = typeof(NavQuery).GetField("s_searchScratch", BindingFlags.NonPublic | BindingFlags.Static)!;
        bool? HitLimit() => hitLimit is null ? null : (bool)hitLimit.GetValue(scratch.GetValue(null))!;

        (PathResult Result, bool Cut, long Exhausted, bool? HitLimit) Run(HazardContext? ctx, Vector3 a, Vector3 b)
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

        var plain = Run(null, from, to);
        c.That(plain.Result.Found && plain.Exhausted == 0 && !plain.Cut, "the game's costs: found straight through, no limit", Short(plain.Result));
        var ctx = HazardContext.For(snap, 0, false, from, to);
        var costed = Run(ctx, from, to);
        c.That(!costed.Result.Found, "acid x25: the costed search finds nothing (cut at the limit)", Short(costed.Result));
        c.That(costed.Cut && costed.Exhausted == 1, "the layer's detection says cut; the game's own count of searches run to the limit agrees (1)",
            $"cut {costed.Cut}, game {costed.Exhausted}");
        if (HazardLayer.Set!.HitLimit) c.That(costed.HitLimit == true, "0.41.0+: the scratch's HitLimit flag agrees", costed.HitLimit?.ToString());
        else c.That(hitLimit is null, $"{HazardLayer.Set.Versions}: no HitLimit flag; the detection reads the iterations (the game's count agrees above)");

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
        bool? smallHit = HitLimit();
        c.That(!smallResult.Found && !smallCut && Exhausted() == s0 && HazardLayer.LastKey is null,
            "an island on a small mesh (unreachable at any cost): an exhaustive failure, not a cut", $"cut {smallCut}, game {Exhausted() - s0}");
        if (HazardLayer.Set.HitLimit) c.That(smallHit == false, "0.41.0+: HitLimit agrees (false)", smallHit?.ToString());

        // A memo hit (no search runs): the remembered search's iterations, under the same hazard state.
        int min = SearchMemo.MinIterations;
        SearchMemo.MinIterations = 1;
        EngineGuards.Memo!.Clear();
        EngineGuards.Switch(false, true);
        long hits0 = EngineGuards.Counters.MemoHits;
        var first = Run(ctx, from, to);
        var again = Run(ctx, from, to);
        long hits = EngineGuards.Counters.MemoHits - hits0;
        EngineGuards.Switch(false, false);
        SearchMemo.MinIterations = min;
        c.That(first.Cut && again.Cut && hits >= 1 && again.Exhausted == 0, "a remembered cut search (no search ran): still detected as cut, from the memo",
            $"hits {hits}, cut {first.Cut}/{again.Cut}, game {again.Exhausted}");

        // Skipped by the region guard: proven unreachable at any cost, not a cut.
        EngineGuards.Labels!.BuildNow(world, RadiusClasses.For(Plain.Radius));
        EngineGuards.Switch(true, false);
        long skipped0 = EngineGuards.Counters.Skipped;
        var skip = Run(ctx, from, island);
        long skipped = EngineGuards.Counters.Skipped - skipped0;
        EngineGuards.Switch(false, false);
        c.That(!skip.Result.Found && !skip.Cut, "a search the region guard skips (the island): not a cut", $"skipped {skipped}, cut {skip.Cut}");
    }

    static void Fallback(Checks c)
    {
        Ensure();
        GuardsOff();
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
        GuardsOff();
        var log = new List<string>();
        HazardLayer.Install(s_harmony, log.Add);
        for (int i = 0; i < HazardLayer.FaultLimit; i++) HazardLayer.Fault("tests", new InvalidOperationException("made up"));
        c.That(!HazardLayer.Running && HazardLayer.State.State == GuardState.Faulted, "3 faults: off for the session", HazardLayer.State.ToString());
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
            c.That(loaded.Profile == profile && loaded.SettingsLayout == 5, what + ": profile kept, layout 5", $"{loaded.Profile} {loaded.SettingsLayout}");
            foreach (string key in SavedSettings.HazardKeys)
                c.That(Equals(typeof(PathfindingSettings).GetProperty(key)!.GetValue(loaded), Ui.ProfileSync.PresetValue(key, profile)),
                    $"{what}: {key} takes the profile's value", typeof(PathfindingSettings).GetProperty(key)!.GetValue(loaded)?.ToString());

            // Through the game's own settings group: still the profile after the carry-over and the reconcile.
            var (group, settings, refused) = SettingsTests.Game(saved);
            var profiles = new Ui.ProfileSync(group, settings);
            var plan = SavedSettings.Plan(settings);
            profiles.Upgrade(plan.Changes);
            profiles.Reconcile();
            c.That(refused.Count == 0 && settings.Profile == profile && settings.SettingsLayout == 5 && !plan.Notice,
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
        c.That(s2.Profile == PathProfile.Custom && s2.WaterAvoidance == 13 && s2.Acceleration == 27 && !s2.BackOffUnreachable && s2.SettingsLayout == 5,
            "2.0.0 Custom: Custom, its values kept");
        c.That(s2.AvoidHostileTowns && s2.HostileTownFactor == 3 && s2.AvoidAcidWater && s2.AcidWaterFactor == 3 && s2.HazardCostCap == 25
            && s2.HazardMargin == 1000 && !s2.PlayerOutpostsHostile, "2.0.0 Custom: the hazard settings at Balanced's");

        // A 1.x preset file: straight to the 2.1.0 preset (VanillaSafe stays off).
        var vs = SavedSettings.FromJson(SettingsTests.Json(new() { ["SettingsLayout"] = "3", ["Profile"] = "VanillaSafe", ["TuneBodies"] = "false",
            ["WideFootprintScale"] = "1", ["Acceleration"] = "20", ["AvoidHazards"] = "false", ["HazardAvoidance"] = "6", ["BackOffUnreachable"] = "false",
            ["RecoverOffMesh"] = "false", ["LongStepsInPieces"] = "false", ["WallFloorBand"] = "false" }), "MeitouPathfinding");
        c.That(vs.Profile == PathProfile.VanillaSafe && !vs.AvoidHostileTowns && !vs.AvoidAcidWater && vs.SettingsLayout == 5, "a 1.3.x VanillaSafe file: the layer off");
        var current = new PathfindingSettings { SettingsLayout = 5, Profile = PathProfile.Aggressive, HostileTownFactor = 5 };
        c.That(SavedSettings.Plan(current) == SavedSettings.Migration.None, "a layout 5 file: nothing to do");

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
        GuardsOff();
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
