using System;
using System.Text;
using TPArch.Core.Updates;
using Xunit;

namespace TPArch.Core.Tests.Updates
{
    /// <summary>Lệnh thay gói sau khi AutoCAD đóng (sửa 02/11: tắt / mở AutoCAD vẫn bản cũ).</summary>
    public class UpdateApplyScriptTests
    {
        [Fact]
        public void Quote_Doubles_Single_Quotes()
        {
            Assert.Equal("'C:\\Users\\O''Brien\\x'", UpdateApplyScript.Quote("C:\\Users\\O'Brien\\x"));
        }

        [Fact]
        public void Encode_Is_Base64_Of_Utf16()
        {
            string encoded = UpdateApplyScript.Encode("Write-Host 'Tường'");

            Assert.Equal("Write-Host 'Tường'", Encoding.Unicode.GetString(Convert.FromBase64String(encoded)));
        }

        [Fact]
        public void Applier_Embeds_Paths_Waits_For_Acad_And_Uses_Mutex()
        {
            string script = UpdateApplyScript.Applier(@"C:\L\Update\0.2.3\TPArch.bundle", @"C:\R\ApplicationPlugins\TPArch.bundle", @"C:\L\apply.log");

            Assert.Contains(@"$Source = 'C:\L\Update\0.2.3\TPArch.bundle'", script);
            Assert.Contains(@"$Target = 'C:\R\ApplicationPlugins\TPArch.bundle'", script);
            Assert.Contains("Get-Process -Name 'acad'", script);
            Assert.Contains("Write-Log ('waiting acad ' + $seen)", script);
            Assert.Contains("Write-Log ('acad ' + $now)", script);
            Assert.Contains(UpdateApplyScript.MutexName, script);
            Assert.Contains("Write-Log 'ok'", script);
            Assert.DoesNotContain("param(", script);
        }

        [Fact]
        public void Launcher_Creates_Detached_Process_With_Encoded_Applier()
        {
            const string ps = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe";
            string launcher = UpdateApplyScript.Launcher(ps, "Write-Log 'x'");

            Assert.Contains("Win32_Process", launcher);
            Assert.Contains("-EncodedCommand " + UpdateApplyScript.Encode("Write-Log 'x'"), launcher);
            Assert.Contains("Start-Process -FilePath '" + ps + "'", launcher);
            Assert.StartsWith("\"" + ps + "\" -NoProfile", UpdateApplyScript.CommandLine(ps, "x"));
        }

        [Theory]
        [InlineData("", ApplyState.None, "")]
        [InlineData("2026-11-02T10:00:00 waiting\r\n", ApplyState.Waiting, "")]
        [InlineData("2026-11-02T10:00:00 waiting\r\n2026-11-02T10:05:00 ok\r\n", ApplyState.Done, "")]
        [InlineData("2026-11-02T10:00:00 waiting\n2026-11-02T10:05:00 error Access denied\n", ApplyState.Failed, "Access denied")]
        [InlineData("error old format\n", ApplyState.Failed, "old format")]
        [InlineData("2026-11-03T13:21:33 waiting acad 4120\n2026-11-03T13:22:05 acad 4120,7788\n", ApplyState.Waiting, "")]
        public void Reads_Last_Log_Line(string log, ApplyState expected, string reason)
        {
            Assert.Equal(expected, UpdateApplyScript.ReadLog(log, out string got));
            Assert.Equal(reason, got);
        }
    }
}
