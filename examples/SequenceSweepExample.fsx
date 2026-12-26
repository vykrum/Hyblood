#r "nuget: Hywe.Core, 2026.12.20"

open Hywe.Core

let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)"

let sweep : (int * int * int) list list list =
    Zaxel.generateSequenceSweep
        syntax
        "0,0"   // fallback entry coordinate
        [||]    // initial occupied/obstacle hexels
        0       // level elevation to override
        None    // optional outer boundary override
        None    // optional islands override
    |> Array.toList
    |> List.map (fun (_, result) ->
        result.Rooms
        |> Array.toList
        |> List.map (fun c ->
            c.Hxls
            |> Array.toList
            |> List.map Hexel.hxlCrd))

printfn "%A" sweep
