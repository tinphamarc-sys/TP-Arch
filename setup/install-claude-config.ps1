<#
  Chạy MỘT LẦN sau khi tải khung TP-Arch về:  ./setup/install-claude-config.ps1
  Chép cấu hình Claude Code (rules, skills, agents, hooks) vào .claude/ và CI vào .github/,
  rồi xóa thư mục tạm setup/claude-config.
  (Hai thư mục này được bảo vệ nên Claude không ghi trực tiếp từ xa được.)
#>
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$source = Join-Path $PSScriptRoot 'claude-config'

if (-not (Test-Path $source)) {
    Write-Host 'Không còn setup/claude-config — có vẻ đã cài rồi.' -ForegroundColor Yellow
    exit 0
}

$pairs = @(
    @{ From = Join-Path $source 'claude'; To = Join-Path $root '.claude' },
    @{ From = Join-Path $source 'github'; To = Join-Path $root '.github' }
)

foreach ($pair in $pairs) {
    New-Item -ItemType Directory -Path $pair.To -Force | Out-Null
    Copy-Item -Path (Join-Path $pair.From '*') -Destination $pair.To -Recurse -Force
    Write-Host "Đã chép -> $($pair.To)" -ForegroundColor Green
}

Remove-Item $source -Recurse -Force
Write-Host 'Xong. Có thể xóa luôn file setup/install-claude-config.ps1 nếu muốn.' -ForegroundColor Green
