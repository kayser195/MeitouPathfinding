using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;
using MeitouPathfinding.Bodies;
using MeitouPathfinding.Routes;
using MeitouPathfinding.Ui;

namespace MeitouPathfinding;

/// <summary>
/// Dimencia's Pathfinding Fix (workshop 3437399704, built on SCAR's Pathfinding Fix, workshop 2424904535) as a MeitouClient code mod. The
/// originals are data mods giving fixed lists of races fixed values (Dimencia's: footprint 2.5, acceleration 30 and water avoidance 30 on 44
/// races, the player faction's road preference 0.36); this mod reaches every race, vanilla or modded, sizes the values per race and splits them
/// by when the game reads them:
/// <list type="bullet">
/// <item>at the game's start, a data pass (<see cref="RaceEdits"/>) for footprint and acceleration, which combat and formations read from the
/// race: only races wider than 4.5 get a smaller footprint, never below 4.5 (humans, whose footprint the navmesh's gate labelling reads, keep
/// theirs), and races holding the placeholder values get the human's acceleration;</item>
/// <item>live, a tick system (<see cref="RouteSystem"/>) for water avoidance and the player's road preference, which each path request
/// reads from the character, sent by the host as a networked command (<see cref="RouteLink"/>);</item>
/// <item>profiles, a key to step through them, "In force" rows and a check for the original mods.</item>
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
        var upgrades = SavedSettings.Upgrades(settings);
        if (upgrades.Count == 0) profiles.Reconcile();

        var worlds = new WorldCounter();
        context.RegisterCommand("route-tuning", new RouteTuningCodec(), RouteLink.Allow);
        context.AddSystem("routes", build => new RouteSystem(build.Data, worlds), SystemAnchor.End);

        var routes = new RouteLink(settings, worlds, context.Enqueue, () => context.Tick);
        var originals = new OriginalMods(context.Data.Files, context.Log);
        var host = new HostSide(settings, profiles, routes, originals, s_bodies, upgrades, context.Log);
        settings.Shown.Show = host.Show;
        host.Refresh();

        context.AddFrame(host.Frame);
        group.Changed += host.Changed;
        context.AddKeyAction("cycle-profile", "Pathfinding: next profile", _ => profiles.Next(),
            Binding.Of(Key.N).With(KeyModifiers.Ctrl | KeyModifiers.Shift));

        context.Log($"loaded: profile {settings.Profile}; races {settings.Shown.Races}; routes {RouteTuning.From(settings).Describe()}.");
    }
}
