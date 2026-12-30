# Hyworks

Zero-coupling solver lab and benchmark workspace connecting [Hywe.Core](https://www.nuget.org/packages/Hywe.Core) layouts to interchangeable patch optimizers via **Hyquan's `PatchHandoff` v1.0 JSON contract** (no `<ProjectReference>` to `Hyquan`).

```text
Hywe.Core layout ──► PatchExporter ──► PatchRequest (v1.0 JSON) ──► solver (F# / F#-SA / Blood / Hyquan)
                                                                                  │
Full layout (updated) ◄── applyPatchResponse (Step 3 gatekeeper) ◄── PatchResponse (v1.0 JSON)
```

## Repository Layout

- `src/Hyworks.Core/` — `HyweBridge` adapter plus `PatchExporter` (`exportPatch`, `exportSeamPatch`, `writePatchRequest`, and the Step 3 `applyPatchResponse` gatekeeper).
- `solvers/fsharp/` — Standalone F# `net11.0` CLI (`Hyworks.Solver.FSharp`) implementing `greedy` (exact-area frontier swap, default) and `sa` (simulated annealing, `--strategy sa --seed 42`) plus `validateContract`.
- `solvers/blood/` — Full Blood `0.0.28` CLI (`patch_handoff.blood`, `package.blood`) implementing the same `PatchHandoff` v1.0 contract via `std.json` and `std.sys.Fs` (runs via WSL Ubuntu or native Blood).
- `patches/` — 8 `PatchRequest` v1.0 JSON fixtures (`VR` and `HR`, frozen cells/borders, already-optimal rejection case, and 4 real seam patches exported from `Hywe.Core`).
- `bench/` — PowerShell benchmark harness (`run-bench.ps1`) building and running all available solvers (`fsharp`, `fsharp-sa`, `blood`, and optional `hyquan`), validating responses, and saving `bench/results.json`.
- `examples/` — `SequenceSweepExample.fsx` and `ExportSeamPatch.fsx`.
- `tests/Hyworks.Tests/` — Unit and end-to-end round-trip tests covering `Hywe.Core`, `PatchExporter`, and `Hyworks.Solver.FSharp` (`greedy` and `sa`).

## Build & Test

```powershell
dotnet test
```

To build against a sibling local `Hywe` checkout instead of the NuGet package:

```powershell
dotnet test -p:UseLocalHyweCore=true
```

## Export Real Seam Patches from `Hywe.Core`

```powershell
dotnet build
dotnet fsi examples/ExportSeamPatch.fsx
```

## Running the Solvers

**F# (`greedy` or `sa`):**

```powershell
dotnet run --project solvers/fsharp/Hyworks.Solver.FSharp.fsproj -- --patch-in patches/L0-frontier-01.json --patch-out bench/out/fsharp/L0-frontier-01.response.json
dotnet run --project solvers/fsharp/Hyworks.Solver.FSharp.fsproj -- --patch-in patches/L0-hr-compact-02.json --patch-out bench/out/fsharp-sa/L0-hr-compact-02.response.json --strategy sa --seed 42
```

**Blood `0.0.28` (WSL Ubuntu):**

```powershell
wsl -d Ubuntu bash -c "cd /mnt/c/Users/vykru/source/repos/Hyworks && /home/vykrum/.blood/bin/blood run solvers/blood/patch_handoff.blood -- --patch-in patches/L0-frontier-01.json --patch-out bench/out/blood/L0-frontier-01.response.json"
```

## Benchmark

```powershell
# Run F# (greedy + SA) and Blood (auto-detected via WSL or PATH)
powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1

# Also cross-check parity against a sibling Hyquan.Cli checkout
powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1 -IncludeHyquan
```

Latest 4-way results (from `bench/results.json`):
- `fsharp`, `hyquan`, and `blood` achieve **exact parity** on all 8 fixtures (including `VR`/`HR` acceptance, already-optimal rejection, and frozen cell/border handling).
- `fsharp-sa` matches on all 7 connected/optimal fixtures and additionally repairs the disconnected `L0-hr-compact-02` patch (`boundary 16->10`, `tails 5->3`, `connected: true`).

## Example Usage (`HyweBridge`)

```fsharp
open Hywe.Core
open Hyworks.Core

let syntax = "L0(Q=VRCWEE/W=30/H=20)(1/20/Living)(1.1/10/Entry)(1.2/12/Kitchen)"
let sweep = HyweBridge.fromHyweSyntax syntax

for sqn, coxels in sweep do
    let summary =
        coxels
        |> Array.map (fun c -> sprintf "%s (%d hexels)" (Coxel.prpVlu c.Name) c.Hxls.Length)
        |> String.concat ", "
    printfn "%A: %s" sqn summary
```

Run the sample sweep script:

```powershell
dotnet fsi examples/SequenceSweepExample.fsx
```
