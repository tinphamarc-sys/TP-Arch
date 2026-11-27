<#
.SYNOPSIS
  Thử bản TP-Arch đang sửa trong MỘT AutoCAD riêng — AutoCAD đang làm việc giữ nguyên, không phải tắt.
.DESCRIPTION
  1. Test Core (dotnet test) → 2. build → 3. chép bản build sang thư mục riêng (artifacts\thu-song-song\<giờ>) →
  4. đóng AutoCAD thử LẦN TRƯỚC (chỉ tiến trình do script này mở, nhận theo mã tiến trình đã ghi) → 5. mở AutoCAD thử mới.
  AutoCAD thử nạp bản vừa build nhờ biến TPARCH_DEV_BIN (TPArch.Loader.dll trong gói cài đọc biến này); AutoCAD mở bình thường
  không có biến → vẫn nạp bản đã cài. Lỗi test / build → dừng, AutoCAD thử cũ vẫn mở.
  File bản vẽ thử nhớ trong %AppData%\TPArch\thu-song-song.txt (lần đầu: kéo thả file .dwg vào THU-SONG-SONG.bat).
  AutoCAD thử bị đóng ngang → bấm Ctrl+S trong AutoCAD thử trước khi chạy lại nếu muốn giữ thay đổi.
.EXAMPLE
  ./tools/thu-song-song.ps1                              # file thử lần trước, AutoCAD mới nhất trên máy
  ./tools/thu-song-song.ps1 'D:\Thu\Test.dwg'            # đổi file thử (nhớ cho lần sau)
  ./tools/thu-song-song.ps1 -SkipTest -AcadVersion 2021
  ./tools/thu-song-song.ps1 -SkipTest -Script 'C:\Tam\thu.scr'   # AI thử tự động: chạy file script AutoCAD sau khi mở (không lưu file thử)
  ./tools/thu-song-song.ps1 -SkipTest -Script 'C:\Tam\thu.scr' -Background   # như trên, AutoCAD thử mở thu nhỏ — không chiếm màn hình người dùng
#>
param(
    [Parameter(Position = 0)]
    [string]$Dwg,

    # Script AutoCAD (.scr) chạy ngay sau khi AutoCAD thử mở bản vẽ — để AI chạy lệnh + ghi kết quả ra file mà không cần bấm tay.
    [string]$Script,

    [ValidateSet('', '2021', '2022', '2023', '2024', '2025', '2026')]
    [string]$AcadVersion = '',

    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    [switch]$SkipTest,

    [switch]$SkipBuild,

    # AI thử ngầm (người dùng 27/11: "mở cad chụp ngầm để màn hình tôi làm việc khác"): AutoCAD thử mở THU NHỎ, không chiếm màn hình — xem kết quả bằng in ra PNG / đọc dòng lệnh.
    [switch]$Background
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$work = Join-Path $root 'artifacts\thu-song-song'
$pidFile = Join-Path $work 'acad.json'
$memory = Join-Path $env:APPDATA 'TPArch\thu-song-song.txt'
$devVariable = 'TPARCH_DEV_BIN'

function Step([string]$text) { Write-Host "`n$text" -ForegroundColor Yellow }
function Fail([string]$text) { Write-Host "`n$text" -ForegroundColor Red; exit 1 }

# ------------------------------------------------------------------ AutoCAD + file thử
if (-not $AcadVersion) {
    $AcadVersion = @('2026', '2025', '2024', '2023', '2022', '2021') |
        Where-Object { Test-Path (Join-Path $env:ProgramFiles "Autodesk\AutoCAD $_\acad.exe") } | Select-Object -First 1
    if (-not $AcadVersion) {
        Fail 'Không thấy AutoCAD 2021–2026 trong Program Files.'
    }
}
$acad = Join-Path $env:ProgramFiles "Autodesk\AutoCAD $AcadVersion\acad.exe"
if (-not (Test-Path $acad)) {
    Fail "Không thấy $acad."
}
$buildVersion = if ([int]$AcadVersion -le 2024) { '2021' } else { $AcadVersion }

if ($Dwg) {
    $Dwg = $Dwg.Trim('"')
    New-Item -ItemType Directory -Path (Split-Path $memory) -Force | Out-Null
    [IO.File]::WriteAllText($memory, $Dwg, (New-Object Text.UTF8Encoding($false)))
} elseif (Test-Path $memory) {
    $Dwg = (Get-Content $memory -Raw -Encoding UTF8).Trim()
}
if ($Dwg -and -not (Test-Path $Dwg)) {
    Write-Host "Không thấy file thử $Dwg — mở AutoCAD với bản vẽ trống." -ForegroundColor DarkYellow
    $Dwg = ''
}

Write-Host '============================================================' -ForegroundColor Cyan
Write-Host "  TP-Arch thử song song — AutoCAD $AcadVersion (bản build $buildVersion, $Configuration)" -ForegroundColor Cyan
Write-Host '  AutoCAD đang làm việc giữ nguyên.' -ForegroundColor Cyan
Write-Host '============================================================' -ForegroundColor Cyan

# ------------------------------------------------------------------ Gói cài có cửa vào TPArch.Loader chưa
$installed = @(
    (Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\TPArch.bundle\PackageContents.xml'),
    (Join-Path $env:ProgramData 'Autodesk\ApplicationPlugins\TPArch.bundle\PackageContents.xml')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($installed -and -not (Select-String -Path $installed -Pattern 'TPArch.Loader.dll' -Quiet)) {
    Fail ("Bản TP-Arch đã cài ($installed) là bản cũ: AutoCAD thử sẽ nạp bản cài, KHÔNG nạp bản vừa build.`n" +
        'Làm MỘT lần: tắt hết AutoCAD → chạy THU-NHANH.bat (nhánh đang thử) → chạy lại file này.')
}

# ------------------------------------------------------------------ 1. Test Core
if ($SkipTest) {
    Step '[1/5] Bỏ qua test (-SkipTest).'
} else {
    Step '[1/5] Test Core (không cần AutoCAD)...'
    & dotnet test (Join-Path $root 'tests\TPArch.Core.Tests') --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        Fail 'Có test KHÔNG đạt — dừng, AutoCAD thử cũ vẫn mở.'
    }
}

# ------------------------------------------------------------------ 2. Build
if ($SkipBuild) {
    Step '[2/5] Bỏ qua build (-SkipBuild).'
} else {
    Step "[2/5] Build cho AutoCAD $buildVersion..."
    try {
        & (Join-Path $PSScriptRoot 'build.ps1') -AcadVersion $buildVersion -Configuration $Configuration
    } catch {
        Fail "Build lỗi — dừng, AutoCAD thử cũ vẫn mở. $($_.Exception.Message)"
    }
}

# ------------------------------------------------------------------ 3. Chép bản build sang thư mục riêng
# AutoCAD thử khóa DLL đang chạy → mỗi lần một thư mục mới, artifacts\bin luôn build lại được.
Step '[3/5] Chép bản build...'
$output = Join-Path $root "artifacts\bin\$Configuration\acad$buildVersion"
if (-not (Test-Path (Join-Path $output 'TPArch.Plugin.dll'))) {
    Fail "Chưa có bản build ở $output."
}
$hot = Join-Path $work (Get-Date -Format 'yyyyMMdd-HHmmss')
New-Item -ItemType Directory -Path $hot -Force | Out-Null
Get-ChildItem $output -File | Where-Object { $_.Extension -in '.dll', '.pdb', '.json' } | Copy-Item -Destination $hot
# Plugin đọc standards\ cạnh TPArch.Plugin.dll (như trong gói cài).
Copy-Item (Join-Path $root 'standards') (Join-Path $hot 'standards') -Recurse
Write-Host "  $hot"

# ------------------------------------------------------------------ 4. Đóng AutoCAD thử lần trước (chỉ đúng tiến trình đã ghi)
Step '[4/5] Đóng AutoCAD thử lần trước...'
$previous = $null
if (Test-Path $pidFile) {
    try {
        $saved = Get-Content $pidFile -Raw | ConvertFrom-Json
        $process = Get-Process -Id ([int]$saved.Id) -ErrorAction SilentlyContinue
        if ($process -and $process.ProcessName -eq 'acad' -and $process.StartTime.ToString('o') -eq $saved.StartTime) {
            $previous = $process
        }
    } catch {
        $previous = $null
    }
}
if ($previous) {
    Write-Host "  Đóng AutoCAD thử (PID $($previous.Id))."
    Stop-Process -Id $previous.Id -Force
    $previous.WaitForExit(15000) | Out-Null
} else {
    Write-Host '  Không có AutoCAD thử nào đang mở.' -ForegroundColor DarkGray
}

# ------------------------------------------------------------------ 5. Mở AutoCAD thử
Step "[5/5] Mở AutoCAD $AcadVersion thử..."
$arguments = @('/nologo')
$extra = if ($Script) { Get-Content $Script -Raw } else { '' }
if (-not $installed) {
    # Máy chưa cài TP-Arch: không có cửa vào → NETLOAD thẳng bản vừa chép (+ script thử nếu có — AutoCAD chỉ nhận một /b).
    $loader = Join-Path $hot 'load.scr'
    $plugin = (Join-Path $hot 'TPArch.Plugin.dll').Replace('\', '/')
    [IO.File]::WriteAllText($loader, "(command `"_.NETLOAD`" `"$plugin`")`r`n$extra", (New-Object Text.UTF8Encoding($false)))
    $arguments += @('/b', "`"$loader`"")
} elseif ($Script) {
    $arguments += @('/b', "`"$Script`"")
}
if ($Dwg) {
    $arguments += "`"$Dwg`""
}

$env:TPARCH_DEV_BIN = $hot
try {
    $style = if ($Background) { 'Minimized' } else { 'Normal' }
    $started = Start-Process -FilePath $acad -ArgumentList $arguments -WindowStyle $style -PassThru
} finally {
    Remove-Item "Env:\$devVariable" -ErrorAction SilentlyContinue
}
@{ Id = $started.Id; StartTime = $started.StartTime.ToString('o') } | ConvertTo-Json | Set-Content $pidFile -Encoding UTF8

# Dọn bản chép cũ (bản AutoCAD khác còn khóa thì để lần sau).
Get-ChildItem $work -Directory | Where-Object { $_.FullName -ne $hot } |
    ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }

Write-Host ''
Write-Host "Xong — AutoCAD thử đang mở (PID $($started.Id)). Dòng lệnh hiện 'TP-Arch bản thử: …' là đúng bản vừa build." -ForegroundColor Green
if ($Dwg) {
    Write-Host "  File thử: $Dwg" -ForegroundColor DarkGray
}
Write-Host '  Sửa code xong chạy lại file này. Muốn giữ thay đổi trong file thử thì Ctrl+S trước.' -ForegroundColor DarkGray
