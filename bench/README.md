# Hyworks Solver Benchmark

Runs the `patches/*.json` fixtures against every available solver implementing Hyquan's `PatchHandoff` v1.0 JSON contract, validates every response, and records timings in `bench/results.json`.

## Usage

```powershell
# Run F# solver (and Blood if installed on PATH)
powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1

# Also cross-check parity against the sibling Hyquan.Cli checkout
powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1 -IncludeHyquan
```

## Outputs

- `bench/out/fsharp/*.response.json` — F# solver responses per patch
- `bench/out/hyquan/*.response.json` — optional Hyquan.Cli parity responses
- `bench/results.json` — machine-readable summary table (`Solver`, `PatchId`, `Orientation`, `Accepted`, `BoundaryDelta`, `TailsDelta`, `Links`, `Connected`, `ElapsedMs`)
