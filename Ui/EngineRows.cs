using System.Globalization;
using MeitouPathfinding.Engine;

namespace MeitouPathfinding.Ui;

/// <summary>
/// The texts of the "Engine guards: so far" rows, from the engine guards' counters and states.
/// </summary>
static class EngineRows
{
    static string N(long n) => n.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Sets the four rows' texts on <paramref name="shown"/>.</summary>
    public static void Fill(InForceTexts shown, EngineCounters c, (GuardState State, string? Why) guard, (GuardState State, string? Why) memo)
    {
        shown.Skipped = $"{N(c.Skipped)} searches, about {N(c.SkippedPolygons)} polygons saved, {N(c.SkippedAtLimit)} would have hit the limit";
        shown.Remembered = $"{N(c.MemoHits)} searches, {N(c.MemoPolygons)} polygons saved, {N(c.MemoAtLimit)} would have hit the limit "
            + $"({N(c.MemoStored)} remembered)";
        shown.Labels = c.ZonesLabelled == 0 ? "none yet"
            : $"{N(c.ZonesLabelled)} zone labels in {c.LabelMs.ToString("0", CultureInfo.InvariantCulture)} ms "
              + $"(+{c.JoinMs.ToString("0", CultureInfo.InvariantCulture)} ms joining zones)";
        shown.Engine = $"skip hopeless searches {Short(guard)}; remember repeated requests {Short(memo)}; {N(c.Faults)} faults";
    }

    /// <summary>
    /// A guard's state for the row, short enough that both guards and the faults fit its 300 characters (2.1.1); the reasons in full are in the
    /// log: "active", "off", "off: this MeitouClient version is not checked", "off: left out at start (see the log)", "turned off: why".
    /// </summary>
    static string Short((GuardState State, string? Why) g) => g.State switch
    {
        GuardState.Active => "active",
        GuardState.Off => "off",
        GuardState.Refused when EngineGuards.UnknownVersion => "off: this MeitouClient version is not checked",
        GuardState.Refused => "off: left out at start (see the log)",
        _ => "turned off: " + g.Why,
    };

    /// <summary>
    /// The notice for a guard the player asked for that is not running (refused at start or faulted), or null.
    /// </summary>
    public static string? Notice((GuardState State, string? Why) guard, (GuardState State, string? Why) memo)
    {
        var off = new List<string>();
        if (guard.State is GuardState.Refused or GuardState.Faulted) off.Add("skip hopeless searches");
        if (memo.State is GuardState.Refused or GuardState.Faulted) off.Add("remember repeated requests");
        if (off.Count == 0) return null;

        if (EngineGuards.UnknownVersion) return Versions.Unchecked("engine guards off", "the game's own path search runs and nothing is broken", "them");
        if (guard.State is not GuardState.Faulted && memo.State is not GuardState.Faulted)
            return $"{Versions.Mod}: engine guards off ({string.Join(", ", off)}): left out at start, see the log. The game's own search runs; "
                + "answers are unchanged.";
        string why = guard.Why ?? memo.Why ?? "";
        return $"Pathfinding: engine guards off ({string.Join(", ", off)}): {why}. The game's own search runs; answers are unchanged.";
    }
}
