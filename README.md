# MeitouPathfinding

A MeitouClient code mod (0.33.0 or later, API 9), based on **Dimencia's Pathfinding Fix** and **SCAR's Pathfinding Fix**, for every race,
vanilla or modded. What it does now, on top of what MeitouClient already fixes:

- **Acceleration** (next start): every race reaches its speed sooner and stops on its spot (Balanced at least 24, Aggressive at least 30, less
  for large races).
- **Placeholder race values** (next start, its own setting, on by default, every profile): modded races that hold 3 for footprint, acceleration,
  water avoidance and hull size get the human's acceleration 20, and nothing else.
- **Wide-race footprints** (next start): only races wider than 4.5 (Garru, bulls, Bonedogs, Gorillos, spiders, Beak Things) get a smaller path
  footprint, never below 4.5, so they detour less. Humans and smaller races keep theirs.
- **Water avoidance** (live): land races avoid lakes and rivers more (Balanced lifts only races under 6, to 9; Aggressive every land race to 30).
- **Road preference** (live, Aggressive): the player's squads take the roads on long trips at 0.36.
- Profiles (VanillaSafe, Balanced, Aggressive) with **Ctrl+Shift+N**, an "In force" view, and a warning when the original mods are still on.

It does **not** keep squads together: MeitouClient's own follower and speed-group fixes do that. It does **not** avoid acid as such: the navmesh
holds only water, so water avoidance applies to every lake alike.

## Credits

- **Dimencia's Pathfinding Fix** by D.Mentia (Dimencia), Steam Workshop 3437399704: the values this mod's Aggressive profile reproduces.
- **SCAR's Pathfinding Fix** by SCARaw (<https://www.nexusmods.com/kenshi/users/16691049>, <https://www.nexusmods.com/kenshi/mods/602>,
  Steam Workshop 2424904535), which Dimencia's builds on: the values of the Balanced profile. Licensed CC BY-SA 4.0; its licence file is in
  `licenses/`. Changes from it: listed under "Differences from the originals" below.
- No records, meshes or text of either mod are included: this mod reads the game's data and writes its own numbers at start.

## Requirements

- Kenshi with MeitouClient 0.33.0 or later (code-mod API 9). Tested with 0.33.0 and 0.35.0.
- To build: the .NET 11 SDK; the `Meitou.References` 0.33.0 package is restored by the build.

## Install

Copy `bin/Release/MeitouPathfinding/` (`MeitouPathfinding.dll`, `meitou.json`, `MeitouPathfinding.mod`, `_MeitouPathfinding.info`,
`_MeitouPathfinding.img`, `licenses/`) to `<Kenshi>/mods/MeitouPathfinding/`, enable it in the launcher, and **disable Dimencia's and SCAR's
Pathfinding Fix** (the mod warns if they are still on). Build: `~/.dotnet/dotnet build -c Release` (Meitou.References 0.33.0).

The `.info`, `.img` and `.mod` are the Workshop item's own (item 3857516752; the `.mod` carries the author, the Workshop description and the
header version, 2 since 1.1.0): with them FCS updates that item instead of uploading a new one. The build copies them into the output and stops
if the `.info` has no Workshop id.

## Multiplayer

- **Every player needs the same start profile** (the race settings: footprint scale, acceleration, scale by size, the placeholder fix), or the
  server refuses them: a MeitouClient server compares what each code mod's data pass changed and refuses a client whose changes differ.
- The live settings (water avoidance, road preference) are the host's: it sends them as a networked command; a joined player's own live settings
  do not apply.

## MeitouClient and this mod

MeitouClient replaces the original pathfinding (Havok) with its own navmesh and search, and already fixes much of what the original mods worked
around (`docs/game/pathfinding.md`):

- **Narrow gaps**: gaps between two shapes are measured as they are, not by the navmesh edge's length ("Measured portals").
- **The 4.5 retry**: a walker wider than 4.5 that finds no path is asked again at 4.5, so big animals no longer get "can't get there" at a
  narrow neck ("Wide walkers").
- **Swimming instead of walking round**: water costs the race's factor or the time the water takes, whichever is more, so a path never swims
  where walking round is quicker ("Water costs").
- Followers re-path at once, keep to their leader's floor and aim ahead of the leader; speed groups as the original.

MeitouClient has no pathfinding setting and does not change these races' data, so this mod's numbers are the ones the game uses. What stays this
mod's own: the acceleration (MeitouClient reads it as it is, x 10, for starting, braking at corners and stopping on the goal), the placeholder
fix, shorter detours for wide races (the 4.5 retry only helps where there is no path at all), a stronger water preference, the player's road
preference, the profiles and the live switching.

Why the footprint rule stops at 4.5: in MeitouClient an animal whose footprint is under 4.5 may enter buildings, and the human footprint decides
how the navmesh labels walled ground (inside or outside a gate). So humans keep 4 (1.0.0 gave them 3.25 or 2.5) and no race is brought under 4.5.

## What the originals change

Both are data mods (no code). Diffed with MeitouClient's own FCS reader against the base game (`gamedata.base`, `Newwworld.mod`,
`rebirth.mod`). What each field does is taken from MeitouClient's docs and code (`docs/game/pathfinding.md`, `RaceData`, `NavQuery`,
`MovementSystem`):

| Field (record type) | Read by | Effect of the originals' change |
|---|---|---|
| `pathfind footprint radius` (RACE) | path queries (a gap must be twice the radius wide), movement separation, combat spacing, formations, the navmesh's gate labelling (Greenlander's) | Smaller: fits through narrower gaps and doorways, so fewer detours, backtracks and "can't get there"; bodies also stand and fight closer together. |
| `pathfind acceleration` (RACE) | the walker's acceleration, ×10 units/s², and its stopping curve | Higher: reaches walking speed sooner and stops on its point instead of overshooting, so walkers start and stop more crisply. Garru and bulls go from 4 to 30. |
| `water avoidance` (RACE) | each path's cost of water faces: a + 1 (halved for the player's faction) | Higher: paths go round water. The navmesh holds only water, so this is water avoidance for every lake. 30 is outside the editor's −10..10, and the game reads it as is. |
| `road preference` (FACTION) | whether a long trip (over 1000 units) takes the roads | Nameless 0.3 → 0.36 (Dimencia, more roads) or → 0.1 (SCAR, fewer). |

Neither original changes CHARACTER records: a character's values come from its race and faction.

### Dimencia's Pathfinding Fix (45 records, every value a float)

| Type | Record (string id) | pathfind footprint radius | pathfind acceleration | water avoidance | road preference |
|---|---|---|---|---|---|
| FACTION | Nameless (`204-gamedata.base`) | – | – | – | 0.3 → **0.36** |
| RACE | ----edad (`57773-Newwworld.mod`) | 2.6 → **2.5** | 20 → **30** | 0 → **30** | – |
| RACE | Beak Thing (`2860-gamedata.base`) | 16 → **2.5** | 5 → **30** | 0 → **30** | – |
| RACE | Black Gorillo (`55668-rebirth.mod`) | 12 → **2.5** | 15 → **30** | 2 → **30** | – |
| RACE | Bonedog (`3976-gamedata.base`) | 10 → **2.5** | 20 → **30** | 10 → **30** | – |
| RACE | Boneyard Wolf (`66294-Newwworld.mod`) | 10 → **2.5** | 20 → **30** | 10 → **30** | – |
| RACE | Bull (`3985-gamedata.base`) | 7 → **2.5** | 4 → **30** | 5 → **30** | – |
| RACE | Bull (domesticated) (`43947-rebirth.mod`) | 7 → **2.5** | 4 → **30** | 8 → **30** | – |
| RACE | Cage Beast (`42068-small_changes_otto.mod`) | 24 → **2.5** | 5 → **30** | 0 → **30** | – |
| RACE | Cannibal (`2603-gamedata.base`) | 4 → **2.5** | 20 → **30** | 2 → **30** | – |
| RACE | Cannibal Skav (`50523-rebirth.mod`) | 4 → **2.5** | 20 → **30** | 4 → **30** | – |
| RACE | Crab (`56089-Newwworld.mod`) | 10 → **2.5** | 20 → **30** | -1 → **30** | – |
| RACE | Crimper (`65260-Newwworld.mod`) | 9 → **2.5** | 15 → **30** | 10 → **30** | – |
| RACE | Deadhive Prince (`18915-small_changes_otto.mod`) | 4 → **2.5** | 20 → **30** | 0 → **30** | – |
| RACE | Deadhive Soldier (`42031-rebirth.mod`) | 4 → **2.5** | 20 → **30** | 0 → **30** | – |
| RACE | Deadhive Worker (`42027-rebirth.mod`) | 4 → **2.5** | 20 → **30** | 0 → **30** | – |
| RACE | Flayed Man (`96800-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 6 → **30** | – |
| RACE | Flayed Woman (`96904-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 6 → **30** | – |
| RACE | Garru (`3998-gamedata.base`) | 7 → **2.5** | 4 → **30** | 6 → **30** | – |
| RACE | Goat (`3992-gamedata.base`) | 4 → **2.5** | 20 → **30** | 10 → **30** | – |
| RACE | Gorillo (`43898-rebirth.mod`) | 12 → **2.5** | 15 → **30** | 10 → **30** | – |
| RACE | Greenlander (`17-gamedata.quack`) | 4 → **2.5** | 20 → **30** | 6 → **30** | – |
| RACE | Hive Prince (`5346-stick_people.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Hive Prince South Hive (`57770-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Hive Queen (`57335-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Hive Soldier Drone (`18961-gamedata.base`) | 4 → **2.5** | 20 → **30** | 5 → **30** | – |
| RACE | Hive Soldier Drone South Hive (`57771-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 5 → **30** | – |
| RACE | Hive Worker Drone (`18960-gamedata.base`) | 4 → **2.5** | 20 → **30** | 5 → **30** | – |
| RACE | Hive Worker Drone South Hive (`57772-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 5 → **30** | – |
| RACE | Land Bat (`97570-Newwworld.mod`) | 10 → **2.5** | 15 → **30** | 10 → **30** | – |
| RACE | P4 Unit (`57778-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Robot Guard Spider (`48689-rebirth.mod`) | 10 → **2.5** | 20 → **30** | 0 → **30** | – |
| RACE | Robot Spider Worker (`42070-small_changes_otto.mod`) | 10 → **2.5** | 20 → **30** | 0 → **30** | – |
| RACE | Scorchlander (`18019-gamedata.base`) | 4 → **2.5** | 20 → **30** | 4 → **30** | – |
| RACE | Screamer MkI (`57774-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Shek (`5276-chareditor.mod`) | 4 → **2.5** | 20 → **30** | 10 → **30** | – |
| RACE | Skeleton (`17946-stick_people.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Skeleton Log-Head MKII (`66529-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Skeleton MKII Screamer (`1533504-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Skeleton No-Head MkII (`95870-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Skeleton P4MkII (`65266-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Skimmer (`56088-rebirth.mod`) | 22 → **2.5** | 20 → **30** | 2 → **30** | – |
| RACE | Small Spider (`50641-rebirth.mod`) | 14 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Soldierbot (`57782-Newwworld.mod`) | 4 → **2.5** | 20 → **30** | 8 → **30** | – |
| RACE | Spider (`43870-rebirth.mod`) | 14 → **2.5** | 20 → **30** | 8 → **30** | – |

### SCAR's Pathfinding Fix (19 records)

| Type | Record | footprint | acceleration | water avoidance | hull size X / Y / Z | road preference | Dimencia's value for the same record |
|---|---|---|---|---|---|---|---|
| FACTION | Nameless | – | – | – | – / – / – | 0.3 → **0.1** | road preference 0.36 |
| RACE | Bonedog | 10 → **5** | 20 → **24** | 10 → **9** | 10 → **8** / – / 10 → **8** | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Bull | 7 → **5** | 4 → **24** | 5 → **9** | 15 → **10** / 20 → **17** / 15 → **10** | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Bull (domesticated) | 7 → **5** | 4 → **20** | 8 → **9** | 15 → **10** / 20 → **17** / 15 → **10** | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Crab | 10 → **6** | – | – | 25 → **10** / – / 25 → **10** | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Garru | 7 → **5** | 4 → **24** | 6 → **9** | 15 → **10** / – / 15 → **10** | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Goat | – | 20 → **24** | 10 → **9** | 8 → **6** / – / 8 → **6** | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Greenlander | – | 20 → **24** | 6 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Hive Prince | – | 20 → **24** | 8 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Hive Prince South Hive | – | 20 → **24** | 8 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Hive Soldier Drone | – | 20 → **24** | 5 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Hive Soldier Drone South Hive | – | 20 → **24** | 5 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Hive Worker Drone | – | 20 → **24** | 5 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Hive Worker Drone South Hive | – | 20 → **24** | 5 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | P4 Unit | – | 20 → **24** | 8 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Scorchlander | – | 20 → **24** | 4 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Shek | – | 20 → **24** | 10 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Skeleton | – | 20 → **24** | 8 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |
| RACE | Soldierbot | – | 20 → **24** | 8 → **9** | – / – / – | – | acceleration 30, footprint radius 2.5, water avoidance 30 |

Neither original touches the amphibious races (Fishman, Alpha and King Fishman −3, Big-Bones and Leviathan −4, River and Swamp Raptor and Swamp
Turtle −10).

## Profiles

*Pathfinding profile* (top of the mod's settings, or **Ctrl+Shift+N** in game, rebindable on the Controls page) sets the governed settings, and
the page shows the result. Changing a governed setting by hand makes the profile *Custom*. *Scale by race size* and *Fix placeholder race
values* are yours in every profile.

| Setting | VanillaSafe | Balanced (default) | Aggressive |
|---|---|---|---|
| Tune race footprints and acceleration (next start) | off | on | on |
| Wide race footprint scale (next start) | 1 | 0.8125 | 0.625 |
| Acceleration at least (next start) | 20 | 24 (SCAR) | 30 (Dimencia) |
| Raise water avoidance (live) | off | on | on |
| Water avoidance (live) | 6 | 9 (SCAR) | 30 (Dimencia) |
| Only races with water avoidance under (live) | 6 | 6 | 30 |
| Player road preference (live) | faction's | faction's | 0.36 (Dimencia) |
| Fix placeholder race values (next start) | on (not governed) | on | on |

## When things take effect

- **Next start (data pass):** footprint, acceleration and the placeholder fix. The game builds its races, combat and formations from them before
  any mod's `Initialize`, so they cannot change in a running game. The settings say "(next start)", and changing one shows "takes effect after
  the game restarts". The changes go into the navmesh cache key, so **the first start after changing them rebuilds the navmesh cache** (slow
  once).
- **Live:** water avoidance and the player's road preference. They are per-character copies that every path request reads, so a tick system sets
  them; the values are not saved.
- **Navmesh rebuild:** not needed. No value here is part of the navmesh itself.

## Per-race rules

A race's size is its footprint over the human's (Greenlander's, from the data). With the profile's tuning on:

- **Footprint:** a race at or below 4.5 keeps its own. A wider one gets own x scale (sized) or 4.5 (flat), never below 4.5 and never above its
  own. A Bonedog 10 goes to 8.125 (Balanced) or 6.25 (Aggressive); Garru and bulls 7 to 5.69 or 4.5; a Beak Thing 16 to 13 or 10; a Leviathan
  40 to 32.5 or 25.
- **Acceleration:** the larger of its own and the setting over the size (sized) or the setting (flat). A human 20 goes to 24 or 30; Garru 4 to
  13.7 or 17.1; a Leviathan keeps 3.
- **Flat mode** (*Scale by race size* off): amphibious races (water avoidance -2 or below: fishmen, raptors, the Swamp Turtle, Leviathan,
  Big-Bones) are left alone entirely, as Dimencia's mod leaves them, so flat mode is never harsher than the original it copies.
- **Placeholder races** (its own setting): a race that no base-game file (`gamedata.base`, `Newwworld.mod`, `Dialogue.mod`, `rebirth.mod`)
  defines and that holds exactly 3 for footprint, acceleration, water avoidance and hull size X, Y and Z gets acceleration 20 (the base game's
  human) before the profile's rule; its footprint, water and hull are not changed. Base-game giants such as Leviathan and Big-Bones keep 3 on
  purpose.

**Water** (live): a land race whose own water avoidance is under the threshold gets the setting where that is higher; a race at or below -2
(amphibious) keeps its own. A value is never lowered.

## The settings page

Groups *Bodies (next start)*, *Routes (live)* and *In force*. *In force* has two read-only rows:
- *Races now*: what this start's data pass applied, how many footprints, accelerations and placeholder races changed, and the next start's
  tuning when the settings now differ.
- *Routes now*: what the running world uses.

*Show what is in force* puts both on the notice line and in the log. The data pass also logs every race it changes
(`mod MeitouPathfinding: Bonedog (3976-gamedata.base): footprint 10 -> 8.125, acceleration 20 -> 20`).

**Settings from 1.0.0** load as they are: the retired *Human footprint radius* is still read (hidden) and turned into the wide race scale (its
value over 4: 4 → 1, 3.25 → 0.8125, 2.5 → 0.625, the three profiles'), the water threshold is the profile's (Custom keeps 1.0.0's rule: every
land race under the setting), and a hidden *Settings layout* value marks the file as carried over. The values are written back on the first
frame, so the profile stays what it was.

## Compatibility check

If `DimenciaPathfindingFix.mod` or `SCAR's pathfinding fix.mod` is in the load order, the mod logs a warning at start and shows a notice
each time a world is entered. Left on, the originals' values become the "data" this mod scales from, and the races are tuned twice.

## Differences from the originals

- Every RACE in the merged data, not 44 (Dimencia) or 17 (SCAR) listed ones; races added by other mods included.
- Footprints shrink only for races wider than 4.5 and never below 4.5 (the originals give 2.5 or 5..6, and Dimencia's also shrinks humans);
  MeitouClient's 4.5 retry covers the rest.
- Water avoidance and the player's road preference are live, not data, and switch back to the game's values when turned off.
- Values are only raised, never lowered: SCAR's lowers Shek, Goat and Bonedog water avoidance 10 → 9; this mod keeps their 10.
- SCAR's hull size X/Y/Z changes (the click and hit box of Garru, bulls, goats, Bonedog and Crab) are not reproduced: Dimencia's dropped them
  too, and they change combat hits, not paths.
- Road preference applies to the player's characters (every player faction in multiplayer), not to the Nameless record, so it also covers
  recruits and clans.
- The placeholder fix has no counterpart in either original.

## Tests

`~/.dotnet/dotnet build tests/MeitouPathfinding.Tests -c Debug` then run `tests/MeitouPathfinding.Tests/bin/Debug/net11.0/MeitouPathfinding.Tests`
(a console runner; exit code = failed checks; Debug, so the mod's Release folder is not rebuilt against the game's own assemblies). It builds
against an installed MeitouClient (`-p:MeitouGameDir=<release folder>`, default `~/.local/share/Meitou/versions/0.33.0`) and checks: the 4.5
floor (every footprint over 4.5 at every scale, sized and flat), races at exactly 4.5, amphibious races, flat mode, acceleration, the placeholder
fix (pattern, base-game races excluded, VanillaSafe, the setting off), the water threshold, the route command, the data pass on made-up game data
through the game's own loader and data context, 1.0.0 settings files (through the data pass's reader and the game's own settings group), the
page's hidden settings, the profile cycle, and the Workshop files and versions.

Not tested (needs a live world): how characters actually walk, the networked command over a real `--server --listen` session, the notices on
screen, and the navmesh cache rebuild time.

## Licence

This mod is based on SCAR's Pathfinding Fix by SCARaw, licensed CC BY-SA 4.0, and on Dimencia's Pathfinding Fix by D.Mentia (Dimencia),
which builds on it. It is shared under the same licence, Creative Commons Attribution-ShareAlike 4.0 International ([`LICENSE`](LICENSE));
SCAR's licence file is in [`licenses/`](licenses/). When you share it or a work based on it, credit SCARaw (with the profile link above)
and Dimencia, say that changes were made, and keep the licence.
