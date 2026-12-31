# Hyblood Solver Benchmark

Runs real `Hywe.Core` seam fixtures in `patches/*.json` through Blood `0.0.28` (`greedy` and `sa`) and writes timings to `bench/results.json`.

## Usage

```powershell
powershell -ExecutionPolicy Bypass -File bench/run-bench.ps1
powershell -ExecutionPolicy Bypass -File bench/run-sweep24.ps1
powershell -ExecutionPolicy Bypass -File bench/build-pages-data.ps1
```
