namespace MeitouPathfinding.Engine;

/// <summary>
/// The game code this version was read and proven on: each target's canonical fingerprint (<see cref="Gate"/>), the readers of the search scratch
/// and the walker fixes' look-ups. Since 2.3.0 a difference turns nothing off: it goes into the log, makes the guards check their answers and
/// hooks new readers. Written by PathfindingLab/Lab220 (check-update.sh --write; do not edit by hand).
/// </summary>
public static class KnownPrints
{
    /// <summary>The MeitouClient version the values were measured on.</summary>
    public const string Version = "0.52.0";

    /// <summary>The guards' targets.</summary>
    public static readonly IReadOnlyDictionary<string, string> Guards = new Dictionary<string, string>
    {
        ["NavQuery+SearchScratch.AddNode(Int64, Int32)"] = "C913BFE23DC69BFF",
        ["NavQuery+SearchScratch.At(Int32)"] = "1BE8727CB4F1FB50",
        ["NavQuery+SearchScratch.HashKey(Int64)"] = "6AEBEF4FB83C6782",
        ["NavQuery+SearchScratch.Reset()"] = "0CC019325CC94400",
        ["NavQuery+SearchScratch.Take(NavRef, Vector3, Single, Single)"] = "6BFBB9852BA748DB",
        ["NavQuery+SearchScratch.TryGetNode(Int64, Int32&)"] = "840F83BD48CC2D1B",
        ["NavQuery+SearchScratch.get_Count()"] = "A39AF0AC1EA8A935",
        ["NavQuery.AddReachedByFailed(HashSet`1)"] = "22B8D0C5CC74309D",
        ["NavQuery.AddZonesOfLastSearch(HashSet`1)"] = "3D695F556FFA7D7E",
        ["NavQuery.Clears(NavRef, NavRef, Vector3, Vector3, Boolean, Boolean, Single)"] = "63145CB256D22F79",
        ["NavQuery.Descends(SearchScratch, Int32, Int32)"] = "6A0A3133EA0EE243",
        ["NavQuery.Expand(CorridorSearch&, Int32, ZoneNavMesh, Int32)"] = "49ECFF0B4E063798",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "7ECDA2308F2812B9",
        ["NavQuery.FindPath(Vector3, Vector3, NavAgent, Func`2, NavRef&)"] = "25EB361D26BAEB2E",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Fits(NavRef, Int32, NavRef, Single)"] = "CE8573BFA52A8075",
        ["NavQuery.IsDoorClosed(ZoneNavMesh, Int32)"] = "62803BE780DAAE95",
        ["NavQuery.LastSearchReached()"] = "55B7332ABAD78C8D",
        ["NavQuery.LastSearchReachedRanges()"] = "465ABFAD519C00C7",
        ["NavQuery.Relax(CorridorSearch&, Int32, ZoneNavMesh, Int32, NavRef, Single)"] = "01BEB4A639F66BC4",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "9769136D04F2F98D",
        ["NavQuery.SqueezeOut(CorridorSearch&)"] = "B82E954863AA2BF1",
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

    /// <summary>The hazard layer's targets.</summary>
    public static readonly IReadOnlyDictionary<string, string> Hazard = new Dictionary<string, string>
    {
        ["NavQuery.Expand(CorridorSearch&, Int32, ZoneNavMesh, Int32)"] = "49ECFF0B4E063798",
        ["NavQuery.Factor(Byte, NavAgent)"] = "41A1B312DB701553",
        ["NavQuery.FindCorridor(NavRef, Vector3, NavRef, Vector3, NavAgent, Boolean, String, Int64)"] = "7ECDA2308F2812B9",
        ["NavQuery.FindPathToward(Vector3, Vector3, NavAgent)"] = "760F3B1F31B873E2",
        ["NavQuery.Relax(CorridorSearch&, Int32, ZoneNavMesh, Int32, NavRef, Single)"] = "01BEB4A639F66BC4",
        ["NavQuery.Search(CorridorSearch&, NavRef, Boolean, Int64)"] = "9769136D04F2F98D",
        ["NavQuery.TravelFactor(NavRef, NavAgent)"] = "E952D0415E870B39",
        ["NavQuery.TryCross(NavRef, NavRef, NavAgent, Vector3, Vector3&, Single&)"] = "DB64DDCDD515319C",
        ["NavmeshWalkability.ContinueRoad(Vector3, Vector3, RoadWaypoint[], Int32, RoadExitProof, NavAgent)"] = "4E6A6B51D875C947",
        ["NavmeshWalkability.Exact(NavQuery, Vector3, Vector3, NavAgent, Boolean)"] = "7F5DC18284D87CD1",
        ["NavmeshWalkability.Exact(NavWorld, Vector3, Vector3, NavAgent)"] = "369C86D349CFC3CB",
        ["NavmeshWalkability.LongRoute(NavWorld, Vector3, Vector3, NavAgent, Boolean, List`1)"] = "F2FA6527D3D7CD2F",
        ["NavmeshWalkability.WalkRoadWaypoints(NavWorld&, Vector3, Vector3, RoadWaypoint[], Int32, NavAgent, Boolean, Boolean, Int32, RoadExitProof)"] = "093523640F290DA6",
        ["PathService.Answer(PathRequest)"] = "93B96EFF809615F6",
    };

    /// <summary>The methods the walker fixes look up (a changed one is only named in the log).</summary>
    public static readonly IReadOnlyDictionary<string, string> Walkers = new Dictionary<string, string>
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
    };

    /// <summary>The game's reader list.</summary>
    public static readonly IReadOnlyList<string> Readers =
    [
        "Meitou.Simulation.Navigation.GateCodeFlood.AddSearched(System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.AddZonesOfLastSearch",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.FindCorridor",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.LastSearchReachedRanges",
        "Meitou.Simulation.Navigation.GateCodeFlood.Search(Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,Meitou.Simulation.Navigation.NavRef,System.Numerics.Vector3,System.Collections.Generic.HashSet`1<Meitou.Data.World.ZoneCoordinate>) -> NavQuery.get_LastSearchExhaustive",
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
}
