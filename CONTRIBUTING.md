# Contributing to MeitouPathfinding

Thanks for helping! Bug reports, fixes and new tuning ideas are all welcome.

## Reporting a bug

Open an issue with the **Bug report** template. Please say which version of the mod and of MeitouClient you run, which pathfinding profile
you use, what you did and what happened, and paste the mod's lines from the game's log (they start with `loaded: profile ...` and
`races: ...`).

## Sending a change

1. **Fork** this repository on GitHub (the *Fork* button), then clone your fork:
   `git clone https://github.com/<you>/MeitouPathfinding.git`
2. Make a branch for your change: `git checkout -b my-change`.
3. **Build** with the .NET 11 SDK:
   ```
   dotnet build -c Release
   ```
   The build gets the MeitouClient references from the `Meitou.References` package on nuget.org (the version in
   `MeitouPathfinding.csproj`). To build against an installed MeitouClient instead, add `-p:MeitouGameDir=/path/to/MeitouClient`.
   Warnings count as errors, so the build must be clean.
4. **Test in game:** copy `bin/Release/MeitouPathfinding/` to `<Kenshi>/mods/MeitouPathfinding/`, enable the mod in the launcher (with
   any data mod that sets fixed race footprint, acceleration or water values disabled), and play with the profile or setting you changed. Settings marked *next start* need a
   restart; the others apply live. Check the mod's lines in the game's log.
5. Push your branch and open a **pull request** against `main`.

## Changing the patches

`Engine/` (`MeitouPathfinding.Engine.dll`) holds the Harmony patches on MeitouClient: the walker fixes and the hazard layer. A change there needs
the tests (`tests/MeitouPathfinding.Tests`), run against the newest MeitouClient.

The patches stay on through MeitouClient updates: a feature turns off only when something it needs is gone (`Engine/Targets.cs`,
`Engine/HazardLayer.cs`, `Engine/KnownPrints.cs`). When a new MeitouClient comes out nothing has to be done as long as no notice appears. To
bring the known code up to date, run the tests on it, read the game methods the failed checks name as changed, change the layer if one now does
something else, and only then write the new table by running the tests with `MEITOU_PRINTS=1`.

## What a pull request should include

- **A clear description** of what changed and why.
- **One change per pull request**, so each can be reviewed and reverted on its own.
- **The profile or setting it touches** (VanillaSafe, Balanced, Aggressive, or a single setting such as the wide race footprint scale).
- **How you tested it in game**: the profile, the situation (a squad through a doorway, a trip past a lake, a town gate...) and what you saw.

The pull request template asks for these.

## Licence

This mod is shared under the **MIT** licence ([`LICENSE`](LICENSE)) since 2.0.0. By sending a contribution you agree that it is shared
under the MIT licence. Please send only code and values of your own: no code copied from MeitouClient (GPLv3) and no values taken from other
mods; a preset value comes with how it was derived (README, *How the presets are derived*).
