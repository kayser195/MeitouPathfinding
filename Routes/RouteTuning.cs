using Meitou.Simulation;
using Meitou.Simulation.Network;
using MeitouPathfinding.Bodies;

namespace MeitouPathfinding.Routes;

/// <summary>
/// The live route settings, as the world uses them: the water and acid avoidance land races' paths use at least (when <see cref="Hazards"/>),
/// and the road preference of the player's characters (when <see cref="Roads"/>).
/// </summary>
readonly record struct RouteTuning(bool Hazards, float Hazard, bool Roads, float Road)
{
    /// <summary>
    /// The base game's: nothing changed.
    /// </summary>
    public static RouteTuning Vanilla => default;

    /// <summary>
    /// The route settings of <paramref name="s"/>.
    /// </summary>
    public static RouteTuning From(PathfindingSettings s) => new(s.AvoidHazards, s.HazardAvoidance, s.PlayerRoads, s.RoadPreference);

    /// <summary>
    /// The tuning in words, for the "In force" row.
    /// </summary>
    public string Describe()
    {
        string water = Hazards ? "water and acid avoided at " + BodyTuning.Num(Hazard) + " (land races)" : "water and acid as the races' data";
        string roads = Roads ? "player road preference " + BodyTuning.Num(Road) : "road preference as the factions'";
        return water + "; " + roads;
    }
}

/// <summary>
/// The host's route settings for the world (docs/modding.md "Networked commands"): applied by <see cref="RouteSystem"/> at its tick on every
/// machine that runs the world, so the settings, which are the host's own, never make two machines' worlds differ.
/// </summary>
sealed record RouteTuningCommand(RouteTuning Tuning) : SimCommand;

/// <summary>
/// Writes <see cref="RouteTuningCommand"/> for the wire and reads it back.
/// </summary>
sealed class RouteTuningCodec : ICommandCodec<RouteTuningCommand>
{
    /// <inheritdoc/>
    public void Write(BinaryWriter writer, RouteTuningCommand command)
    {
        var t = command.Tuning;
        writer.Write(t.Hazards);
        writer.Write(t.Hazard);
        writer.Write(t.Roads);
        writer.Write(t.Road);
    }

    /// <inheritdoc/>
    public RouteTuningCommand Read(BinaryReader reader, long tick)
    {
        var tuning = new RouteTuning(reader.ReadBoolean(), reader.ReadSingle(), reader.ReadBoolean(), reader.ReadSingle());
        return new RouteTuningCommand(tuning) { Tick = tick };
    }
}
