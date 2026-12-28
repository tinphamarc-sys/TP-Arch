using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    /// <summary>Bộ icon của nút công cụ (kiểu F, ADR-0037, spec docs/specs/ui/icon-tabs.md).</summary>
    public class ToolIconsTests
    {
        public static TheoryData<string> Keys()
        {
            var data = new TheoryData<string>();
            foreach (string key in ToolIcons.Keys)
            {
                data.Add(key);
            }

            return data;
        }

        /// <summary>Nét đúng cú pháp (số đủ cho từng lệnh) và nằm trong khung 20 × 20 — sai là nút trống / nét bị cắt mép.</summary>
        [Theory]
        [MemberData(nameof(Keys))]
        public void Paths_Are_Well_Formed_And_Inside_The_Frame(string key) => Check(ToolIcons.Find(key)!, ToolIcons.Size, ToolIcons.Size, key);

        [Fact]
        public void Unknown_Key_Has_No_Icon()
        {
            Assert.Null(ToolIcons.Find("Không có"));
            Assert.Null(ToolIcons.Find(null));
            Assert.False(ToolIcons.Has(null));
            Assert.True(ToolIcons.Has("Wall"));
        }

        /// <summary>Hai icon khác nhau thì nét phải khác nhau: chép nhầm một dòng trong bảng là hai nút trông như một.</summary>
        [Fact]
        public void No_Two_Icons_Are_Drawn_The_Same()
        {
            var drawn = ToolIcons.Keys.Select(k => ToolIcons.Find(k)!).Select(i => string.Join("|", i.Main, i.Soft, i.Dash)).ToList();
            Assert.Equal(drawn.Count, drawn.Distinct().Count());
        }

        [Fact]
        public void Every_Button_Has_An_Icon_And_No_Two_Buttons_Of_A_Tab_Share_One()
        {
            Assert.All(CommandPlacements.Buttons, b => Assert.True(ToolIcons.Has(b.Icon), b.Command + " thiếu icon " + b.Icon));
            foreach (var tab in CommandPlacements.Buttons.GroupBy(b => CommandPlacements.Groups.Single(g => g.Id == b.Group).Tab))
            {
                Assert.Equal(tab.Count(), tab.Select(b => b.Icon).Distinct().Count());
            }
        }

        private static void Check(ToolIcon icon, double width, double height, string key)
        {
            foreach (string path in icon.Paths.Where(p => p.Length > 0))
            {
                Assert.Matches("^M", path);
                Assert.DoesNotMatch("[^MLHVACZ0-9,. -]", path);
                foreach (Match part in Regex.Matches(path, "([MLHVACZ])([^MLHVACZ]*)"))
                {
                    double[] n = Regex.Matches(part.Groups[2].Value, @"-?\d*\.?\d+").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
                    int per = part.Groups[1].Value switch { "M" => 2, "L" => 2, "H" => 1, "V" => 1, "C" => 6, "A" => 7, _ => 0 };
                    Assert.True(per == 0 ? n.Length == 0 : n.Length > 0 && n.Length % per == 0, key + ": " + part.Value);
                    for (int i = 0; i + per <= n.Length && per > 0; i += per)
                    {
                        (double[] xs, double[] ys) = part.Groups[1].Value switch
                        {
                            "H" => (new[] { n[i] }, Array.Empty<double>()),
                            "V" => (Array.Empty<double>(), new[] { n[i] }),
                            "A" => (new[] { n[i + 5] }, new[] { n[i + 6] }),
                            _ => (n.Skip(i).Take(per).Where((_, k) => k % 2 == 0).ToArray(), n.Skip(i).Take(per).Where((_, k) => k % 2 == 1).ToArray()),
                        };
                        Assert.All(xs, x => Assert.True(x >= 0 && x <= width, key + ": x = " + x + " ngoài khung · " + part.Value));
                        Assert.All(ys, y => Assert.True(y >= 0 && y <= height, key + ": y = " + y + " ngoài khung · " + part.Value));
                    }
                }
            }
        }
    }
}
