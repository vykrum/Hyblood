#r "nuget: Hywe.Core, 2026.12.20"
#r "../src/Hyworks.Core/bin/Debug/net11.0/Hyworks.Core.dll"

open System
open System.IO
open Hywe.Core
open Hyworks.Core

let args = fsi.CommandLineArgs
let defaultSyntax =
    "L0(Q=HRCCNW/L=0/W=30/H=30/X=1/E=0/B=0/O=/I=/T=3)(1/12/Foyer)(1.1/12/Living)(1.1.1/18/Dining)(1.1.1.1/15/Kitchen)(1.1.1.1.1/6/Utility)(1.1.1.2/14/Bed-1)(1.1.1.2.1/8/Bath-1)(1.1.1.3/18/Bed-2)(1.1.1.3.1/10/Closet-2)(1.1.1.3.1.1/10/Bath-2)(1.1.1.4/18/Bed-3)(1.1.1.4.1/11/Closet-3)(1.1.1.4.2/10/Bath-3)(1.1.2/12/Staircase)(1.2/12/Study)"

let syntax = if args.Length > 1 && not (String.IsNullOrWhiteSpace(args.[1])) then args.[1] else defaultSyntax
let windowSize = if args.Length > 2 then int args.[2] else 19
let outDir =
    if args.Length > 3 then args.[3]
    else Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "bench", "out", "sweep24", "patches"))

Directory.CreateDirectory(outDir) |> ignore

let sweep = HyweBridge.fromHyweSyntax syntax
printfn "Exporting %d orientations (window=%d) -> %s" sweep.Length windowSize outDir

for sqn, rooms in sweep do
    let name = Hexel.sqnToString sqn
    let patch = PatchExporter.exportSeamPatch name 0 sqn rooms windowSize
    PatchExporter.writePatchRequest (Path.Combine(outDir, $"{name}.json")) patch

printfn "Done: exported %d VR/HR seam patches." sweep.Length
