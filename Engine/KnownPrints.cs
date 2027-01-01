namespace MeitouPathfinding.Engine;

/// <summary>
/// The game code this version was read on: the canonical fingerprint (<see cref="Gate"/>) of each of the hazard layer's targets and of the walker
/// fixes' look-ups. A difference turns nothing off (2.3.0): it goes into the log. Written by the tests (MEITOU_PRINTS=1; do not edit by hand).
/// </summary>
public static class KnownPrints
{
    /// <summary>The MeitouClient version the values were measured on.</summary>
    public const string Version = "0.61.0";

    /// <summary>The hazard layer's targets.</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Int32, ZoneNavMesh, Int32)"] = "49ECFF0B4E063798",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "C516A2C3B5434F38",
        ["NavQuery.Relax(CorridorSearch&, Int32, ZoneNavMesh, Int32, NavRef, Single)"] = "3A8BD76C3A6B92B2",
        ["NavQuery.RelaxPortal(CorridorSearch&, Int32, NavRef, Single, Int32, Byte, Vector3, Vector3, GateSearchCache)"] = "14122770C9F8688D",
        ["NavQuery.RunSearch(NavRef, Vector3, NavRef, Vector3, NavAgent, String, Int64, GateSearchCache, SearchScratch&)"] = "0D04EA95D1798D63",
        ["NavQuery.Search(CorridorSearch&, NavRef, Int64, GateSearchCache, Int32)"] = "0BA78303F22CBC6D",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, Corridor&)"] = "D293B65C159D50AD",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "A50B7552B1455CF5",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "0F891A6432E48549",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "2A762E9380740129",
        ["PathService.Answer(PathRequest)"] = "FBF5194D9106DC33",
    };

    /// <summary>The methods the walker fixes look up (a changed one is only named in the log).</summary>
    public static readonly IReadOnlyDictionary<string, string> Walkers = new Dictionary<string, string>
    {
        ["AiSystem.WalkTo"] = "CA31DB7621DC2CC5",
        ["MovementSystem.ApplyAnswers"] = "779ACF0A4D2A44B2",
        ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
        ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
        ["MovementSystem.CanCut"] = "76EF90C6D59B4372",
        ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
        ["MovementSystem.MoveCharacter"] = "856189C4F2D0A78B",
        ["MovementSystem.NoPathFound"] = "E2A07C1E608C6D47",
        ["MovementSystem.Place"] = "C55BD12F3FFFC623",
        ["MovementSystem.TakePath"] = "34793C0E594C1F37",
        ["MovementSystem.ThinkFollow"] = "56346568F93033E9",
        ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
        ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
        ["NavmeshWalkability.Of"] = "2FF065540772B563",
        ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
    };
}
