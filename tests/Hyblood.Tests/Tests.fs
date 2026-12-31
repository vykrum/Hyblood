module Tests

open System.Text.Json
open Xunit
open Hywe.Core
open Hyblood.Core

[<Fact>]
let ``Hywe.Core bridge generates expected room hexels`` () =
    let rooms = HyweBridge.generateSampleRooms Hexel.Sqn.VRCWEE 6 "Entry"
    Assert.Single(rooms) |> ignore
    Assert.Equal(6, rooms.[0].Hxls.Length)

[<Fact>]
let ``Hywe.Core bridge compiles HYWE syntax into 24 orientations`` () =
    let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)"
    let sweep = HyweBridge.fromHyweSyntax syntax
    Assert.Equal(24, sweep.Length)
    for _, coxels in sweep do
        Assert.Equal(2, coxels.Length)
        Assert.Contains(coxels, fun c -> Coxel.prpVlu c.Name = "Living")
        Assert.Contains(coxels, fun c -> Coxel.prpVlu c.Name = "Entry")

[<Fact>]
let ``PatchExporter emits valid v1.0 seam request and gatekeeper rejects tampered response`` () =
    let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)"
    let sqn, rooms = HyweBridge.fromHyweSyntax syntax |> Array.head
    let exported = PatchExporter.exportSeamPatch "contract-01" 0 sqn rooms 12
    Assert.Equal("1.0", exported.schemaVersion)
    Assert.True(exported.cells.Length > 0 && exported.cells.Length <= 12)
    Assert.True(exported.rooms.Length >= 2)

    let json = JsonSerializer.Serialize(exported, PatchExporter.jsonOptions)
    let roundtrip = JsonSerializer.Deserialize<PatchExporter.PatchRequest>(json, PatchExporter.jsonOptions)
    Assert.Equal(exported.patchId, roundtrip.patchId)
    Assert.Equal(exported.cells.Length, roundtrip.cells.Length)

    let unchanged : PatchExporter.PatchResponse = {
        schemaVersion = "1.0"
        patchId = exported.patchId
        engine = "test"
        orientation = exported.orientation
        accepted = false
        reason = "unchanged"
        metricsBefore = { internalBoundaryEdges = 0; tailCells = 0; linksMet = 0; linksTotal = 0; allConnected = true }
        metricsAfter = { internalBoundaryEdges = 0; tailCells = 0; linksMet = 0; linksTotal = 0; allConnected = true }
        cells = exported.cells
    }
    match PatchExporter.applyPatchResponse exported unchanged rooms with
    | Error err -> Assert.Fail($"Gatekeeper rejected unchanged response: {err}")
    | Ok updated -> Assert.Equal(rooms.Length, updated.Length)

    let badSchema = { unchanged with schemaVersion = "9.9" }
    Assert.True(Result.isError (PatchExporter.applyPatchResponse exported badSchema rooms))
