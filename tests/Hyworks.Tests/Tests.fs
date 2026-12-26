module Tests

open Xunit
open Hywe.Core
open Hyworks.Core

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
