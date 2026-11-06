using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace TPArch.Core.Tests.Repo
{
    /// <summary>
    /// Lưới an toàn cho XAML (Quy chuẩn UI v2, ADR-0017): máy Linux / CI không dựng được WPF, key resource thiếu chỉ lộ khi người dùng mở bảng trong AutoCAD.
    /// Test này đọc mọi file .xaml như chữ và bắt: key không có (trong Dark.xaml hoặc chính file), tham chiếu tới trước trong Dark.xaml,
    /// brush TpaPalette dùng bằng StaticResource (WPF freeze → đổi sáng / tối lỗi), màu hex viết cứng ngoài theme.
    /// </summary>
    public class XamlResourceTests
    {
        private const string ThemePath = "src/UI/TPArch.UI/Themes/Dark.xaml";

        private static readonly Regex KeyPattern = new Regex("x:Key=\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly Regex RefPattern = new Regex(@"\{(StaticResource|DynamicResource)\s+(?:ResourceKey=)?([^\s,}]+)", RegexOptions.Compiled);
        private static readonly Regex ElementRefPattern = new Regex("<StaticResource\\s+ResourceKey=\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly Regex HexPattern = new Regex("\"(#[0-9A-Fa-f]{6,8})\"", RegexOptions.Compiled);
        private static readonly Regex CodeRefPattern = new Regex("(?:FindResource|TryFindResource|SetResourceReference)\\([^\"]*\"(Tpa\\.[^\"]+)\"", RegexOptions.Compiled);

        /// <summary>Màu được phép viết thẳng: lớp phủ mờ khi mở thanh icon (không phải màu theme).</summary>
        private static readonly HashSet<string> AllowedHex = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "#33000000" };

        [Fact]
        public void Every_Resource_Reference_Has_A_Definition()
        {
            string root = RepoRoot();
            HashSet<string> themeKeys = Keys(Read(Path.Combine(root, ThemePath)));
            var missing = new List<string>();

            foreach (string file in XamlFiles(root))
            {
                string text = Read(file);
                HashSet<string> own = Keys(text);
                foreach (string key in References(text))
                {
                    if (!own.Contains(key) && !themeKeys.Contains(key))
                    {
                        missing.Add(Relative(root, file) + ": " + key);
                    }
                }
            }

            foreach (string file in CodeFiles(root))
            {
                foreach (Match match in CodeRefPattern.Matches(Read(file)))
                {
                    string key = match.Groups[1].Value;
                    if (!themeKeys.Contains(key))
                    {
                        missing.Add(Relative(root, file) + ": " + key);
                    }
                }
            }

            Assert.True(missing.Count == 0, "Thiếu resource:\n" + string.Join("\n", missing));
        }

        [Fact]
        public void Theme_Static_References_Point_Backwards()
        {
            string text = Read(Path.Combine(RepoRoot(), ThemePath));
            var firstDefinition = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match match in KeyPattern.Matches(text))
            {
                if (!firstDefinition.ContainsKey(match.Groups[1].Value))
                {
                    firstDefinition[match.Groups[1].Value] = match.Index;
                }
            }

            var forward = new List<string>();
            foreach (Match match in RefPattern.Matches(text))
            {
                string key = match.Groups[2].Value;
                if (match.Groups[1].Value == "StaticResource" && firstDefinition.TryGetValue(key, out int at) && at > match.Index)
                {
                    forward.Add(key);
                }
            }

            Assert.True(forward.Count == 0, "StaticResource dùng trước khi khai báo trong Dark.xaml:\n" + string.Join("\n", forward));
        }

        [Fact]
        public void Palette_Brushes_Are_Never_Static_Resources()
        {
            string root = RepoRoot();
            HashSet<string> brushes = new HashSet<string>(
                Regex.Matches(Read(Path.Combine(root, ThemePath)), "<x:Static x:Key=\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value),
                StringComparer.Ordinal);
            var bad = new List<string>();

            foreach (string file in XamlFiles(root))
            {
                foreach (Match match in RefPattern.Matches(Read(file)))
                {
                    if (match.Groups[1].Value == "StaticResource" && brushes.Contains(match.Groups[2].Value))
                    {
                        bad.Add(Relative(root, file) + ": " + match.Groups[2].Value);
                    }
                }
            }

            Assert.True(bad.Count == 0, "Brush TpaPalette phải dùng DynamicResource:\n" + string.Join("\n", bad));
        }

        [Fact]
        public void Views_Have_No_Hardcoded_Colors()
        {
            string root = RepoRoot();
            var bad = new List<string>();

            foreach (string file in XamlFiles(root))
            {
                if (file.EndsWith("Dark.xaml", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (Match match in HexPattern.Matches(Read(file)))
                {
                    if (!AllowedHex.Contains(match.Groups[1].Value))
                    {
                        bad.Add(Relative(root, file) + ": " + match.Groups[1].Value);
                    }
                }
            }

            Assert.True(bad.Count == 0, "Màu viết cứng (dùng Tpa.* / Tpa.Preview.*):\n" + string.Join("\n", bad));
        }

        private static readonly Regex CommentPattern = new Regex("<!--.*?-->", RegexOptions.Compiled | RegexOptions.Singleline);

        /// <summary>Đọc file, thay ghi chú XAML bằng khoảng trắng cùng độ dài (giữ vị trí cho test thứ tự).</summary>
        private static string Read(string path) =>
            CommentPattern.Replace(System.IO.File.ReadAllText(path), m => new string(' ', m.Length));

        private static HashSet<string> Keys(string text) =>
            new HashSet<string>(KeyPattern.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value), StringComparer.Ordinal);

        private static IEnumerable<string> References(string text)
        {
            foreach (Match match in RefPattern.Matches(text))
            {
                string key = match.Groups[2].Value;
                if (!key.StartsWith("{", StringComparison.Ordinal))
                {
                    yield return key;
                }
            }

            foreach (Match match in ElementRefPattern.Matches(text))
            {
                yield return match.Groups[1].Value;
            }
        }

        private static IEnumerable<string> XamlFiles(string root) =>
            new[] { "src", "templates" }
                .Select(dir => Path.Combine(root, dir))
                .Where(Directory.Exists)
                .SelectMany(dir => Directory.EnumerateFiles(dir, "*.xaml", SearchOption.AllDirectories))
                .Where(NotBuildOutput);

        private static IEnumerable<string> CodeFiles(string root) =>
            new[] { "src/UI", "src/Modules", "src/Host" }
                .Select(dir => Path.Combine(root, dir))
                .Where(Directory.Exists)
                .SelectMany(dir => Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
                .Where(NotBuildOutput);

        private static bool NotBuildOutput(string path)
        {
            string p = path.Replace('\\', '/');
            return !p.Contains("/obj/") && !p.Contains("/bin/");
        }

        private static string Relative(string root, string file) => file.Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/');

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
