# Hyblood Solver (Blood 0.0.28)

Full [Blood](https://blood-lang.org/) 0.0.28 CLI solver implementing Hyquan's `PatchHandoff` v1.0 JSON contract via `std.json` and `std.sys.Fs`.

## Running (WSL Ubuntu or native Blood)

```powershell
# Run directly on a patch request
wsl -d Ubuntu bash -c 'cd /path/to/hyblood && "$HOME/.blood/bin/blood" run solvers/blood/patch_handoff.blood -- --patch-in patches/hywe-hr-seam-06.json --patch-out bench/out/blood/hywe-hr-seam-06.response.json --strategy sa --seed 42'
```

`bench/run-bench.ps1` automatically detects `blood` (either in WSL Ubuntu at `$HOME/.blood/bin/blood` or on Windows `PATH`), builds an optimized binary, and runs both `greedy` and `sa` across every real `Hywe.Core` fixture in `patches/*.json`.
