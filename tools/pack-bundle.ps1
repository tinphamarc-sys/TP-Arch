<#
.SYNOPSIS
  Đóng gói artifacts/bundle/TPArch.bundle từ các bản build Release.
.DESCRIPTION
  Chạy trước: ./tools/build.ps1 -AcadVersion all -Configuration Release
  Cài thử: chép TPArch.bundle vào %AppData%\Autodesk\ApplicationPlugins\ rồi mở lại AutoCAD.
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$bundle = Join-Path $root 'artifacts\bundle\TPArch.bundle'

if (Test-Path $bundle) {
    Remove-Item $bundle -Recurse -Force
}
New-Item -ItemType Directory -Path (Join-Path $bundle 'Contents') -Force | Out-Null
Copy-Item (Join-Path $root 'deploy\TPArch.bundle\PackageContents.xml') $bundle

$found = 0
foreach ($version in @('2021', '2025', '2026')) {
    $source = Join-Path $root "artifacts\bin\$Configuration\acad$version"
    if (-not (Test-Path (Join-Path $source 'TPArch.Plugin.dll'))) {
        Write-Warning "Thiếu bản build AutoCAD $version ($source) — bỏ qua."
        continue
    }

    $target = Join-Path $bundle "Contents\$version"
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    Get-ChildItem $source -File | Where-Object { $_.Extension -in '.dll', '.pdb', '.json' } |
        Copy-Item -Destination $target
    # Plugin đọc standards\ cạnh TPArch.Plugin.dll (StandardsFiles.GetDirectory) → chép vào TỪNG thư mục phiên bản.
    Copy-Item (Join-Path $root 'standards') (Join-Path $target 'standards') -Recurse
    $found++
}

if ($found -eq 0) {
    throw "Không có bản build nào. Chạy ./tools/build.ps1 -AcadVersion all -Configuration $Configuration trước."
}

Write-Host "Đã tạo $bundle" -ForegroundColor Green
