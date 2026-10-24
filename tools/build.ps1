<#
.SYNOPSIS
  Build TP-Arch cho một hoặc mọi phiên bản AutoCAD.
.EXAMPLE
  ./tools/build.ps1                                  # AutoCAD 2025, Debug
  ./tools/build.ps1 -AcadVersion 2021                # AutoCAD 2021–2024 (net48)
  ./tools/build.ps1 -AcadVersion all -Configuration Release
#>
param(
    [ValidateSet('2021', '2025', '2026', 'all')]
    [string]$AcadVersion = '2025',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$solution = Join-Path $root 'TPArch.sln'
$versions = if ($AcadVersion -eq 'all') { @('2021', '2025', '2026') } else { @($AcadVersion) }

foreach ($version in $versions) {
    Write-Host "== Build TP-Arch cho AutoCAD $version ($Configuration) ==" -ForegroundColor Cyan
    dotnet build $solution -c $Configuration "-p:AcadVersion=$version" --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Build cho AutoCAD $version thất bại."
    }

    $output = Join-Path $root "artifacts\bin\$Configuration\acad$version"
    Write-Host "   -> $output" -ForegroundColor DarkGray
}
