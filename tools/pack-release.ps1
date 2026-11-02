<#
.SYNOPSIS
  Tạo gói phát hành cho người dùng: artifacts\release\TPArch-<phiên bản>.zip (TPArch.bundle + CAI-DAT.bat + hướng dẫn).
.DESCRIPTION
  Build Release cho AutoCAD 2021 (chạy 2021–2024), 2025, 2026 → đóng gói .bundle → nén zip.
  Không cần cài AutoCAD: DLL tham chiếu lấy từ gói NuGet AutoCAD.NET (ADR-0008).
  GitHub Actions (.github/workflows/release.yml) chạy script này khi có tag v*; chạy tay được trên máy dev.
.EXAMPLE
  ./tools/pack-release.ps1 -Version 0.2.0
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$solution = Join-Path $root 'TPArch.sln'

foreach ($acad in '2021', '2025', '2026') {
    Write-Host "== Build TP-Arch $Version cho AutoCAD $acad ==" -ForegroundColor Cyan
    # Kênh "release" (ADR-0014: bản này tự kiểm tra cập nhật) — trừ 0.0.0 = gói thử của pull request.
    $channel = if ($Version -eq '0.0.0') { 'dev' } else { 'release' }
    & dotnet build $solution -c Release "-p:AcadVersion=$acad" "-p:Version=$Version" "-p:TpaChannel=$channel" --nologo -v minimal
    if ($LASTEXITCODE -ne 0) {
        throw "Build cho AutoCAD $acad thất bại."
    }
}

& (Join-Path $PSScriptRoot 'pack-bundle.ps1') -Configuration Release -Version $Version

$name = "TPArch-$Version"
$staging = Join-Path $root "artifacts\release\$name"
$zip = Join-Path $root "artifacts\release\$name.zip"
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory -Path $staging -Force | Out-Null

Copy-Item (Join-Path $root 'artifacts\bundle\TPArch.bundle') $staging -Recurse
Copy-Item (Join-Path $root 'deploy\installer\*') $staging

# Zip chứa một thư mục TPArch-<phiên bản>\ → giải nén ra không lẫn với file khác.
Compress-Archive -Path $staging -DestinationPath $zip
Write-Host "Đã tạo $zip" -ForegroundColor Green
