param(
    [string]$OutFile = "docs\data.json"
)

$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$outPath = Join-Path $repoRoot $OutFile

$patchDirs = @(
    @{ Label = "Repo Fixture"; Path = (Join-Path $repoRoot "patches") },
    @{ Label = "HF Dataset";   Path = (Join-Path $repoRoot "bench\out\hf_patches") }
)

$solverDefs = @(
    @{ Key = "fsharp";    Dir = "fsharp";    Suffix = ".response.json";    Label = "F# (greedy)" },
    @{ Key = "fsharp-sa"; Dir = "fsharp-sa"; Suffix = ".response.json";    Label = "F# (SA, seed 42)" },
    @{ Key = "hyquan";    Dir = "hyquan";    Suffix = ".response.json";    Label = "Hyquan.Cli (greedy)" },
    @{ Key = "blood";     Dir = "blood";     Suffix = ".response.json";    Label = "Blood 0.0.28 (greedy)" },
    @{ Key = "blood-sa";  Dir = "blood";     Suffix = ".sa.response.json"; Label = "Blood 0.0.28 (SA, seed 42)" }
)

$benchResults = @()
$repoResultsPath = Join-Path $repoRoot "bench\results.json"
$hfResultsPath = Join-Path $repoRoot "bench\out\hf_results.json"
if (Test-Path $repoResultsPath) {
    $benchResults += (Get-Content $repoResultsPath -Raw | ConvertFrom-Json)
}
if (Test-Path $hfResultsPath) {
    $benchResults += (Get-Content $hfResultsPath -Raw | ConvertFrom-Json)
}

$timingMap = @{}
foreach ($row in $benchResults) {
    $timingMap["$($row.Solver)|$($row.PatchId)"] = $row.ElapsedMs
}

$patches = @()
foreach ($pd in $patchDirs) {
    if (-not (Test-Path $pd.Path)) { continue }
    $files = Get-ChildItem -Path $pd.Path -Filter "*.json" | Sort-Object Name
    foreach ($f in $files) {
        $req = Get-Content $f.FullName -Raw | ConvertFrom-Json
        $responses = @{}
        foreach ($sd in $solverDefs) {
            $respPath = Join-Path (Join-Path $repoRoot "bench\out\$($sd.Dir)") ($f.BaseName + $sd.Suffix)
            if (Test-Path $respPath) {
                $r = Get-Content $respPath -Raw | ConvertFrom-Json
                $elapsed = $timingMap["$($sd.Key)|$($req.patchId)"]
                $responses[$sd.Key] = [ordered]@{
                    engine        = $r.engine
                    accepted      = $r.accepted
                    reason        = $r.reason
                    metricsBefore = $r.metricsBefore
                    metricsAfter  = $r.metricsAfter
                    cells         = $r.cells
                    elapsedMs     = $elapsed
                }
            }
        }
        $patches += [ordered]@{
            source    = $pd.Label
            request   = $req
            responses = $responses
        }
    }
}

$payload = [ordered]@{
    generatedAt = (Get-Date).ToUniversalTime().ToString("o")
    solvers     = $solverDefs | ForEach-Object { [ordered]@{ key = $_.Key; label = $_.Label } }
    patches     = $patches
}

$outDir = Split-Path $outPath -Parent
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$payload | ConvertTo-Json -Depth 12 -Compress | Set-Content -Path $outPath -Encoding UTF8
Write-Host "Wrote $($patches.Count) patches to $outPath" -ForegroundColor Green
