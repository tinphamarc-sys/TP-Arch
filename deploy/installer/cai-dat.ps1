<#
.SYNOPSIS
  Cài (hoặc gỡ) TP-Arch cho người dùng hiện tại. Nằm trong gói phát hành TPArch-<phiên bản>.zip, chạy qua CAI-DAT.bat /
  GO-CAI-DAT.bat. Không cần quyền Administrator, không cần .NET SDK hay mã nguồn.
.DESCRIPTION
  Chép TPArch.bundle (cạnh file này) vào %AppData%\Autodesk\ApplicationPlugins\. AutoCAD 2021–2026 tự nạp khi mở.
  File tải từ Internet bị Windows đánh dấu → AutoCAD (.NET Framework) từ chối nạp DLL → bỏ đánh dấu bằng Unblock-File.
#>
param(
    # Gỡ TP-Arch thay vì cài
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$pluginsDir = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'
$destination = Join-Path $pluginsDir 'TPArch.bundle'

function Wait-AcadClosed {
    while (Get-Process -Name 'acad' -ErrorAction SilentlyContinue) {
        Write-Warning 'AutoCAD đang mở. Hãy LƯU bản vẽ và ĐÓNG AutoCAD, rồi bấm Enter để tiếp tục (Ctrl+C để hủy)...'
        Read-Host | Out-Null
    }
}

try {
    Wait-AcadClosed

    if ($Uninstall) {
        if (Test-Path $destination) {
            Remove-Item $destination -Recurse -Force
            Write-Host "Đã gỡ TP-Arch ($destination)." -ForegroundColor Green
        }
        else {
            Write-Host 'Máy này chưa cài TP-Arch — không có gì để gỡ.'
        }
        return
    }

    $source = Join-Path $PSScriptRoot 'TPArch.bundle'
    if (-not (Test-Path (Join-Path $source 'PackageContents.xml'))) {
        throw "Không thấy thư mục TPArch.bundle cạnh file cài đặt ($source). Hãy GIẢI NÉN toàn bộ file zip rồi chạy lại CAI-DAT.bat."
    }

    $version = ([xml](Get-Content (Join-Path $source 'PackageContents.xml') -Raw -Encoding UTF8)).ApplicationPackage.AppVersion
    Write-Host "Cài TP-Arch $version..." -ForegroundColor Cyan

    $found = @(2021..2026 | Where-Object {
            Test-Path (Join-Path $env:ProgramFiles "Autodesk\AutoCAD $_\acad.exe")
        })
    if ($found.Count -gt 0) {
        Write-Host ("  AutoCAD trên máy: " + ($found -join ', '))
    }
    else {
        Write-Warning 'Không thấy AutoCAD 2021–2026 trong C:\Program Files\Autodesk\ — vẫn cài; AutoCAD cài chỗ khác vẫn tự nạp được.'
    }

    New-Item -ItemType Directory -Path $pluginsDir -Force | Out-Null
    if (Test-Path $destination) {
        Remove-Item $destination -Recurse -Force
    }
    Copy-Item $source $destination -Recurse
    Get-ChildItem $destination -Recurse -File | Unblock-File

    Write-Host "`nXONG. Đã cài vào: $destination" -ForegroundColor Green
    Write-Host 'Mở AutoCAD → nếu hỏi "Unsigned Executable File" chọn "Always Load" → gõ TPA_PALETTE để mở bảng công cụ.'
}
catch {
    Write-Host "`nLỖI: $($_.Exception.Message)" -ForegroundColor Red
    $global:LASTEXITCODE = 1
}
