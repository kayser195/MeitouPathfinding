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
   SCAR's and Dimencia's Pathfinding Fix disabled), and play with the profile or setting you changed. Settings marked *next start* need a
   restart; the others apply live. Check the mod's lines in the game's log.
5. Push your branch and open a **pull request** against `main`.

## What a pull request should include

- **A clear description** of what changed and why.
- **One change per pull request**, so each can be reviewed and reverted on its own.
- **The profile or setting it touches** (VanillaSafe, Balanced, Aggressive, or a single setting such as the human footprint radius).
- **How you tested it in game**: the profile, the situation (a squad through a doorway, a trip past a lake, a town gate...) and what you saw.

The pull request template asks for these.

## Licence

This mod is based on **SCAR's Pathfinding Fix** by SCARaw and **Dimencia's Pathfinding Fix** by D.Mentia (Dimencia), and is shared under
the **Creative Commons Attribution-ShareAlike 4.0** licence ([`LICENSE`](LICENSE); SCAR's licence file is in [`licenses/`](licenses/)).
By sending a contribution you agree that it is shared under the same licence. Keep the credits to SCARaw and Dimencia (see the README's
*Credits* and *Licence* sections) in anything you change or share.
