using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>G8: thêm hệ trục từ nét CAD vào lưới chung đang có (<see cref="GridCurves.Merge"/>).</summary>
    public class GridCurveMergeTests
    {
        /// <summary>Hai họ nét xiên 45° / 135° (mỗi họ 3 nét), đặt cạnh lưới có sẵn — như ảnh người dùng gửi 27/10.</summary>
        private static List<Curve2> DiagonalCurves(double x0 = 30000, double y0 = 0)
        {
            var curves = new List<Curve2>();
            for (int k = 0; k < 3; k++)
            {
                double x = x0 + (4000 * k);
                curves.Add(Curve2.Line(new Vector2(x, y0), new Vector2(x + 10000, y0 + 10000)));
                curves.Add(Curve2.Line(new Vector2(x, y0 + 10000), new Vector2(x + 10000, y0)));
            }

            return curves;
        }

        private static List<Curve2> WorldAxes(PlacedGrid placement, GridSystem system) =>
            placement.With(system).Layout(0, new GridTolerances()).Axes.Select(a => a.Curve).ToList();

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(1000, 2000, 30)]
        public void Merge_Adds_New_Groups_Where_The_Curves_Are(double x, double y, double angleDeg)
        {
            GridSystem shared = GridTestData.Rectangle();
            var placement = new PlacedGrid(shared.Clone(), x, y, angleDeg * GridTestData.Deg);
            List<Curve2> curves = DiagonalCurves();

            GridCurveMerge result = GridCurves.Merge(shared, placement, curves, null);

            Assert.Equal(6, result.Added);
            Assert.Equal(0, result.Skipped);
            Assert.Equal(shared.Groups.Count + 2, result.System.Groups.Count);
            Assert.Equal(shared.Axes.Count + 6, result.System.Axes.Count);
            Assert.Equal(2, result.NewIds.Count);
            List<Curve2> world = WorldAxes(placement, result.System);
            foreach (Curve2 curve in curves)
            {
                Assert.Contains(world, axis => GridCurves.Covers(axis, curve));
            }

            // Trục cũ giữ nguyên tên + chỗ; lưới truyền vào không đổi.
            Assert.Equal(shared.Axes.Select(a => a.Name), result.System.Axes.Take(shared.Axes.Count).Select(a => a.Name));
            Assert.Equal(shared.Axes.Count, GridTestData.Rectangle().Axes.Count);
        }

        [Fact]
        public void Merge_Gives_Names_That_Do_Not_Clash()
        {
            GridSystem shared = GridTestData.Rectangle();
            var placement = new PlacedGrid(shared.Clone(), 0, 0, 0);
            var curves = new List<Curve2>
            {
                // Hai nét đứng (đánh số) + hai nét ngang (đánh chữ) + một nét lẻ xiên.
                Curve2.Line(new Vector2(40000, 0), new Vector2(40000, 9000)),
                Curve2.Line(new Vector2(45000, 0), new Vector2(45000, 9000)),
                Curve2.Line(new Vector2(38000, 1000), new Vector2(47000, 1000)),
                Curve2.Line(new Vector2(38000, 6000), new Vector2(47000, 6000)),
            };

            GridCurveMerge result = GridCurves.Merge(shared, placement, curves, null);

            List<string> names = result.System.Axes.Select(a => a.Name.Trim()).ToList();
            Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            int maxNumber = shared.Axes.Select(a => int.TryParse(a.Name, out int n) ? n : 0).Max();
            Assert.Contains((maxNumber + 1).ToString(), names);
        }

        [Fact]
        public void Merge_Skips_Curves_Lying_On_Existing_Axes()
        {
            GridSystem shared = GridTestData.Rectangle();
            var placement = new PlacedGrid(shared.Clone(), 500, 500, 0);
            Curve2 axis = WorldAxes(placement, shared)[1];
            Vector2 u = (axis.End - axis.Start) / axis.Start.DistanceTo(axis.End);
            var traced = Curve2.Line(axis.Start + (u * 300), axis.End - (u * 700)); // nét CAD vẽ lại trục có sẵn, ngắn hơn

            GridCurveMerge result = GridCurves.Merge(shared, placement, new[] { traced, traced }, null);

            Assert.Equal(0, result.Added);
            Assert.Equal(2, result.Skipped);
            Assert.Equal(shared.Axes.Count, result.System.Axes.Count);
            Assert.Empty(result.NewIds);
        }

        [Fact]
        public void Single_Curve_Becomes_Free_Axis_With_Unused_Name()
        {
            GridSystem shared = GridTestData.Rectangle();
            shared.Axes[0].Name = "X1";
            var placement = new PlacedGrid(shared.Clone(), 0, 0, 0);
            var lone = Curve2.Line(new Vector2(50000, 0), new Vector2(53000, 7000));

            GridCurveMerge result = GridCurves.Merge(shared, placement, new[] { lone }, null);

            Assert.Equal(1, result.Added);
            GridAxisDef added = result.System.Axes.Last();
            Assert.True(string.IsNullOrEmpty(added.Group));
            Assert.Equal("X2", added.Name);
            Assert.Equal(new[] { added.Id }, result.NewIds);
        }

        [Fact]
        public void Covers_Matches_Lines_And_Arcs()
        {
            var line = Curve2.Line(new Vector2(0, 0), new Vector2(10000, 0));
            Assert.True(GridCurves.Covers(line, Curve2.Line(new Vector2(12000, 5), new Vector2(15000, -5))));
            Assert.False(GridCurves.Covers(line, Curve2.Line(new Vector2(0, 600), new Vector2(10000, 600))));
            Assert.False(GridCurves.Covers(line, Curve2.Line(new Vector2(0, 0), new Vector2(10000, 3000))));

            Curve2 arc = Curve2.Arc(new Vector2(0, 0), 6000, 0, Math.PI / 2);
            Assert.True(GridCurves.Covers(arc, Curve2.Arc(new Vector2(3, 0), 6002, Math.PI, Math.PI / 4)));
            Assert.False(GridCurves.Covers(arc, Curve2.Arc(new Vector2(0, 0), 8000, 0, Math.PI / 2)));
            Assert.False(GridCurves.Covers(arc, line));
        }
    }
}
