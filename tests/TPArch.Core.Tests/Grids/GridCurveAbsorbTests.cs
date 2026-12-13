using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Quét lưới có cả lưới cũ + nét mới (06/12): nét song song nối vào nhóm đã có (<see cref="GridCurves.Absorb"/>).</summary>
    public class GridCurveAbsorbTests
    {
        private static List<Curve2> WorldAxes(PlacedGrid placement, GridSystem system) =>
            placement.With(system).Layout(0, new GridTolerances()).Axes.Select(a => a.Curve).ToList();

        private static List<string> Names(GridSystem system, string group) => system.AxesOf(group).Select(a => a.Name).ToList();

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(1000, 2000, 30)]
        public void Absorb_Appends_Parallel_Lines_To_The_Group_And_Cross_Axes_Reach_Them(double x, double y, double angleDeg)
        {
            // Trục dọc 1–5 cách 3600 (x = 0 … 14400); ba nét dọc mới ở x = 18000, 21600, 26000 — như ảnh: nét CAD bên phải lưới.
            GridSystem system = GridTestData.Rectangle();
            var placement = new PlacedGrid(system.Clone(), x, y, angleDeg * GridTestData.Deg);
            var curves = new[] { 18000.0, 21600, 26000 }
                .Select(lx => Curve2.Line(placement.ToWorld(new Vector2(lx, -2000)), placement.ToWorld(new Vector2(lx, 12000))))
                .ToList();

            GridCurveMerge result = GridCurves.Absorb(system, placement, curves, null);

            Assert.Equal(3, result.Added);
            Assert.Equal(3, result.Extended);
            Assert.Equal(system.Groups.Count, result.System.Groups.Count); // không thêm nhóm
            Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "7", "8" }, Names(result.System, "v"));
            Assert.Equal(new[] { 3600.0, 3600, 3600, 3600, 3600, 3600, 4400 }, result.System.FindGroup("v")!.Spacings);

            List<Curve2> world = WorldAxes(placement, result.System);
            foreach (Curve2 curve in curves)
            {
                Assert.Contains(world, axis => GridCurves.Covers(axis, curve));
            }

            // Trục ngang A kéo dài ôm tới trục 8 (x = 26000 + đoạn thò).
            LaidOutAxis axisA = placement.With(result.System).Layout(0, new GridTolerances()).Axes.Single(a => a.Name == "A");
            double reach = new[] { axisA.Curve.Start, axisA.Curve.End }.Max(p => placement.ToLocal(p).X);
            Assert.True(reach >= 26000 - 1e-6, $"trục A chỉ tới x = {reach}");
            Assert.Equal(5, GridTestData.Rectangle().AxesOf("v").Count); // lưới truyền vào không đổi
        }

        [Fact]
        public void Absorb_Inserts_Between_As_Sub_Axis_And_Before_First_Moves_Anchor()
        {
            GridSystem system = GridTestData.Rectangle();
            var placement = new PlacedGrid(system.Clone(), 0, 0, 0);
            var curves = new List<Curve2>
            {
                Curve2.Line(new Vector2(5000, 0), new Vector2(5000, 9000)),   // giữa trục 2 (3600) và 3 (7200)
                Curve2.Line(new Vector2(-3000, 0), new Vector2(-3000, 9000)), // trước trục 1
            };

            GridCurveMerge result = GridCurves.Absorb(system, placement, curves, null);

            Assert.Equal(2, result.Extended);
            Assert.Equal(new[] { "6", "1", "2", "2a", "3", "4", "5" }, Names(result.System, "v"));
            Assert.Equal(new[] { 3000.0, 3600, 1400, 2200, 3600, 3600 }, result.System.FindGroup("v")!.Spacings);
            GridGroup v = result.System.FindGroup("v")!;
            Assert.Contains("h", v.Crosses); // dời điểm gắn: vẫn cùng khối với trục ngang
            List<Curve2> world = WorldAxes(placement, result.System);
            foreach (Curve2 curve in curves)
            {
                Assert.Contains(world, axis => GridCurves.Covers(axis, curve));
            }

            // Trục ngang A kéo dài ôm tới trục mới trước trục 1 (x = −3000).
            LaidOutAxis axisA = placement.With(result.System).Layout(0, new GridTolerances()).Axes.Single(a => a.Name == "A");
            Assert.True(new[] { axisA.Curve.Start, axisA.Curve.End }.Min(p => p.X) <= -3000 + 1e-6);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(1)]
        public void Absorb_Slanted_Lines_Cross_The_Perpendicular_Group_With_Aligned_Bubbles(int count)
        {
            // Ảnh 06/12: nét xiên ~70° bên phải lưới (trục đứng 1–5 đánh số, trục ngang A–D chữ) → tên tiếp dãy gần cùng phương (6, 7, 8 trái → phải),
            // trục xiên kéo dài cắt A–D, đầu trục thẳng hàng đầu trục đứng (y = −1500 / 10500), trục A–D kéo dài ôm tới trục xiên.
            GridSystem system = GridTestData.Rectangle();
            var placement = new PlacedGrid(system.Clone(), 0, 0, 0);
            var curves = Enumerable.Range(0, count)
                .Select(k => Curve2.Line(new Vector2(20000 + (4000 * k), 2000 + (500 * k)), new Vector2(22000 + (4000 * k), 2000 + (500 * k) + (2000 * System.Math.Tan(70 * GridTestData.Deg)))))
                .ToList();

            GridCurveMerge result = GridCurves.Absorb(system, placement, curves, null);

            Assert.Equal(count, result.Added);
            List<GridAxisDef> fresh = result.System.Axes.Where(a => system.FindAxis(a.Id) is null).ToList();
            GridLayoutResult layout = placement.With(result.System).Layout(0, new GridTolerances());
            List<LaidOutAxis> slanted = fresh.Select(a => layout.Axis(a.Id)!).OrderBy(a => a.Curve.PointAt(0.5).X).ToList();
            Assert.Equal(Enumerable.Range(6, count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)), slanted.Select(a => a.Name));
            foreach (LaidOutAxis axis in slanted)
            {
                double[] ys = new[] { axis.Curve.Start.Y, axis.Curve.End.Y }.OrderBy(y => y).ToArray();
                Assert.Equal(-1500, ys[0], 3);
                Assert.Equal(10500, ys[1], 3);
            }

            LaidOutAxis axisA = layout.Axes.Single(a => a.Name == "A");
            double farthest = slanted.Max(a => System.Math.Max(a.Curve.Start.X, a.Curve.End.X));
            Assert.True(System.Math.Max(axisA.Curve.Start.X, axisA.Curve.End.X) >= slanted.Last().Curve.Start.X - 1e-6);
            Assert.True(farthest > 20000);
        }

        [Fact]
        public void Absorb_Skips_Existing_Axes_And_Sends_Other_Lines_To_New_Groups()
        {
            GridSystem system = GridTestData.Rectangle();
            var placement = new PlacedGrid(system.Clone(), 0, 0, 0);
            var curves = new List<Curve2>
            {
                Curve2.Line(new Vector2(3600, -500), new Vector2(3600, 9500)),     // trùng trục 2
                Curve2.Line(new Vector2(20000, 0), new Vector2(30000, 10000)),     // xiên 45° — nhóm mới
                Curve2.Line(new Vector2(24000, 0), new Vector2(34000, 10000)),
                Curve2.Line(new Vector2(0, 12000), new Vector2(14400, 12000)),     // ngang, sau trục D (9000) → E
            };

            GridCurveMerge result = GridCurves.Absorb(system, placement, curves, null);

            Assert.Equal(1, result.Skipped);
            Assert.Equal(1, result.Extended);
            Assert.Equal(3, result.Added);
            Assert.Equal(new[] { "A", "B", "C", "D", "E" }, Names(result.System, "h"));
            Assert.Equal(system.Groups.Count + 1, result.System.Groups.Count);
        }

        [Fact]
        public void Absorb_Many_Lines_In_Any_Order_Continues_Names_In_Sequence()
        {
            // Quét xref (13/12): nét đến theo thứ tự chọn, không theo vị trí → vẫn nối tên 6, 7, 8 (không chen thành 5a, 5aa).
            GridSystem system = GridTestData.Rectangle();
            var placement = new PlacedGrid(system.Clone(), 0, 0, 0);
            var curves = new[] { 30000.0, 18000, 24000 }.Select(x => Curve2.Line(new Vector2(x, -2000), new Vector2(x, 12000))).ToList();

            GridCurveMerge result = GridCurves.Absorb(system, placement, curves, null);

            Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "7", "8" }, Names(result.System, "v"));
        }
    }
}
