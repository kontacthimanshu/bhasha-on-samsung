# T013 — Build, test and validate content in one command. Exits non-zero on any failure.
#   pwsh scripts/build.ps1            (Release)
#   pwsh scripts/build.ps1 -SkipTv    (skip the Tizen TV projects, e.g. on CI without Tizen packages)
param([switch]$SkipTv)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Invoke-Step([string]$name, [scriptblock]$cmd) {
    Write-Host "==> $name" -ForegroundColor Cyan
    & $cmd
    if ($LASTEXITCODE -ne 0) { Write-Host "FAILED: $name" -ForegroundColor Red; exit $LASTEXITCODE }
}

if ($SkipTv) {
    $projects = Get-ChildItem -Recurse -Filter *.csproj src, tests, tools |
        Where-Object { $_.FullName -notmatch 'AirLearning\.(Tv|Tizen)' }
    foreach ($p in $projects) { Invoke-Step "build $($p.Name)" { dotnet build $p.FullName -c Release } }
} else {
    Invoke-Step 'build solution' { dotnet build AirLearning.sln -c Release }
}
Invoke-Step 'test solution' { dotnet test AirLearning.sln -c Release --no-build }
Invoke-Step 'validate content' {
    dotnet run --project tools/AirLearning.ContentValidator -c Release --no-build -- content/en content/hi content/numbers
}
Write-Host 'All steps passed.' -ForegroundColor Green
