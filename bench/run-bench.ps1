param(
    [string]$PatchesDir = "patches",
    [string]$OutDir = "bench\out",
    [string]$ResultsFile = "bench\results.json"
)

$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$patchesPath = Join-Path $repoRoot $PatchesDir
$outPath = Join-Path $repoRoot $OutDir
$resultsPath = Join-Path $repoRoot $ResultsFile
$bloodOutDir = Join-Path $outPath "blood"

if (-not (Test-Path $patchesPath)) {
    throw "Patches directory not found: $patchesPath"
}

$bloodCmd = Get-Command blood -ErrorAction SilentlyContinue
$useWslBlood = $false
$wslCmd = Get-Command wsl -ErrorAction SilentlyContinue
if ($wslCmd) {
    wsl -d Ubuntu bash -c 'test -x "$HOME/.blood/bin/blood"' 2>$null
    if ($LASTEXITCODE -eq 0) {
        $useWslBlood = $true
    }
}

if (-not ($bloodCmd -or $useWslBlood)) {
    throw "Blood compiler not found on PATH or in WSL Ubuntu at `$HOME/.blood/bin/blood"
}

New-Item -ItemType Directory -Force -Path $bloodOutDir | Out-Null
$bloodBin = Join-Path $bloodOutDir "hyworks_blood"
$patchFiles = Get-ChildItem -Path $patchesPath -Filter "*.json" | Sort-Object Name
$results = @()

function New-BenchResult {
    param([string]$Solver, $Response, [double]$ElapsedMs)
    [PSCustomObject]@{
        Solver        = $Solver
        PatchId       = $Response.patchId
        Orientation   = $Response.orientation
        Accepted      = $Response.accepted
        BoundaryDelta = "$($Response.metricsBefore.internalBoundaryEdges)->$($Response.metricsAfter.internalBoundaryEdges)"
        TailsDelta    = "$($Response.metricsBefore.tailCells)->$($Response.metricsAfter.tailCells)"
        Links         = "$($Response.metricsAfter.linksMet)/$($Response.metricsAfter.linksTotal)"
        Connected     = $Response.metricsAfter.allConnected
        ElapsedMs     = [math]::Round($ElapsedMs, 2)
    }
}

if ($useWslBlood) {
    $drive = $repoRoot.Path.Substring(0, 1).ToLowerInvariant()
    $rest = ($repoRoot.Path.Substring(2)) -replace '\\', '/'
    $wslRoot = "/mnt/$drive$rest"
    $wslBin = "$wslRoot/bench/out/blood/hyworks_blood"
    $wslPatchesDir = "$wslRoot/$($PatchesDir -replace '\\', '/')"

    Write-Host "Building Hyworks.Solver.Blood in WSL (release)..." -ForegroundColor Cyan
    wsl -d Ubuntu bash -c "cd '$wslRoot/solvers/blood' && `"`$HOME/.blood/bin/blood`" build patch_handoff.blood -o '$wslBin' --release"
    if ($LASTEXITCODE -ne 0) { throw "Failed to build Blood solver in WSL" }

    foreach ($pf in $patchFiles) {
        $wslIn = "$wslPatchesDir/$($pf.Name)"
        foreach ($strat in @("greedy", "sa")) {
            $suffix = if ($strat -eq "sa") { ".sa.response.json" } else { ".response.json" }
            $label = if ($strat -eq "sa") { "blood-sa" } else { "blood" }
            $respFile = Join-Path $bloodOutDir ($pf.BaseName + $suffix)
            $wslOut = "$wslRoot/bench/out/blood/$($pf.BaseName)$suffix"
            $extra = if ($strat -eq "sa") { "--strategy sa --seed 42" } else { "--strategy greedy" }

            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            wsl -d Ubuntu bash -c "'$wslBin' --patch-in '$wslIn' --patch-out '$wslOut' $extra --quiet"
            $exit = $LASTEXITCODE
            $sw.Stop()
            if ($exit -ne 0) { throw "Blood ($strat) failed on $($pf.Name) with exit code $exit" }

            $resp = Get-Content $respFile -Raw | ConvertFrom-Json
            $results += New-BenchResult -Solver $label -Response $resp -ElapsedMs $sw.Elapsed.TotalMilliseconds
        }
    }
} else {
    Write-Host "Building Hyworks.Solver.Blood (release)..." -ForegroundColor Cyan
    Push-Location (Join-Path $repoRoot "solvers\blood")
    try {
        & $bloodCmd.Source build patch_handoff.blood -o $bloodBin --release
    } finally {
        Pop-Location
    }
    if ($LASTEXITCODE -ne 0) { throw "Failed to build Blood solver" }

    foreach ($pf in $patchFiles) {
        foreach ($strat in @("greedy", "sa")) {
            $suffix = if ($strat -eq "sa") { ".sa.response.json" } else { ".response.json" }
            $label = if ($strat -eq "sa") { "blood-sa" } else { "blood" }
            $respFile = Join-Path $bloodOutDir ($pf.BaseName + $suffix)
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            if ($strat -eq "sa") {
                & $bloodBin --patch-in $pf.FullName --patch-out $respFile --strategy sa --seed 42 --quiet
            } else {
                & $bloodBin --patch-in $pf.FullName --patch-out $respFile --strategy greedy --quiet
            }
            $exit = $LASTEXITCODE
            $sw.Stop()
            if ($exit -ne 0) { throw "Blood ($strat) failed on $($pf.Name) with exit code $exit" }

            $resp = Get-Content $respFile -Raw | ConvertFrom-Json
            $results += New-BenchResult -Solver $label -Response $resp -ElapsedMs $sw.Elapsed.TotalMilliseconds
        }
    }
}

$results | ConvertTo-Json -Depth 4 | Set-Content -Path $resultsPath -Encoding UTF8
Write-Host ""
Write-Host "Blood Solver Results (Real Hywe.Core Layouts):" -ForegroundColor Green
$results | Format-Table -AutoSize
Write-Host "Saved JSON summary to $resultsPath" -ForegroundColor DarkGray
