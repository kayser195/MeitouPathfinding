namespace MeitouPathfinding.Engine;

/// <summary>
/// The version gate's known values (2.1.1), measured on every installed MeitouClient version by PathfindingLab Lab211 "prints" and written
/// by results/stage-211-scripts/knownprints.py (do not edit by hand): each set's targets' canonical fingerprints (<see cref="Gate"/>), the
/// same on every version the set names; the game's reader list per line of versions; the walker fixes' look-ups per line of versions.
/// </summary>
public static class KnownPrints
{
    /// <summary>The fingerprints of the set for 0.33.0-0.37.0 (the same on 0.33.0, 0.34.0, 0.35.0, 0.37.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> GuardsBefore038 = new Dictionary<string, string>
    {
        ["NavQuery.AddReachedByFailed(HashSet`1)"] = "4F51A46A27257F83",
        ["NavQuery.AddZonesOfLastSearch(HashSet`1)"] = "A704C015C454AD8F",
        ["NavQuery.Clears(NavRef, NavRef, Vector3, Vector3, Boolean, Boolean, Single)"] = "63145CB256D22F79",
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "386624FA404C6F43",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "B48DAAFDCA7CF007",
        ["NavQuery.FindPath(Vector3, Vector3, NavAgent, Func`2, NavRef&)"] = "04F0E9227933BC5A",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Fits(NavRef, Int32, NavRef, Single)"] = "CE8573BFA52A8075",
        ["NavQuery.IsDoorClosed(ZoneNavMesh, Int32)"] = "62803BE780DAAE95",
        ["NavQuery.LastSearchReached()"] = "117A0D91243AD36F",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.SqueezeOut(CorridorSearch&)"] = "769518D5587EBD1A",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "9CE7928E86AE62E9",
        ["NavmeshWalkability.FindPath(Vector3, Vector3, NavAgent)"] = "28052058EBEC9DA1",
        ["NavmeshWalkability.NextStart(NavQuery, Vector3, Vector3, NavAgent, NavRef)"] = "550A395695ADAE31",
        ["NavmeshWalkability.Remembered(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32)"] = "1E702141FC639D65",
    };

    /// <summary>The fingerprints of the set for 0.38.1, 0.40.0 (the same on 0.38.1, 0.40.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> Guards038 = new Dictionary<string, string>
    {
        ["NavQuery.AddReachedByFailed(HashSet`1)"] = "4F51A46A27257F83",
        ["NavQuery.AddZonesOfLastSearch(HashSet`1)"] = "A704C015C454AD8F",
        ["NavQuery.Clears(NavRef, NavRef, Vector3, Vector3, Boolean, Boolean, Single)"] = "63145CB256D22F79",
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "386624FA404C6F43",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "B48DAAFDCA7CF007",
        ["NavQuery.FindPath(Vector3, Vector3, NavAgent, Func`2, NavRef&)"] = "25EB361D26BAEB2E",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Fits(NavRef, Int32, NavRef, Single)"] = "CE8573BFA52A8075",
        ["NavQuery.IsDoorClosed(ZoneNavMesh, Int32)"] = "62803BE780DAAE95",
        ["NavQuery.LastSearchReached()"] = "117A0D91243AD36F",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.SqueezeOut(CorridorSearch&)"] = "769518D5587EBD1A",
        ["NavQuery.TryCanReach(Vector3, Vector3, NavAgent, Func`2)"] = "C9FCD28FA7169C5F",
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, Corridor&)"] = "EDE762117BBB345B",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.FindPath(Vector3, Vector3, NavAgent, List`1)"] = "DF7C7E67418FE5D0",
        ["NavmeshWalkability.NextStart(NavQuery, Vector3, Vector3, NavAgent, NavRef)"] = "550A395695ADAE31",
        ["NavmeshWalkability.Remembered(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32)"] = "1E702141FC639D65",
        ["NavmeshWalkability.UnreachableOrSnap(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32, PathResult, List`1, RoadWaypoint[], Int32, List`1, RoadExitProof)"] = "7A3FDE3A586E9731",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
    };

    /// <summary>The fingerprints of the set for 0.41.0, 0.42.0 (the same on 0.41.0, 0.42.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> Guards041 = new Dictionary<string, string>
    {
        ["GateCodeFlood.AddSearched(HashSet`1)"] = "4472BA417263E12F",
        ["GateCodeFlood.Search(Vector3, Vector3, HashSet`1)"] = "7C1F1A3196F83C1A",
        ["NavQuery.AddReachedByFailed(HashSet`1)"] = "DF039704B47511C2",
        ["NavQuery.AddZonesOfLastSearch(HashSet`1)"] = "A704C015C454AD8F",
        ["NavQuery.Clears(NavRef, NavRef, Vector3, Vector3, Boolean, Boolean, Single)"] = "63145CB256D22F79",
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "386624FA404C6F43",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "1780767AA4CC37CB",
        ["NavQuery.FindPath(Vector3, Vector3, NavAgent, Func`2, NavRef&)"] = "25EB361D26BAEB2E",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Fits(NavRef, Int32, NavRef, Single)"] = "CE8573BFA52A8075",
        ["NavQuery.IsDoorClosed(ZoneNavMesh, Int32)"] = "62803BE780DAAE95",
        ["NavQuery.LastSearchReached()"] = "117A0D91243AD36F",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.SqueezeOut(CorridorSearch&)"] = "769518D5587EBD1A",
        ["NavQuery.TryCanReach(Vector3, Vector3, NavAgent, Func`2)"] = "C9FCD28FA7169C5F",
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, Corridor&)"] = "136CEC98D10BCE33",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.FindPath(Vector3, Vector3, NavAgent, List`1)"] = "DF7C7E67418FE5D0",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "C15EE345108B4611",
        ["NavmeshWalkability.NextStart(NavQuery, Vector3, Vector3, NavAgent, NavRef)"] = "550A395695ADAE31",
        ["NavmeshWalkability.Remembered(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32)"] = "D1C1495B56ACF766",
        ["NavmeshWalkability.TryPartialRoadStep(NavWorld&, NavQuery&, List`1, Vector3, Vector3, Single, NavAgent, Boolean, Vector3, Boolean&)"] = "D23CF3AA4762B5F6",
        ["NavmeshWalkability.UnreachableOrSnap(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32, PathResult, List`1, RoadWaypoint[], Int32, List`1, RoadExitProof)"] = "7A3FDE3A586E9731",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
    };

    /// <summary>The fingerprints of the set for 0.45.0 (the same on 0.45.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> Guards045 = new Dictionary<string, string>
    {
        ["GateCodeFlood.AddSearched(HashSet`1)"] = "4472BA417263E12F",
        ["GateCodeFlood.Search(Vector3, Vector3, HashSet`1)"] = "7C1F1A3196F83C1A",
        ["NavQuery.AddReachedByFailed(HashSet`1)"] = "DF039704B47511C2",
        ["NavQuery.AddZonesOfLastSearch(HashSet`1)"] = "A704C015C454AD8F",
        ["NavQuery.Clears(NavRef, NavRef, Vector3, Vector3, Boolean, Boolean, Single)"] = "63145CB256D22F79",
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "5BF8FB82C1930BAB",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "1780767AA4CC37CB",
        ["NavQuery.FindPath(Vector3, Vector3, NavAgent, Func`2, NavRef&)"] = "25EB361D26BAEB2E",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Fits(NavRef, Int32, NavRef, Single)"] = "CE8573BFA52A8075",
        ["NavQuery.IsDoorClosed(ZoneNavMesh, Int32)"] = "62803BE780DAAE95",
        ["NavQuery.LastSearchReached()"] = "271A5020DBCBBCFB",
        ["NavQuery.LastSearchReachedRanges()"] = "5D643F6B2BF0B2C9",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.SqueezeOut(CorridorSearch&)"] = "769518D5587EBD1A",
        ["NavQuery.TryCanReach(Vector3, Vector3, NavAgent, Func`2)"] = "C9FCD28FA7169C5F",
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, Corridor&)"] = "136CEC98D10BCE33",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.FindPath(Vector3, Vector3, NavAgent, List`1)"] = "DF7C7E67418FE5D0",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "C15EE345108B4611",
        ["NavmeshWalkability.NextStart(NavQuery, Vector3, Vector3, NavAgent, NavRef)"] = "550A395695ADAE31",
        ["NavmeshWalkability.Remembered(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32)"] = "01DC9E6860FF569F",
        ["NavmeshWalkability.TryPartialRoadStep(NavWorld&, NavQuery&, List`1, Vector3, Vector3, Single, NavAgent, Boolean, Vector3, Boolean&)"] = "D23CF3AA4762B5F6",
        ["NavmeshWalkability.UnreachableOrSnap(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32, PathResult, List`1, RoadWaypoint[], Int32, List`1, RoadExitProof)"] = "2BD2BD6AE0910852",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["ZoneNavMesh+LocalEdges.Next(Int32&, Int32&)"] = "F31C5A3DA56F3CBB",
        ["ZoneNavMesh.EdgesOf(Int32)"] = "0211B179D2E83FF4",
    };

    /// <summary>The fingerprints of the set for 0.46.1, 0.46.2, 0.47.1 (the same on 0.46.1, 0.46.2, 0.47.1).</summary>
    public static readonly IReadOnlyDictionary<string, string> Guards046 = new Dictionary<string, string>
    {
        ["GateCodeFlood.AddSearched(HashSet`1)"] = "4472BA417263E12F",
        ["GateCodeFlood.Search(Vector3, Vector3, HashSet`1)"] = "7C1F1A3196F83C1A",
        ["NavQuery.AddReachedByFailed(HashSet`1)"] = "DF039704B47511C2",
        ["NavQuery.AddZonesOfLastSearch(HashSet`1)"] = "A704C015C454AD8F",
        ["NavQuery.Clears(NavRef, NavRef, Vector3, Vector3, Boolean, Boolean, Single)"] = "63145CB256D22F79",
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "5BF8FB82C1930BAB",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "1780767AA4CC37CB",
        ["NavQuery.FindPath(Vector3, Vector3, NavAgent, Func`2, NavRef&)"] = "25EB361D26BAEB2E",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Fits(NavRef, Int32, NavRef, Single)"] = "CE8573BFA52A8075",
        ["NavQuery.IsDoorClosed(ZoneNavMesh, Int32)"] = "62803BE780DAAE95",
        ["NavQuery.LastSearchReached()"] = "271A5020DBCBBCFB",
        ["NavQuery.LastSearchReachedRanges()"] = "5D643F6B2BF0B2C9",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.SqueezeOut(CorridorSearch&)"] = "769518D5587EBD1A",
        ["NavQuery.TryCanReach(Vector3, Vector3, NavAgent, Func`2)"] = "C9FCD28FA7169C5F",
        ["NavQuery.TryFindCorridor(Vector3, Vector3, NavAgent, Func`2, NavRef&, Corridor&)"] = "136CEC98D10BCE33",
        ["NavQuery.get_LastSearchExhaustive()"] = "1D0E0B062719332D",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.FindPath(Vector3, Vector3, NavAgent, List`1)"] = "DF7C7E67418FE5D0",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "F2FA6527D3D7CD2F",
        ["NavmeshWalkability.NextStart(NavQuery, Vector3, Vector3, NavAgent, NavRef)"] = "550A395695ADAE31",
        ["NavmeshWalkability.Remembered(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32)"] = "01DC9E6860FF569F",
        ["NavmeshWalkability.TryPartialRoadStep(NavWorld&, NavQuery&, List`1, Vector3, Vector3, Single, NavAgent, Boolean, Vector3, Boolean&)"] = "517A658FB8BB78FB",
        ["NavmeshWalkability.UnreachableOrSnap(NavWorld, Vector3, Vector3, NavAgent, Nullable`1, Int32, PathResult, List`1, RoadWaypoint[], Int32, List`1, RoadExitProof)"] = "2BD2BD6AE0910852",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["ZoneNavMesh+LocalEdges.Next(Int32&, Int32&)"] = "F31C5A3DA56F3CBB",
        ["ZoneNavMesh.EdgesOf(Int32)"] = "0211B179D2E83FF4",
    };

    /// <summary>The fingerprints of the set for 0.33.0-0.37.0 (the same on 0.33.0, 0.34.0, 0.35.0, 0.37.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> HazardBefore038 = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "386624FA404C6F43",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "B48DAAFDCA7CF007",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "9CE7928E86AE62E9",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean)"] = "F4A4007E67E9B155",
        ["PathService.Answer(PathRequest)"] = "A83409BCEDD48CA2",
    };

    /// <summary>The fingerprints of the set for 0.38.1, 0.40.0 (the same on 0.38.1, 0.40.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard038 = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "386624FA404C6F43",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "B48DAAFDCA7CF007",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "369C86D349CFC3CB",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "C15EE345108B4611",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["PathService.Answer(PathRequest)"] = "419CA8CC005403BD",
    };

    /// <summary>The fingerprints of the set for 0.41.0, 0.42.0 (the same on 0.41.0, 0.42.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard041 = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "386624FA404C6F43",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "1780767AA4CC37CB",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "369C86D349CFC3CB",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "C15EE345108B4611",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["PathService.Answer(PathRequest)"] = "419CA8CC005403BD",
    };

    /// <summary>The fingerprints of the set for 0.45.0 (the same on 0.45.0).</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard045 = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "5BF8FB82C1930BAB",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "1780767AA4CC37CB",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "369C86D349CFC3CB",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "C15EE345108B4611",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["PathService.Answer(PathRequest)"] = "419CA8CC005403BD",
    };

    /// <summary>The fingerprints of the set for 0.46.1, 0.46.2, 0.47.1 (the same on 0.46.1, 0.46.2, 0.47.1).</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard046 = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Node, ZoneNavMesh, Int32)"] = "5BF8FB82C1930BAB",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "1780767AA4CC37CB",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Relax(CorridorSearch&, Node, ZoneNavMesh, Int32, NavRef, Single)"] = "0291EBF3EAD24D8F",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "0E0FF0DA9F284707",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "369C86D349CFC3CB",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "F2FA6527D3D7CD2F",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["PathService.Answer(PathRequest)"] = "93B96EFF809615F6",
    };

    /// <summary>The reader list on 0.33.0-0.37.0.</summary>
    public static readonly IReadOnlyList<string> ReadersBefore038 =
    [
        "Meitou.Simulation.Navigation.GateCodeFlood.AddSearched(System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.AddZonesOfLastSearch",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(System.Numerics.Vector3,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.AddReachedByFailed(System.Collections.Generic.HashSet`1<System.Int64>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.AddZonesOfLastSearch(System.Collections.Generic.HashSet`1<System.Int32>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery.Search",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindPathToward(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.LastSearchReached() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.Propose(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Int64) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavmeshWalkability..ctor(System.Func`3<System.Single,System.Single,System.Single>,Meitou.Simulation.IWalkability,System.Func`1<System.Func`3<System.Single,System.Single,System.Single>>,System.Func`1<System.Collections.Generic.IReadOnlyList`1<System.Numerics.Vector2[]>>) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Exact(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.LastSearchReached",
        "Meitou.Simulation.Navigation.NavmeshWalkability.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavmeshWalkability.Remember",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.AddReachedByFailed",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remember(System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>,Meitou.Simulation.Navigation.NavmeshWalkability+Unreachable) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.SetWorld(Meitou.Simulation.Navigation.NavWorld) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Toward(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPathToward",
    ];

    /// <summary>The reader list on 0.38.1, 0.40.0.</summary>
    public static readonly IReadOnlyList<string> Readers038 =
    [
        "Meitou.Simulation.Navigation.GateCodeFlood.AddSearched(System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.AddZonesOfLastSearch",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(System.Numerics.Vector3,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.AddReachedByFailed(System.Collections.Generic.HashSet`1<System.Int64>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.AddZonesOfLastSearch(System.Collections.Generic.HashSet`1<System.Int32>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery.Search",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&) -> NavQuery.TryFindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindPathToward(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.LastSearchReached() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.Propose(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Int64) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryCanReach(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>) -> NavQuery.TryFindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryFindCorridor(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&,Meitou.Simulation.Navigation.NavQuery+Corridor&) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryFindCorridor(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&,Meitou.Simulation.Navigation.NavQuery+Corridor&) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavmeshWalkability..ctor(System.Func`3<System.Single,System.Single,System.Single>,Meitou.Simulation.IWalkability,System.Func`1<System.Func`3<System.Single,System.Single,System.Single>>,System.Func`1<System.Collections.Generic.IReadOnlyList`1<System.Numerics.Vector2[]>>) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Exact(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.AddReachedByFailed",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remember(System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>,Meitou.Simulation.Navigation.NavmeshWalkability+Unreachable) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.SetWorld(Meitou.Simulation.Navigation.NavWorld) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Toward(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPathToward",
        "Meitou.Simulation.Navigation.NavmeshWalkability.UnreachableOrSnap(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32,Meitou.Simulation.PathResult,System.Collections.Generic.List`1<System.Numerics.Vector3>,Meitou.Simulation.RoadWaypoint[],System.Int32,System.Collections.Generic.List`1<System.Int32>,Meitou.Simulation.RoadExitProof) -> NavQuery.LastSearchReached",
        "Meitou.Simulation.Navigation.NavmeshWalkability.UnreachableOrSnap(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32,Meitou.Simulation.PathResult,System.Collections.Generic.List`1<System.Numerics.Vector3>,Meitou.Simulation.RoadWaypoint[],System.Int32,System.Collections.Generic.List`1<System.Int32>,Meitou.Simulation.RoadExitProof) -> NavmeshWalkability.Remember",
    ];

    /// <summary>The reader list on 0.45.0.</summary>
    public static readonly IReadOnlyList<string> Readers045 =
    [
        "Meitou.Simulation.Navigation.GateCodeFlood.AddSearched(System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.AddZonesOfLastSearch",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(System.Numerics.Vector3,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.AddReachedByFailed(System.Collections.Generic.HashSet`1<System.Int64>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.AddZonesOfLastSearch(System.Collections.Generic.HashSet`1<System.Int32>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery.Search",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&) -> NavQuery.TryFindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindPathToward(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.LastSearchReached() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.LastSearchReachedRanges() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.Propose(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Int64) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryCanReach(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>) -> NavQuery.TryFindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryFindCorridor(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&,Meitou.Simulation.Navigation.NavQuery+Corridor&) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryFindCorridor(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&,Meitou.Simulation.Navigation.NavQuery+Corridor&) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavmeshWalkability..ctor(System.Func`3<System.Single,System.Single,System.Single>,Meitou.Simulation.IWalkability,System.Func`1<System.Func`3<System.Single,System.Single,System.Single>>,System.Func`1<System.Collections.Generic.IReadOnlyList`1<System.Numerics.Vector2[]>>) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Exact(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.AddReachedByFailed",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remember(System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>,Meitou.Simulation.Navigation.NavmeshWalkability+Unreachable) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.SetWorld(Meitou.Simulation.Navigation.NavWorld) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Toward(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPathToward",
        "Meitou.Simulation.Navigation.NavmeshWalkability.UnreachableOrSnap(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32,Meitou.Simulation.PathResult,System.Collections.Generic.List`1<System.Numerics.Vector3>,Meitou.Simulation.RoadWaypoint[],System.Int32,System.Collections.Generic.List`1<System.Int32>,Meitou.Simulation.RoadExitProof) -> NavQuery.LastSearchReachedRanges",
        "Meitou.Simulation.Navigation.NavmeshWalkability.UnreachableOrSnap(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32,Meitou.Simulation.PathResult,System.Collections.Generic.List`1<System.Numerics.Vector3>,Meitou.Simulation.RoadWaypoint[],System.Int32,System.Collections.Generic.List`1<System.Int32>,Meitou.Simulation.RoadExitProof) -> NavmeshWalkability.Remember",
    ];

    /// <summary>The reader list on 0.46.1, 0.46.2, 0.47.1.</summary>
    public static readonly IReadOnlyList<string> Readers046 =
    [
        "Meitou.Simulation.Navigation.GateCodeFlood.AddSearched(System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.AddZonesOfLastSearch",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(System.Numerics.Vector3,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.AddReachedByFailed(System.Collections.Generic.HashSet`1<System.Int64>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.AddZonesOfLastSearch(System.Collections.Generic.HashSet`1<System.Int32>) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery.Search",
        "Meitou.Simulation.Navigation.NavQuery.FindCorridor(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.String,System.Int64) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavQuery.FindPath(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&) -> NavQuery.TryFindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.FindPathToward(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.LastSearchReached() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.LastSearchReachedRanges() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.Propose(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Int64) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryCanReach(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>) -> NavQuery.TryFindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryFindCorridor(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&,Meitou.Simulation.Navigation.NavQuery+Corridor&) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.NavQuery.TryFindCorridor(System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Func`2<Meitou.Simulation.Navigation.NavRef,System.Boolean>,Meitou.Simulation.Navigation.NavRef&,Meitou.Simulation.Navigation.NavQuery+Corridor&) -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavQuery.get_LastSearchExhaustive() -> NavQuery::s_searchScratch",
        "Meitou.Simulation.Navigation.NavmeshWalkability..ctor(System.Func`3<System.Single,System.Single,System.Single>,Meitou.Simulation.IWalkability,System.Func`1<System.Func`3<System.Single,System.Single,System.Single>>,System.Func`1<System.Collections.Generic.IReadOnlyList`1<System.Numerics.Vector2[]>>) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Exact(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.LongRoute(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.Collections.Generic.List`1<System.ValueTuple`2<System.Numerics.Vector2,System.Single>>) -> NavQuery.LastSearchReachedRanges",
        "Meitou.Simulation.Navigation.NavmeshWalkability.LongRoute(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.Collections.Generic.List`1<System.ValueTuple`2<System.Numerics.Vector2,System.Single>>) -> NavQuery.get_LastSearchExhaustive",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.AddReachedByFailed",
        "Meitou.Simulation.Navigation.NavmeshWalkability.NextStart(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,Meitou.Simulation.Navigation.NavRef) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remember(System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>,Meitou.Simulation.Navigation.NavmeshWalkability+Unreachable) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavQuery.FindPath",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Remembered(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.SetWorld(Meitou.Simulation.Navigation.NavWorld) -> NavmeshWalkability::_unreachable",
        "Meitou.Simulation.Navigation.NavmeshWalkability.Toward(Meitou.Simulation.Navigation.NavQuery,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent) -> NavQuery.FindPathToward",
        "Meitou.Simulation.Navigation.NavmeshWalkability.TryPartialRoadStep(Meitou.Simulation.Navigation.NavWorld&,Meitou.Simulation.Navigation.NavQuery&,System.Collections.Generic.List`1<System.Numerics.Vector3>,System.Numerics.Vector3,System.Numerics.Vector3,System.Single,Meitou.Simulation.Navigation.NavAgent,System.Boolean,System.Numerics.Vector3,System.Boolean&) -> NavQuery.get_LastSearchExhaustive",
        "Meitou.Simulation.Navigation.NavmeshWalkability.UnreachableOrSnap(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32,Meitou.Simulation.PathResult,System.Collections.Generic.List`1<System.Numerics.Vector3>,Meitou.Simulation.RoadWaypoint[],System.Int32,System.Collections.Generic.List`1<System.Int32>,Meitou.Simulation.RoadExitProof) -> NavQuery.LastSearchReachedRanges",
        "Meitou.Simulation.Navigation.NavmeshWalkability.UnreachableOrSnap(Meitou.Simulation.Navigation.NavWorld,System.Numerics.Vector3,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavAgent,System.Nullable`1<System.ValueTuple`3<Meitou.Simulation.Navigation.NavRef,System.Single,System.Boolean>>,System.Int32,Meitou.Simulation.PathResult,System.Collections.Generic.List`1<System.Numerics.Vector3>,Meitou.Simulation.RoadWaypoint[],System.Int32,System.Collections.Generic.List`1<System.Int32>,Meitou.Simulation.RoadExitProof) -> NavmeshWalkability.Remember",
    ];

    /// <summary>The walker fixes' look-ups on each line of versions with the same code in all of them.</summary>
    public static readonly (string Versions, IReadOnlyDictionary<string, string> Prints)[] Walkers =
    [
        ("0.33.0 to 0.37.0", new Dictionary<string, string>
        {
            ["AiSystem.WalkTo"] = "8B244A6E503DC5C4",
            ["MovementSystem.ApplyAnswers"] = "809CA0C58B8D792C",
            ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
            ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
            ["MovementSystem.CanCut"] = "9836B4C828F8E1C4",
            ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
            ["MovementSystem.MoveCharacter"] = "5FD730F1DD30B1A9",
            ["MovementSystem.NoPathFound"] = "5A5B7A2F3E2F1977",
            ["MovementSystem.Place"] = "92CB15ECF08C1A41",
            ["MovementSystem.TakePath"] = "BD9A440896FE4837",
            ["MovementSystem.ThinkFollow"] = "E91D22DC64FFCDEE",
            ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
            ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
            ["NavmeshWalkability.Of"] = "2FF065540772B563",
            ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
        }),
        ("0.38.1 to 0.40.0", new Dictionary<string, string>
        {
            ["AiSystem.WalkTo"] = "8B244A6E503DC5C4",
            ["MovementSystem.ApplyAnswers"] = "F114B02125C06ED6",
            ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
            ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
            ["MovementSystem.CanCut"] = "9836B4C828F8E1C4",
            ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
            ["MovementSystem.MoveCharacter"] = "5FD730F1DD30B1A9",
            ["MovementSystem.NoPathFound"] = "1F0044C29024225F",
            ["MovementSystem.Place"] = "92CB15ECF08C1A41",
            ["MovementSystem.TakePath"] = "3C4BE93B9A4B1F6E",
            ["MovementSystem.ThinkFollow"] = "E91D22DC64FFCDEE",
            ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
            ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
            ["NavmeshWalkability.Of"] = "2FF065540772B563",
            ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
        }),
        ("0.41.0 to 0.42.0", new Dictionary<string, string>
        {
            ["AiSystem.WalkTo"] = "8B244A6E503DC5C4",
            ["MovementSystem.ApplyAnswers"] = "42174ECE89630BF6",
            ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
            ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
            ["MovementSystem.CanCut"] = "9836B4C828F8E1C4",
            ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
            ["MovementSystem.MoveCharacter"] = "5FD730F1DD30B1A9",
            ["MovementSystem.NoPathFound"] = "8FC096EA52F2E83B",
            ["MovementSystem.Place"] = "92CB15ECF08C1A41",
            ["MovementSystem.TakePath"] = "32C4070D3B95BA93",
            ["MovementSystem.ThinkFollow"] = "E91D22DC64FFCDEE",
            ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
            ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
            ["NavmeshWalkability.Of"] = "2FF065540772B563",
            ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
        }),
        ("0.45.0", new Dictionary<string, string>
        {
            ["AiSystem.WalkTo"] = "8B244A6E503DC5C4",
            ["MovementSystem.ApplyAnswers"] = "42174ECE89630BF6",
            ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
            ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
            ["MovementSystem.CanCut"] = "9836B4C828F8E1C4",
            ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
            ["MovementSystem.MoveCharacter"] = "CE18A68C30BFF14C",
            ["MovementSystem.NoPathFound"] = "8FC096EA52F2E83B",
            ["MovementSystem.Place"] = "77CDF6D32322EF91",
            ["MovementSystem.TakePath"] = "32C4070D3B95BA93",
            ["MovementSystem.ThinkFollow"] = "E91D22DC64FFCDEE",
            ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
            ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
            ["NavmeshWalkability.Of"] = "2FF065540772B563",
            ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
        }),
        ("0.46.1 to 0.47.1", new Dictionary<string, string>
        {
            ["AiSystem.WalkTo"] = "8B244A6E503DC5C4",
            ["MovementSystem.ApplyAnswers"] = "42174ECE89630BF6",
            ["MovementSystem.AskFollowPath"] = "FABC5987DDC66D69",
            ["MovementSystem.AsksAgainBlocked"] = "263027A5897EAA60",
            ["MovementSystem.CanCut"] = "9836B4C828F8E1C4",
            ["MovementSystem.Followed"] = "2CB7D227B2FE131C",
            ["MovementSystem.MoveCharacter"] = "F012A34BFF0CA1B9",
            ["MovementSystem.NoPathFound"] = "8FC096EA52F2E83B",
            ["MovementSystem.Place"] = "77CDF6D32322EF91",
            ["MovementSystem.TakePath"] = "7D7109D1ADC450E1",
            ["MovementSystem.ThinkFollow"] = "E91D22DC64FFCDEE",
            ["NavmeshWalkability.AddWalls"] = "EA3F229EDC06C552",
            ["NavmeshWalkability.ClosedDoor"] = "AC86CA419048C0CC",
            ["NavmeshWalkability.Of"] = "2FF065540772B563",
            ["NavmeshWalkability.Slide"] = "2839C232C73477BC",
        }),
    ];
}
