<#
.SYNOPSIS
  Mở AutoCAD và tự NETLOAD bản TP-Arch vừa build (qua load.scr).
.DESCRIPTION
  AutoCAD 2021–2024 dùng bản build "2021" (net48). AutoCAD 2025/2026 dùng bản build cùng năm.
  Để debug: sau khi AutoCAD mở, trong Visual Studio chọn Debug > Attach to Process > acad.exe.
.EXAMPLE
  ./tools/start-acad.ps1 -AcadVersion 2025 -Build
  ./tools/start-acad.ps1 -AcadVersion 2024          # chạy bản net48 trên AutoCAD 2024
#>
param(
    [ValidateSet('2021', '2022', '2023', '2024', '2025', '2026')]
    [string]$AcadVersion = '2025',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    [switch]$Build,

    # Thư mục cài AutoCAD nếu không nằm ở Program Files
    [string]$AcadInstallDir
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$buildVersion = if ([int]$AcadVersion -le 2024) { '2021' } else { $AcadVersion }

if ($Build) {
    & (Join-Path $PSScriptRoot 'build.ps1') -AcadVersion $buildVersion -Configuration $Configuration
}

$script = Join-Path $root "artifacts\bin\$Configuration\acad$buildVersion\load.scr"
if (-not (Test-Path $script)) {
    throw "Chưa có $script. Chạy: ./tools/build.ps1 -AcadVersion $buildVersion"
}

if (-not $AcadInstallDir) {
    $AcadInstallDir = Join-Path $env:ProgramFiles "Autodesk\AutoCAD $AcadVersion"
}
$acad = Join-Path $AcadInstallDir 'acad.exe'
if (-not (Test-Path $acad)) {
    throw "Không tìm thấy $acad. Truyền -AcadInstallDir nếu AutoCAD cài chỗ khác."
}

Write-Host "Mở AutoCAD $AcadVersion với TP-Arch (build $buildVersion, $Configuration)..." -ForegroundColor Cyan
Start-Process -FilePath $acad -ArgumentList @('/nologo', '/b', "`"$script`"")
