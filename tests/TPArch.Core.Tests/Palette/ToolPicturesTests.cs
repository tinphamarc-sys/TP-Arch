using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class ToolPicturesTests
    {
        public static TheoryData<string> Keys()
        {
            var data = new TheoryData<string>();
            foreach (string key in ToolPictures.Keys)
            {
                data.Add(key);
            }

            return data;
        }

        /// <summary>Nét đúng cú pháp (số đủ cho từng lệnh) và nằm trong khung 64 × 40 — sai là nút trống / nét thò ra ngoài ô.</summary>
        [Theory]
        [MemberData(nameof(Keys))]
        public void Paths_Are_Well_Formed_And_Inside_The_Frame(string key)
        {
            ToolPicture picture = ToolPictures.Find(key)!;

            foreach (string path in picture.Paths)
            {
                Assert.Matches("^M", path);
                Assert.DoesNotMatch("[^MLHVACZ0-9,. -]", path);
                foreach (Match part in Regex.Matches(path, "([MLHVACZ])([^MLHVACZ]*)"))
                {
                    double[] n = Regex.Matches(part.Groups[2].Value, @"-?\d+(\.\d+)?").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
                    int per = part.Groups[1].Value switch { "M" => 2, "L" => 2, "H" => 1, "V" => 1, "C" => 6, "A" => 7, _ => 0 };
                    Assert.True(per == 0 ? n.Length == 0 : n.Length > 0 && n.Length % per == 0, key + ": " + part.Value);
                    for (int i = 0; i + per <= n.Length && per > 0; i += per)
                    {
                        (double[] xs, double[] ys) = part.Groups[1].Value switch
                        {
                            "H" => (new[] { n[i] }, new double[0]),
                            "V" => (new double[0], new[] { n[i] }),
                            "A" => (new[] { n[i + 5] }, new[] { n[i + 6] }),
                            _ => (n.Skip(i).Take(per).Where((_, k) => k % 2 == 0).ToArray(), n.Skip(i).Take(per).Where((_, k) => k % 2 == 1).ToArray()),
                        };
                        Assert.All(xs, x => Assert.InRange(x, 0, ToolPictures.Width));
                        Assert.All(ys, y => Assert.InRange(y, 0, ToolPictures.Height));
                    }
                }
            }

            Assert.All(picture.Texts, t => Assert.True(t.Text.Length > 0 && t.X > 0 && t.X < ToolPictures.Width && t.Y > t.Size * 0.6 && t.Y < ToolPictures.Height, key + ": " + t.Text));
        }

        [Fact]
        public void Unknown_Key_Has_No_Picture()
        {
            Assert.Null(ToolPictures.Find("Không có"));
            Assert.Null(ToolPictures.Find(null));
            Assert.False(ToolPictures.Has(null));
            Assert.True(ToolPictures.Has("Wall"));
        }

        /// <summary>Người dùng 24/12: tab trực quan, nhiều hình — mọi nút có chữ đều có hình minh hoạ; hai nút không dùng chung một hình.</summary>
        [Fact]
        public void Every_Labelled_Button_Has_Its_Own_Picture()
        {
            var labelled = CommandPlacements.Buttons.Where(b => !CommandPlacements.Groups.Single(g => g.Id == b.Group).Compact).ToList();

            Assert.All(labelled, b => Assert.True(ToolPictures.Has(b.Picture), b.Command + " thiếu hình"));
            Assert.Equal(labelled.Count, labelled.Select(b => b.Picture).Distinct().Count());
        }
    }
}
