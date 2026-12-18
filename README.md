# MeitouPathfinding

A MeitouClient code mod (0.33.0, API 9) that brings **Dimencia's Pathfinding Fix** to every race, vanilla or modded, sized per race, with
live water/acid avoidance, profiles and an "In force" view.

## Credits

- **Dimencia's Pathfinding Fix** by D.Mentia (Dimencia), Steam Workshop 3437399704: the values this mod's Aggressive profile reproduces.
- **SCAR's Pathfinding Fix** by SCARaw (<https://www.nexusmods.com/kenshi/users/16691049>, <https://www.nexusmods.com/kenshi/mods/602>,
  Steam Workshop 2424904535), which Dimencia's builds on: the values of the Balanced profile. Licensed CC BY-SA 4.0; its licence file is in
  `licenses/`. Changes from it: listed under "Differences from the originals" below.
- No records, meshes or text of either mod are included: this mod reads the game's data and writes its own numbers at start.

## Requirements

- Kenshi with MeitouClient 0.33.0 or later (code-mod API 9).
- To build: the .NET 11 SDK; the `Meitou.References` 0.33.0 package is restored by the build.

## Install

Copy `bin/Release/MeitouPathfinding/` (`MeitouPathfinding.dll`, `meitou.json`, `MeitouPathfinding.mod`, `licenses/`) to
`<Kenshi>/mods/MeitouPathfinding/`, enable it in the launcher, and **disable Dimencia's and SCAR's Pathfinding Fix** (the mod warns if they are
still on). Build: `~/.dotnet/dotnet build -c Release` (Meitou.References 0.33.0).

## What the originals change, and what it does

Both are data mods (no code). Diffed with MeitouClient's own FCS reader against the base game (`gamedata.base`, `Newwworld.mod`,
`rebirth.mod`). What each field does is taken from MeitouClient's docs and code (`docs/game/pathfinding.md`, `RaceData`, `NavQuery`,
`MovementSystem`):

| Field (record type) | Read by | Effect of the originals' change |
|---|---|---|
| `pathfind footprint radius` (RACE) | path queries (a gap must be twice the radius wide), movement separation, combat spacing, formations, the navmesh's gate labelling (Greenlander's) | Smaller: fits through narrower gaps and doorways, so fewer detours, backtracks and "can't get there"; bodies also stand and fight closer together. |
| `pathfind acceleration` (RACE) | the walker's acceleration, ×10 units/s², and its stopping curve | Higher: reaches walking speed sooner and stops on its point instead of overshooting, so a squad stays together instead of stringing out. Garru and bulls go from 4 to 30. |
| `water avoidance` (RACE) | each path's cost of water faces: a + 1 (halved for the player's faction) | Higher: paths go round water. The navmesh knows no acid, so acid lakes are avoided too ("dive into acid"). 30 is outside the editor's −10..10, and the game reads it as is. |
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
the page shows the result. Changing a governed setting by hand makes the profile *Custom*. *Scale by race size* is yours in every profile.

| Setting | VanillaSafe | Balanced (default) | Aggressive |
|---|---|---|---|
| Tune race footprints and acceleration (next start) | off | on | on |
| Human footprint radius (next start) | 4 | 3.25 | 2.5 (Dimencia) |
| Acceleration at least (next start) | 20 | 24 (SCAR) | 30 (Dimencia) |
| Avoid water and acid (live) | off | on, 9 (SCAR) | on, 30 (Dimencia) |
| Player road preference (live) | faction's | faction's | 0.36 (Dimencia) |

## When things take effect

- **Next start (data pass):** footprint and acceleration. The game builds its races, combat and formations from them before any mod's
  `Initialize`, so they cannot change in a running game. The settings say "(next start)", and changing one shows "takes effect after the game
  restarts". The changes go into the navmesh cache key, so **the first start after changing them rebuilds the navmesh cache** (slow once).
- **Live:** water/acid avoidance and the player's road preference. They are per-character copies that every path request reads, so a tick
  system sets them. The host sends them as a networked command, so in a multiplayer game the host's settings apply; the values are not saved.
- **Navmesh rebuild:** not needed. No value here is part of the navmesh itself. The original's Ctrl+Shift+F11 (`rebuild_navmesh`) has no
  counterpart a mod can call: MeitouClient's F10 *Tools → Rebuild navmesh zone* (`NavSystem.RebuildZoneFresh`) is not on `ModContext`. Only
  `context.Navigation.Set` shapes rebuild the zones they reach.

## Per-race scaling

A race's size is its footprint over the human's (Greenlander's, from the data). With *Scale by race size* on:
- footprint = own × (human setting ÷ human's), never below 2 (or the race's own if smaller), never above its own;
- acceleration = the larger of its own and (setting ÷ size).

So at Aggressive a Beak Thing goes 16 → 10 and 5 → 7.5, not 2.5 and 30, and a Leviathan 40 → 25 stays at its own acceleration 3. Modded
races are included the same way. Off, every race gets min(own, setting) and max(own, setting): Dimencia's flat values.

Water: a land race's avoidance becomes the setting where that is higher. A race at or below −2 (amphibious) keeps its own. A value is never
lowered.

## The settings page

Groups *Bodies (next start)*, *Routes (live)* and *In force*. *In force* has two read-only rows:
- *Races now*: what this start's data pass applied, how many races changed, and the next start's tuning when the settings now differ.
- *Routes now*: what the running world uses.

*Show what is in force* puts both on the notice line and in the log. The data pass also logs every race it changes
(`mod MeitouPathfinding: Greenlander (17-gamedata.quack): footprint 4 -> 3.25, acceleration 20 -> 24`).

## Compatibility check

If `DimenciaPathfindingFix.mod` or `SCAR's pathfinding fix.mod` is in the load order, the mod logs a warning at start and shows a notice
each time a world is entered. Left on, the originals' values become the "data" this mod scales from, and the races are tuned twice.

## Differences from the originals

- Every RACE in the merged data, not 44 (Dimencia) or 17 (SCAR) listed ones; races added by other mods included.
- Sized per race by default (above). Aggressive with *Scale by race size* off gives exactly Dimencia's footprint, acceleration and water on
  all 44 races it lists (checked through the game's own data pass and merge). It differs only in that it also shrinks the amphibious races'
  footprints, which Dimencia's leaves alone.
- Water/acid avoidance and the player's road preference are live, not data, and switch back to the game's values when turned off.
- Values are only raised, never lowered: SCAR's lowers Shek, Goat and Bonedog water avoidance 10 → 9; this mod keeps their 10.
- SCAR's hull size X/Y/Z changes (the click and hit box of Garru, bulls, goats, Bonedog and Crab) are not reproduced: Dimencia's dropped them
  too, and they change combat hits, not paths.
- Road preference applies to the player's characters (every player faction in multiplayer), not to the Nameless record, so it also covers
  recruits and clans.

## Tested, and what could not be tested without a live world

Tested with scratch harnesses outside the repo, against MeitouClient 0.33.0:
- the settings group through the game's settings reader (12 settings, profile cycle, Custom, read-only rows, the button, saved values and the
  data pass's reader);
- the data pass on the real game data through `ModDataContext` and the game's merge, every profile (see the parity note above);
- the route system in a headless `World` with real races: the Balanced, Aggressive and VanillaSafe tunings, a character spawned later,
  restoring, the state hash, the command codec and the host-only check.

Not tested (needs a live world):
- how characters actually walk: getting stuck, splitting up, wading into acid. This depends on the navmesh and terrain;
- the networked command over a real `--server --listen` session;
- the frame-side sending on world load, the notices on screen and how the Mods page lays out the rows;
- the navmesh cache rebuild time after changing the startup values;
- whether a 2.5 footprint lets bodies clip through narrow building gaps visually.

## Licence

This mod is based on SCAR's Pathfinding Fix by SCARaw, licensed CC BY-SA 4.0, and on Dimencia's Pathfinding Fix by D.Mentia (Dimencia),
which builds on it. It is shared under the same licence, Creative Commons Attribution-ShareAlike 4.0 International ([`LICENSE`](LICENSE));
SCAR's licence file is in [`licenses/`](licenses/). When you share it or a work based on it, credit SCARaw (with the profile link above)
and Dimencia, say that changes were made, and keep the licence.
