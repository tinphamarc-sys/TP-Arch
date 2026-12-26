using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace TPArch.Core.Tests.Repo
{
    /// <summary>
    /// Chặn lỗi 26/12 (xóa một tường, bảng thống kê đã đúng sẵn → Ctrl+Z phải bấm hai lần): lệnh tool tự gửi theo thao tác của người dùng phải luôn để lại bước UNDO có nội dung.
    /// Mọi lệnh gửi qua <c>EditSync.SendFollowUp</c> / <c>RegisterLast</c> / <c>AfterBlockEdit</c> chạy trong khung <c>Run</c> của module (khung gọi <c>EditSync.KeepFollowUp</c>),
    /// hoặc tự gọi <c>KeepFollowUp</c> / <c>TakeScope</c>.
    /// </summary>
    public sealed class FollowUpRepoTests
    {
        private static readonly Regex ConstPattern = new Regex(@"const\s+string\s+(\w+)\s*=\s*([^;]+);", RegexOptions.Compiled);
        private static readonly Regex ClassPattern = new Regex(@"class\s+(\w+)", RegexOptions.Compiled);
        private static readonly Regex MethodPattern = new Regex(@"\[CommandMethod\(\s*(""\w+""|[\w\.]+)", RegexOptions.Compiled);
        private static readonly Regex SentPattern = new Regex(@"(?:SendFollowUp\(\s*[\w\.]+\s*,|RegisterLast\(|AfterBlockEdit\()\s*(""TPA_\w+""|\w+CommandNames\.\w+)", RegexOptions.Compiled);
        private static readonly Regex RunPattern = new Regex(@"\bstatic\s+void\s+Run\(string\s+action\b", RegexOptions.Compiled);

        [Fact]
        public void Every_FollowUp_Command_Leaves_An_Undo_Step()
        {
            List<string> files = Sources(RepoRoot());
            Dictionary<string, string> constants = Constants(files);
            string Resolve(string name) => constants.TryGetValue(name, out string? value) ? Resolve(value) : name; // hằng trỏ sang hằng (ProjectCommandNames.ViewUpdate)

            var bodies = new Dictionary<string, string>(StringComparer.Ordinal);
            var sent = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string text in files.Select(File.ReadAllText))
            {
                foreach (Match match in SentPattern.Matches(text))
                {
                    sent.Add(Resolve(match.Groups[1].Value));
                }

                MatchCollection methods = MethodPattern.Matches(text);
                for (int i = 0; i < methods.Count; i++)
                {
                    int end = i + 1 < methods.Count ? methods[i + 1].Index : text.Length;
                    bodies[Resolve(methods[i].Groups[1].Value)] = text.Substring(methods[i].Index, end - methods[i].Index);
                }
            }

            Assert.True(sent.Count > 8, "Đọc được quá ít lệnh tự gửi: " + string.Join(", ", sent));
            List<string> problems = sent.Where(name => !bodies.TryGetValue(name, out string? body) || !Keeps(body)).ToList();

            Assert.True(problems.Count == 0,
                "Lệnh tool tự gửi có thể để lại bước UNDO rỗng (gọi EditSync.KeepFollowUp ở đầu lệnh, hoặc cho chạy trong khung Run): " + string.Join(", ", problems));
        }

        [Fact]
        public void Every_Module_Frame_Keeps_The_Step()
        {
            string root = RepoRoot();
            List<string> frames = Sources(root).Where(f => RunPattern.IsMatch(File.ReadAllText(f))).ToList();

            Assert.True(frames.Count >= 5, "Đọc được quá ít khung lệnh: " + frames.Count);
            Assert.All(frames, f =>
            {
                string text = File.ReadAllText(f);
                string frame = text.Substring(RunPattern.Match(text).Index);
                Assert.True(frame.IndexOf("EditSync.KeepFollowUp(", StringComparison.Ordinal) is int at && at >= 0 && at < 900, "Khung Run thiếu EditSync.KeepFollowUp: " + f.Substring(root.Length));
            });
        }

        [Theory]
        [InlineData("EditSync.SendFollowUp(doc, WallCommandNames.ScheduleUpdate, false);", "WallCommandNames.ScheduleUpdate")]
        [InlineData("EditSync.SendFollowUp(tab.Master, ProjectCommandNames.RoomDeploySync);", "ProjectCommandNames.RoomDeploySync")]
        [InlineData("EditSync.SendFollowUp(doc, \"TPA_WALL_SCHEDULE_UPDATE\", false);", "\"TPA_WALL_SCHEDULE_UPDATE\"")]
        [InlineData("EditSync.RegisterLast(InteriorCommandNames.RoomWallsAuto, x, y, z);", "InteriorCommandNames.RoomWallsAuto")]
        [InlineData("SendFollowUp(doc, registration.Command);", "")]
        public void Pattern_Finds_Sent_Commands(string line, string expected)
        {
            Assert.Equal(expected, SentPattern.Match(line).Groups[1].Value);
        }

        private static bool Keeps(string body) =>
            new[] { " Run(", ".RunShared(", "KeepFollowUp(", "TakeScope(" }.Any(call => body.Contains(call, StringComparison.Ordinal));

        private static List<string> Sources(string root) =>
            Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
                .Where(p => !p.Replace('\\', '/').Contains("/obj/") && !p.Replace('\\', '/').Contains("/bin/"))
                .ToList();

        private static Dictionary<string, string> Constants(IEnumerable<string> files)
        {
            var constants = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string text in files.Where(f => f.EndsWith("CommandNames.cs", StringComparison.Ordinal)).Select(File.ReadAllText))
            {
                string cls = ClassPattern.Match(text).Groups[1].Value;
                foreach (Match match in ConstPattern.Matches(text))
                {
                    constants[cls + "." + match.Groups[1].Value] = match.Groups[2].Value.Trim();
                }
            }

            return constants;
        }

        private static string RepoRoot()
        {
            string? dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "TPArch.sln")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return dir ?? throw new InvalidOperationException("Không tìm thấy TPArch.sln.");
        }
    }
}
