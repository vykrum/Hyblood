param(
    [string]$PatchesDir = "patches",
    [string]$OutDir = "bench\out",
    [string]$ResultsFile = "bench\results.json",
    [switch]$IncludeHyquan
)

$ErrorActionPreference = "Stop"

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$patchesPath = Join-Path $repoRoot $PatchesDir
$outPath = Join-Path $repoRoot $OutDir
$resultsPath = Join-Path $repoRoot $ResultsFile

if (-not (Test-Path $patchesPath)) {
    throw "Patches directory not found: $patchesPath"
}

$fsharpProj = Join-Path $repoRoot "solvers\fsharp\Hyworks.Solver.FSharp.fsproj"
$fsharpOutDir = Join-Path $outPath "fsharp"
$fsharpSaOutDir = Join-Path $outPath "fsharp-sa"
New-Item -ItemType Directory -Force -Path $fsharpOutDir | Out-Null
New-Item -ItemType Directory -Force -Path $fsharpSaOutDir | Out-Null

Write-Host "Building Hyworks.Solver.FSharp (Release)..." -ForegroundColor Cyan
dotnet build $fsharpProj -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) {
    throw "Failed to build Hyworks.Solver.FSharp"
}

$fsharpDll = Join-Path $repoRoot "solvers\fsharp\bin\Release\net11.0\Hyworks.Solver.FSharp.dll"
if (-not (Test-Path $fsharpDll)) {
    throw "Compiled solver DLL not found: $fsharpDll"
}

$patchFiles = Get-ChildItem -Path $patchesPath -Filter "*.json" | Sort-Object Name
$results = @()

foreach ($pf in $patchFiles) {
    $req = Get-Content $pf.FullName -Raw | ConvertFrom-Json
    $respFile = Join-Path $fsharpOutDir ($pf.BaseName + ".response.json")

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    dotnet $fsharpDll --patch-in $pf.FullName --patch-out $respFile --quiet
    $exitCode = $LASTEXITCODE
    $sw.Stop()

    if ($exitCode -ne 0) {
        throw "Hyworks.Solver.FSharp failed on $($pf.Name) with exit code $exitCode"
    }

    $resp = Get-Content $respFile -Raw | ConvertFrom-Json
    if ($resp.schemaVersion -ne "1.0" -or $resp.patchId -ne $req.patchId -or $resp.cells.Count -ne $req.cells.Count) {
        throw "Contract check failed for $($pf.Name)"
    }

    $results += [PSCustomObject]@{
        Solver        = "fsharp"
        PatchId       = $resp.patchId
        Orientation   = $resp.orientation
        Accepted      = $resp.accepted
        BoundaryDelta = "$($resp.metricsBefore.internalBoundaryEdges)->$($resp.metricsAfter.internalBoundaryEdges)"
        TailsDelta    = "$($resp.metricsBefore.tailCells)->$($resp.metricsAfter.tailCells)"
        Links         = "$($resp.metricsAfter.linksMet)/$($resp.metricsAfter.linksTotal)"
        Connected     = $resp.metricsAfter.allConnected
        ElapsedMs     = [math]::Round($sw.Elapsed.TotalMilliseconds, 2)
    }

    $saRespFile = Join-Path $fsharpSaOutDir ($pf.BaseName + ".response.json")
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    dotnet $fsharpDll --patch-in $pf.FullName --patch-out $saRespFile --strategy sa --seed 42 --quiet
    $saExit = $LASTEXITCODE
    $sw.Stop()

    if ($saExit -ne 0) {
        throw "Hyworks.Solver.FSharp (sa) failed on $($pf.Name) with exit code $saExit"
    }

    $saResp = Get-Content $saRespFile -Raw | ConvertFrom-Json
    $results += [PSCustomObject]@{
        Solver        = "fsharp-sa"
        PatchId       = $saResp.patchId
        Orientation   = $saResp.orientation
        Accepted      = $saResp.accepted
        BoundaryDelta = "$($saResp.metricsBefore.internalBoundaryEdges)->$($saResp.metricsAfter.internalBoundaryEdges)"
        TailsDelta    = "$($saResp.metricsBefore.tailCells)->$($saResp.metricsAfter.tailCells)"
        Links         = "$($saResp.metricsAfter.linksMet)/$($saResp.metricsAfter.linksTotal)"
        Connected     = $saResp.metricsAfter.allConnected
        ElapsedMs     = [math]::Round($sw.Elapsed.TotalMilliseconds, 2)
    }
}

if ($IncludeHyquan) {
    $hyquanProj = Resolve-Path (Join-Path $repoRoot "..\Hyquan\cli\Hyquan.Cli.fsproj") -ErrorAction SilentlyContinue
    if ($hyquanProj) {
        $hyquanOutDir = Join-Path $outPath "hyquan"
        New-Item -ItemType Directory -Force -Path $hyquanOutDir | Out-Null

        Write-Host "Building Hyquan.Cli (Release)..." -ForegroundColor Cyan
        dotnet build $hyquanProj.Path -c Release --nologo -v quiet
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to build Hyquan.Cli"
        }

        $hyquanDll = Join-Path (Split-Path $hyquanProj.Path -Parent) "bin\Release\net11.0\Hyquan.Cli.dll"
        if (-not (Test-Path $hyquanDll)) {
            $foundDll = Get-ChildItem -Path (Join-Path (Split-Path $hyquanProj.Path -Parent) "bin\Release") -Filter "Hyquan.Cli.dll" -Recurse | Select-Object -First 1
            if ($foundDll) { $hyquanDll = $foundDll.FullName }
        }

        foreach ($pf in $patchFiles) {
            $respFile = Join-Path $hyquanOutDir ($pf.BaseName + ".response.json")
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            dotnet $hyquanDll --patch-in $pf.FullName --patch-out $respFile | Out-Null
            $exitCode = $LASTEXITCODE
            $sw.Stop()

            if ($exitCode -ne 0) {
                throw "Hyquan.Cli failed on $($pf.Name) with exit code $exitCode"
            }

            $resp = Get-Content $respFile -Raw | ConvertFrom-Json
            $results += [PSCustomObject]@{
                Solver        = "hyquan"
                PatchId       = $resp.patchId
                Orientation   = $resp.orientation
                Accepted      = $resp.accepted
                BoundaryDelta = "$($resp.metricsBefore.internalBoundaryEdges)->$($resp.metricsAfter.internalBoundaryEdges)"
                TailsDelta    = "$($resp.metricsBefore.tailCells)->$($resp.metricsAfter.tailCells)"
                Links         = "$($resp.metricsAfter.linksMet)/$($resp.metricsAfter.linksTotal)"
                Connected     = $resp.metricsAfter.allConnected
                ElapsedMs     = [math]::Round($sw.Elapsed.TotalMilliseconds, 2)
            }
        }
    } else {
        Write-Host "Skipping Hyquan.Cli (sibling ..\Hyquan\cli\Hyquan.Cli.fsproj not found)." -ForegroundColor Yellow
    }
}

$bloodOutDir = Join-Path $outPath "blood"
$bloodCmd = Get-Command blood -ErrorAction SilentlyContinue
$useWslBlood = $false
$wslCmd = Get-Command wsl -ErrorAction SilentlyContinue
if ($wslCmd) {
    wsl -d Ubuntu test -x /home/vykrum/.blood/bin/blood 2>$null
    if ($LASTEXITCODE -eq 0) {
        $useWslBlood = $true
    }
}

if ($bloodCmd -or $useWslBlood) {
    New-Item -ItemType Directory -Force -Path $bloodOutDir | Out-Null
    $bloodSrc = Join-Path $repoRoot "solvers\blood\patch_handoff.blood"
    $bloodBin = Join-Path $bloodOutDir "hyworks_blood"

    if ($useWslBlood) {
        $drive = $repoRoot.Path.Substring(0, 1).ToLowerInvariant()
        $rest = ($repoRoot.Path.Substring(2)) -replace '\\', '/'
        $wslRoot = "/mnt/$drive$rest"
        $wslSrc = "$wslRoot/solvers/blood/patch_handoff.blood"
        $wslBin = "$wslRoot/bench/out/blood/hyworks_blood"

        Write-Host "Building Hyworks.Solver.Blood in WSL (release)..." -ForegroundColor Cyan
        wsl -d Ubuntu bash -c "cd '$wslRoot/solvers/blood' && /home/vykrum/.blood/bin/blood build patch_handoff.blood -o '$wslBin' --release"
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to build Blood solver in WSL"
        }

        foreach ($pf in $patchFiles) {
            $respFile = Join-Path $bloodOutDir ($pf.BaseName + ".response.json")
            $wslIn = "$wslRoot/patches/$($pf.Name)"
            $wslOut = "$wslRoot/bench/out/blood/$($pf.BaseName).response.json"

            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            wsl -d Ubuntu bash -c "'$wslBin' --patch-in '$wslIn' --patch-out '$wslOut' --quiet"
            $bloodExit = $LASTEXITCODE
            $sw.Stop()
            if ($bloodExit -ne 0) {
                throw "Blood solver failed on $($pf.Name) with exit code $bloodExit"
            }

            $resp = Get-Content $respFile -Raw | ConvertFrom-Json
            $results += [PSCustomObject]@{
                Solver        = "blood"
                PatchId       = $resp.patchId
                Orientation   = $resp.orientation
                Accepted      = $resp.accepted
                BoundaryDelta = "$($resp.metricsBefore.internalBoundaryEdges)->$($resp.metricsAfter.internalBoundaryEdges)"
                TailsDelta    = "$($resp.metricsBefore.tailCells)->$($resp.metricsAfter.tailCells)"
                Links         = "$($resp.metricsAfter.linksMet)/$($resp.metricsAfter.linksTotal)"
                Connected     = $resp.metricsAfter.allConnected
                ElapsedMs     = [math]::Round($sw.Elapsed.TotalMilliseconds, 2)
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
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to build Blood solver"
        }

        foreach ($pf in $patchFiles) {
            $respFile = Join-Path $bloodOutDir ($pf.BaseName + ".response.json")
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            & $bloodBin --patch-in $pf.FullName --patch-out $respFile --quiet
            $bloodExit = $LASTEXITCODE
            $sw.Stop()
            if ($bloodExit -ne 0) {
                throw "Blood solver failed on $($pf.Name) with exit code $bloodExit"
            }

            $resp = Get-Content $respFile -Raw | ConvertFrom-Json
            $results += [PSCustomObject]@{
                Solver        = "blood"
                PatchId       = $resp.patchId
                Orientation   = $resp.orientation
                Accepted      = $resp.accepted
                BoundaryDelta = "$($resp.metricsBefore.internalBoundaryEdges)->$($resp.metricsAfter.internalBoundaryEdges)"
                TailsDelta    = "$($resp.metricsBefore.tailCells)->$($resp.metricsAfter.tailCells)"
                Links         = "$($resp.metricsAfter.linksMet)/$($resp.metricsAfter.linksTotal)"
                Connected     = $resp.metricsAfter.allConnected
                ElapsedMs     = [math]::Round($sw.Elapsed.TotalMilliseconds, 2)
            }
        }
    }
} else {
    Write-Host "Skipping Blood solver (blood compiler not found on PATH or WSL)." -ForegroundColor Yellow
}

$results | ConvertTo-Json -Depth 4 | Set-Content -Path $resultsPath -Encoding UTF8
Write-Host ""
Write-Host "PatchHandoff v1.0 Solver Lab Results:" -ForegroundColor Green
$results | Format-Table -AutoSize
Write-Host "Saved JSON summary to $resultsPath" -ForegroundColor DarkGray
