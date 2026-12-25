# MeitouPathfinding

A MeitouClient code mod (0.33.0 or later, API 9) that tunes pathfinding for every race, vanilla or modded. On top of what MeitouClient
already fixes, it gives:

- **Acceleration** (next start): every race reaches its speed sooner and stops on its spot (Balanced at least 24, Aggressive at least 30, less
  for large races: 0.5 s and 0.4 s from standing to the top run speed).
- **Placeholder race values** (next start, its own setting, on by default, every profile): modded races that hold 3 for footprint, acceleration,
  water avoidance and hull size get the human's acceleration 20, and nothing else.
- **Wide-race footprints** (next start): only races wider than 4.5 get a smaller path footprint, never below 4.5, so they detour less: in
  Balanced the smaller of their footprint and half their hull width, their body (Bonedogs 10 to 5, Beak Things 16 to 9, Cage Beasts 24 to 17.5;
  Garru, bulls and crabs are no wider than their body and keep theirs); in Aggressive that times 0.9. Humans and smaller races keep theirs.
- **Water avoidance** (live): land races avoid lakes and rivers more (Balanced lifts races under 6 to 6, the Greenlander's own; Aggressive every
  land race under 10 to 10, the Shek's own). Water-loving races (any negative value: crabs, fishmen, raptors, turtles, leviathans) keep theirs.
- **Road preference** (live): every profile keeps the faction's own; a separate switch and slider set the player's.
- Profiles (VanillaSafe, Balanced, Aggressive) with **Ctrl+Shift+N**, an "In force" view, and a warning when a data mod that sets the same race values is on.
- **Engine guards** (1.2.0; on MeitouClient 0.38.1 too since 1.2.1, on 0.40.0 since 1.2.2, on 0.41.0, 0.42.0, 0.45.0, 0.46.1 and 0.46.2
  since 1.3.4, and on 0.47.1 since 2.1.1, which recognises the game's search by its code rather than its size; next start, on by default,
  every profile; a version whose search is not one the mod has checked runs with them off, with a notice): path searches that cannot succeed are skipped and costly searches asked
  again unchanged are remembered. **Every answer stays exactly the game's own** (bit for bit); only the wasted work goes. See *Engine guards*.
- **Walker fixes** (1.3.0; live, each its own switch, on in Balanced and Aggressive, off in VanillaSafe; **NPCs only, never player
  characters**): NPCs back off after repeated "no path" answers, NPCs stuck off the navmesh are put back on their path, far characters' long steps
  are tested in pieces, and the movement wall test takes walls from the walker's own floor. **These change NPC behaviour.** See *Walker fixes*.
  1.3.1: the back-off also covers repeated "Provisional" answers (a search that stopped at its limit), and Mod Settings shows the walker fixes
  in *Engine guards and walker fixes: so far*, right under the guards' rows. 1.3.2: **followers back off too** (squad members walking behind
  a leader they cannot reach), and NPCs stuck just beside the navmesh are put back on it. 1.3.3: **the wall test no longer counts a seam as a
  wall** (two navmesh pieces at the same height that overlap without being joined, as in some modded buildings), under the wall floor band
  switch.
- **Hostile towns and acid water** (2.1.0; live, on in Balanced and Aggressive, off in VanillaSafe; **NPCs only**): NPC paths go round the
  placed towns of factions hostile to them and round deep water in acidic regions, when a way round costs less than the higher cost inside
  (towns x3, Aggressive x5; acid water x3 the walker's own water cost; at most 25 per unit). Never forbidden: when the only way leads through,
  they still go. **This changes NPC behaviour.** See *Hostile towns and acid water*.

It does **not** keep squads together: MeitouClient's own follower and speed-group fixes do that. Water avoidance applies to every lake alike
(the navmesh holds only water); since 2.1.0 deep water in the regions whose water the game's data marks acidic costs NPCs more on top (not acid
ground, not acid rain, and never for races immune to acid). The hazard layer counts only the placed town sites (towns, villages, outposts,
slave camps, military bases, prisons), not spawned camps or nests, and acts on NPCs only, never on long road trips.

## How the presets are derived

The presets are the mod's own since 2.0.0, measured in `../PathfindingLab` (`results/presets-200-measure-report.md`).

**From the game's data** (no choice of ours beyond the rule):
- **Water, Balanced 6**: the Greenlander's own water avoidance. No land race avoids water less than the base game's human.
- **Water, Aggressive 10**: the most water-shy vanilla land race's own (Shek, Goat, Bonedog, Gorillo, Land Bat). No land race avoids water
  less than a Shek.
- **Land race**: a race whose water avoidance in the data is 0 or more, animals, robots and acid-immune races included. Any negative value (the
  Crab −1, fishmen −3, Leviathan and Big-Bones −4, raptors and the Swamp Turtle −10) marks a water-loving race, which is left alone.
- **Roads**: the faction's own road preference in every profile.
- **The 4.5 floor**: MeitouClient's own animal building-entry radius and wide-walker retry radius.
- **The placeholder fix**: the 3/3/3/3 pattern of modded placeholder races, and the base game's human acceleration 20.

**Tuning choices** (ours, with the reason and the measurement):
- **Footprint, Balanced: the smaller of a race's footprint and half its hull width.** The data supports it: across the 53 base races the
  footprint follows half the hull width plus a margin of about 1.4 (the human: 4 = 2.5 + 1.5). Taking half the hull itself, without that
  margin, is our choice. In the lab it reaches exactly the trips vanilla reaches, with less detour (3.4 % against vanilla's 5.1 %) and less
  search work, and the footprint never gets narrower than the body.
- **Footprint, Aggressive: Balanced's times 0.9.** Measured: as much search work saved as 0.8 (16 % less than vanilla) with half its wall
  overlap (at most 3.75 units, the Leviathan's).
- **Acceleration 24 (Balanced) and 30 (Aggressive).** No race field fixes it. The meaning: time from standing to the top run speed (120 for every
  base race) is 12 / acceleration seconds, so 0.5 s and 0.4 s. In the lab, 20 to 35 could not be told apart in walking; 40 began to lose more
  arrivals than chance.
- **Over size**: a race larger than a human gets the acceleration target divided by its size (its footprint over the human's).

**History**: 1.0.0 to 1.3.4 used preset values from SCAR's Pathfinding Fix (by SCARaw) and Dimencia's Pathfinding Fix (by D.Mentia); those
releases are CC BY-SA 4.0 as published. 2.0.0 contains none of those values.

## Requirements

- Kenshi with MeitouClient 0.33.0 or later (code-mod API 9). Tested with 0.33.0, 0.34.0, 0.35.0, 0.37.0, 0.38.1, 0.40.0, 0.41.0, 0.42.0,
  0.45.0, 0.46.1, 0.46.2 and 0.47.1 (tests and the game's mod check, alone and with MeitouPathTelemetry). The engine guards and the hazard
  layer are on when the running MeitouClient's search is one the mod has checked (*Engine guards > Safety*, the version gate); on any other
  (0.43.x, 0.44.x and 0.46.0 were never installed here; a newer release that changes the search) the mod runs with them off, with a notice,
  and everything else works as usual.
- To build: the .NET 11 SDK; the `Meitou.References` 0.33.0 package is restored by the build.

## Install

Copy `bin/Release/MeitouPathfinding/` (`MeitouPathfinding.dll`, `MeitouPathfinding.Engine.dll`, `meitou.json`, `MeitouPathfinding.mod`, `_MeitouPathfinding.info`,
`_MeitouPathfinding.img`) to `<Kenshi>/mods/MeitouPathfinding/`, enable it in the launcher, and disable any data mod that sets fixed race
footprint, acceleration or water values (the mod warns if it finds a known one). Build: `~/.dotnet/dotnet build -c Release` (Meitou.References 0.33.0).

The `.info`, `.img` and `.mod` are the Workshop item's own (item 3857516752; the `.mod` carries the author, the Workshop description and the
header version, 14 since 2.1.1): with them FCS updates that item instead of uploading a new one. The build copies them into the output and stops
if the `.info` has no Workshop id, or if any text in the `.mod` header is over 8,000 bytes: FCS cannot read a header text over 8,192 bytes and
crashes while it opens (2.1.1's first `.mod`, with an 8,254-byte description, did). The description is 7,631 bytes (the Workshop item's, as last saved in FCS).

## Multiplayer

- **Every player needs the same start profile** (the race settings: footprint scale, acceleration, scale by size, the placeholder fix), or the
  server refuses them: a MeitouClient server compares what each code mod's data pass changed and refuses a client whose changes differ.
- The live settings (water avoidance, road preference) are the host's: it sends them as a networked command; a joined player's own live settings
  do not apply.
- **Every player needs the mod** (the game checks that code mods match). The engine guards change no path answer, so the world the server
  simulates is the same with them on or off (proven by the world hash in the lab, below); each player's own guard settings only change how much
  work their machine does.
- **The walker fixes change how NPCs move**, so they are the host's: the host sends its four switches as a networked command
  (`walker-tuning`, taken only from the host) and every machine that runs the world applies those; a joined player's own switches do not apply.
  With all four off the world is exactly 1.2.2's (same world hash).
- **Hostile towns and acid water (2.1.0) are the host's too**: the host sends its settings as a networked command (`hazard-tuning`, taken
  only from the host), they enter the world hash while the layer is on, and every machine that runs the world uses them; a joined player's own
  settings do not apply. **Everyone needs the same version** of the mod. With both off (VanillaSafe) the world is exactly 2.0.0's (same world
  hash).

## MeitouClient and this mod

MeitouClient replaces the base game's pathfinding (Havok) with its own navmesh and search, and already fixes much of what pathfinding mods for
the base game worked around (`docs/game/pathfinding.md`):

- **Narrow gaps**: gaps between two shapes are measured as they are, not by the navmesh edge's length ("Measured portals").
- **The 4.5 retry**: a walker wider than 4.5 that finds no path is asked again at 4.5, so big animals no longer get "can't get there" at a
  narrow neck ("Wide walkers").
- **Swimming instead of walking round**: water costs the race's factor or the time the water takes, whichever is more, so a path never swims
  where walking round is quicker ("Water costs").
- Followers re-path at once, keep to their leader's floor and aim ahead of the leader; speed groups as in the base game.

MeitouClient has no pathfinding setting and does not change these races' data, so this mod's numbers are the ones the game uses. What stays this
mod's own: the acceleration (MeitouClient reads it as it is, x 10, for starting, braking at corners and stopping on the goal), the placeholder
fix, shorter detours for wide races (the 4.5 retry only helps where there is no path at all), a stronger water preference, the player's road
preference, the profiles and the live switching.

The engine guards (1.2.0) are a different kind of change: they leave MeitouClient's answers exactly as they are and only remove work its search
does for nothing. MeitouClient already remembers a goal found unreachable for 10 seconds (its "unreachable memo"); the guards add what that memo
does not cover: the first search to such a goal, the searches its own shortcut runs again (a remembered point that snaps into another sliver
floods again), and repeats of other costly searches.

Why the footprint rule stops at 4.5: in MeitouClient an animal whose footprint is under 4.5 may enter buildings, and the human footprint decides
how the navmesh labels walled ground (inside or outside a gate). So humans keep 4 (1.0.0 gave them 3.25 or 2.5) and no race is brought under 4.5.

## Engine guards

Two Harmony patches on MeitouClient's navmesh search (NavQuery's private `FindCorridor`, the one A* entry every search goes through), in their
own library, `MeitouPathfinding.Engine.dll`, which the scratch lab (`../PathfindingLab`) runs too. Both are read once when the game starts
(*(next start)* on the page) and are on by default in every profile.

**Skip hopeless searches.** The telemetry's worst case is a walker whose goal lies in a nook or sliver narrower than its body (a goal polygon
that joins the rest only through a portal too narrow for radius 4, or 18 for a Swamp Turtle). The search cannot know that in advance, so it
expands every polygon it can reach, up to the 100,000 limit (90-300 ms), and finds nothing; the game then runs a nearest-point search, and
often its unreachable memo's shortcut floods once more. The guard labels the navmesh's connected regions in the background, for radius classes
(2, 3, 4, 4.5, 6, 8, 10, 12, 15, 18, 22, 26, 30, 36), with the search's own clearance rule and **every door open**. An exact search whose goal
is outside the start's region at the largest class at or below the walker's radius cannot succeed under any door state, so it is answered
"no corridor" at once, as the search would have answered after its flood. It is never skipped when:
- the labels for this navmesh are not ready yet (the search runs as normal and the labelling is queued);
- the walker could squeeze out of its start (MeitouClient opens a dead end of at most 32 polygons to narrow exits; the guard checks the
  walker's own reach at its own radius and doors first);
- the search is a nearest-point search, a client's route proposal (it has a deadline), a closed-doors agent's (the gate labelling), or starts on
  a closed door;
- it is one of the off-mesh start tries (see below).

**Remember repeated requests.** A search that expanded 1,000 polygons or more is remembered by everything it reads: the navmesh (the
instance: MeitouClient publishes a new one for every change), the door table and its version (raised by every door flip), the start and goal
polygons and points bit for bit, the walker's radius, water costs and door rule, and whether a nearest point will do. The same search asked
again gets the remembered corridor. A nearest-point search also keeps the ground it covered, which the game reads right after it. Bounded:
512 searches and 1,000,000 polygons of ground (8 MB), least recently used out; a search on another navmesh or door version drops everything.

**Why the answers are the same.** A skipped search returns what the real one would have returned (nothing). A remembered search returns what
the real one would return, because a search reads only what its key holds. The only other thing a search leaves is the thread's scratch state,
which the game reads in two places: the off-mesh start tries (`NextStart`, which skip the failed search's region) and the ground after a
nearest-point search (`LastSearchReached`; from 0.45.0 `LastSearchReachedRanges`, the same ground as key ranges). Before the first, the skipped
or remembered search is run for real and nothing is skipped inside; the second is answered from the remembered ground, or after running the
search for real. From 0.41.0 the scratch also holds two flags, `Exhaustive` (the search covered everything it could reach) and `HitLimit`
(it stopped at 100,000 polygons), which `NextStart` reads and, from 0.46.1, the road legs (`LongRoute`, `TryPartialRoadStep`, through
`LastSearchExhaustive`) after a nearest-point search: a skipped search leaves both cleared, as the real one does, and a remembered search
puts back the flags its real run left. A thread that has no scratch yet runs its first search for real. Proven in the lab with the shipped code (612 requests
at the 12 telemetry hotspots, the 17.53 town for 900 ticks with the world hash every 30 ticks, 1 vs 4 path threads; every answer hashed point by
point; see `../PathfindingLab/results/engine.txt`) and in the tests on made-up meshes.

**Safety: the version gate (2.1.1).** At start each patched method and each method the proof reads is checked on the running MeitouClient:
its name and parameter types, its **fingerprint**, and that a patched one is too large to be inlined (tiered compilation is off). Until 2.1.0
the check was the method's exact IL size; since 2.1.1 it is the fingerprint, and the IL size is only written to the log.
- **The fingerprint** of a method is a hash of its whole instruction list as text: every opcode, every constant, every branch as the index of
  the instruction it goes to, and every method, field, type and string it uses by name (its declaring type and parameter types, never a
  metadata token or an assembly version). The numbers the C# compiler gives its closures and lambdas (`<>c__DisplayClass12_0`, `<Run>b__3`)
  are left out, since they change when unrelated code in the same file moves. So a rebuild that leaves a method alone gives the same
  fingerprint, and a change to what it does (a constant, a condition, a call, a field, a branch, an instruction more or less) gives another.
  On the report's mutation test (`../PathfindingLab/results/durable-gates-design-report.md`; a unit test since 2.1.1) the fingerprint
  rejected 695 of 696 deliberate changes of the 0.46.x targets; the one let through changes no byte (a float constant that is infinity,
  "doubled plus one", is infinity again). IL size rejected 140.
- **The reader list.** The proof holds only if every method that reads the search's scratch (its reached polygons, its flags, the
  unreachable memory's entries) is one the proof looked at. At start the mod scans every method of MeitouClient's simulation assembly for the
  members that hold or hand out that scratch (`NavQuery`'s `LastSearchReached`, `LastSearchReachedRanges`, `LastSearchExhaustive`,
  `AddReachedByFailed`, `AddZonesOfLastSearch`, its search entry points and scratch field; `NavmeshWalkability`'s unreachable memory;
  `CorridorSearch.Exhaustive` and `HitLimit`) and lists who uses them. Each set carries the list it was proven with: a new reader (or one
  gone) makes the set not match, even when every target's fingerprint is unchanged.
- **Cost.** Measured once per start, on the main thread before the first world: about 15 to 25 ms for the 40 to 51 fingerprints and about
  110 to 130 ms for the reader list (about 48,000 methods scanned on 0.47.1); the log has the line `version gate: ...`.

There is one set of targets per line of MeitouClient versions, and the guards use the first set whose every target and whose reader list
match:
- **0.33.0 to 0.37.0** (17 targets: 5 patched, 12 anchors; the same IL on 0.33.0, 0.34.0, 0.35.0 and 0.37.0);
- **0.38.1** (22 targets: 5 patched, 17 anchors). 0.38.1 moved a request's work out of `NavmeshWalkability.FindPath(from, to, agent)` (now an
  11-byte forwarder) into an internal overload that can follow roads in legs, `ContinueRoad` (the next legs of a road route) and
  `UnreachableOrSnap`; and `NavQuery.FindPath`'s body into its private `TryFindCorridor` (also behind the new reachability test
  `TryCanReach`). The search itself (`FindCorridor`, `Search`, its steps) and the game's three readers of the search scratch (`NextStart`,
  `LastSearchReached`, the gate pass) are unchanged, so the proof holds as before; the guards patch `TryFindCorridor` where they patched
  `NavQuery.FindPath`, and the new callers are anchors. Re-proven on 0.38.1 with the same lab runs (`../PathfindingLab/results/engine-0.38.1.txt`).
  **0.40.0** takes this set too (1.2.2): an IL diff of 0.38.1 against 0.40.0 (`../PathfindingLab/results/il-diff-0.40.txt`, tokens resolved to
  names) found all 22 targets with the same IL, and the whole search around them unchanged (`NavQuery`, `NavmeshWalkability` with the
  unreachable memory and the road planner, `NavWorld`, `NavDoors` and its version, the gate pass, `PathService`, the path queue, and
  `MovementSystem` but for walking speed). What 0.40.0 changed is how the navmesh is built (an interior's door now joins outdoor polygons that
  overlap the doorway, not only those with a corner near it), so the same search runs on slightly different meshes near buildings; that does
  not touch the proof, which is about the search's code. Re-proven on 0.40.0 (`engine-0.40.0.txt`: 612 requests in six modes, the 17.53 town
  with the world hash every 30 ticks, 1 vs 4 threads: every answer and hash identical; `hopeless-set612-0.40.0.txt`: 0 unsound skips). Since
  the two versions cannot be told apart by their targets, the set is named "0.38.1, 0.40.0"; any other build whose targets differ turns the
  guards off as below.
- **0.41.0, 0.42.0** (1.3.4; 26 targets: 5 patched, 21 anchors). The search sets a second flag, `HitLimit`, where it sets `Exhaustive`;
  the guards clear it wherever they clear `Exhaustive`. Anchors added for the scratch's readers and the gate pass (`AddReachedByFailed`,
  `GateCodeFlood.Search`, `AddSearched`) and the road legs (`LongRoute`, `TryPartialRoadStep`).
- **0.45.0** (1.3.4; 29 targets: 6 patched, 23 anchors). The game reads a nearest-point search's ground as key ranges
  (`LastSearchReachedRanges`, called by `UnreachableOrSnap` for the unreachable memory); the guards patch it too and the memo keeps the
  ranges, so after a skipped or remembered search the unreachable memory gets exactly the entries it gets after a real one. `Expand` is
  shorter (its edges come from `ZoneNavMesh.EdgesOf`, now an anchor with its edge walk).
- **0.46.1, 0.46.2, 0.47.1** (1.3.4; 30 targets: 6 patched, 24 anchors; 0.47.1 since 2.1.1, whose fingerprints and reader list are those
  of 0.46.2, with identity runs of 2.1.1 against 2.1.0 on it in `../PathfindingLab/results/stage-211-report.md`). As 0.45.0, and the road legs read `LastSearchExhaustive` after a
  nearest-point search, so the memo keeps and puts back the search's flags. `LongRoute`, `TryPartialRoadStep` and `get_LastSearchExhaustive`
  are anchors: if a later build changes how they read the scratch, the guards turn off.

Each set was proven on exactly those versions (tests, the game's mod check; the lab's identity runs for 0.41.0 to 0.46.2 in
`../PathfindingLab/results/stage3-134-report.md`, for 0.47.1 in `stage-211-report.md`). Every set's fingerprints and reader list are the same
on every version it names (the table, `Engine/KnownPrints.cs`, is made by the mod's own code from the installed versions). MeitouClient
0.43.x, 0.44.x and 0.46.0 are not installed here and were not tested: if their code matches a set they take it.

**On a version whose search the mod has not checked**, both guards stay off and the game's own search runs; nothing is broken. The notice
says so in two sentences, with both versions: *"Pathfinding 2.1.1: engine guards off, because MeitouClient 0.48.0 has not been checked with
this version of the mod. The game's own path search runs and nothing is broken; an updated MeitouPathfinding is needed to turn them on."*
The *Guards* row reads *"skip hopeless searches off: this MeitouClient version is not checked; ..."*. The details (the closest set, how many
of its checks differ, the first target or the reader list that differs, with fingerprints and IL sizes) are in the log only, once.

**The honest limit.** The gate keeps the guards on through MeitouClient releases that leave the search's code as it was, which before 2.1.1
needed a new mod version even when nothing had changed (0.47.1 was one). It cannot judge a change: a release that really changes the search
code (a target or a reader of the scratch) turns the guards off until an updated MeitouPathfinding has been checked against it, as before.
Four of the eleven version steps so far changed the targets.

If a patch fails, both guards stay off too, the log says why and the notice says they were left out at start. The
guards' code never throws into the game: a fault is counted, and after 3 both turn off for the session (with a notice). They work beside
MeitouPathTelemetry's probes (tested together: mod check, tests).

**What they do not do.** They change no path, no answer, no setting and no preset: a walker sent to a nook it cannot enter still gets the same
answer (and still gives up, as before). Fixing that is a behaviour change, left to a later milestone. Inside the off-mesh start tries nothing
is skipped, so a flood there (the Swamp Raptor at 48.35) costs what it did.

**The counters** (*Engine guards and walker fixes: so far*, read-only): searches skipped, the polygons they would have expanded (an estimate: the start's region,
at most the limit) and how many would have hit the limit; searches answered from the memo and their polygons; zone meshes labelled and the
time; whether each guard is active, and faults.

**Cost.** Labelling takes about 0.3 ms a zone mesh and radius class on a background thread (49 zones: about 15 ms a class), only for zones
new to a navmesh; the labels are 4 bytes a polygon and class (25 zones, classes 4 and 4.5: 0.8 MB) and go with their navmesh. A search the
guards change nothing in pays a table lookup: no measurable cost (300 reachable trips: 97.5 ms off, 97.3 ms on).

## Walker fixes

1.3.0 adds four fixes for NPCs that the lab found stuck or wasting work in a real session (MeitouPathTelemetry 0.4.1 on MeitouClient 0.40.0;
`../PathfindingLab/results/stage2-041-report.md`, the 1.3.0 proofs in `../PathfindingLab/results/stage3-130-report.md`). Each is its own
setting in *Walker fixes (live, NPCs only)*, acts at once, is on in Balanced and Aggressive and off in VanillaSafe, and **never acts for a
player character** (it checks `IsPlayer` first). They are Harmony patches on MeitouClient's movement code and the AI's walk request; if a
MeitouClient update removes or renames one of their targets, that fix stays off and the log says which. They are not turned off when a
target's code changed (they are behaviour changes, not proofs): since 2.1.1 the start's log line says whether the 15 methods they look up have
the fingerprints of a checked MeitouClient version ("as on the checked MeitouClient 0.46.1, 0.46.2, 0.47.1") or which differ, and what was
installed. Their state (a back-off, the last recovery) lives
per character, enters the world hash while a fix is on and is not saved: after a load every walker starts fresh.

**MeitouClient's own, since 0.45.0.** The game itself now has two fixes like two of these: `MovementSystem.Place` tests a long step that does
not stand in pieces of 12 (`TryStandAlong`, when a step spans more than one tick), like *long steps in pieces*; and `MoveCharacter` holds a
walker that moved less than 1 in 5 seconds (`CheckWalkProgress`), which overlaps the back-off. This mod's fixes are unchanged in 1.3.4 and
still run first (their hooks act before the game's own code), so on 0.45.0 and later they act as before.

- **Back off after unreachable answers** (`BackOffUnreachable`; case 5, the Blood Spiders in Rebirth's shut yard, also on base data): after a
  "no path" answer for an NPC, the AI's next walk request for it waits 2 s (the game's own wait), then 4, 8, 16, 32 and at most 60 s for each
  further no-path, while it stays within 8 of where the run began. A path found, any door opened or shut, or a move of more than 8 ends the
  run, so **a gate that opens is answered at the next think** (lab: within 0.5 s, as without the fix). NPCs idle longer where nothing can be
  reached. Lab, 20 game minutes at the shut yard: no-paths of all NPCs there 3,285 → 1,382 (played data) and 5,187 → 714 (base data).
  **1.3.1:** a search that stops at its limit gives a "Provisional" answer (a partial path toward the goal), which the 1.3.0 back-off ended its run
  on, so an NPC asking again and again from the same spot (a spider at 19.44 asked about 30 times in 3 minutes, every ask at the limit) never
  waited. Now, for the same NPC walk (the same goal), the first Provisional answer is the game's own and each further one while the NPC stays
  within 8 of where the first came, with no door change, is a step of the run as a no-path is (2 s, 4, 8 ... 60 s before the AI's next walk
  ask). A full path found, a door opened or shut, a move of more than 8 or another goal ends it. Same switch; NPCs only.
  **1.3.2: followers back off too.** A squad member following its leader (task Follow) does not ask through the AI's walk request but through
  the movement's own follow step, which asks again every 2 s after a no-path; 1.3.0 and 1.3.1 never held those asks. A real session had a UC
  Crossbowman on an upper floor of 42.22 asking for its leader's place 240 times in 9 game minutes, every answer Unreachable. Now, after an
  Unreachable or not-found answer for an NPC follower (or its second and further Provisional answer), the follow step's next ask waits 2 s,
  then 4, 8 ... at most 60 s while the follower stays put. The run ends, and the follower asks again no later than the game would have, when
  a path is found, a door opens or shuts, the follower or its leader moves more than 8, its formation place moves more than 8, or it follows
  someone else. So **a follower still keeps up with a leader who walks somewhere reachable**: lab, the shut-in follower's no-paths in 5 game
  minutes 148 → 25, and when its leader came within reach it asked 0.1 s later and joined it in 3.7 s (6.9 s without the fix); formation
  walks of 64 NPC squads with 206 followers: the same arrivals (130 → 131), fewer differences than a start one tick later. Never a player
  character, never a follower of a player. Counted apart (*Back-off for followers so far*: waits, follow asks held, runs ended).
- **Recover walkers stuck off the navmesh** (`RecoverOffMesh`; case 3, walkers on a surface the navmesh does not cover): when an NPC's
  blocked repaths reach the game's limit (just before it would give the walk up), at most once a game minute: if it stands more than 6 above or
  below every navmesh layer, it is put on the last waypoint it passed that is on the navmesh (at most 30 away) and the game asks again from
  there; on the navmesh, when it cannot reach its next waypoint but can reach the one before, it steps back to that one.
  **1.3.2: just beside the navmesh.** The 6-above-or-below test counted a walker as on the navmesh when it stood just past the navmesh's edge
  at its own height (the edge is within the game's tolerance of 2), so a Slave Hunter at 41.23, 1.7 beside the edge, gave up its walk 164
  times in 9 game minutes. Now a walker with no navmesh under it but a navmesh edge within 5 across (and within 6 in height) is put 0.5 inside
  that edge, where it stands, and the game asks again from there: same limits (at most once a game minute per walker, NPCs only). 5 is the
  game's own edge tolerance (2) plus about one human-sized walker (4) less its held step: as far as a walker can have slid past the edge;
  farther off is the 30-reach recovery's job. Lab, at the session's spot: give-ups in 9 game minutes 262 → 0, joining its leader in 1.5 s.
- **Test long steps in pieces** (`LongStepsInPieces`; cases 4 and 6): characters far from the camera move in long steps (several ticks at
  once, twice that off screen). The game tests a step only where it ends, at the walker's height, so on a steep stair a step that ends below the
  stair is refused and the walker stops. A step longer than 5 that is refused is walked in pieces of 3 (a normal step), each from the last
  one's height, and taken when every piece stands; so a long step climbs no steeper than a walker at normal speed may.
- **Walls from the walker's own floor only** (`WallFloorBand`; case 2, a walker held by a wall of the floor 3.2 below): the game's wall test
  takes navmesh walls up to 16 above or below the walker. Where another navmesh floor lies within 32 of the walker's own (the one nearest its
  feet), walls whose height is nearer that other floor than its own are left out. One floor, or floors 32 apart: unchanged. Lab sweep (2,844
  NPC walks): 259 moves changed, none of them leaving out a wall within 1.5 of the walker's feet and none ending where its own floor stops.
  **1.3.3: seams are not walls.** The game reads a wall's height from the corners of the polygon that owns the edge. Where two navmesh
  polygons at the same height overlap along an edge but share no corners (an unjoined seam, common in CATO V4 buildings), the edge counts as a
  wall although the floor goes on just across it. A real session had an Empire Noble Guard at 42.22 (48104, 1557, -42434) standing still for 21
  game minutes (533 given-up walks): the landing polygon's corners lie at 1565.6, its real surface there at 1557.3, and the stair polygon goes on
  at 1557.55 across the edge. Now, in an NPC's own move with this switch on, a wall is left out when, 0.25 across it at its point nearest the
  walker, another polygon of the same zone mesh (kept, not behind a closed door) goes on within 1.5 of the wall polygon's own surface there
  (both read with the polygon's height grid). Same switch, no new one; NPCs only. The off-mesh recovery's step back to the previous waypoint
  now tests that waypoint with the same wall test the walker's move uses (the band and the seam rule), so it can act on stairs where the floor
  below gave a wall that the walker's own move never meets. Lab: the walls at the session's three seam spots are no longer counted (the game's
  own Slide); over 944 NPC walks in five zones (two seeds), new stuck walkers and arrivals within the spread of three starts a tick or two later;
  floor jumps (more than 4 in height in one sample) at 42.22 rose by 6-7, from walkers that now cross such a seam onto the stair below (a drop of
  about 9 from the landing polygon's corner height) or take another stair. See `../PathfindingLab/results/stage3-133-report.md`.

**Is it on?** *Mod Settings > MeitouPathfinding > Engine guards and walker fixes: so far* (1.3.1; the group under the guards' rows, not folded
under a switch). *Walker fixes so far*: `system running (tick N); world uses 4 of 4 fixes` when the world has them (`waiting for the host's
switches` or `system not running yet` say why not). Then one row per fix: `on`, `off`, `on (not in world yet)`, `on (host: off)` (a joined
player whose host switched it off) or `not on this game version`, then how often it acted and its faults: *Back-off so far* (waits, walk asks
held, how many waits came from Provisional answers), *Back-off for followers so far* (1.3.2: waits, follow asks held, runs ended),
*Off-mesh recovery so far* (walkers put back, put back from beside the navmesh, cursors stepped back), *Long steps so far*
(steps taken in pieces), *Wall floor band so far* (wall tests that left out a wall of another floor, and 1.3.3: seams left out). The counters count since the game started.
The log says `walker fixes: the world applied the host's switches at tick N: ...` each time a world takes them (after every load and new game,
and after a change). For telemetry, `MeitouPathfinding.Engine.Walkers.Snapshot()` (public, static) gives the same numbers under stable names:
`installed.*`, `world.*` (backoff, recover, longsteps, floorband: 1 or 0), `system.worldsReady`, `system.commandsApplied`, `system.appliedTick`,
`system.lastTick`, `backoff.acted|provisional|asksHeld|runsEnded|faults`, `backoff.followerWaits|followerAsksHeld|followerRunsEnded` (1.3.2;
not part of `backoff.acted`), `recover.acted|recovered|beside|cursorBacks|faults` (`recover.beside` 1.3.2, part of `recover.acted`), `longsteps.acted|faults`,
`floorband.acted|seamDropped|faults` (`floorband.seamDropped` 1.3.3: walls the seam rule left out, counted per wall test, not part of
`floorband.acted`) and `faults`; `Walkers.Counters` and `Walkers.Status` are the typed forms.

**1.3.0 in a normal game.** The 1.3.0 fixes were on and acting in a normal game: a 1.2.2 settings file is carried over (layout 2 to 3) with
the switches on except in VanillaSafe, the host sends them to every world once it is ready (new game, load, load from a running world), and the
world applies them on its next tick (checked in the real MeitouClient 0.40.0, headless, for each of those starts and each profile; see
`../PathfindingLab/results/stage3-131-report.md`). What was missing was the row: 1.3.0 kept *Walker fixes so far* in the walker group, whose
title row is the *Back off after unreachable answers* switch, folded under it with the three other switches; and it showed only the switches,
cut off by the box before the counters.

What the lab showed (details in the stage 3 report): with all four off, path answers, every walker and the world hash equal 1.2.2's bit for
bit (18 runs). With all four on, over 2,844 NPC walks in six towns at normal and 8x step time, arrivals 2,073 → 2,079 and stuck walkers 616 →
615. A few walkers end differently either way, far fewer than a start one tick later changes (the world is chaotic once anything differs).
No fix ever acted for a player character; a player's walk can still change when an NPC it meets moves differently.

## Hostile towns and acid water

2.1.0 adds a hazard layer to NPC path searches, measured in the lab (`../PathfindingLab/results/hazard-210-measure-report.md`; the build's proofs
in `stage-210-report.md`). It does not forbid any way: it raises the cost of two kinds of ground, so a search takes a way round when that costs
less, and goes through when it does not (the only bridge, the only pass).

- **Hostile towns.** A placed town site (towns, villages, outposts, slave camps, military bases, prisons: the map's own, with their radius) of a
  faction hostile to the walker costs *Hostile town cost* times the normal inside its radius (Balanced 3, Aggressive 5). Hostile: either side's
  relation is -30 or below now (relations are one-sided in Kenshi: the walker's view of the owner, or the owner's view of the walker). A site
  that holds the walk's start or goal costs nothing extra for that walk, so NPCs still go home, trade and visit.
- **Acid water.** Deep water in a region whose water the game's region data marks acidic costs *Acid water cost* times the walker's own water
  cost (3 in Balanced and Aggressive). Races immune to acid in the race data (hive drones, fishmen) are left alone; skeletons are not immune in
  the game data and avoid it too.
- **The cap.** The whole cost per unit of such ground, the walker's own included, is at most *Hazard cost cap* (25), and never below the
  walker's own: water-shy walkers' searches then stay within the game's search limit.
- **Only near the walk.** A walk counts a hazard only when it lies within *Hazard search margin* (1,000) of the straight line from its start
  to its goal; other walks cost nothing extra to search.
- **Who.** NPCs only. Player characters, anyone in a player's squad or a player faction, and animals are never touched. Player towns
  (placed and built) do not count unless *Player towns count as hostile towns* is on (off by default, every profile).
- **What it leaves alone:** long road trips (MeitouClient's long routes and road walks), the nearest-point search after a failed path, the
  gate pass and combat steering. It does not see spawned camps or nests (Dust Bandit camps are not placed sites), acid ground or acid rain.
- **Never a false "no path".** When the layer touched a search that the game's 100,000-polygon limit cut short and no path was found, the
  search runs again at the game's own costs, so the layer never decides whether a goal is reachable, nor what the game's unreachable memory
  keeps (that memory is shared by every walker; without this a slow costed search turned a reachable goal Unreachable for everyone, measured
  at Stobe's Gamble in the lab).
- **Safety.** Harmony patches on MeitouClient's search (`NavQuery.Expand`, `Relax`, `TryCross`, `FindCorridor`, `Search`;
  `PathService.Answer`; `NavmeshWalkability.LongRoute`, the road walks and the searching `Exact`), checked by the version gate (fingerprints
  and the reader list, as the guards' since 2.1.1) on the versions 0.33.0-0.37.0, 0.38.1 and 0.40.0, 0.41.0 and 0.42.0, 0.45.0, 0.46.1,
  0.46.2 and 0.47.1. On a version whose search is not checked the layer stays off, NPC paths are the game's own, and a notice names both
  versions; the row reads "off: this MeitouClient version is not checked". Three
  faults in its code turn it off for the session. The engine guards' memo keeps searches under different hazard states apart.
- **Cost.** A snapshot of who is hostile to which site, made in the world's serial phase when relations, owners or characters change and every
  10 seconds (about 0.3 ms); per-zone polygon tables on demand (about 0.02 ms per 1,000 polygons, 6 bytes a polygon).

*Hostile towns and acid water so far* (read-only) shows the layer's state, the NPC searches it touched and their share, detours (searches that
met a higher cost and found a way), fallback reruns, how many of those found the way (a false Unreachable prevented), and faults. The game's
log gets the same row, with the town and acid split, the searches cut by the limit and the walkers left alone, about every 5 minutes while
the layer sees searches.

## The race fields it tunes

What each field does, from MeitouClient's docs and code (`docs/game/pathfinding.md`, `RaceData`, `NavQuery`, `MovementSystem`):

| Field (record type) | Read by | Effect of a change |
|---|---|---|
| `pathfind footprint radius` (RACE) | path queries (a gap must be twice the radius wide), movement separation, combat spacing, formations, the navmesh's gate labelling (Greenlander's) | Smaller: fits through narrower gaps and doorways, so fewer detours, backtracks and "can't get there"; bodies also stand and fight closer together. |
| `pathfind acceleration` (RACE) | the walker's acceleration, ×10 units/s², and its stopping curve | Higher: reaches walking speed sooner and stops on its point instead of overshooting, so walkers start and stop more crisply. |
| `water avoidance` (RACE) | each path's cost of water faces: a + 1 (halved for the player's faction) | Higher: paths go round water. The navmesh holds only water, so this is water avoidance for every lake. Values above the editor's −10..10 are read as they are. |
| `road preference` (FACTION) | whether a long trip (over 1000 units) takes the roads | Higher: more road travel. This mod sets it per character for the player's characters only (live), not on a faction record. |

Character records are not changed: a character's values come from its race and faction. Hull size (the click and hit box) is not changed
either: it affects combat hits, not paths.

## Profiles

*Pathfinding profile* (top of the mod's settings, or **Ctrl+Shift+N** in game, rebindable on the Controls page) sets the governed settings, and
the page shows the result. Changing a governed setting by hand makes the profile *Custom*. *Scale by race size* and *Fix placeholder race
values* are yours in every profile.

| Setting | VanillaSafe | Balanced (default) | Aggressive |
|---|---|---|---|
| Tune race footprints and acceleration (next start) | off | on | on |
| Wide race footprint scale (next start; times the body footprint) | 1 | 1 | 0.9 |
| Acceleration at least (next start) | 20 | 24 | 30 |
| Raise water avoidance (live) | off | on | on |
| Water avoidance (live) | 6 | 6 | 10 |
| Only races with water avoidance under (live) | 6 | 6 | 10 |
| Player road preference (live) | faction's | faction's | faction's |
| Fix placeholder race values (next start) | on (not governed) | on | on |
| Back off after unreachable answers (live) | off | on | on |
| Recover walkers stuck off the navmesh (live) | off | on | on |
| Test long steps in pieces (live) | off | on | on |
| Walls from the walker's own floor only (live) | off | on | on |
| Avoid hostile towns (live) | off | on | on |
| Hostile town cost (live) | 3 | 3 | 5 |
| Avoid acid water (live) | off | on | on |
| Acid water cost (live; times the water cost) | 3 | 3 | 3 |
| Hazard cost cap (live) | 25 | 25 | 25 |
| Hazard search margin (live) | 1,000 | 1,000 | 1,000 |
| Player towns count as hostile towns (live) | off | off | off |

## When things take effect

- **Next start (data pass):** footprint, acceleration and the placeholder fix. The game builds its races, combat and formations from them before
  any mod's `Initialize`, so they cannot change in a running game. The settings say "(next start)", and changing one shows "takes effect after
  the game restarts". The changes go into the navmesh cache key, so **the first start after changing them rebuilds the navmesh cache** (slow
  once).
- **Live:** water avoidance and the player's road preference. They are per-character copies that every path request reads, so a tick system sets
  them; the values are not saved. The four walker fixes and the hazard layer are live too (the host's settings reach the world through
  networked commands).
- **Navmesh rebuild:** not needed. No value here is part of the navmesh itself.

## Per-race rules

A race's size is its footprint over the human's (Greenlander's, from the data). With the profile's tuning on:

- **Footprint:** a race at or below 4.5 keeps its own. A wider one gets its body footprint (the smaller of its footprint and half its hull width,
  `hull size X`; its footprint when it has no hull) x scale (sized) or 4.5 (flat), never below 4.5 and never above its own. A Bonedog 10 (hull
  10) goes to 5 (Balanced) or 4.5 (Aggressive); Garru and bulls 7 (hull 15) keep 7 or go to 6.3; a Beak Thing 16 (hull 18) to 9 or 8.1; a Cage
  Beast 24 (hull 35) to 17.5 or 15.75; a Leviathan 40 (hull 75) to 37.5 or 33.75; the Crab 10 (hull 25) keeps 10 or goes to 9.
- **Acceleration:** the larger of its own and the setting over the size (sized) or the setting (flat). A human 20 goes to 24 or 30; Garru 4 to
  13.7 or 17.1; a Leviathan keeps 3.
- **Flat mode** (*Scale by race size* off): water-loving races (any negative water avoidance: the Crab, fishmen, raptors, the Swamp Turtle,
  Leviathan, Big-Bones) are left alone entirely, so flat mode never changes a race that likes water.
- **Placeholder races** (its own setting): a race that no base-game file (`gamedata.base`, `Newwworld.mod`, `Dialogue.mod`, `rebirth.mod`)
  defines and that holds exactly 3 for footprint, acceleration, water avoidance and hull size X, Y and Z gets acceleration 20 (the base game's
  human) before the profile's rule; its footprint, water and hull are not changed. Base-game giants such as Leviathan and Big-Bones keep 3 on
  purpose.

**Water** (live): a land race (water avoidance 0 or more, animals and robots included) whose own value is under the threshold gets the setting
where that is higher; a water-loving race (any negative value; 1.x drew the line at -2, so the Crab was lifted) keeps its own. A value is never
lowered.

## The settings page

Groups *Bodies (next start)*, *Routes (live)*, *Engine guards* (*Skip hopeless searches (next start)*, *Remember repeated requests (next
start)*), *Walker fixes (live, NPCs only)* (the four switches), *Hostile towns and acid water (live, NPCs only)* (its seven settings and its "so far" row),
*Engine guards and walker fixes: so far* (read-only counters: the
guards', see *Engine guards*, then the walker fixes' five rows, see *Walker fixes*) and *In force*. *In force* has two read-only rows:
- *Races now*: what this start's data pass applied, how many footprints, accelerations and placeholder races changed, and the next start's
  tuning when the settings now differ.
- *Routes now*: what the running world uses.

*Show what is in force* puts both on the notice line and in the log. The data pass also logs every race it changes
(`mod MeitouPathfinding: Bonedog (3976-gamedata.base): footprint 10 -> 5, acceleration 20 -> 20`).

**Settings from 1.0.0** load as they are: the retired *Human footprint radius* is still read (hidden) and turned into the wide race scale (its
value over 4: 4 → 1, 3.25 → 0.8125, 2.5 → 0.625, the three profiles'), the water threshold is the profile's (Custom keeps 1.0.0's rule: every
land race under the setting), and a hidden *Settings layout* value marks the file as carried over. The values are written back on the first
frame, so the profile stays what it was.

**Settings from 1.1.0 to 1.2.2** (layout 2) get the four walker fixes as their profile has them (VanillaSafe off, Balanced, Aggressive and
Custom on), so a VanillaSafe file stays VanillaSafe.

**Settings from 1.x (2.0.0, layout 4).** A VanillaSafe, Balanced or Aggressive file whose values are exactly that 1.x preset takes the 2.0.0
preset: the log says so, and Balanced and Aggressive show "profile values updated for 2.0.0" once, when a world is first entered. Custom, or a
profile whose values were changed by hand, keeps its values: the 1.x footprint scale and water value move to the new settings (the scale now
multiplies the body footprint, so the same number gives a smaller footprint for races wider than their body). The first start of 2.0.0
rebuilds the navmesh cache once, as any footprint change does. Earlier files are carried through each step in turn.

**Settings from 2.0.0 (2.1.0, layout 5).** The hostile-town and acid-water settings take the saved profile's values: VanillaSafe stays off,
Balanced and Aggressive get theirs. Custom keeps every value it has and gets the new settings at Balanced's (on, x3, cap 25, margin 1,000,
player towns off). No notice is shown.

**2.1.1** adds no setting and changes no default: the layout stays 5, and 2.1.0's files load unchanged (no migration).

## Compatibility check

If a known data mod that sets fixed race footprint, acceleration or water values is in the load order (checked by file name), the mod logs a
warning at start and shows a notice naming it each time a world is entered. Left on, that mod's values become the "data" this mod scales
from, and the races are tuned twice.

## Tests

`~/.dotnet/dotnet build tests/MeitouPathfinding.Tests -c Debug` then run `tests/MeitouPathfinding.Tests/bin/Debug/net11.0/MeitouPathfinding.Tests`
(a console runner; exit code = failed checks; Debug, so the mod's Release folder is not rebuilt against the game's own assemblies). It builds
against an installed MeitouClient (`-p:MeitouGameDir=<release folder>`, default `~/.local/share/Meitou/versions/0.33.0`) and checks: the 4.5
floor (every footprint over 4.5 at every scale and hull, sized and flat), races at exactly 4.5, the body footprint (half hull) with base-game
values, water-loving races, flat mode, acceleration, the placeholder fix (pattern, base-game races excluded, VanillaSafe, the setting off), the
water threshold, the route command, the data pass on made-up game data through the game's own loader and data context, the 2.0.0 presets, the
2.0.0 carry-over of every earlier layout (1.0.0, 1.1.0 to 1.2.2, 1.3.x) and profile (through the data pass's reader and the game's own
settings group, saved and read back), Custom and hand-edited files kept, the one-time notice, the page's hidden settings, the profile cycle,
and the Workshop files, licence and versions. The hazard layer (`HazardTests`, 2.1.0): its install on the version's set and the
refusal when any target has another fingerprint; the lab's synthetic checks (detour round a hostile town, the only way through, exempt start and
goal, acid water for immune and non-immune walkers, fishmen, the cap, the pre-test); the hostile rule; player characters, followers, a player
faction and animals left alone through PathService's own answer; the memo key with two factions; the limit-cut detection against the game's
own count (and the HitLimit flag from 0.41.0); the fallback against a made-up false Unreachable; faults; the command; the layout 5 migration;
and a check that every installed patch of the layer runs. The engine guards (`EngineTests`): region labels on made-up
meshes (rooms, narrow necks, a door, a zone border), the radius ladder, doors, a new navmesh getting new labels, the memo (hit, miss, door
version, new navmesh, bound), the fall-through while labels are not ready, the scratch the game reads after a skipped or remembered search
(from 0.41.0 its `Exhaustive` and `HitLimit` flags, from 0.45.0 its key ranges, against the game's own), the refusal when a target differs,
every target of the version's set changed by one byte in turn (each one turns the guards off with the notice), faults, the settings keys, 3,000 requests on 8 threads, and MeitouPathTelemetry's probes installed alongside
(when its build is found next to this project); every guarded answer compared with the game's own. The walker fixes (`WalkerTests`): all four
install on the version under test (signatures, inline size, the wall test's single `|dy| > 16` site), and off they leave the game's values;
the settings tests cover their keys, presets, the layout 2 carry-over and the command's codec. The chain (`ChainTests`, 1.3.1): settings
files of every start (1.2.2 files of each profile, a fresh install, 1.3.0 files) loaded into the game's own settings group, the upgrade, the
host side's frame step, the command through its codec onto a real world told ready as a load or a new game, its walkers system's tick, and the
tuning the fixes read; a second world; profile switches and one switch off; the rows' place, their length and the reflection names. The
1.3.2 rules (`WalkerChainTests`): a follower whose leader is out of reach asks 50-62 times in 2 minutes off and 5-9 on; once its leader walks
somewhere reachable it asks no later than off; a reachable leader is followed exactly as off; a player follower and a follower of a player
are untouched; a walker 1.7 and 3.5 beside a made-up navmesh is put back (the real blocked-repath hook), 6 beside or a player is not. 1.3.3:
two floors 0.5 apart overlapping without shared corners pass an NPC's step (the game's Slide inside the move hooks) with the band on, hold it
with the band off, for a player and outside a move; 3 apart they hold it; the cursor-back steps back over a lower floor's edge with the band. The real
game end to end: `../PathfindingLab/e2e/` (MeitouClient headless in a sandbox; `starts.sh`). Their behaviour is proven in the lab
(`Lab.dll walkers spots|sweep|compare|spider`, see `../PathfindingLab/results/stage3-130-report.md`; 1.3.2's follower and beside cases: `../PathfindingLab/Lab132`, `Lab.dll walkers132 follow|formation|compare|beside`, `stage3-132-report.md`; 1.3.3's seam rule: `../PathfindingLab/LabSeam`, `stage3-133-report.md`).

The version gate (`GateTests`, 2.1.1): the report's 696 mutations of the 0.46.x targets (on other versions their own targets'), every one that
changes a byte rejected; a changed fingerprint and a changed reader list each turn the guards and the hazard layer off; the notice names both
versions and the *Guards* row keeps both guards and the faults within its 300 characters; the walker fixes' look-ups recognised.

The identity proof on real navmesh is the lab's: `dotnet ../PathfindingLab/Lab/bin/Release/net11.0/Lab.dll engine --save <a copy of a save>
--out <folder>` (see `../PathfindingLab/README.md`); for 0.41.0 and later also `Lab.dll identity134` (`../PathfindingLab/Lab134`: answers, every
scratch read and the unreachable memory, guards on against off; `stage3-134-report.md`).

Not tested (needs a live world): how much the walker fixes help in a played session (watch MeitouPathTelemetry's give-ups, no-paths and stuck
walkers, and the rows), the guards' savings in a real session (compare MeitouPathTelemetry's limit hits), how characters actually walk, the networked command over a real `--server --listen` session, the notices on
screen, and the navmesh cache rebuild time.

## Changes

- **2.1.1:** the version gate recognises a MeitouClient release by each checked method's fingerprint instead of its exact IL size, so
  MeitouClient 0.47.1 (whose search is 0.46.2's) keeps the guards and the hazard layer on; the start's log says whether the walker fixes'
  look-ups were found; the build and the tests refuse a `.mod` header text over 8,000 bytes (FCS cannot read one over 8,192). `.mod` header
  version 14. No setting key or default changed.
- **2.1.0:** hostile towns and acid water (a hazard layer on NPC path searches; NPCs only); includes 1.3.4 (engine guards for MeitouClient
  0.41.0 to 0.46.2) and 2.0.0 (MIT licence, the mod's own presets).
- Earlier releases: see *How the presets are derived*, History.

## Licence

MIT ([`LICENSE`](LICENSE)), since 2.0.0. Releases 1.0.0 to 1.3.4 stay under Creative Commons Attribution-ShareAlike 4.0 as published (see
*How the presets are derived*, History). MeitouClient, which the mod runs in, is GPLv3 and its own; the mod calls its code and contains none of
it.
