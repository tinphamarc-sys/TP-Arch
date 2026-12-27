<#
.SYNOPSIS
  "Người máy thử": mở MỘT AutoCAD riêng với bản TP-Arch đang sửa rồi chạy kịch bản bằng chuột + phím thật, chụp ảnh, chấm đạt / không đạt (ADR-0034).
.DESCRIPTION
  An toàn cho người dùng:
  - mặc định: chuột + phím ẢO, AutoCAD thử nằm ở NỬA PHẢI màn hình chính, người dùng vẫn làm việc bình thường ở phần còn lại;
  - -Cho: chỗ khác người dùng nhường — phai | trai | tren | duoi (nửa màn hình chính) hoặc x,y,rộng,cao; nhớ trên máy cho các lần sau;
  - -ThatChuot: chuột + phím thật (cần cho kéo thả trong bảng) — chỉ chạy khi người dùng đã rời máy ít nhất -IdleMinutes phút, màn hình không khóa; chạm chuột / phím là dừng ngay
    (mã thoát 3 → thử lại sau);
  - chỉ gửi chuột / phím vào AutoCAD do script này mở, chỉ chụp cửa sổ của nó, chỉ đóng đúng nó — AutoCAD khác giữ nguyên;
  - thiết lập, thư viện nằm trong thư mục giả (TPARCH_DEV_HOME) → không đụng thư mục TP Arch thật; bản vẽ thử là bản trống hoặc bản CHÉP.
.EXAMPLE
  ./tools/robot/thu-that.ps1 dat-do                      # chạy tools/robot/kich-ban/dat-do.txt
  ./tools/robot/thu-that.ps1 dat-do -Dwg D:\Thu\A.dwg     # trên bản chép của A.dwg
  ./tools/robot/thu-that.ps1 dat-do -SkipBuild -WaitMinutes 120
  ./tools/robot/thu-that.ps1 dat-do -Cho duoi             # nửa dưới màn hình chính; các lần sau khỏi gõ lại
#>
param(
    [Parameter(Mandatory = $true, Position = 0)][string]$Scenario,
    [string]$Dwg,
    [string]$AcadVersion = '',
    [double]$IdleMinutes = 5,
    [int]$WaitMinutes = 0,
    [switch]$SkipBuild,
    [switch]$ThatChuot,
    # Giữ thư mục giả của lần trước (thử "đóng mở lại AutoCAD vẫn nhớ").
    [switch]$KeepHome,
    # Chỗ đặt AutoCAD thử khi dùng chuột ảo: phai | trai | tren | duoi | x,y,rộng,cao. Nhớ trên máy.
    [string]$Cho
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$robotRoot = Join-Path $env:LOCALAPPDATA 'TP-Arch\robot'
$script = if (Test-Path $Scenario) { (Resolve-Path $Scenario).Path } else { Join-Path $PSScriptRoot "kich-ban\$Scenario.txt" }
if (-not (Test-Path $script)) { Write-Host "Không thấy kịch bản $script"; exit 2 }

$placeFile = Join-Path $robotRoot 'cho-dat.txt'
if ($Cho) {
    if ($Cho -notmatch '^(phai|trai|tren|duoi|-?\d+,-?\d+,\d{3,},\d{3,})$') { Write-Host "Chỗ đặt lạ: $Cho — dùng phai | trai | tren | duoi | x,y,rộng,cao"; exit 2 }
    New-Item -ItemType Directory -Path $robotRoot -Force | Out-Null
    Set-Content -Path $placeFile -Value $Cho -Encoding ascii
} elseif (Test-Path $placeFile) { $Cho = (Get-Content $placeFile -TotalCount 1).Trim() }

if (-not $AcadVersion) {
    $AcadVersion = @('2026', '2025', '2024', '2023', '2022', '2021') | Where-Object { Test-Path (Join-Path $env:ProgramFiles "Autodesk\AutoCAD $_\acad.exe") } | Select-Object -First 1
}
$acad = Join-Path $env:ProgramFiles "Autodesk\AutoCAD $AcadVersion\acad.exe"
if (-not (Test-Path $acad)) { Write-Host 'Không thấy AutoCAD 2021–2026.'; exit 2 }
# Không có "cửa vào" thì AutoCAD thử nạp bản đã cài, không nạp bản đang sửa.
$installed = @($env:APPDATA, $env:ProgramData) | ForEach-Object { Join-Path $_ 'Autodesk\ApplicationPlugins\TPArch.bundle\PackageContents.xml' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $installed -or -not (Select-String -Path $installed -Pattern 'TPArch.Loader.dll' -Quiet)) { Write-Host 'Máy chưa cài TP-Arch bản có TPArch.Loader.dll — chạy THU-NHANH.bat một lần.'; exit 2 }
$buildVersion = if ([int]$AcadVersion -le 2024) { '2021' } else { $AcadVersion }

# Mỗi lúc chỉ một lượt thử trên máy (hai AI cùng chạy thì chờ nhau).
$mutex = New-Object Threading.Mutex($false, 'Local\TPArchRobot')
$held = $false
try { $held = $mutex.WaitOne([TimeSpan]::FromMinutes([Math]::Max(1, $WaitMinutes))) } catch [Threading.AbandonedMutexException] { $held = $true }
if (-not $held) { Write-Host 'Máy đang có lượt thử khác.'; exit 3 }

$started = $null
try {
    $exe = Join-Path $root 'artifacts\robot\exe\TPArch.Robot.exe'
    $probe = Join-Path $root "artifacts\robot\probe\acad$buildVersion\TPArch.Module.ZzProbe.dll"
    if (-not $SkipBuild) {
        & (Join-Path $root 'tools\build.ps1') -AcadVersion $buildVersion
        dotnet build (Join-Path $PSScriptRoot 'Probe\TPArch.Module.ZzProbe.csproj') "-p:AcadVersion=$buildVersion" --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw 'Build đầu dò lỗi.' }
        dotnet build (Join-Path $PSScriptRoot 'Robot\TPArch.Robot.csproj') --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw 'Build người máy lỗi.' }
    }

    # ---- chờ người dùng rời máy
    $deadline = (Get-Date).AddMinutes($WaitMinutes)
    while ($ThatChuot) {
        $idle, $lock = (& $exe ranh) -split ';'
        if ($lock -eq 'mo' -and [double]$idle -ge $IdleMinutes * 60) { break }
        if ((Get-Date) -ge $deadline) {
            if ($lock -ne 'mo') { Write-Host 'Màn hình đang khóa — không thử được.' } else { Write-Host "Người dùng đang dùng máy (mới rời $idle giây)." }
            exit 3
        }
        Start-Sleep -Seconds 20
    }

    # Hết chỗ giữa chừng thì AutoCAD treo và kết quả sai.
    $free = (Get-PSDrive ($env:LOCALAPPDATA.Substring(0, 1))).Free / 1GB
    if ($free -lt 5) { Write-Host ("Ổ đĩa chỉ còn {0:0.0} GB trống — cần ít nhất 5 GB." -f $free); exit 2 }

    # ---- bản thử riêng + thư mục giả
    $name = [IO.Path]::GetFileNameWithoutExtension($script)
    $run = Join-Path $robotRoot ("{0:yyyyMMdd-HHmmss}-{1}" -f (Get-Date), $name)
    $hot = Join-Path $run 'ban-thu'
    New-Item -ItemType Directory -Path $hot -Force | Out-Null
    Get-ChildItem (Join-Path $root "artifacts\bin\Debug\acad$buildVersion") -File | Where-Object { $_.Extension -in '.dll', '.pdb', '.json' } | Copy-Item -Destination $hot
    Copy-Item $probe $hot
    Copy-Item (Join-Path $root 'standards') (Join-Path $hot 'standards') -Recurse
    $fakeHome = Join-Path $robotRoot 'nha-gia'
    if (-not $KeepHome -and (Test-Path $fakeHome)) { Remove-Item $fakeHome -Recurse -Force }
    New-Item -ItemType Directory -Path $fakeHome -Force | Out-Null

    $arguments = @('/nologo')
    if ($Dwg) {
        $copy = Join-Path $run ([IO.Path]::GetFileName($Dwg))
        Copy-Item $Dwg $copy
        $arguments += "`"$copy`""
    } else {
        $arguments += @('/t', 'acadiso.dwt')
    }

    $pipe = 'tparch-robot-' + [Guid]::NewGuid().ToString('N')
    $env:TPARCH_DEV_BIN = $hot; $env:TPARCH_DEV_HOME = $fakeHome; $env:TPARCH_ROBOT = $pipe
    if (-not $ThatChuot) { $env:TPARCH_ROBOT_AO = '1' }
    try { $started = Start-Process -FilePath $acad -ArgumentList $arguments -WindowStyle Minimized -WorkingDirectory $run -PassThru }
    finally { 'TPARCH_DEV_BIN', 'TPARCH_DEV_HOME', 'TPARCH_ROBOT', 'TPARCH_ROBOT_AO' | ForEach-Object { Remove-Item "Env:\$_" -ErrorAction SilentlyContinue } }

    $hands = if ($ThatChuot) { @('that') } elseif ($Cho) { @('ao', $Cho) } else { @('ao') }
    & $exe $script $started.Id $pipe $run $fakeHome @hands
    $code = $LASTEXITCODE
    Write-Host "Kết quả + ảnh: $run"
    exit $code
} catch {
    Write-Host "Hỏng: $($_.Exception.Message)"
    exit 2
} finally {
    if ($started -and -not $started.HasExited) {
        Stop-Process -Id $started.Id -Force -ErrorAction SilentlyContinue
        $started.WaitForExit(15000) | Out-Null
    }
    if ($run -and (Test-Path (Join-Path $run 'ban-thu'))) { Start-Sleep 1; Remove-Item (Join-Path $run 'ban-thu') -Recurse -Force -ErrorAction SilentlyContinue }
    # Giữ 20 lần thử gần nhất.
    Get-ChildItem $robotRoot -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d{8}-' } | Sort-Object Name -Descending | Select-Object -Skip 20 |
        ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
    if ($held) { $mutex.ReleaseMutex() }
}
