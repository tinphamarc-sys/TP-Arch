using System;
using System.Linq;
using System.Text;

namespace TPArch.Core.Updates
{
    /// <summary>Kết quả lần cài trước đọc từ apply.log: đang chờ / xong / lỗi (+ lý do).</summary>
    public enum ApplyState
    {
        None,
        Waiting,
        Done,
        Failed,
    }

    /// <summary>
    /// Lệnh PowerShell thay gói TPArch.bundle sau khi AutoCAD đóng (ADR-0014; sửa 02/11 — người dùng báo tắt / mở AutoCAD vẫn bản cũ):
    /// - chạy NGAY khi tải xong + mỗi lần mở AutoCAD còn bản chờ cài (không đợi AutoCAD gọi Terminate lúc đóng — có máy không gọi / tiến trình con bị đóng theo);
    /// - script truyền bằng <c>-EncodedCommand</c> (chính sách chặn file .ps1 không áp dụng), tiến trình chờ tạo qua WMI <c>Win32_Process.Create</c> để
    ///   KHÔNG là con của acad.exe (AutoCAD đóng không kéo theo); một khóa mutex → chỉ một tiến trình chờ;
    /// - ghi mã tiến trình acad.exe đang chờ (và mỗi lần đổi) vào log — 03/11: tắt / mở lại nhanh, acad.exe cũ chưa thoát hẳn thì gói không thay được, log cho biết vì sao;
    /// - chờ mọi acad.exe thoát (kiểm lại sau 2 giây) → đổi tên gói cũ → chép gói mới → bỏ dấu tải từ Internet → xóa gói cũ; lỗi → trả gói cũ, ghi log.
    /// Thuần (chỉ dựng chuỗi) — test <c>UpdateApplyScriptTests</c>.
    /// </summary>
    public static class UpdateApplyScript
    {
        public const string MutexName = @"Global\TPArchUpdate";

        /// <summary>Chuỗi PowerShell trong nháy đơn ('…', nháy đơn bên trong nhân đôi).</summary>
        public static string Quote(string value) => "'" + (value ?? string.Empty).Replace("'", "''") + "'";

        /// <summary>Giá trị cho <c>powershell -EncodedCommand</c>: Base64 của UTF-16LE.</summary>
        public static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script ?? string.Empty));

        /// <summary>Script chờ AutoCAD đóng rồi thay gói <paramref name="target"/> bằng <paramref name="source"/>; ghi từng bước vào <paramref name="log"/>.</summary>
        public static string Applier(string source, string target, string log, int waitDays = 3) =>
            "$ErrorActionPreference = 'Stop'\n"
            + "$Source = " + Quote(source) + "\n"
            + "$Target = " + Quote(target) + "\n"
            + "$Log = " + Quote(log) + "\n"
            + "function Write-Log([string]$t) { Add-Content -Path $Log -Value ((Get-Date -Format s) + ' ' + $t) -Encoding UTF8 }\n"
            + "$mutex = New-Object System.Threading.Mutex($false, " + Quote(MutexName) + ")\n"
            + "if (-not $mutex.WaitOne(0)) { exit }\n"
            + "$backup = $Target + '.old'\n"
            + "try {\n"
            + "  function Get-Acad { (@(Get-Process -Name 'acad' -ErrorAction SilentlyContinue | ForEach-Object { $_.Id }) | Sort-Object) -join ',' }\n"
            + "  $seen = Get-Acad\n"
            + "  Write-Log ('waiting acad ' + $seen)\n"
            + "  $deadline = (Get-Date).AddDays(" + waitDays + ")\n"
            + "  while ($true) {\n"
            + "    $now = Get-Acad\n"
            + "    if ($now -eq '') {\n"
            + "      Start-Sleep -Seconds 2\n"
            + "      if ((Get-Acad) -eq '') { break }\n"
            + "      continue\n"
            + "    }\n"
            + "    if ($now -ne $seen) { Write-Log ('acad ' + $now); $seen = $now }\n"
            + "    if ((Get-Date) -gt $deadline) { Write-Log 'stopped'; exit }\n"
            + "    Start-Sleep -Seconds 2\n"
            + "  }\n"
            + "  if (-not (Test-Path (Join-Path $Source 'PackageContents.xml'))) { throw 'update package missing' }\n"
            + "  if (Test-Path $backup) { Remove-Item $backup -Recurse -Force }\n"
            + "  if (Test-Path $Target) { Rename-Item -Path $Target -NewName (Split-Path $backup -Leaf) }\n"
            + "  Copy-Item -Path $Source -Destination $Target -Recurse\n"
            + "  Get-ChildItem $Target -Recurse -File | Unblock-File\n"
            + "  Remove-Item $backup -Recurse -Force -ErrorAction SilentlyContinue\n"
            + "  Write-Log 'ok'\n"
            + "}\n"
            + "catch {\n"
            + "  if (-not (Test-Path (Join-Path $Target 'PackageContents.xml')) -and (Test-Path $backup)) {\n"
            + "    if (Test-Path $Target) { Remove-Item $Target -Recurse -Force -ErrorAction SilentlyContinue }\n"
            + "    Rename-Item -Path $backup -NewName (Split-Path $Target -Leaf)\n"
            + "  }\n"
            + "  Write-Log ('error ' + $_.Exception.Message)\n"
            + "}\n"
            + "finally { $mutex.ReleaseMutex() }\n";

        /// <summary>Dòng lệnh chạy <paramref name="script"/> ẩn: <c>"powershell.exe" -NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand …</c>.</summary>
        public static string CommandLine(string powershell, string script) =>
            "\"" + powershell + "\" -NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + Encode(script);

        /// <summary>
        /// Script ngắn (tiến trình con của AutoCAD) tạo tiến trình chạy <paramref name="applier"/> qua WMI — tiến trình mới không thuộc AutoCAD; WMI lỗi → Start-Process.
        /// </summary>
        public static string Launcher(string powershell, string applier)
        {
            string line = CommandLine(powershell, applier);
            string args = line.Substring(line.IndexOf(" -NoProfile", StringComparison.Ordinal) + 1);
            return "$line = " + Quote(line) + "\n"
                + "try {\n"
                + "  $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $line }\n"
                + "  if ($r.ReturnValue -ne 0) { throw ('Win32_Process.Create ' + $r.ReturnValue) }\n"
                + "}\n"
                + "catch {\n"
                + "  Start-Process -FilePath " + Quote(powershell) + " -ArgumentList " + Quote(args) + " -WindowStyle Hidden\n"
                + "}\n";
        }

        /// <summary>Dòng cuối apply.log → trạng thái + lý do lỗi.</summary>
        public static ApplyState ReadLog(string? logText, out string reason)
        {
            reason = string.Empty;
            string last = (logText ?? string.Empty).Replace("\r\n", "\n").Split('\n')
                .Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? string.Empty;
            if (last.Length == 0)
            {
                return ApplyState.None;
            }

            // Dòng mới: "<giờ> ok|error …|waiting"; bản 0.2.1 ghi "ok …" / "error …" không có giờ.
            int space = last.IndexOf(' ');
            bool bare = last.StartsWith("ok", StringComparison.OrdinalIgnoreCase) || last.StartsWith("error", StringComparison.OrdinalIgnoreCase);
            string body = bare || space <= 0 ? last : last.Substring(space + 1).Trim();
            if (body.StartsWith("ok", StringComparison.OrdinalIgnoreCase))
            {
                return ApplyState.Done;
            }

            if (body.StartsWith("error", StringComparison.OrdinalIgnoreCase))
            {
                reason = body.Substring(5).Trim();
                return ApplyState.Failed;
            }

            return ApplyState.Waiting;
        }
    }
}
