<#
  Hook "Stop" của Claude Code (.claude/settings.json).
  Nếu có thay đổi chưa commit trong src/Core hoặc tests → chạy test Core.
  Test đỏ → exit 2: Claude Code nhận thông báo và phải sửa tiếp thay vì kết thúc.
#>
$ErrorActionPreference = 'Continue'

$raw = [Console]::In.ReadToEnd()
$payload = $null
try { $payload = $raw | ConvertFrom-Json } catch { }
if ($payload -and $payload.stop_hook_active) {
    exit 0   # đã chặn một lần trong lượt này — không lặp vô hạn
}

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
Set-Location $root

$changed = $true
if (Get-Command git -ErrorAction SilentlyContinue) {
    $status = git status --porcelain -- src/Core tests 2>$null
    if ($LASTEXITCODE -eq 0) {
        $changed = -not [string]::IsNullOrWhiteSpace(($status -join ''))
    }
}
if (-not $changed) {
    exit 0
}

$output = dotnet test tests/TPArch.Core.Tests/TPArch.Core.Tests.csproj --nologo -v q 2>&1
if ($LASTEXITCODE -ne 0) {
    [Console]::Error.WriteLine('Test Core (tests/TPArch.Core.Tests) đang ĐỎ — sửa cho xanh trước khi kết thúc:')
    $output | Select-Object -Last 40 | ForEach-Object { [Console]::Error.WriteLine($_) }
    exit 2
}
exit 0
