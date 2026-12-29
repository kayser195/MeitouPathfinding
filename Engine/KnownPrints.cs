namespace MeitouPathfinding.Engine;

/// <summary>
/// The game code this version was read on: the canonical fingerprint (<see cref="Gate"/>) of each of the hazard layer's targets and of the walker
/// fixes' look-ups. A difference turns nothing off (2.3.0): it goes into the log. Written by the tests (MEITOU_PRINTS=1; do not edit by hand).
/// </summary>
public static class KnownPrints
{
    /// <summary>The MeitouClient version the values were measured on.</summary>
    public const string Version = "0.56.0";

    /// <summary>The hazard layer's targets.</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Int32, ZoneNavMesh, Int32)"] = "49ECFF0B4E063798",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "71AAAE4BD3BFA9CE",
        ["NavQuery.Relax(CorridorSearch&, Int32, ZoneNavMesh, Int32, NavRef, Single)"] = "BB26DABED819689B",
        ["NavQuery.RelaxPortal(CorridorSearch&, Int32, NavRef, Single, Int32, Byte, Vector3, Vector3, GateSearchCache)"] = "8FA65A1FD63FB2B5",
        ["NavQuery.RunSearch(NavRef, Vector3, NavRef, Vector3, NavAgent, String, Int64, GateSearchCache, SearchScratch&)"] = "808F2F16BF01EFB0",
        ["NavQuery.Search(CorridorSearch&, NavRef, Int64, GateSearchCache)"] = "D26B03C9B4D1EF88",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, Corridor&)"] = "60FD5810DD898C37",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "BEEB478C84878008",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "1FDC233826C047F1",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "777F9F0913FE3322",
        ["PathService.Answer(PathRequest)"] = "93B96EFF809615F6",
    };

    /// <summary>The methods the walker fixes look up (a changed one is only named in the log).</summary>
    public static readonly IReadOnlyDictionary<string, string> Walkers = new Dictionary<string, string>
    {
        ["AiSystem.WalkTo"] = "CA31DB7621DC2CC5",
        ["MovementSystem.ApplyAnswers"] = "1CC6D1C4F5B7AB22",
        ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
        ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
        ["MovementSystem.CanCut"] = "9836B4C828F8E1C4",
        ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
        ["MovementSystem.MoveCharacter"] = "856189C4F2D0A78B",
        ["MovementSystem.NoPathFound"] = "E2A07C1E608C6D47",
        ["MovementSystem.Place"] = "C55BD12F3FFFC623",
        ["MovementSystem.TakePath"] = "6C9E064105669E9F",
        ["MovementSystem.ThinkFollow"] = "E91D22DC64FFCDEE",
        ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
        ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
        ["NavmeshWalkability.Of"] = "2FF065540772B563",
        ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
    };
}
