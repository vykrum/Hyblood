# Hyworks

Private workspace built on [Hywe.Core](https://www.nuget.org/packages/Hywe.Core).

## Build & Test

```powershell
dotnet test
```

To build against a sibling local `Hywe` checkout instead of the NuGet package:

```powershell
dotnet test -p:UseLocalHyweCore=true
```

## Example Usage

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

Run the sample script after building:

```powershell
dotnet build
dotnet fsi examples/SequenceSweepExample.fsx
```

## Solver Lab (`PatchHandoff` v1.0)

Zero-coupling solver lab built against Hyquan's `PatchHandoff` v1.0 JSON contract (no `<ProjectReference>` to `Hyquan`):

- `patches/` — Sample `PatchRequest` JSON fixtures (`VR`, `HR` with `frozenBorder` / `frozen` cells, and an already-optimal rejection fixture).
- `solvers/fsharp/` — Standalone F# CLI implementing exact-area frontier swaps and contract validation:
  ```powershell
  dotnet run --project solvers/fsharp/Hyworks.Solver.FSharp.fsproj -- --patch-in patches/L0-frontier-01.json --patch-out bench/out/fsharp/L0-frontier-01.response.json
  ```
- `solvers/blood/` — Blood prototype kernel using algebraic effects (`effect SolverTrace`) mirroring the same evaluator and swap loop.
- `bench/` — Benchmark runner validating responses and capturing timings in `bench/results.json`:
  ```powershell
  powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1
  powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1 -IncludeHyquan
  ```
