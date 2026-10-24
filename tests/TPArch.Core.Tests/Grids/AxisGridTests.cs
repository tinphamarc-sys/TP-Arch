using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Lưới trục + chia đường tim thành đoạn tường (spec docs/specs/walls/plan-walls.md).</summary>
    public class AxisGridTests
    {
        [Theory]
        [InlineData("3x3600 4500", new[] { 3600.0, 3600.0, 3600.0, 4500.0 })]
        [InlineData("2*3000, 1500;1500", new[] { 3000.0, 3000.0, 1500.0, 1500.0 })]
        [InlineData("4200", new[] { 4200.0 })]
        [InlineData("", new double[0])]
        public void Spacing_Quick_Entry_Parses(string text, double[] expected)
        {
            Assert.True(GridSpacing.TryParse(text, out List<double> spans, out _));
            Assert.Equal(expected, spans);
        }

        [Theory]
        [InlineData("3x")]
        [InlineData("0")]
        [InlineData("abc")]
        [InlineData("0x3600")]
        public void Spacing_Rejects_Bad_Input(string text)
        {
            Assert.False(GridSpacing.TryParse(text, out _, out string error));
            Assert.NotEmpty(error);
        }

        [Fact]
        public void Spacing_Formats_Compactly()
        {
            Assert.Equal("3x3600 4500 2x1200", GridSpacing.Format(new[] { 3600.0, 3600, 3600, 4500, 1200, 1200 }));
        }

        [Fact]
        public void Names_Skip_I_And_O_And_Roll_Over()
        {
            List<string> letters = GridNames.Letters(26);

            Assert.Equal("A", letters[0]);
            Assert.Equal("H", letters[7]);
            Assert.Equal("J", letters[8]);          // bỏ I
            Assert.DoesNotContain("O", letters);
            Assert.Equal("Z", letters[23]);
            Assert.Equal("AA", letters[24]);
            Assert.Equal(new[] { "1", "2", "3" }, GridNames.Numbers(3));
        }

        private static AxisGrid Grid(double[] xSpans, double[] ySpans) => new AxisGrid
        {
            OriginX = 1000,
            OriginY = 2000,
            Vertical = GridSpacing.ToAxes(xSpans, GridNames.Numbers(xSpans.Length + 1)),
            Horizontal = GridSpacing.ToAxes(ySpans, GridNames.Letters(ySpans.Length + 1)),
            Overhang = 1500,
            BubbleBothEnds = true,
        };

        [Fact]
        public void Geometry_Places_Axes_Bubbles_And_Wall_Lines()
        {
            GridShape shape = GridGeometry.Compute(Grid(new[] { 7000.0, 7000 }, new[] { 4500.0, 4500 }), 300);

            Assert.Equal(6, shape.Lines.Count);
            Assert.Equal(12, shape.Bubbles.Count);
            Segment2 first = shape.Lines[0];         // trục 1: x = 1000, y từ 2000 − 1500 tới 11000 + 1500
            Assert.Equal(1000, first.Start.X, 6);
            Assert.Equal(500, first.Start.Y, 6);
            Assert.Equal(12500, first.End.Y, 6);
            Assert.Contains(shape.Bubbles, b => b.Name == "1" && b.Center.IsEqualTo(new Vector2(1000, 200)));
            Assert.Equal(6, shape.WallLines.Count);
            Assert.All(shape.WallLines.Take(3), l => Assert.Equal(9000, l.Length, 6)); // trục dọc: chỉ giữa A và C
        }

        [Fact]
        public void Grid_3x3_Splits_Into_12_Wall_Segments()
        {
            // Spec plan-walls.md: 3 trục dọc × 3 trục ngang → 12 đoạn tường.
            GridShape shape = GridGeometry.Compute(Grid(new[] { 7000.0, 7000 }, new[] { 4500.0, 4500 }), 300);

            List<Segment2> pieces = AxisSplitter.Split(shape.WallLines);

            Assert.Equal(12, pieces.Count);
            Assert.Equal(6, pieces.Count(p => System.Math.Abs(p.Length - 4500) < 1e-6));
            Assert.Equal(6, pieces.Count(p => System.Math.Abs(p.Length - 7000) < 1e-6));
        }

        [Fact]
        public void Splitter_Cuts_At_Tee_And_Drops_Duplicates()
        {
            var lines = new List<Segment2>
            {
                new Segment2(new Vector2(0, 0), new Vector2(6000, 0)),
                new Segment2(new Vector2(3000, 0), new Vector2(3000, 3000)), // chạm giữa đường đầu (chữ T)
                new Segment2(new Vector2(6000, 0), new Vector2(0, 0)),       // trùng đường đầu (ngược chiều)
            };

            List<Segment2> pieces = AxisSplitter.Split(lines);

            Assert.Equal(3, pieces.Count);
            Assert.Equal(2, pieces.Count(p => System.Math.Abs(p.Length - 3000) < 1e-6 && System.Math.Abs(p.Start.Y) < 1e-6 && System.Math.Abs(p.End.Y) < 1e-6));
        }

        [Fact]
        public void Grid_Roundtrips_Json_And_Validates()
        {
            AxisGrid grid = Grid(new[] { 3600.0, 3600 }, new[] { 4500.0 });

            AxisGrid back = JsonCodec.Deserialize<AxisGrid>(JsonCodec.Serialize(grid));

            Assert.Equal(3, back.Vertical.Count);
            Assert.Equal(new[] { 1000.0, 4600, 8200 }, back.VerticalPositions);
            Assert.Empty(back.Validate());
            back.Horizontal[1].Spacing = 0;
            back.Vertical[2].Name = "1";
            Assert.Equal(2, back.Validate().Count);
        }
    }
}
