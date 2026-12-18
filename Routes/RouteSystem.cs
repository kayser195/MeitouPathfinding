using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace MeitouPathfinding.Routes;

/// <summary>
/// Applies the host's <see cref="RouteTuning"/> to the world's characters. Both values it sets are each character's own copy that every path
/// request reads (docs/game/pathfinding.md "Water costs" and "Roads"; <c>CharacterCold.WaterFactor</c> and <c>RoadPreference</c>), neither saved
/// nor hashed by the game, so a change acts on the next path asked for and leaves no trace in a save. Runs in the serial phases only: the new
/// tuning in the inputs, then every <see cref="Cadence"/> ticks for characters made or changed since. Without a tuning (until the host's first
/// command) and once a value is switched off and put back, it changes nothing.
/// </summary>
sealed class RouteSystem(PopulationData data, WorldCounter worlds) : IWorldReady, IStateHashed
{
    #region State

    /// <summary>
    /// Ticks between two passes over the characters (one second at 30 Hz), for characters made, recruited or changed since the last.
    /// </summary>
    const int Cadence = 30;

    /// <summary>
    /// The tuning in force.
    /// </summary>
    RouteTuning _tuning = RouteTuning.Vanilla;

    /// <summary>
    /// The water factors are to be put back to the game's at the next pass (avoidance was just switched off).
    /// </summary>
    bool _restoreWater;

    /// <summary>
    /// The player's road preferences are to be put back to their factions' at the next pass.
    /// </summary>
    bool _restoreRoads;

    #endregion

    #region Phases

    /// <summary>
    /// Tells the host's frame that a world is ready, so it sends the tuning again (each world starts without one).
    /// </summary>
    public void Ready(World world, bool fromSave) => worlds.Next();

    /// <summary>
    /// Takes the last tuning command of the tick and applies it to every character at once.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (commands.OfType<RouteTuningCommand>().LastOrDefault() is not { } command || command.Tuning == _tuning) return;

        _restoreWater |= _tuning.Hazards && !command.Tuning.Hazards;
        _restoreRoads |= _tuning.Roads && !command.Tuning.Roads;
        _tuning = command.Tuning;
        Pass(world);
    }

    /// <summary>
    /// The pass every <see cref="Cadence"/> ticks while a value is changed.
    /// </summary>
    public void SlowWorld(World world)
    {
        if (world.Tick % Cadence == 0 && (_tuning.Hazards || _tuning.Roads)) Pass(world);
    }

    /// <inheritdoc/>
    public void Hash(ref StateHasher hasher)
    {
        hasher.Add(_tuning.Hazards);
        hasher.Add(_tuning.Hazard);
        hasher.Add(_tuning.LiftBelow);
        hasher.Add(_tuning.Roads);
        hasher.Add(_tuning.Road);
    }

    #endregion

    #region Pass

    /// <summary>
    /// Sets every character's water factor and, for the player's, road preference by the tuning (or back to the game's after a switch-off).
    /// </summary>
    void Pass(World world)
    {
        var table = world.Characters;
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { } cold) continue;

            if (_tuning.Hazards || _restoreWater) Water(cold);
            if ((_tuning.Roads || _restoreRoads) && data.IsPlayerFaction(world, cold.Faction)) Road(cold);
        }

        _restoreWater = false;
        _restoreRoads = false;
    }

    /// <summary>
    /// The character's water factor: the game's, or the tuning's for a land race that the data lets wade more.
    /// </summary>
    void Water(CharacterCold cold)
    {
        if (cold.Race is not { } race) return;

        float factor = HazardRule.Factor(race, PlayerHalf(cold), _tuning);
        if (cold.WaterFactor != factor) cold.WaterFactor = factor;
    }

    /// <summary>
    /// A player character's road preference: the tuning's, or its faction's.
    /// </summary>
    void Road(CharacterCold cold)
    {
        float preference = _tuning.Roads ? _tuning.Road : data.RoadPreferenceOf(cold.Faction);
        if (cold.RoadPreference != preference) cold.RoadPreference = preference;
    }

    /// <summary>
    /// Whether the player's halving applies: the same test the game makes when it gives a character its water factor (<c>CharacterAssembly</c>;
    /// kept apart because the game's is inline in the assembly).
    /// </summary>
    bool PlayerHalf(CharacterCold cold) => cold.Faction == data.PlayerFaction && data.PlayerFaction >= 0;

    #endregion
}

/// <summary>
/// Counts the worlds made ready, written by the simulation's <see cref="RouteSystem"/> and read by the host's frame.
/// </summary>
sealed class WorldCounter
{
    /// <summary>
    /// The count.
    /// </summary>
    int _count;

    /// <summary>
    /// The count as last written.
    /// </summary>
    public int Value => Volatile.Read(ref _count);

    /// <summary>
    /// One more world ready.
    /// </summary>
    public void Next() => Interlocked.Increment(ref _count);
}
