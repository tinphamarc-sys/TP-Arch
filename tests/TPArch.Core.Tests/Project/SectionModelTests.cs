using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mặt cắt / mặt đứng có cấu kiện (R5b, spec docs/specs/project/sections.md).</summary>
    public class SectionModelTests
    {
        private static readonly Vector2 Start = new Vector2(0, 0);

        private static readonly Vector2 End = new Vector2(10000, 0);

        private static Wall MakeWall(double x0, double y0, double x1, double y1, double height = 3000, double thickness = 200)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = 0;
            wall.Height = height;
            return wall;
        }

        private static WallOpening Opening(double station, double width, double sill, double height)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Station = station;
            opening.Width = width;
            opening.SillHeight = sill;
            opening.Height = height;
            return opening;
        }

        private static List<Segment2> Horizontal(SectionDrawing d, double y) =>
            d.Beyond.Where(s => Math.Abs(s.Start.Y - y) < 1e-6 && Math.Abs(s.End.Y - y) < 1e-6).OrderBy(s => Math.Min(s.Start.X, s.End.X)).ToList();

        [Fact]
        public void Crossing_Wall_Is_Cut_And_Hides_Wall_Behind()
        {
            var solids = SectionSolids.FromWall(MakeWall(1000, 3000, 9000, 3000))
                .Concat(SectionSolids.FromWall(MakeWall(5000, -2000, 5000, 2000))).ToList();

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, solids);

            SectionRect cut = Assert.Single(d.Cuts);
            Assert.Equal(4900, cut.X0, 6);
            Assert.Equal(5100, cut.X1, 6);
            Assert.Equal(0, cut.Y0, 6);
            Assert.Equal(3000, cut.Y1, 6);
            Assert.Equal(SolidKinds.Wall, cut.Kind);

            // Tường phía sau: 2 cạnh đứng + đỉnh / chân bị vùng cắt chia đôi.
            Assert.Equal(6, d.Beyond.Count);
            List<Segment2> top = Horizontal(d, 3000);
            Assert.Equal(2, top.Count);
            Assert.Equal(1000, Math.Min(top[0].Start.X, top[0].End.X), 6);
            Assert.True(Math.Max(top[0].Start.X, top[0].End.X) < 4900);
            Assert.True(Math.Min(top[1].Start.X, top[1].End.X) > 5100);
            Assert.Equal(4, d.CutOutline.Count);
        }

        [Theory]
        [InlineData(900, 1200, 2)]  // cửa sổ: phần dưới bậu + phần trên đầu cửa
        [InlineData(0, 2100, 1)]    // cửa đi: chỉ phần trên đầu cửa
        public void Cut_Through_Opening_Leaves_Wall_Above_And_Below(double sill, double height, int pieces)
        {
            Wall wall = MakeWall(5000, -2000, 5000, 2000);
            wall.Openings.Add(Opening(2000, 900, sill, height));

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, SectionSolids.FromWall(wall));

            Assert.Equal(pieces, d.Cuts.Count);
            Assert.Contains(d.Cuts, c => Math.Abs(c.Y0 - (sill + height)) < 1e-6 && Math.Abs(c.Y1 - 3000) < 1e-6);
            if (pieces == 2)
            {
                Assert.Contains(d.Cuts, c => Math.Abs(c.Y0) < 1e-6 && Math.Abs(c.Y1 - sill) < 1e-6);
            }
        }

        [Fact]
        public void Looking_Right_Mirrors_And_Skips_What_Is_Behind_The_Viewer()
        {
            var solids = SectionSolids.FromWall(MakeWall(1000, 3000, 9000, 3000))
                .Concat(SectionSolids.FromWall(MakeWall(3000, -2000, 3000, 2000))).ToList();

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: false, solids);

            SectionRect cut = Assert.Single(d.Cuts);
            Assert.Equal(6900, cut.X0, 6);
            Assert.Equal(7100, cut.X1, 6);
            Assert.Empty(d.Beyond); // tường y = 3000 nằm sau lưng khi nhìn về phía y âm
        }

        [Fact]
        public void Elevation_Shows_Window_Outline_Without_Cutting()
        {
            Wall wall = MakeWall(1000, 3000, 9000, 3000);
            wall.Openings.Add(Opening(4000, 1200, 900, 1500));

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, SectionSolids.FromWall(wall), cut: false);

            Assert.Empty(d.Cuts);
            Assert.Equal(8, d.Beyond.Count);
            Assert.Contains(d.Beyond, s => Math.Abs(s.Start.Y - 900) < 1e-6 && Math.Abs(s.End.Y - 900) < 1e-6
                && Math.Abs(Math.Min(s.Start.X, s.End.X) - 4400) < 1e-6 && Math.Abs(Math.Max(s.Start.X, s.End.X) - 5600) < 1e-6);
        }

        [Fact]
        public void Nearer_Wall_Hides_Farther_One_And_Bottom_Line_Stays_Continuous()
        {
            var solids = SectionSolids.FromWall(MakeWall(1000, 3000, 9000, 3000))
                .Concat(SectionSolids.FromWall(MakeWall(2000, 1500, 4000, 1500, height: 1500))).ToList();

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, solids, cut: false);

            Assert.Equal(7, d.Beyond.Count);
            Segment2 ground = Assert.Single(Horizontal(d, 0));
            Assert.Equal(1000, Math.Min(ground.Start.X, ground.End.X), 6);
            Assert.Equal(9000, Math.Max(ground.Start.X, ground.End.X), 6);
            Assert.Single(Horizontal(d, 1500));
        }

        private static List<Segment2> Vertical(SectionDrawing d) =>
            d.Beyond.Where(s => Math.Abs(s.Start.X - s.End.X) < 1e-6).OrderBy(s => s.Start.X).ToList();

        private static void AssertSpan(double lo, double hi, double a, double b)
        {
            Assert.InRange(Math.Min(a, b), lo - 0.6, lo + 0.6); // khối che nở 0,5 mm
            Assert.InRange(Math.Max(a, b), hi - 0.6, hi + 0.6);
        }

        [Fact]
        public void Elevation_Of_A_Closed_Ring_Keeps_Its_Two_Corner_Edges()
        {
            // Mặt đứng từng mất nét đứng hai góc nhà (26/12): tường trước và tường hông cùng kết thúc ở góc, hai khối che lẫn nhau.
            Wall ring = MakeWall(1000, 2000, 7000, 2000);
            ring.Path = new List<WallVertex> { new WallVertex(1000, 2000), new WallVertex(7000, 2000), new WallVertex(7000, 6000), new WallVertex(1000, 6000) };
            ring.Closed = true;

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, SectionSolids.FromWall(ring), cut: false);

            List<Segment2> edges = Vertical(d);
            Assert.Equal(2, edges.Count); // không có vạch ở bề dày tường hông (1100 / 6900)
            Assert.Equal(900, edges[0].Start.X, 3);
            Assert.Equal(7100, edges[1].Start.X, 3);
            Assert.All(edges, e => AssertSpan(0, 3000, e.Start.Y, e.End.Y));
            foreach (double y in new[] { 0.0, 3000 })
            {
                Segment2 line = Assert.Single(Horizontal(d, y));
                AssertSpan(900, 7100, line.Start.X, line.End.X);
            }
        }

        [Theory]
        [InlineData(WallJustification.Left)]
        [InlineData(WallJustification.Center)]
        [InlineData(WallJustification.Right)]
        public void Four_Separate_Walls_Look_Like_One_Ring(string side)
        {
            // Tách vòng tường (X1) thành bốn tường rời: góc nhà vẫn kín, không thêm vạch ở bề dày tường hông (26/12).
            var corners = new[] { new Vector2(1000, 2000), new Vector2(7000, 2000), new Vector2(7000, 6000), new Vector2(1000, 6000) };
            List<Wall> walls = Enumerable.Range(0, 4).Select(i =>
            {
                Vector2 a = corners[i], b = corners[(i + 1) % 4];
                Wall wall = MakeWall(a.X, a.Y, b.X, b.Y);
                wall.Justification = side;
                return wall;
            }).ToList();
            WallJoinResult joins = WallJoiner.Compute(walls);
            walls.ForEach(w => w.Joins = joins.Joins[w.Id]);
            Wall ring = MakeWall(0, 0, 1, 0);
            ring.Justification = side;
            ring.Path = corners.Select(p => new WallVertex(p.X, p.Y)).ToList();
            ring.Closed = true;

            foreach (bool cut in new[] { false, true })
            {
                var start = new Vector2(0, cut ? 4000 : 0);
                SectionDrawing one = SectionCutter.Build(start, start + End, lookLeft: true, SectionSolids.FromWallWithNiches(ring), cut);
                SectionDrawing four = SectionCutter.Build(start, start + End, lookLeft: true, walls.SelectMany(SectionSolids.FromWallWithNiches), cut);

                Assert.Equal(cut ? 2 : 0, four.Cuts.Count);
                Assert.Equal(Lines(one.Beyond), Lines(four.Beyond));
                Assert.Equal(Lines(one.CutOutline), Lines(four.CutOutline));
            }
        }

        private static List<string> Lines(IEnumerable<Segment2> segments) => segments
            .Select(s => FormattableString.Invariant($"{s.Start.X:0} {s.Start.Y:0} - {s.End.X:0} {s.End.Y:0}")).OrderBy(s => s, StringComparer.Ordinal).ToList();

        [Theory]
        [InlineData(8000, false)] // tường chạy quá mép hình: để hở
        [InlineData(5000, true)] // tường hết đúng ở mép hình: có nét đầu tường
        public void A_View_That_Stops_Inside_The_House_Has_No_Line_At_Its_Edge(double wallEnd, bool line)
        {
            Vector2[] Box(double x0, double y0, double x1, double y1) => new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
            var solids = new[] { new SectionSolid(SolidKinds.Wall, Box(1000, 2900, wallEnd, 3100), 0, 3000), new SectionSolid(SolidKinds.Slab, Box(-900, -500, 9000, 2000), -120, 0) };
            bool AtEdge(Segment2 s, double x) => Math.Abs(s.Start.X - x) < 1 && Math.Abs(s.End.X - x) < 1;

            SectionDrawing closed = SectionCutter.Build(Start, new Vector2(5000, 0), lookLeft: true, solids);
            SectionDrawing open = SectionCutter.Build(Start, new Vector2(5000, 0), lookLeft: true, solids, open: true);

            Assert.Contains(closed.Beyond, s => AtEdge(s, 5000));
            Assert.Equal(line, open.Beyond.Any(s => AtEdge(s, 5000)));
            Assert.Contains(open.Beyond, s => AtEdge(s, 1000)); // đầu tường thật ở giữa hình
            Assert.Contains(closed.CutOutline, s => AtEdge(s, 0)); // sàn bị cắt dọc, dài quá hai mép
            Assert.DoesNotContain(open.CutOutline, s => AtEdge(s, 0) || AtEdge(s, 5000));
            Assert.Equal(2, open.CutOutline.Count); // mặt trên, mặt dưới sàn
        }

        [Fact]
        public void Ground_Line_Replaces_The_Wall_Foot_Lines_Under_It()
        {
            Wall wall = MakeWall(1000, 3000, 9000, 3000);
            wall.Openings.Add(Opening(4000, 900, 0, 2100));
            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, SectionSolids.FromWall(wall), cut: false);
            int before = d.Beyond.Count;

            Segment2 ground = SectionCutter.Ground(d, 500)!.Value;

            AssertSpan(500, 9500, ground.Start.X, ground.End.X);
            Assert.Equal(0, ground.Start.Y, 3);
            Assert.Empty(Horizontal(d, 0)); // chân tường nằm trùng đường mặt đất: chỉ còn một nét
            Assert.Equal(before - 1, d.Beyond.Count);
            Assert.Null(SectionCutter.Ground(new SectionDrawing(), 500));
        }

        [Fact]
        public void Walls_In_One_Face_Have_No_Seam_And_A_Lower_One_Keeps_Its_Own_End()
        {
            var solids = SectionSolids.FromWall(MakeWall(1000, 3000, 5000, 3000))
                .Concat(SectionSolids.FromWall(MakeWall(5000, 3000, 7000, 3000)))
                .Concat(SectionSolids.FromWall(MakeWall(7000, 3000, 9000, 3000, height: 1200))).ToList();

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, solids, cut: false);

            List<Segment2> edges = Vertical(d);
            Assert.Equal(new[] { 1000.0, 7000, 9000 }, edges.Select(e => Math.Round(e.Start.X, 3)).ToArray());
            AssertSpan(0, 3000, edges[0].Start.Y, edges[0].End.Y);
            AssertSpan(1200, 3000, edges[1].Start.Y, edges[1].End.Y); // chỉ phần nhô cao hơn tường thấp
            AssertSpan(0, 1200, edges[2].Start.Y, edges[2].End.Y);
            Segment2 top = Assert.Single(Horizontal(d, 3000));
            AssertSpan(1000, 7000, top.Start.X, top.End.X);
        }

        [Theory]
        [InlineData(3000, 2)] // cột bằng mặt giữa tường: không vạch
        [InlineData(8850, 2)] // cột bằng mặt ở đầu tường: mép ngoài là mép cột
        public void Column_Flush_With_The_Wall_Draws_No_Seam(double x, int edges)
        {
            var solids = SectionSolids.FromWall(MakeWall(1000, 3000, 9000, 3000)).ToList();
            var box = new List<Vector2> { new Vector2(x, 2900), new Vector2(x + 300, 2900), new Vector2(x + 300, 3200), new Vector2(x, 3200) };
            solids.Add(new SectionSolid(SolidKinds.Column, box, 0, 3000));

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, solids, cut: false);

            List<Segment2> vertical = Vertical(d);
            Assert.Equal(edges, vertical.Count);
            Assert.Equal(1000, vertical[0].Start.X, 3);
            Assert.Equal(Math.Max(9000, x + 300), vertical[1].Start.X, 3);
        }

        [Fact]
        public void Slab_And_Beam_Are_Cut_With_Their_Own_Elevations()
        {
            var slab = new Slab
            {
                Boundary = new List<SlabVertex> { new SlabVertex(0, -3000), new SlabVertex(6000, -3000), new SlabVertex(6000, 3000), new SlabVertex(0, 3000) },
                Thickness = 120,
                TopElevation = 3600,
            };
            var beam = new Beam { X = 3000, Y = -3000, Angle = Math.PI / 2, Length = 6000, Width = 220, Depth = 400, TopElevation = 3600 };

            SectionDrawing d = SectionCutter.Build(Start, End, lookLeft: true, new[] { SectionSolids.FromSlab(slab), SectionSolids.FromBeam(beam) });

            Assert.Contains(d.Cuts, c => c.Kind == SolidKinds.Slab && Math.Abs(c.X0) < 1e-6 && Math.Abs(c.X1 - 6000) < 1e-6
                && Math.Abs(c.Y0 - 3480) < 1e-6 && Math.Abs(c.Y1 - 3600) < 1e-6);
            Assert.Contains(d.Cuts, c => c.Kind == SolidKinds.Beam && Math.Abs(c.X0 - 2890) < 1e-6 && Math.Abs(c.X1 - 3110) < 1e-6
                && Math.Abs(c.Y0 - 3200) < 1e-6);
        }

        [Fact]
        public void Elevation_Title_Uses_Axes_And_Names_Count_Up()
        {
            var view = new SectionView { Kind = SectionKinds.Elevation, Name = "MĐ1" };

            Assert.Equal("MẶT ĐỨNG TRỤC 1-3", SectionRules.Title(view, new[] { "1", "2", "3" }));
            Assert.Equal("MẶT ĐỨNG MĐ1", SectionRules.Title(view));
            Assert.Equal("MẶT CẮT A-A", SectionRules.Title(new SectionView { Name = "A" }));
            Assert.Equal("MĐ2", SectionRules.NextElevationName(new[] { "MĐ1" }));
        }

        [Fact]
        public void Elevation_Line_Outside_Grid_Still_Crosses_Extended_Axes()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 4000.0, 4000 }, GridNames.Numbers(3));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 5000.0 }, GridNames.Letters(2));
            var start = new Vector2(-1000, -100000);
            var end = new Vector2(9000, -100000);

            Assert.Empty(SectionRules.AxisCrossings(grid, start, end));
            Assert.Equal(new[] { "1", "2", "3" }, SectionRules.AxisCrossings(grid, start, end, extendAxes: true).Select(c => c.Name).ToArray());
        }

        [Fact]
        public void Occluder_Wall_Hides_Column_Behind_It_And_Draws_Nothing_Itself()
        {
            // Người dùng 04/12: cột nằm sau tường trên mặt bằng → mặt cắt không được thấy nét cột. Nhìn về -Y: tường (y -1500…-1700) trước cột (y -2000…-2300).
            static List<Vector2> Box(double x0, double y0, double x1, double y1) => new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
            var column = new SectionSolid(SolidKinds.Column, Box(4000, -2300, 4300, -2000), 0, 3300);
            var wall = new SectionSolid(SolidKinds.Wall, Box(0, -1700, 10000, -1500), 0, 3300);

            SectionDrawing open = SectionCutter.Build(Start, End, false, new[] { column });
            SectionDrawing hidden = SectionCutter.Build(Start, End, false, new[] { column }, occluders: new[] { wall });

            Assert.NotEmpty(open.Beyond);
            Assert.Empty(hidden.Beyond); // tường che hết, bản thân tường (chỉ che) không có nét
            Assert.Empty(hidden.Cuts);
        }

        [Fact]
        public void Long_Slanted_Wall_Does_Not_Hide_Column_Jutting_In_Front_Of_It()
        {
            // ABC 04/12 ("cột mb lòi ra khỏi tường mà mặt cắt không thấy"): tường dài xiên — đầu gần nằm TRƯỚC mặt cột, nhưng ngay chỗ cột mặt tường nằm SAU mặt cột.
            // Nhìn về -Y: mặt tường từ độ sâu 1000 (x = 0) tới 1200 (x = 10000); cột x 8000…8400, mặt trước sâu 1150 (mặt tường chỗ đó ≈ 1160–1168).
            var wall = new SectionSolid(SolidKinds.Wall, new List<Vector2> { new Vector2(0, -1000), new Vector2(10000, -1200), new Vector2(10000, -1400), new Vector2(0, -1200) }, 0, 3300);
            var column = new SectionSolid(SolidKinds.Column, new List<Vector2> { new Vector2(8000, -1400), new Vector2(8400, -1400), new Vector2(8400, -1150), new Vector2(8000, -1150) }, 0, 3300);

            SectionDrawing drawing = SectionCutter.Build(Start, End, false, new[] { column }, occluders: new[] { wall });

            Assert.NotEmpty(drawing.Beyond);
        }
    }
}
