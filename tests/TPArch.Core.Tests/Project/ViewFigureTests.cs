using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class ViewFigureTests
    {
        private static readonly Vector2[] Flat = { new Vector2(-500, 2000), new Vector2(5500, 2000) };

        private static readonly Vector2[] Steps = { new Vector2(-500, 1000), new Vector2(2500, 1000), new Vector2(2500, 3000), new Vector2(5500, 3000) };

        private static FigureLabel Label(Figure figure, string key) => Assert.Single(figure.Labels, l => l.Key == key);

        private static FigureNumber Number(Figure figure, string key) => Assert.Single(figure.Numbers, n => n.Key == key);

        /// <summary>Chữ đứng phía nhìn, dim đứng phía kia: nhìn hình là biết mặt cắt nhìn về đâu.</summary>
        [Theory]
        [InlineData(true, 1)]
        [InlineData(false, -1)]
        public void The_Letters_Stand_On_The_Side_Looked_At(bool lookLeft, int side)
        {
            Figure figure = ViewFigures.Cut(Flat, lookLeft, false, "A", "A'");
            FigureLabel start = Label(figure, ViewFigureKeys.Start), end = Label(figure, ViewFigureKeys.End);
            Assert.Equal(("A", "A'"), (start.Text, end.Text));
            Assert.True(start.At.X < end.At.X && start.At.Y * side > 0 && end.At.Y * side > 0);
            FigureNumber length = Number(figure, ViewFigureKeys.Length);
            Assert.True(length.Editable && length.Center.Y * side < 0);
            Assert.Equal(6000, length.Value);
        }

        /// <summary>Vừa gõ xong thì hình đã hiện số, chữ mới, không chờ bản vẽ; nét và ô khác y nguyên.</summary>
        [Fact]
        public void Typed_Values_Show_At_Once()
        {
            Figure figure = ViewFigures.Cut(Flat, true, false, "A", "A'"), typed = figure.With(ViewFigureKeys.Length, 7200).With(ViewFigureKeys.End, "B");
            FigureNumber length = Number(typed, ViewFigureKeys.Length);
            Assert.Equal((7200d, true, Number(figure, ViewFigureKeys.Length).Tip), (length.Value, length.Editable, length.Tip));
            Assert.Equal(("A", "B"), (Label(typed, ViewFigureKeys.Start).Text, Label(typed, ViewFigureKeys.End).Text));
            Assert.Same(figure.Shapes[0], typed.Shapes[0]);
            Assert.Equal(6000, Number(figure, ViewFigureKeys.Length).Value);
        }

        /// <summary>Đường cắt trên bản vẽ nằm hướng nào thì trong hình nằm hướng đó.</summary>
        [Theory]
        [InlineData(0, 6000)]
        [InlineData(3000, 3000)]
        [InlineData(-4000, 0)]
        public void The_Line_Keeps_Its_Direction(double dx, double dy)
        {
            var path = new[] { new Vector2(100, 200), new Vector2(100 + dx, 200 + dy) };
            IReadOnlyList<Vector2> line = Assert.Single(ViewFigures.Cut(path, true, false, "A", "A").Shapes, s => s.Tone == FigureTone.Axis).Points;
            Vector2 drawn = (line[1] - line[0]).Normalized(), real = (path[1] - path[0]).Normalized();
            Assert.True(drawn.DistanceTo(real) < 1e-9);
        }

        [Fact]
        public void A_Stepped_Line_Shows_Its_Jog_And_Its_Length_Is_Only_Read()
        {
            Figure figure = ViewFigures.Cut(Steps, true, false, "A", "A");
            Assert.Equal(4, Assert.Single(figure.Shapes, s => s.Tone == FigureTone.Axis).Points.Count);
            FigureNumber length = Number(figure, ViewFigureKeys.Length);
            Assert.False(length.Editable);
            Assert.Equal(6000, length.Value);
        }

        /// <summary>Mặt đứng: nhà đứng hẳn về phía nhìn, đường nhìn không chạm nhà, không có nét cắt đậm.</summary>
        [Fact]
        public void An_Elevation_Stands_Outside_The_House()
        {
            Figure section = ViewFigures.Cut(Flat, true, false, "MĐ1", "MĐ1"), elevation = ViewFigures.Cut(Flat, true, true, "MĐ1", "MĐ1");
            Assert.All(elevation.Shapes.Where(s => s.Tone == FigureTone.Around), s => Assert.All(s.Points, p => Assert.True(p.Y > 5)));
            Assert.Contains(section.Shapes.Where(s => s.Tone == FigureTone.Around), s => s.Points.Any(p => p.Y < -5));
            Assert.True(elevation.Shapes.Count < section.Shapes.Count);
        }

        [Fact]
        public void A_Callout_Shows_Its_Proportions_And_Its_Name()
        {
            Figure figure = ViewFigures.Callout(3000, 1500, "TĐ1");
            FigureShape box = figure.Shapes.First(s => s.Tone == FigureTone.Main);
            Assert.Equal(2, (box.Points.Max(p => p.X) - box.Points.Min(p => p.X)) / (box.Points.Max(p => p.Y) - box.Points.Min(p => p.Y)), 6);
            Assert.Equal(("TĐ1", 3000d, 1500d), (Label(figure, ViewFigureKeys.Name).Text, Number(figure, ViewFigureKeys.Width).Value, Number(figure, ViewFigureKeys.Height).Value));
        }

        /// <summary>Bóng tên vừa chữ: "TĐ10" dài hơn "TĐ1" thì bóng to hơn; cả hai đều là khung của ô gõ.</summary>
        [Fact]
        public void The_Ring_Grows_With_The_Name()
        {
            double RingOf(string name) => ViewFigures.Callout(3000, 1500, name).Shapes.Last().Points.Max(p => p.X) - ViewFigures.Callout(3000, 1500, name).Shapes.Last().Points.Min(p => p.X);
            Assert.True(RingOf("TĐ10") > RingOf("TĐ1"));
            Assert.Equal(RingOf("D1"), RingOf("TĐ1"), 6);
            Assert.True(Label(ViewFigures.Callout(3000, 1500, "TĐ1"), ViewFigureKeys.Name).Ringed);
            Assert.False(Label(ViewFigures.Cut(Flat, true, false, "A", "A"), ViewFigureKeys.Start).Ringed);
        }

        public static TheoryData<string> Every() => new TheoryData<string> { "flat", "upright", "slanted", "steps", "elevation", "far", "callout", "wide", "tall", "tenth" };

        private static Figure Of(string kind) => kind switch
        {
            "flat" => ViewFigures.Cut(Flat, true, false, "A", "A"),
            "upright" => ViewFigures.Cut(new[] { new Vector2(0, 0), new Vector2(0, 9000) }, false, false, "A", "A"),
            "slanted" => ViewFigures.Cut(new[] { new Vector2(0, 0), new Vector2(7000, 5000) }, true, false, "A", "A"),
            "steps" => ViewFigures.Cut(Steps, false, false, "A", "A"),
            "elevation" => ViewFigures.Cut(Flat, false, true, "MĐ1", "MĐ1"),
            "far" => ViewFigures.Cut(Flat.Select(p => p + new Vector2(5e6, -3e6)).ToList(), true, false, "A", "A"),
            "wide" => ViewFigures.Callout(20000, 500, "TĐ1"),
            "tall" => ViewFigures.Callout(500, 20000, "TĐ1"),
            "tenth" => ViewFigures.Callout(2000, 2000, "TĐ10"),
            _ => ViewFigures.Callout(3000, 1500, "TĐ1"),
        };

        /// <summary>Hình nào cũng nằm gọn quanh gốc, số và chữ không đè lên nhau (ô số cao 20 px, tỷ lệ hình lớn nhất 1,2).</summary>
        [Theory]
        [MemberData(nameof(Every))]
        public void Numbers_And_Letters_Do_Not_Collide(string kind)
        {
            Figure figure = Of(kind);
            (Vector2 min, Vector2 max) = figure.Bounds;
            Assert.True(max.X - min.X <= 175 && max.Y - min.Y <= 112, $"{max.X - min.X} x {max.Y - min.Y}");
            List<Vector2> spots = figure.Labels.Select(l => l.At).Concat(figure.Numbers.Select(n => n.Center)).ToList();
            for (int i = 0; i < spots.Count; i++)
            {
                for (int j = i + 1; j < spots.Count; j++)
                {
                    Assert.True(Math.Abs(spots[i].X - spots[j].X) >= 36 || Math.Abs(spots[i].Y - spots[j].Y) >= 19, $"{spots[i]} - {spots[j]}");
                }
            }
        }

        [Fact]
        public void Nothing_To_Show_Is_An_Empty_Figure()
        {
            Assert.Empty(ViewFigures.Cut(new[] { new Vector2(5, 5) }, true, false, "A", "A").Shapes);
            Assert.Empty(ViewFigures.Cut(new[] { new Vector2(5, 5), new Vector2(5, 5) }, true, false, "A", "A").Labels);
            Assert.Empty(ViewFigures.Callout(0, 100, "TĐ1").Numbers);
        }
    }
}
