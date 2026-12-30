# Hyworks.Solver.Blood

Full [Blood](https://blood-lang.org/) 0.0.28 CLI solver implementing Hyquan's `PatchHandoff` v1.0 JSON contract via `std.json` and `std.sys.Fs`.

## Running (WSL Ubuntu or native Blood)

```powershell
# Run directly on a patch request
wsl -d Ubuntu bash -c 'cd /path/to/Hyworks && "$HOME/.blood/bin/blood" run solvers/blood/patch_handoff.blood -- --patch-in patches/L0-frontier-01.json --patch-out bench/out/blood/L0-frontier-01.response.json'
```

`bench/run-bench.ps1` automatically detects `blood` (either in WSL Ubuntu at `$HOME/.blood/bin/blood` or on Windows `PATH`), builds an optimized binary, runs every fixture in `patches/*.json`, and includes `blood` side-by-side with `fsharp`, `fsharp-sa`, and `hyquan`.
