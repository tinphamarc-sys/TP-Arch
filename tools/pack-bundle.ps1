<#
.SYNOPSIS
  Đóng gói artifacts/bundle/TPArch.bundle từ các bản build Release.
.DESCRIPTION
  Chạy trước: ./tools/build.ps1 -AcadVersion all -Configuration Release
  Cài thử: chép TPArch.bundle vào %AppData%\Autodesk\ApplicationPlugins\ rồi mở lại AutoCAD.
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    # Phiên bản ghi vào AppVersion của PackageContents.xml (vd. 0.2.0). Bỏ trống = giữ nguyên trong file mẫu.
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$bundle = Join-Path $root 'artifacts\bundle\TPArch.bundle'

if (Test-Path $bundle) {
    Remove-Item $bundle -Recurse -Force
}
New-Item -ItemType Directory -Path (Join-Path $bundle 'Contents') -Force | Out-Null
$manifest = Get-Content (Join-Path $root 'deploy\TPArch.bundle\PackageContents.xml') -Raw -Encoding UTF8
if ($Version) {
    $manifest = $manifest -replace 'AppVersion="[^"]*"', "AppVersion=`"$Version`""
}
[IO.File]::WriteAllText((Join-Path $bundle 'PackageContents.xml'), $manifest, (New-Object Text.UTF8Encoding($false)))

$found = 0
foreach ($version in @('2021', '2025', '2026')) {
    $source = Join-Path $root "artifacts\bin\$Configuration\acad$version"
    # PackageContents.xml nạp TPArch.Loader.dll (cửa vào) → thiếu nó thì gói không chạy.
    if (-not (Test-Path (Join-Path $source 'TPArch.Plugin.dll')) -or -not (Test-Path (Join-Path $source 'TPArch.Loader.dll'))) {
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
