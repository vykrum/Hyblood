# Hyworks.Solver.Blood

Full [Blood](https://blood-lang.org/) 0.0.28 CLI solver implementing Hyquan's `PatchHandoff` v1.0 JSON contract via `std.json` and `std.sys.Fs`.

## Running (WSL Ubuntu or native Blood)

```powershell
# Run directly on a patch request
wsl -d Ubuntu bash -c "cd /mnt/c/Users/vykru/source/repos/Hyworks && /home/vykrum/.blood/bin/blood run solvers/blood/patch_handoff.blood -- --patch-in patches/L0-frontier-01.json --patch-out bench/out/blood/L0-frontier-01.response.json"
```

`bench/run-bench.ps1` automatically detects `blood` (either on Windows `PATH` or in WSL Ubuntu at `/home/vykrum/.blood/bin/blood`), builds an optimized binary, runs every fixture in `patches/*.json`, and includes `blood` side-by-side with `fsharp`, `fsharp-sa`, and `hyquan`.
