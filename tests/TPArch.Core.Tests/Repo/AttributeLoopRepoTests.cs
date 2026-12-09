using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace TPArch.Core.Tests.Repo
{
    /// <summary>
    /// Chặn lỗi 07/12 ("Lỗi khi sửa trục cos" — eWasErased): <c>ToolBlocks.SetAttributes</c> xóa thuộc tính cũ rồi thêm mới, mã đã xóa VẪN nằm trong
    /// <c>AttributeCollection</c> tới khi lưu / mở lại bản vẽ. Mọi vòng duyệt <c>AttributeCollection</c> trong src phải bỏ mã đã xóa (<c>IsErased</c>) ngay trong vài dòng đầu,
    /// hoặc duyệt qua <c>ToolBlocks.LiveAttributes</c>.
    /// </summary>
    public sealed class AttributeLoopRepoTests
    {
        private static readonly Regex Loop = new Regex(@"foreach\s*\(.*\bin\b.*\.AttributeCollection\b", RegexOptions.Compiled);

        [Fact]
        public void Every_Attribute_Loop_Skips_Erased_Attributes()
        {
            string root = RepoRoot();
            var problems = new List<string>();
            foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
            {
                string relative = file.Substring(root.Length).Replace('\\', '/');
                if (relative.Contains("/obj/") || relative.Contains("/bin/"))
                {
                    continue;
                }

                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!Loop.IsMatch(lines[i]))
                    {
                        continue;
                    }

                    bool guarded = Enumerable.Range(i, Math.Min(5, lines.Length - i)).Any(n => lines[n].Contains("IsErased"));
                    if (!guarded)
                    {
                        problems.Add($"{relative}:{i + 1}");
                    }
                }
            }

            Assert.True(problems.Count == 0,
                "Vòng duyệt AttributeCollection chưa bỏ thuộc tính đã xóa (thêm `id.IsErased` hoặc dùng ToolBlocks.LiveAttributes): " + string.Join(", ", problems));
        }

        [Theory]
        [InlineData("foreach (ObjectId id in mark.AttributeCollection)", true)]
        [InlineData("            foreach (ObjectId attributeId in reference.AttributeCollection.Cast<ObjectId>().ToList())", true)]
        [InlineData("foreach (AttributeReference a in ToolBlocks.LiveAttributes(tr, mark))", false)]
        [InlineData("reference.AttributeCollection.AppendAttribute(attribute);", false)]
        public void Loop_Pattern_Finds_Only_Attribute_Loops(string line, bool expected)
        {
            Assert.Equal(expected, Loop.IsMatch(line));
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
