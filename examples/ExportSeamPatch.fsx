#r "nuget: Hywe.Core, 2026.12.20"
#r "../src/Hyblood.Core/bin/Debug/net11.0/Hyblood.Core.dll"

open System.IO
open Hywe.Core
open Hyblood.Core

let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)"
let sweep = HyweBridge.fromHyweSyntax syntax

let vrSqn, vrRooms =
    sweep |> Array.find (fun (sqn, _) -> PatchExporter.orientationOf sqn = "VR")

let hrSqn, hrRooms =
    sweep |> Array.find (fun (sqn, _) -> PatchExporter.orientationOf sqn = "HR")

let patchesDir = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", "patches"))

let vrPatch = PatchExporter.exportSeamPatch "hywe-vr-seam-05" 0 vrSqn vrRooms 12
let hrPatch = PatchExporter.exportSeamPatch "hywe-hr-seam-06" 0 hrSqn hrRooms 12

PatchExporter.writePatchRequest (Path.Combine(patchesDir, "hywe-vr-seam-05.json")) vrPatch
PatchExporter.writePatchRequest (Path.Combine(patchesDir, "hywe-hr-seam-06.json")) hrPatch

let multiSyntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)(1.3/14/Dining)"
let multiSweep = HyweBridge.fromHyweSyntax multiSyntax
let vrSqn18, vrRooms18 =
    multiSweep |> Array.find (fun (sqn, _) -> PatchExporter.orientationOf sqn = "VR")
let hrSqn18, hrRooms18 =
    multiSweep |> Array.find (fun (sqn, _) -> PatchExporter.orientationOf sqn = "HR")

let vrPatch18 = PatchExporter.exportSeamPatch "hywe-vr-seam18-07" 0 vrSqn18 vrRooms18 18
let hrPatch18 = PatchExporter.exportSeamPatch "hywe-hr-seam18-08" 0 hrSqn18 hrRooms18 18

PatchExporter.writePatchRequest (Path.Combine(patchesDir, "hywe-vr-seam18-07.json")) vrPatch18
PatchExporter.writePatchRequest (Path.Combine(patchesDir, "hywe-hr-seam18-08.json")) hrPatch18

printfn "Exported %s (%s, %d cells, %d border, %d links)"
    vrPatch.patchId vrPatch.orientation vrPatch.cells.Length vrPatch.frozenBorder.Length vrPatch.requiredLinks.Length
printfn "Exported %s (%s, %d cells, %d border, %d links)"
    hrPatch.patchId hrPatch.orientation hrPatch.cells.Length hrPatch.frozenBorder.Length hrPatch.requiredLinks.Length
printfn "Exported %s (%s, %d cells, %d border, %d links)"
    vrPatch18.patchId vrPatch18.orientation vrPatch18.cells.Length vrPatch18.frozenBorder.Length vrPatch18.requiredLinks.Length
printfn "Exported %s (%s, %d cells, %d border, %d links)"
    hrPatch18.patchId hrPatch18.orientation hrPatch18.cells.Length hrPatch18.frozenBorder.Length hrPatch18.requiredLinks.Length
