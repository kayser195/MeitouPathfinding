using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Engine;
using MeitouPathfinding.Routes;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding;

/// <summary>
/// Pathfinding tuning for MeitouClient: race footprint, acceleration and water avoidance and the player's road preference, for every race,
/// vanilla or modded, sized per race and split by when the game reads them:
/// <list type="bullet">
/// <item>at the game's start, a data pass (<see cref="RaceEdits"/>) for footprint and acceleration, which combat and formations read from the
/// race: only races wider than 4.5 get a smaller footprint, never below 4.5 (humans, whose footprint the navmesh's gate labelling reads, keep
/// theirs), and races holding the placeholder values get the human's acceleration;</item>
/// <item>live, a tick system (<see cref="RouteSystem"/>) for water avoidance and the player's road preference, which each path request
/// reads from the character, sent by the host as a networked command (<see cref="RouteLink"/>);</item>
/// <item>profiles, a key to step through them, "In force" rows and a check for data mods that tune the same race values;</item>
/// <item>at the game's start, the engine guards (<see cref="EngineGuards"/>, 1.2.0): Harmony patches on MeitouClient's navmesh search that skip
/// searches proven hopeless and remember costly ones, leaving every answer as it was;</item>
/// <item>live, the walker fixes (<see cref="Walkers"/>, 1.3.0): Harmony patches on the movement code and the AI's walk request, each behind its
/// own switch, sent by the host as a networked command (<see cref="WalkerLink"/>, <see cref="WalkerSystem"/>); they change NPC behaviour only.</item>
/// <item>live, the hazard layer (<see cref="HazardLayer"/>, 2.1.0): NPC paths go round hostile placed towns and acidic deep water by a higher
/// cost, never forbidden, sent by the host as a networked command (<see cref="HazardLink"/>, <see cref="HazardSystem"/>).</item>
/// </list>
/// </summary>
public sealed class PathfindingMod : IMod, IModDataPhase
{
    /// <summary>
    /// What this session's data pass did; null when it did not run (the game reads data without the phase in some tools). Static: the data
    /// phase and <c>Initialize</c> are one session's, whichever instance the game calls.
    /// </summary>
    static BodyOutcome? s_bodies;

    /// <summary>
    /// Nothing: races are tuned in the late pass, so races other code mods add in their data phase are included.
    /// </summary>
    public void EditData(ModDataContext context)
    {
    }

    /// <summary>
    /// Tunes every race's footprint and acceleration by the saved settings, logging each race changed.
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        var tuning = BodyTuning.From(SavedSettings.Read(context.Id, context.Log));
        context.Log("races: " + tuning.Describe());

        var outcome = RaceEdits.Apply(context, tuning, detail: true);
        s_bodies = outcome;
        context.Log($"races: {outcome.Footprints} footprints and {outcome.Accelerations} accelerations changed of {outcome.Races} races "
            + $"({outcome.Placeholders} placeholder races fixed).");
    }

    /// <summary>
    /// The settings and profiles, the route command and system, the host's frame and the key.
    /// </summary>
    public void Initialize(ModContext context)
    {
        var settings = new PathfindingSettings();
        var group = context.AddSettings(settings);
        var profiles = new ProfileSync(group, settings);
        var migration = SavedSettings.Plan(settings);
        if (migration.Changes.Count == 0) profiles.Reconcile();

        // The saved values are loaded by AddSettings: the guards are installed as they say, for the whole session.
        EngineGuards.Install(context.Harmony, new EngineOptions(settings.SkipHopelessSearches, settings.RememberRepeatedRequests), context.Log);

        // The walker fixes' patches are installed for the whole session; each does nothing until the world's tuning switches it on.
        Walkers.Install(context.Harmony, context.Log);

        // The hazard layer's patches (2.1.0), for the whole session on a known version; each gives the game's value until the world's hazard
        // tuning switches the layer on. An unknown version: nothing patched, a notice.
        HazardLayer.Install(context.Harmony, context.Log);

        // 2.1.1: what the version gate measured for the three installs, and the time it took (once per process).
        context.Log($"{Gate.Cost()} (MeitouClient {Gate.GameVersion}).");

        var worlds = new WorldCounter();
        context.RegisterCommand("route-tuning", new RouteTuningCodec(), RouteLink.Allow);
        context.RegisterCommand("walker-tuning", new WalkerTuningCodec(), WalkerLink.Allow);
        context.RegisterCommand("hazard-tuning", new HazardTuningCodec(), HazardLink.Allow);
        context.AddSystem("routes", build => new RouteSystem(build.Data, worlds), SystemAnchor.End);
        context.AddSystem("walkers", _ => new WalkerSystem(), SystemAnchor.End);
        context.AddSystem("hazards", build => new HazardSystem(build.Data), SystemAnchor.End);

        var routes = new RouteLink(settings, worlds, context.Enqueue, () => context.Tick);
        var walkers = new WalkerLink(settings, worlds, context.Enqueue, () => context.Tick);
        var hazards = new HazardLink(settings, worlds, context.Enqueue, () => context.Tick);
        var overlapping = new OverlappingMods(context.Data.Files, context.Log);
        var host = new HostSide(settings, profiles, routes, walkers, hazards, overlapping, s_bodies, migration, context.Log);
        settings.Shown.Show = host.Show;
        host.Refresh();

        context.AddFrame(host.Frame);
        group.Changed += host.Changed;
        context.AddKeyAction("cycle-profile", "Pathfinding: next profile", _ => profiles.Next(),
            Binding.Of(Key.N).With(KeyModifiers.Ctrl | KeyModifiers.Shift));

        context.Log($"loaded: profile {settings.Profile}; races {settings.Shown.Races}; routes {RouteTuning.From(settings).Describe()}; "
            + (migration.Changes.Count > 0 ? "older settings carried over at the first frame (the switches then follow)." : WalkerLink.From(settings).Describe() + "; " + HazardTuning.From(settings).Describe() + "."));
    }
}
