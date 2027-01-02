namespace MeitouPathfinding.Engine;

/// <summary>
/// The game code this version was read on: the canonical fingerprint (<see cref="Gate"/>) of each of the hazard layer's targets and of the path
/// fixes' patched methods. A difference turns nothing off (2.3.0): it goes into the log. Written by the tests (MEITOU_PRINTS=1; do not edit by hand).
/// </summary>
public static class KnownPrints
{
    /// <summary>The MeitouClient version the values were measured on.</summary>
    public const string Version = "0.63.0";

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
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, PathResult&, Boolean)"] = "9187339F67263AEF",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "A50B7552B1455CF5",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "0F891A6432E48549",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "2A762E9380740129",
        ["PathService.Answer(PathRequest)"] = "FBF5194D9106DC33",
    };

    /// <summary>The methods the path fixes patch (a changed one is only named in the log).</summary>
    public static readonly IReadOnlyDictionary<string, string> PathFixes = new Dictionary<string, string>
    {
        ["BuildingFootprints.Obstacles"] = "ADCFBFDE4FF7E249",
        ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
        ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
        ["MovementSystem.CornerPassed"] = "385E295BF37420D4",
        ["MovementSystem.Hold"] = "AE5B43BCF095AF75",
        ["MovementSystem.InTheWay"] = "3B54BDAE3A2CE092",
        ["MovementSystem.NotePushOut"] = "7BEB1AFD026742CA",
        ["MovementSystem.OffTheWall"] = "F43BEDF70D011DAA",
        ["MovementSystem.PathSpeed"] = "C73D479E4E39D8B3",
        ["MovementSystem.Place"] = "C55BD12F3FFFC623",
        ["MovementSystem.StepBody"] = "06DF445433E9A77A",
        ["MovementSystem.ThinkFollow"] = "56346568F93033E9",
        ["NavQuery.Portals"] = "9967B7611751FD38",
        ["NavQuery.RunSearch"] = "0D04EA95D1798D63",
        ["NavSystem.UpdatePlayerRoute"] = "32AA169FFBCE2EDF",
        ["NavmeshWalkability.FindPath"] = "30251E08EC2786A5",
        ["NavmeshWalkability.Rough"] = "E90B44F78D47CD33",
        ["NavmeshWalkability.WalkRoadWaypoints"] = "2A762E9380740129",
    };
}
