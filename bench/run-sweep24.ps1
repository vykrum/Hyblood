param(
    [string]$Label = "Residence with 3 Bedrooms (HF Dataset)",
    [string]$Syntax = "L0(Q=HRCCNW/L=0/W=30/H=30/X=1/E=0/B=0/O=/I=/T=3)(1/12/Foyer)(1.1/12/Living)(1.1.1/18/Dining)(1.1.1.1/15/Kitchen)(1.1.1.1.1/6/Utility)(1.1.1.2/14/Bed-1)(1.1.1.2.1/8/Bath-1)(1.1.1.3/18/Bed-2)(1.1.1.3.1/10/Closet-2)(1.1.1.3.1.1/10/Bath-2)(1.1.1.4/18/Bed-3)(1.1.1.4.1/11/Closet-3)(1.1.1.4.2/10/Bath-3)(1.1.2/12/Staircase)(1.2/12/Study)",
    [int]$WindowSize = 19,
    [int]$Seed = 42,
    [string]$OutFile = "docs\sweep24.json"
)

$ErrorActionPreference = "Stop"
$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$sweepDir = Join-Path $repoRoot "bench\out\sweep24"
$patchesDir = Join-Path $sweepDir "patches"
$greedyDir = Join-Path $sweepDir "greedy"
$saDir = Join-Path $sweepDir "sa"
$bloodBin = Join-Path $repoRoot "bench\out\blood\hyworks_blood"
$outPath = Join-Path $repoRoot $OutFile

New-Item -ItemType Directory -Force -Path $patchesDir, $greedyDir, $saDir | Out-Null
Get-ChildItem -Path $patchesDir, $greedyDir, $saDir -Filter "*.json" -ErrorAction SilentlyContinue | Remove-Item -Force

Write-Host "1/3 Exporting all 24 VR/HR seam patches from Hywe.Core..." -ForegroundColor Cyan
dotnet fsi (Join-Path $repoRoot "examples\ExportSweep24.fsx") $Syntax $WindowSize $patchesDir
if ($LASTEXITCODE -ne 0) { throw "ExportSweep24.fsx failed" }

$drive = $repoRoot.Path.Substring(0, 1).ToLowerInvariant()
$rest = ($repoRoot.Path.Substring(2)) -replace '\\', '/'
$wslRoot = "/mnt/$drive$rest"
$wslBin = "$wslRoot/bench/out/blood/hyworks_blood"
$wslPatches = "$wslRoot/bench/out/sweep24/patches"
$wslGreedy = "$wslRoot/bench/out/sweep24/greedy"
$wslSa = "$wslRoot/bench/out/sweep24/sa"

if (-not (Test-Path $bloodBin)) {
    Write-Host "Building Hyworks.Solver.Blood in WSL (release)..." -ForegroundColor Cyan
    wsl -d Ubuntu bash -c "cd '$wslRoot/solvers/blood' && `"`$HOME/.blood/bin/blood`" build patch_handoff.blood -o '$wslBin' --release"
    if ($LASTEXITCODE -ne 0) { throw "Failed to build Blood solver in WSL" }
}

Write-Host "2/3 Running Blood greedy + SA across all 24 orientations in a single WSL call..." -ForegroundColor Cyan
$patchFiles = Get-ChildItem -Path $patchesDir -Filter "*.json" | Sort-Object Name
$cmds = foreach ($pf in $patchFiles) {
    "$wslBin --patch-in $wslPatches/$($pf.Name) --patch-out $wslGreedy/$($pf.Name) --strategy greedy --quiet"
    "$wslBin --patch-in $wslPatches/$($pf.Name) --patch-out $wslSa/$($pf.Name) --strategy sa --seed $Seed --quiet"
}
$bashScript = ($cmds -join "; ")
$sw = [System.Diagnostics.Stopwatch]::StartNew()
wsl -d Ubuntu bash -c $bashScript
$wslExit = $LASTEXITCODE
$sw.Stop()
if ($wslExit -ne 0) { throw "Blood 24-orientation sweep failed" }

$totalMs = [math]::Round($sw.Elapsed.TotalMilliseconds, 1)
Write-Host "   48 native Blood runs (24 greedy + 24 SA) finished in $totalMs ms ($([math]::Round($totalMs / 48, 2)) ms/run)" -ForegroundColor Green

Write-Host "3/3 Bundling results into $OutFile..." -ForegroundColor Cyan
$items = @()
$patchFiles = Get-ChildItem -Path $patchesDir -Filter "*.json" | Sort-Object Name
foreach ($pf in $patchFiles) {
    $req = Get-Content $pf.FullName -Raw | ConvertFrom-Json
    $g = Get-Content (Join-Path $greedyDir $pf.Name) -Raw | ConvertFrom-Json
    $s = Get-Content (Join-Path $saDir $pf.Name) -Raw | ConvertFrom-Json
    $items += [ordered]@{
        sqn         = $req.patchId
        orientation = $req.orientation
        request     = $req
        greedy      = [ordered]@{
            accepted      = $g.accepted
            metricsBefore = $g.metricsBefore
            metricsAfter  = $g.metricsAfter
            cells         = $g.cells
            reason        = $g.reason
        }
        sa          = [ordered]@{
            accepted      = $s.accepted
            metricsBefore = $s.metricsBefore
            metricsAfter  = $s.metricsAfter
            cells         = $s.cells
            reason        = $s.reason
        }
    }
}

$greedyImproved = ($items | Where-Object { $_.greedy.accepted }).Count
$saImproved = ($items | Where-Object { $_.sa.accepted }).Count

$payload = [ordered]@{
    generatedAt    = (Get-Date).ToUniversalTime().ToString("o")
    label          = $Label
    syntax         = $Syntax
    windowSize     = $WindowSize
    seed           = $Seed
    totalRuns      = 48
    totalElapsedMs = $totalMs
    greedyImproved = $greedyImproved
    saImproved     = $saImproved
    items          = $items
}

$outDir = Split-Path $outPath -Parent
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$payload | ConvertTo-Json -Depth 12 -Compress | Set-Content -Path $outPath -Encoding UTF8

Write-Host ""
Write-Host "24-Orientation Blood Sweep Summary ($Label):" -ForegroundColor Green
Write-Host "  Greedy improved: $greedyImproved / 24 orientations"
Write-Host "  SA improved:     $saImproved / 24 orientations"
Write-Host "  Total time:      $totalMs ms for 48 native Blood runs"
Write-Host "  Saved:           $outPath"
