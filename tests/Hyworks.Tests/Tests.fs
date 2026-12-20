module Tests

open Xunit
open Hywe.Core
open Hyworks.Core

[<Fact>]
let ``Hywe.Core bridge generates expected room hexels`` () =
    let rooms = HyweBridge.generateSampleRooms Hexel.Sqn.VRCWEE 6 "Entry"
    Assert.Single(rooms) |> ignore
    Assert.Equal(6, rooms.[0].Hxls.Length)
