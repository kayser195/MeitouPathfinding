using Meitou.Modding;

namespace MeitouPathfinding.Ui;

/// <summary>
/// Keeps <see cref="PathfindingSettings.Profile"/> and the settings it governs in step, through the settings group so the Mods page always shows
/// the values in force and the game saves them: choosing a profile sets each governed setting to the preset's value; changing one by hand turns
/// the profile to <see cref="PathProfile.Custom"/> once the values match no preset. <see cref="PathfindingSettings.ScaleBySize"/> and
/// <see cref="PathfindingSettings.FixPlaceholderRaces"/> are the player's in every profile. Runs on the interface's thread, as the group's <c>Changed</c> does.
/// </summary>
sealed class ProfileSync(ModSettingsGroup group, PathfindingSettings settings)
{
    /// <summary>
    /// Each governed setting and its value in VanillaSafe, Balanced and Aggressive (2.0.0, the mod's own presets: README "How the presets are
    /// derived"). Balanced: the body footprint (half hull), acceleration 24, no land race under the Greenlander's water avoidance 6. Aggressive:
    /// the body footprint x0.9, acceleration 30, none under the Shek's 10. Roads: the faction's own in every profile. 2.1.0: hostile towns x3
    /// (Aggressive x5) and acid water x3 the water cost, cap 25, margin 1000, player towns not counted; VanillaSafe: both off. 3.0.0: the path fixes, off in VanillaSafe.
    /// </summary>
    static readonly (string Key, object VanillaSafe, object Balanced, object Aggressive)[] Presets =
    [
        (nameof(PathfindingSettings.TuneBodies), false, true, true),
        (nameof(PathfindingSettings.HullFootprintScale), 1f, 1f, 0.9f),
        (nameof(PathfindingSettings.Acceleration), 20f, 24f, 30f),
        (nameof(PathfindingSettings.AvoidHazards), false, true, true),
        (nameof(PathfindingSettings.WaterAvoidance), 6f, 6f, 10f),
        (nameof(PathfindingSettings.HazardLiftBelow), 6f, 6f, 10f),
        (nameof(PathfindingSettings.PlayerRoads), false, false, false),
        (nameof(PathfindingSettings.RoadPreference), 0.3f, 0.3f, 0.3f),
        (nameof(PathfindingSettings.PiersOnFarRoutes), false, true, true),
        (nameof(PathfindingSettings.KeepToPathFloor), false, true, true),
        (nameof(PathfindingSettings.CutRouteLoops), false, true, true),
        (nameof(PathfindingSettings.FreeAtWalls), false, true, true),
        (nameof(PathfindingSettings.DownSteepGround), false, true, true),
        (nameof(PathfindingSettings.FollowersAskLess), false, true, true),
        (nameof(PathfindingSettings.StraighterPaths), false, true, true),
        (nameof(PathfindingSettings.KeepFromEdges), false, true, true),
        (nameof(PathfindingSettings.LeadersGetThrough), false, true, true),
        (nameof(PathfindingSettings.FreeStuckWalkers), false, true, true),
        (nameof(PathfindingSettings.ShortHerdSearches), false, true, true),
        (nameof(PathfindingSettings.WaitForFollowers), false, true, true),
        (nameof(PathfindingSettings.RecoverOffMesh), false, true, true),
        (nameof(PathfindingSettings.AvoidHostileTowns), false, true, true),
        (nameof(PathfindingSettings.HostileTownFactor), 3f, 3f, 5f),
        (nameof(PathfindingSettings.AvoidAcidWater), false, true, true),
        (nameof(PathfindingSettings.AcidWaterFactor), 3f, 3f, 3f),
        (nameof(PathfindingSettings.HazardCostCap), 25f, 25f, 25f),
        (nameof(PathfindingSettings.HazardMargin), 1000f, 1000f, 1000f),
        (nameof(PathfindingSettings.PlayerOutpostsHostile), false, false, false),
    ];

    /// <summary>
    /// The order the cycle key steps through; Custom steps to Balanced.
    /// </summary>
    static readonly PathProfile[] Cycle = [PathProfile.VanillaSafe, PathProfile.Balanced, PathProfile.Aggressive];

    /// <summary>
    /// Set while this class changes settings itself, so their <c>Changed</c> is not taken for the player's.
    /// </summary>
    bool _applying;

    /// <summary>
    /// The value of setting <paramref name="key"/> in <paramref name="profile"/> (Custom: Balanced's).
    /// </summary>
    public static object PresetValue(string key, PathProfile profile)
    {
        var row = Presets.First(p => p.Key == key);
        return profile switch
        {
            PathProfile.VanillaSafe => row.VanillaSafe,
            PathProfile.Aggressive => row.Aggressive,
            _ => row.Balanced,
        };
    }

    /// <summary>
    /// The governed settings' names.
    /// </summary>
    public static IEnumerable<string> Governed => Presets.Select(p => p.Key);

    /// <summary>
    /// Whether this class is changing settings itself (a profile's values, an upgrade): their <c>Changed</c> is not the player's.
    /// </summary>
    public bool Applying => _applying;

    /// <summary>
    /// Sets the carried-over values of an older settings file (<see cref="SavedSettings.Upgrades"/>) as the player's would be, so the game keeps
    /// them, without taking them for the player's changes.
    /// </summary>
    public void Upgrade(IEnumerable<(string Key, object Value)> upgrades)
    {
        foreach (var (key, value) in upgrades) SetQuietly(key, value);
    }

    /// <summary>
    /// Makes the profile Custom when the saved values no longer match it (the file edited, or a preset's values changed by an update).
    /// </summary>
    public void Reconcile()
    {
        if (settings.Profile != PathProfile.Custom && !Matches(settings.Profile)) SetQuietly(nameof(PathfindingSettings.Profile), PathProfile.Custom);
    }

    /// <summary>
    /// Steps to the next profile, as choosing it on the page does (its <c>Changed</c> applies it).
    /// </summary>
    public void Next()
    {
        int at = Array.IndexOf(Cycle, settings.Profile);
        var next = at < 0 ? PathProfile.Balanced : Cycle[(at + 1) % Cycle.Length];
        Setting(nameof(PathfindingSettings.Profile)).Set(next);
    }

    /// <summary>
    /// Follows one changed setting; returns the notice to show, or null.
    /// </summary>
    public string? Changed(ModSetting setting)
    {
        if (_applying) return null;
        if (setting.Key == nameof(PathfindingSettings.Profile)) return Apply(settings.Profile);
        if (!Governed.Contains(setting.Key) || settings.Profile == PathProfile.Custom || Matches(settings.Profile)) return null;

        SetQuietly(nameof(PathfindingSettings.Profile), PathProfile.Custom);
        return "Pathfinding profile: Custom";
    }

    /// <summary>
    /// Sets every governed setting to <paramref name="profile"/>'s value; returns the notice, which says when a race setting changed too.
    /// </summary>
    string Apply(PathProfile profile)
    {
        if (profile == PathProfile.Custom) return "Pathfinding profile: Custom";

        bool restart = false;
        foreach (var (key, _, _, _) in Presets)
        {
            var value = PresetValue(key, profile);
            if (Equals(Setting(key).Get(), value)) continue;

            restart |= PathfindingSettings.RestartOnly.Contains(key);
            SetQuietly(key, value);
        }

        string notice = "Pathfinding profile: " + profile;
        return restart ? notice + " (race footprints and acceleration change after the game restarts)" : notice;
    }

    /// <summary>
    /// Whether every governed setting has <paramref name="profile"/>'s value.
    /// </summary>
    bool Matches(PathProfile profile) => Presets.All(p => Equals(Setting(p.Key).Get(), PresetValue(p.Key, profile)));

    /// <summary>
    /// Sets a setting without taking its <c>Changed</c> for the player's.
    /// </summary>
    void SetQuietly(string key, object value)
    {
        _applying = true;
        try
        {
            Setting(key).Set(value);
        }
        finally
        {
            _applying = false;
        }
    }

    /// <summary>
    /// The group's setting of property <paramref name="key"/>.
    /// </summary>
    ModSetting Setting(string key) => group.Settings.First(s => s.Key == key);
}
