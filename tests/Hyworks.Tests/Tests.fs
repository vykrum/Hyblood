module Tests

open System.IO
open System.Text.Json
open Xunit
open Hywe.Core
open Hyworks.Core
open Hyworks.Solver.FSharp

[<Fact>]
let ``Hywe.Core bridge generates expected room hexels`` () =
    let rooms = HyweBridge.generateSampleRooms Hexel.Sqn.VRCWEE 6 "Entry"
    Assert.Single(rooms) |> ignore
    Assert.Equal(6, rooms.[0].Hxls.Length)

[<Fact>]
let ``Hywe.Core bridge compiles HYWE syntax into coxels`` () =
    let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)"
    let sweep = HyweBridge.fromHyweSyntax syntax
    Assert.Equal(24, sweep.Length)
    for _, coxels in sweep do
        Assert.Equal(2, coxels.Length)
        Assert.Contains(coxels, fun c -> Coxel.prpVlu c.Name = "Living")
        Assert.Contains(coxels, fun c -> Coxel.prpVlu c.Name = "Entry")

let private loadPatch (name: string) =
    let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let path = Path.Combine(root, "patches", name)
    JsonSerializer.Deserialize<PatchHandoff.PatchRequest>(File.ReadAllText(path), PatchHandoff.jsonOptions)

[<Fact>]
let ``F# PatchHandoff solver improves L0-frontier-01 matching Hyquan contract`` () =
    let req = loadPatch "L0-frontier-01.json"
    let resp = PatchHandoff.optimizePatch req
    Assert.Empty(PatchHandoff.validateContract req resp)
    Assert.True(resp.accepted)
    Assert.Equal(10, resp.metricsBefore.internalBoundaryEdges)
    Assert.Equal(2, resp.metricsBefore.tailCells)
    Assert.Equal(7, resp.metricsAfter.internalBoundaryEdges)
    Assert.Equal(0, resp.metricsAfter.tailCells)
    Assert.True(resp.metricsAfter.allConnected)
    Assert.Equal(2, resp.metricsAfter.linksMet)

[<Fact>]
let ``F# PatchHandoff solver respects frozen cells and border in HR patch`` () =
    let req = loadPatch "L0-hr-compact-02.json"
    let resp = PatchHandoff.optimizePatch req
    Assert.Empty(PatchHandoff.validateContract req resp)
    Assert.Equal("HR", resp.orientation)

[<Fact>]
let ``F# PatchHandoff solver rejects already-optimal patch`` () =
    let req = loadPatch "L0-already-optimal-03.json"
    let resp = PatchHandoff.optimizePatch req
    Assert.Empty(PatchHandoff.validateContract req resp)
    Assert.False(resp.accepted)
    Assert.Equal(resp.metricsBefore, resp.metricsAfter)

[<Fact>]
let ``Hywe.Core exporter round-trips through F# solver and gatekeeper`` () =
    let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)"
    let sqn, rooms = HyweBridge.fromHyweSyntax syntax |> Array.head
    let exported = PatchExporter.exportSeamPatch "roundtrip-01" 0 sqn rooms 12
    Assert.Equal("1.0", exported.schemaVersion)
    Assert.True(exported.cells.Length > 0 && exported.cells.Length <= 12)
    Assert.True(exported.rooms.Length >= 2)

    let reqJson = JsonSerializer.Serialize(exported, PatchExporter.jsonOptions)
    let solverReq = JsonSerializer.Deserialize<PatchHandoff.PatchRequest>(reqJson, PatchHandoff.jsonOptions)
    let solverResp = PatchHandoff.optimizePatch solverReq
    Assert.Empty(PatchHandoff.validateContract solverReq solverResp)

    let respJson = JsonSerializer.Serialize(solverResp, PatchHandoff.jsonOptions)
    let gateResp = JsonSerializer.Deserialize<PatchExporter.PatchResponse>(respJson, PatchExporter.jsonOptions)
    match PatchExporter.applyPatchResponse exported gateResp rooms with
    | Error err -> Assert.Fail($"Gatekeeper unexpectedly failed: {err}")
    | Ok updated ->
        let totalBefore = rooms |> Array.sumBy (fun c -> c.Hxls.Length)
        let totalAfter = updated |> Array.sumBy (fun c -> c.Hxls.Length)
        Assert.Equal(totalBefore, totalAfter)

[<Fact>]
let ``F# SA strategy repairs disconnected HR patch while preserving contract`` () =
    let req = loadPatch "L0-hr-compact-02.json"
    let resp = PatchHandoff.optimizePatchWithStrategy "sa" 42 req
    Assert.Empty(PatchHandoff.validateContract req resp)
    Assert.True(resp.accepted)
    Assert.True(resp.metricsAfter.allConnected)
    Assert.True(resp.metricsAfter.internalBoundaryEdges < resp.metricsBefore.internalBoundaryEdges)
