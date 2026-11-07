<#
.SYNOPSIS
  THỬ NHANH bản AI vừa làm trên web: lấy nhánh từ GitHub về máy → build → cài vào AutoCAD. Chạy qua THU-NHANH.bat.
.DESCRIPTION
  Dùng khi vibe code trên web (claude.ai…): AI đẩy code lên một nhánh GitHub, file này kéo nhánh đó về thư mục dự án
  trên máy rồi gọi tools/dev-install.ps1 của CHÍNH nhánh đó. Không cần tải zip ở Artifacts.
  Thư mục dự án trên máy chỉ là bản sao để thử — mọi thay đổi đã nằm trên GitHub; file này ghi đè bản sao bằng nhánh chọn.
.EXAMPLE
  THU-NHANH.bat                         # hiện các nhánh mới cập nhật, Enter = nhánh mới nhất
  THU-NHANH.bat claude/g1a-grid-core    # thử thẳng một nhánh
  THU-NHANH.bat main                    # quay về bản chính (đã merge)
#>
param(
    [string]$Branch,

    # Chạy cả test Core (chậm hơn ~30 giây; GitHub đã chạy test cho mỗi pull request)
    [switch]$WithTests
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8   # đọc đúng tiếng Việt trong tên commit của git
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root

function Invoke-Git {
    & git @args
    if ($LASTEXITCODE -ne 0) { throw "Lệnh git $($args -join ' ') bị lỗi." }
}

try {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
        throw 'Máy chưa cài Git. Tải ở https://git-scm.com/download/win, cài xong chạy lại.'
    }

    $isEmptyRepo = $false
    if (-not (Test-Path (Join-Path $root '.git'))) {
        Write-Host "`nThư mục chưa liên kết với GitHub — đang thiết lập lần đầu..." -ForegroundColor Yellow
        Invoke-Git init --quiet
        Invoke-Git remote add origin 'https://github.com/tinphamarc-sys/TP-Arch.git'
        $isEmptyRepo = $true
        Write-Host 'Đã liên kết. Lần đầu lấy code sẽ lâu hơn bình thường.' -ForegroundColor Yellow
    } else {
        & git rev-parse --verify --quiet HEAD 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { $isEmptyRepo = $true }
    }

    Write-Host "`n=== 1/3 Lấy danh sách nhánh từ GitHub ===" -ForegroundColor Cyan
    Invoke-Git fetch origin --prune --quiet

    if (-not $Branch) {
        $refs = @(& git for-each-ref --sort=-committerdate --count=8 `
                --format='%(refname:lstrip=3)|%(committerdate:relative)|%(contents:subject)' refs/remotes/origin |
            Where-Object { $_ -notlike 'HEAD|*' })
        if ($refs.Count -eq 0) { throw 'Không thấy nhánh nào trên GitHub.' }

        Write-Host 'Các nhánh mới cập nhật gần đây:'
        for ($i = 0; $i -lt $refs.Count; $i++) {
            $name, $when, $subject = $refs[$i] -split '\|', 3
            Write-Host ("  {0}. {1}  ({2})  {3}" -f ($i + 1), $name, $when, $subject)
        }
        $answer = Read-Host "Gõ số hoặc tên nhánh rồi Enter (Enter = 1. $(($refs[0] -split '\|')[0]))"
        if (-not $answer) { $answer = '1' }
        $Branch = if ($answer -match '^\d+$' -and [int]$answer -ge 1 -and [int]$answer -le $refs.Count) {
            ($refs[[int]$answer - 1] -split '\|')[0]
        }
        else { $answer.Trim() }
    }
    $Branch = $Branch.Trim() -replace '^origin/', ''

    & git rev-parse --verify --quiet "refs/remotes/origin/$Branch" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Không có nhánh '$Branch' trên GitHub. Kiểm tra lại tên nhánh AI đưa." }

    Write-Host "`n=== 2/3 Chuyển bản sao trên máy sang nhánh $Branch ===" -ForegroundColor Cyan
    # Bản sao trên máy không dùng để sửa tay; nếu lỡ có thay đổi thì cất vào stash (lấy lại được: git stash list).
    # Bỏ qua stash khi repo rỗng (vừa init hoặc lần trước init hỏng) — file ZIP không phải thay đổi cần giữ.
    if (-not $isEmptyRepo -and (& git status --porcelain)) {
        Write-Warning 'Thư mục có thay đổi chưa lưu lên GitHub — cất vào git stash để không mất.'
        Invoke-Git stash push --include-untracked --message "THU-NHANH $(Get-Date -Format 'yyyy-MM-dd HH:mm')"
    }
    if ($isEmptyRepo) {
        Invoke-Git checkout --quiet --force -B $Branch "origin/$Branch"
    } else {
        Invoke-Git checkout --quiet -B $Branch "origin/$Branch"
    }
    Invoke-Git log -1 --format='Bản đang thử: %h — %s (%cr)'

    Write-Host "`n=== 3/3 Build và cài vào AutoCAD ===" -ForegroundColor Cyan
    $install = Join-Path $root 'tools\dev-install.ps1'
    # Gọi script cài của CHÍNH nhánh vừa lấy (PowerShell đọc file lúc gọi → là bản sau checkout).
    # dev-install.ps1 tự in lỗi và đặt $LASTEXITCODE = 1 khi hỏng.
    $global:LASTEXITCODE = 0
    & $install -SkipTests:(-not $WithTests)
    if ($LASTEXITCODE -ne 0) { throw 'Build / cài bị lỗi — xem phía trên, gửi file artifacts\setup-log.txt cho AI.' }

    Write-Host "`nĐang thử nhánh: $Branch. Mở AutoCAD để thử. Muốn quay về bản chính: THU-NHANH.bat main" -ForegroundColor Green
}
catch {
    Write-Host "`nLỖI: $($_.Exception.Message)" -ForegroundColor Red
}
