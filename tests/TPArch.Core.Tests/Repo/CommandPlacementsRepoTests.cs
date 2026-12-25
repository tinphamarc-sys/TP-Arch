using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Repo
{
    /// <summary>
    /// Bảng lệnh → chỗ bấm (V2, spec free-drawing mục 7) so với code thật: đọc mọi <c>[CommandMethod(...)]</c> (tên viết thẳng hoặc hằng trong *CommandNames.cs) →
    /// lệnh nào thiếu chỗ / hai chỗ / bảng ghi lệnh không có → đỏ. Icon của nút phải có trong Dark.xaml.
    /// </summary>
    public class CommandPlacementsRepoTests
    {
        private static readonly Regex ConstPattern = new Regex(@"const\s+string\s+(\w+)\s*=\s*([^;]+);", RegexOptions.Compiled);
        private static readonly Regex ClassPattern = new Regex(@"class\s+(\w+)", RegexOptions.Compiled);
        private static readonly Regex MethodPattern = new Regex(@"\[CommandMethod\(\s*([^,\)]+)", RegexOptions.Compiled);

        [Fact]
        public void Every_Real_Command_Has_Exactly_One_Place()
        {
            IReadOnlyCollection<string> commands = RealCommands(RepoRoot());
            Assert.True(commands.Count > 100, "Đọc được quá ít lệnh: " + commands.Count);

            List<string> problems = CommandPlacements.Problems(commands);

            Assert.True(problems.Count == 0, "Bảng lệnh → chỗ bấm sai:\n" + string.Join("\n", problems));
        }

        [Fact]
        public void Every_Button_Icon_Exists_In_Theme()
        {
            string theme = File.ReadAllText(Path.Combine(RepoRoot(), "src/UI/TPArch.UI/Themes/Dark.xaml"));
            List<string> missing = CommandPlacements.Buttons
                .Where(b => !theme.Contains("x:Key=\"Tpa.Icon." + b.Icon + "\"", StringComparison.Ordinal))
                .Select(b => b.Command + " → Tpa.Icon." + b.Icon)
                .ToList();

            Assert.True(missing.Count == 0, "Icon không có trong Dark.xaml:\n" + string.Join("\n", missing));
            Assert.All(DrawViews.All, v => Assert.Contains("x:Key=\"Tpa.Icon." + DrawViews.Icon(v) + "\"", theme)); // nút gạt Bằng · Cắt · Đứng
        }

        private static IReadOnlyCollection<string> RealCommands(string root)
        {
            List<string> files = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
                .Where(p => !p.Replace('\\', '/').Contains("/obj/") && !p.Replace('\\', '/').Contains("/bin/"))
                .ToList();

            var constants = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string file in files.Where(f => f.EndsWith("CommandNames.cs", StringComparison.Ordinal)))
            {
                string text = File.ReadAllText(file);
                string cls = ClassPattern.Match(text).Groups[1].Value;
                foreach (Match match in ConstPattern.Matches(text))
                {
                    constants[cls + "." + match.Groups[1].Value] = match.Groups[2].Value.Trim();
                }
            }

            string? Resolve(string value, int depth)
            {
                value = value.Trim();
                if (value.StartsWith("\"", StringComparison.Ordinal))
                {
                    return value.Trim('"');
                }

                string[] parts = value.Split('.');
                if (depth > 5 || parts.Length < 2)
                {
                    return null;
                }

                string key = parts[parts.Length - 2] + "." + parts[parts.Length - 1];
                return constants.TryGetValue(key, out string? next) ? Resolve(next, depth + 1) : null;
            }

            var commands = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in files)
            {
                foreach (Match match in MethodPattern.Matches(File.ReadAllText(file)))
                {
                    string? name = Resolve(match.Groups[1].Value, 0);
                    Assert.True(name != null, $"Không đọc được tên lệnh {match.Groups[1].Value} ({Path.GetFileName(file)})");
                    commands.Add(name!.ToUpperInvariant());
                }
            }

            return commands;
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
