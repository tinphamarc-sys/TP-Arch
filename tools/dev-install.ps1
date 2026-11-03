<#
.SYNOPSIS
  MỘT BƯỚC cho máy dev: cài .NET SDK (nếu thiếu) → test → build cho các AutoCAD có trên máy → cài TPArch.bundle
  vào %AppData%\Autodesk\ApplicationPlugins. Sau đó chỉ cần MỞ AUTOCAD là TP-Arch tự nạp.
.DESCRIPTION
  Chạy bằng cách bấm đúp file CAI-DAT-TP-ARCH.bat ở thư mục gốc dự án.
  Không cần quyền Administrator (.NET SDK cài vào %LocalAppData%\Microsoft\dotnet nếu máy chưa có).
  Nhật ký đầy đủ: artifacts\setup-log.txt — gửi file này cho Claude khi có lỗi.
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    # Bỏ qua chạy test (nhanh hơn)
    [switch]$SkipTests,

    # Mở AutoCAD ngay sau khi cài xong
    [switch]$Launch
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
$log = Join-Path $artifacts 'setup-log.txt'
Start-Transcript -Path $log -Force | Out-Null

function Step([string]$text) { Write-Host "`n=== $text ===" -ForegroundColor Cyan }

try {
    # ------------------------------------------------------------------ 1. .NET SDK
    Step '1/6 Kiểm tra .NET SDK (cần bản 8 trở lên)'
    $localDotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
    if (Test-Path (Join-Path $localDotnet 'dotnet.exe')) {
        $env:PATH = "$localDotnet;$env:PATH"
        $env:DOTNET_ROOT = $localDotnet
    }

    function Test-Sdk {
        try {
            $sdks = & dotnet --list-sdks 2>$null
            return [bool]($sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 8 })
        }
        catch { return $false }
    }

    if (-not (Test-Sdk)) {
        Write-Host 'Chưa có .NET SDK 8 — đang tải và cài vào thư mục người dùng (không cần quyền admin)...'
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $installer = Join-Path $env:TEMP 'dotnet-install.ps1'
        Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installer -UseBasicParsing
        & $installer -Channel 8.0 -InstallDir $localDotnet -NoPath
        $env:PATH = "$localDotnet;$env:PATH"
        $env:DOTNET_ROOT = $localDotnet

        # Lưu PATH cho các lần sau (biến môi trường của người dùng)
        $userPath = [Environment]::GetEnvironmentVariable('PATH', 'User')
        if (-not $userPath -or $userPath -notlike "*$localDotnet*") {
            [Environment]::SetEnvironmentVariable('PATH', "$localDotnet;$userPath", 'User')
        }
        [Environment]::SetEnvironmentVariable('DOTNET_ROOT', $localDotnet, 'User')

        if (-not (Test-Sdk)) { throw 'Cài .NET SDK không thành công — xem nhật ký phía trên.' }
    }
    & dotnet --version
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'

    # ------------------------------------------------------------------ 2. Cấu hình Claude Code (một lần)
    Step '2/6 Cấu hình Claude Code'
    $claudeSetup = Join-Path $root 'setup\install-claude-config.ps1'
    if (Test-Path (Join-Path $root 'setup\claude-config')) {
        & $claudeSetup
    }
    else {
        Write-Host 'Đã cài từ trước — bỏ qua.'
    }

    # ------------------------------------------------------------------ 3. Tìm AutoCAD trên máy
    Step '3/6 Tìm AutoCAD trên máy'
    $installed = @{}
    foreach ($year in 2021..2026) {
        $dir = Join-Path $env:ProgramFiles "Autodesk\AutoCAD $year\"
        if (Test-Path (Join-Path $dir 'accoremgd.dll')) {
            $installed[$year] = $dir
            Write-Host "  Có AutoCAD $year — $dir"
        }
    }
    if ($installed.Count -eq 0) {
        throw 'Không thấy AutoCAD 2021–2026 trong C:\Program Files\Autodesk\. Nếu cài chỗ khác, báo Claude đường dẫn.'
    }

    # Bản build "2021" (net48) chạy cho AutoCAD 2021–2024. DLL tham chiếu AutoCAD lấy từ gói NuGet đúng phiên bản (ADR-0008),
    # nên chỉ cần biết máy có những nhóm phiên bản nào để build.
    $targets = [ordered]@{}
    if (2021..2024 | Where-Object { $installed.ContainsKey($_) }) { $targets['2021'] = $true }
    foreach ($year in 2025, 2026) {
        if ($installed.ContainsKey($year)) { $targets["$year"] = $true }
    }

    # ------------------------------------------------------------------ 4. Test phần tính toán
    Step '4/6 Test phần tính toán (Core)'
    if ($SkipTests) {
        Write-Host 'Bỏ qua (-SkipTests).'
    }
    else {
        & dotnet test (Join-Path $root 'tests\TPArch.Core.Tests\TPArch.Core.Tests.csproj') --nologo -v minimal
        if ($LASTEXITCODE -ne 0) {
            Write-Warning 'Có test KHÔNG đạt — vẫn tiếp tục build để thử trong AutoCAD. Gửi artifacts\setup-log.txt cho Claude.'
        }
    }

    # ------------------------------------------------------------------ 5. Build
    Step '5/6 Build'
    $solution = Join-Path $root 'TPArch.sln'
    foreach ($entry in $targets.GetEnumerator()) {
        Write-Host "`n-- Build cho AutoCAD $($entry.Key)" -ForegroundColor Yellow
        & dotnet build $solution -c $Configuration "-p:AcadVersion=$($entry.Key)" --nologo -v minimal
        if ($LASTEXITCODE -ne 0) {
            Write-Warning 'Nếu lỗi là NU1100 / NU1301 (không tải được gói NuGet): kiểm tra máy có mạng, mở được https://api.nuget.org trên trình duyệt; mạng công ty chặn thì nhờ IT mở trang đó.'
            throw "Build cho AutoCAD $($entry.Key) bị lỗi — gửi artifacts\setup-log.txt cho Claude."
        }
    }

    # ------------------------------------------------------------------ 6. Đóng gói + cài .bundle
    Step '6/6 Cài TP-Arch để AutoCAD tự nạp khi mở'
    $running = Get-Process -Name 'acad' -ErrorAction SilentlyContinue
    if ($running) {
        Write-Warning 'AutoCAD đang mở. Hãy LƯU bản vẽ và ĐÓNG AutoCAD, rồi bấm Enter để tiếp tục...'
        Read-Host | Out-Null
        if (Get-Process -Name 'acad' -ErrorAction SilentlyContinue) { throw 'AutoCAD vẫn đang mở — chưa cài được.' }
    }

    & (Join-Path $PSScriptRoot 'pack-bundle.ps1') -Configuration $Configuration
    $source = Join-Path $artifacts 'bundle\TPArch.bundle'
    $pluginsDir = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'
    $destination = Join-Path $pluginsDir 'TPArch.bundle'
    New-Item -ItemType Directory -Path $pluginsDir -Force | Out-Null
    if (Test-Path $destination) { Remove-Item $destination -Recurse -Force }
    Copy-Item $source $destination -Recurse
    Write-Host "Đã cài: $destination" -ForegroundColor Green

    Write-Host "`nXONG. Mở AutoCAD là TP-Arch tự nạp. Gõ TPA_PALETTE để mở bảng công cụ." -ForegroundColor Green
    Write-Host 'Danh sách việc cần thử: docs\user-guide\test-autocad-2021.md (mục F).'

    if ($Launch) {
        $first = ($installed.Keys | Sort-Object | Select-Object -First 1)
        Start-Process (Join-Path $installed[$first] 'acad.exe')
    }
}
catch {
    Write-Host "`nLỖI: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "Gửi file này cho Claude: $log" -ForegroundColor Red
    $global:LASTEXITCODE = 1
}
finally {
    Stop-Transcript | Out-Null
}
