# Hyworks.Solver.Blood

Prototype [Blood](https://blood-lang.org/) solver kernel mirroring Hyquan's `PatchHandoff` v1.0 contract.

## Status

- `patch_handoff.blood` implements the exact `VR`/`HR` neighbor offsets, `PatchMetrics` evaluator (`internal_boundary_edges`, `tail_cells`, `links_met`, `links_total`, `all_connected`), and exact-area pairwise frontier swap loop.
- Swap acceptance events are modeled with an algebraic effect (`effect SolverTrace`) handled by `SilentTrace` or `CountingTrace` via `deep handler`.
- Embedded fixture in `main()` mirrors `patches/L0-frontier-01.json` (7-cell `VR` frontier patch: `boundary=10 -> 7`, `tails=2 -> 0`, `links=2/2`, `all_connected=true`).
- CLI JSON I/O (`--patch-in` / `--patch-out`) will be wired once a `blood` compiler toolchain is installed in this environment.

## Running (when `blood` is installed)

```powershell
blood run solvers/blood/patch_handoff.blood
```

`bench/run-bench.ps1` automatically detects whether `blood` is available on `PATH` and includes it in the benchmark table when present, or reports `skipped (blood not installed)` otherwise.
