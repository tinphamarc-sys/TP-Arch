using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using Xunit;
using static TPArch.Core.Tests.Sections.SectionCeilingsTests;

namespace TPArch.Core.Tests.Sections
{
    /// <summary>Hình trần trên bảng nhỏ: số nào cũng đọc, gõ được — không ô số nào đè ô khác.</summary>
    public class SectionCeilingFigureTests
    {
        private static SectionPart Part(SectionCeiling ceiling) => new SectionPart { Kind = SectionCeilingKinds.Ceiling, Width = 10, Height = 3200, Ceiling = ceiling };

        private static SectionCeiling LowMiddle()
        {
            SectionCeiling ceiling = SectionCeilings.Template(SectionCeilingKinds.Step);
            Assert.True(SectionCeilings.Turn(ceiling));
            return ceiling;
        }

        public static TheoryData<string, SectionCeiling, string> Every() => new TheoryData<string, SectionCeiling, string>
        {
            { "phẳng", Of(new[] { 2765d }), "height" },
            { "mẫu giật cấp", SectionCeilings.Template(SectionCeilingKinds.Step), "height span.0 step.1" },
            { "mẫu giữa thấp", LowMiddle(), "height span.0 step.0" },
            { "mẫu khe rèm", SectionCeilings.Template(SectionCeilingKinds.Curtain), "height span.0 step.0" },
            { "mẫu khe LED", SectionCeilings.Template(SectionCeilingKinds.Led), "height span.1 step.1" },
            { "giật cấp", Of(new[] { 600d, 0, 150, 60 }, new[] { 1565d, 100, 150, 60 }, new[] { 600d }), "height span.0 span.1 span.2 step.1" },
            { "giật cấp không máng", Of(new[] { 600d }, new[] { 1565d, 100 }, new[] { 600d }), "height span.0 span.1 span.2 step.1" },
            { "hai bên khác cao", Of(new[] { 600d }, new[] { 1565d, 100 }, new[] { 600d, 40 }), "height span.0 span.1 span.2 step.0 step.1" },
            { "giữa thấp", Of(new[] { 600d, 100, 150, 60 }, new[] { 1565d, 0, 150, 60 }, new[] { 600d, 100 }), "height span.0 span.1 span.2 step.0 step.1" },
            { "khe rèm", Of(new[] { 200d, 150 }, new[] { 2565d }), "height span.0 span.1 step.0" },
            { "khe rèm phải", Of(new[] { 2565d }, new[] { 200d, 150 }), "height span.0 span.1 step.0" },
            { "khe rèm + giật cấp", Of(new[] { 200d, 150 }, new[] { 600d, 0, 150, 60 }, new[] { 1565d, 100, 150, 60 }, new[] { 600d }), "height span.0 span.1 span.2 span.3 step.0 step.2" },
            { "hai khe rèm + giật cấp", Of(new[] { 200d, 150 }, new[] { 1000d }, new[] { 1565d, 100 }, new[] { 1000d }, new[] { 200d, 150 }), "height span.0 span.1 span.2 span.3 span.4 step.0 step.2 step.3" },
            { "hai cấp lồng nhau", Of(new[] { 500d, 0, 150, 60 }, new[] { 500d, 100, 120, 50 }, new[] { 1000d, 200, 120, 50 }, new[] { 500d, 100, 150, 60 }, new[] { 500d }), "height span.0 span.1 span.2 span.3 span.4 step.2 step.3" },
            { "rèm + giật cấp + LED", Of(new[] { 200d, 150 }, new[] { 600d, 0, 150, 60 }, new[] { 1225d, 100, 150, 60 }, new[] { 150d, 300, 150, 60 }, new[] { 1225d, 100, 150, 60 }, new[] { 600d }), "height span.0 span.1 span.2 span.3 span.4 span.5 step.0 step.3 step.4" },
        };

        [Theory]
        [MemberData(nameof(Every))]
        public void EveryNumber_IsReadable_AndNamedOnce(string name, SectionCeiling ceiling, string keys)
        {
            foreach ((bool mirrored, double height) in new[] { (false, 0d), (true, 0d), (false, 3200d) })
            {
                Figure figure = SectionFigures.Of(Part(ceiling), string.Empty, height, mouthLeft: !mirrored);
                Assert.Equal(figure.Numbers.Count, figure.Numbers.Select(n => n.Key).Distinct().Count());
                Assert.Single(figure.Shapes, s => s.Tone == FigureTone.Main);
                if (!mirrored)
                {
                    Assert.Equal(keys, string.Join(" ", figure.Numbers.Select(n => n.Key).OrderBy(k => k, StringComparer.Ordinal)));
                }

                foreach (FigureNumber number in figure.Numbers.Where(n => n.Value != null))
                {
                    Assert.Equal(ValueOf(ceiling, number.Key), number.Value!.Value, 6); // số trên hình = số trong dữ liệu, lật hay không
                }

                Apart(figure, 132, name + (mirrored ? " (lật)" : string.Empty));
            }
        }

        [Theory]
        [MemberData(nameof(Every))]
        public void Detail_ShowsTheTroughUpClose(string name, SectionCeiling ceiling, string keys)
        {
            Figure figure = SectionFigures.Detail(Part(ceiling))!;
            bool cove = SectionCeilings.HasCove(ceiling);
            Assert.NotEmpty(keys);
            Assert.Equal(cove ? "cove lip width" : "width", string.Join(" ", figure.Numbers.Select(n => n.Key)));
            Assert.All(figure.Numbers, n => Assert.Equal(ValueOf(ceiling, n.Key), n.Value!.Value, 6));
            Apart(figure, 104, name);
        }

        [Fact]
        public void OtherParts_HaveNoDetail_AndFreeShapesHaveNoNumbers()
        {
            Assert.Null(SectionFigures.Detail(new SectionPart { Kind = SolidKinds.Wall, Width = 200 }));
            Assert.Null(SectionFigures.Detail(Part(SectionCeilings.Template(SectionCeilingKinds.Step)), free: true));
            Assert.Empty(SectionFigures.Of(Part(SectionCeilings.Template(SectionCeilingKinds.Step)), string.Empty, 0, free: true).Numbers);
        }

        private static void Apart(Figure figure, double tall, string name)
        {
            List<(string Key, double X0, double X1, double Y0, double Y1)> boxes = Boxes(figure, tall);
            for (int i = 0; i < boxes.Count; i++)
            {
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    bool apart = boxes[i].X1 <= boxes[j].X0 + 1 || boxes[j].X1 <= boxes[i].X0 + 1 || boxes[i].Y1 <= boxes[j].Y0 + 1 || boxes[j].Y1 <= boxes[i].Y0 + 1;
                    Assert.True(apart, $"{name}: {boxes[i].Key} đè {boxes[j].Key}");
                }
            }
        }

        private static double ValueOf(SectionCeiling ceiling, string key)
        {
            int Index() => int.Parse(key.Substring(key.IndexOf('.') + 1), CultureInfo.InvariantCulture);
            List<SectionCeilingSpan> s = ceiling.Spans;
            return key == SectionFigures.Width ? 10 : key == SectionFigures.Height ? 3200 : key == SectionCeilings.CoveKey ? s.Max(x => x.Cove) : key == SectionCeilings.LipKey ? s.Max(x => x.Lip)
                : key.StartsWith(SectionCeilings.SpanPrefix, StringComparison.Ordinal) ? s[Index()].Width : Math.Abs(s[Index() + 1].Raise - s[Index()].Raise);
        }

        /// <summary>Cùng cách xếp với <c>TPArch.UI.Controls.DimFigure</c>: khung rộng 290, ô cao 20, chữ ~6,8 mỗi ký tự.</summary>
        private static List<(string Key, double X0, double X1, double Y0, double Y1)> Boxes(Figure figure, double tall)
        {
            (Vector2 min, Vector2 max) = figure.Bounds;
            for (double scale = 1.2; ; scale -= 0.05)
            {
                var boxes = figure.Numbers.Select(n =>
                {
                    string text = n.Value?.ToString("0.#", CultureInfo.InvariantCulture) ?? n.Placeholder;
                    double half = Math.Max(38, (text.Length * 6.8) + 14) / 2, x = n.Center.X * scale, y = n.Center.Y * scale;
                    return (n.Key, x - half, x + half, y - 10, y + 10);
                }).ToList();
                double left = Math.Min(min.X * scale, boxes.Min(b => b.Item2)), right = Math.Max(max.X * scale, boxes.Max(b => b.Item3));
                double low = Math.Min(min.Y * scale, boxes.Min(b => b.Item4)), high = Math.Max(max.Y * scale, boxes.Max(b => b.Item5));
                if (right - left <= 290 - 14 && high - low <= tall - 14)
                {
                    return boxes;
                }

                Assert.True(scale > 0.4, "Hình không lọt khung");
            }
        }
    }
}
