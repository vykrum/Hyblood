# Hyblood

Focused playground for extending [Hywe.Core](https://www.nuget.org/packages/Hywe.Core) layouts with fast native solvers written in **[Blood](https://blood-lang.org/)** via the zero-coupling `PatchHandoff` v1.0 JSON contract (canonical public spec: **`Hywe/spec/patch-handoff/v1/`**).

`Hywe.Core` already produces valid, contiguous layouts on the irregular **hygrid** lattice. `Hyblood` slices seam windows from those real layouts, runs Blood `0.0.28` optimizers (`greedy` and simulated annealing `sa`), and validates every result before applying it back.

```text
Hywe.Core layout (contiguous) ──► PatchExporter ──► PatchRequest (v1.0 JSON)
                                                          │
                                                Blood 0.0.28 (greedy / sa)
                                                          │
                                                          ▼
Full layout (updated) ◄── applyPatchResponse ◄── PatchResponse (v1.0 JSON)
```

## Repository Layout

- `solvers/blood/` — Blood `0.0.28` CLI (`patch_handoff.blood`, `package.blood`) implementing `greedy` and `sa` via `std.json` and `std.sys.Fs`.
- `src/Hyblood.Core/` — Thin `Hywe.Core` adapter (`HyweBridge` + `PatchExporter` export/gatekeeper).
- `patches/` — Real `Hywe.Core` seam fixtures (`VR` and `HR`).
- `examples/ExportSweep24.fsx` — Exports seam patches across all 24 `Hywe.Core` `Sqn` orientations (12 `VR` + 12 `HR`).
- `bench/` — PowerShell runners (`run-bench.ps1`, `run-sweep24.ps1`, `build-pages-data.ps1`).
- `docs/` — GitHub Pages visual showcase using exact `Hywe.Core` irregular hygrid geometry (`Asxel.Primitives.irregularHexagon`).
- `tests/Hyblood.Tests/` — Unit and contract tests for `Hywe.Core` + `PatchExporter`.

## Build & Test

```powershell
dotnet test
powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1
powershell -ExecutionPolicy Bypass -File bench/run-sweep24.ps1
powershell -ExecutionPolicy Bypass -File bench/build-pages-data.ps1
```

## Running the Blood Solver Directly (WSL Ubuntu)

```powershell
wsl -d Ubuntu bash -c 'cd /path/to/hyblood && "$HOME/.blood/bin/blood" run solvers/blood/patch_handoff.blood -- --patch-in patches/hywe-hr-seam-06.json --patch-out bench/out/blood/hywe-hr-seam-06.response.json --strategy sa --seed 42'
```
