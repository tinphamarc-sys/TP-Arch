using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    public class WallTraceTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(new Vector2(x0, y0), new Vector2(x1, y1));

        private static List<Segment2> Rect(double x0, double y0, double x1, double y1) =>
            new List<Segment2> { S(x0, y0, x1, y0), S(x1, y0, x1, y1), S(x1, y1, x0, y1), S(x0, y1, x0, y0) };

        [Fact]
        public void Two_Parallel_Lines_Make_One_Wall_On_The_Centre_With_A_Rounded_Thickness()
        {
            WallTraceResult result = WallTrace.Trace(new[] { S(0, 0, 3000, 0), S(0, 113, 3000, 113) });

            TracedWall wall = Assert.Single(result.Walls);
            Assert.Equal(110, wall.Thickness, 3); // số tròn (16/12, spec deploy-precision P2: bội 10 lệch ≤ 3); hai mặt dài như nhau → giữ tim (P3)
            Assert.Equal(56.5, wall.Start.Y, 3);
            Assert.Equal(3000, wall.Length, 3);

            // 98,6 → 100 (bắt điểm lệch).
            Assert.Equal(100, Assert.Single(WallTrace.Trace(new[] { S(0, 0, 3000, 0), S(0, 98.6, 3000, 98.6) }).Walls).Thickness, 3);
        }

        [Fact]
        public void Lines_Too_Far_Apart_Or_Too_Close_Are_Not_A_Wall()
        {
            Assert.Empty(WallTrace.Trace(new[] { S(0, 0, 3000, 0), S(0, 3000, 3000, 3000) }).Walls); // hai mặt tường của một phòng
            Assert.Empty(WallTrace.Trace(new[] { S(0, 0, 3000, 0), S(0, 10, 3000, 10) }).Walls); // nét đôi
        }

        [Fact]
        public void Duplicated_And_Split_Faces_Merge_Into_One_Wall()
        {
            var faces = new[] { S(0, 0, 1500, 0), S(1500, 0, 3000, 0), S(0, 0, 3000, 0), S(3000, 200, 0, 200) };

            TracedWall wall = Assert.Single(WallTrace.Trace(faces).Walls);
            Assert.Equal(200, wall.Thickness, 3);
            Assert.Equal(3000, wall.Length, 3);
        }

        [Fact]
        public void L_Corner_Outline_Gives_Two_Walls_Meeting_At_The_Corner_Centre()
        {
            // Tường chữ L dày 200: ngoài (0,0)-(4000,0)-(4000,3000), trong (0,200)-(3800,200)-(3800,3000).
            var faces = new List<Segment2>
            {
                S(0, 0, 4000, 0), S(4000, 0, 4000, 3000), S(0, 200, 3800, 200), S(3800, 200, 3800, 3000), S(0, 0, 0, 200), S(3800, 3000, 4000, 3000),
            };

            List<TracedWall> walls = WallTrace.Trace(faces).Walls;
            Assert.Equal(2, walls.Count);
            var corner = new Vector2(3900, 100);
            Assert.All(walls, w => Assert.True(w.Start.IsEqualTo(corner, 0.01) || w.End.IsEqualTo(corner, 0.01), w.ToString()));
        }

        [Fact]
        public void T_Junction_Keeps_The_Bar_Whole_And_Brings_The_Stem_To_Its_Centre()
        {
            // Thanh ngang dày 200 (y 0..200, x 0..6000); thân đứng dày 100 (x 2950..3050) từ mặt trên thanh lên y 3000.
            var faces = new List<Segment2>
            {
                S(0, 0, 6000, 0), S(0, 200, 2950, 200), S(3050, 200, 6000, 200), S(2950, 200, 2950, 3000), S(3050, 200, 3050, 3000),
            };

            List<TracedWall> walls = WallTrace.Trace(faces).Walls;
            Assert.Equal(2, walls.Count);
            TracedWall bar = walls.Single(w => Math.Abs(w.Thickness - 200) < 0.01);
            TracedWall stem = walls.Single(w => Math.Abs(w.Thickness - 100) < 0.01);
            Assert.Equal(6000, bar.Length, 3);
            Assert.Equal(100, Math.Min(stem.Start.Y, stem.End.Y), 3);
        }

        [Fact]
        public void A_Door_Gap_Is_Bridged_Only_When_A_Door_Block_Sits_In_It()
        {
            var faces = new List<Segment2> { S(0, 0, 1000, 0), S(1900, 0, 4000, 0), S(0, 200, 1000, 200), S(1900, 200, 4000, 200) };

            Assert.Equal(2, WallTrace.Trace(faces).Walls.Count);
            TracedWall wall = Assert.Single(WallTrace.Trace(faces, new[] { new Vector2(1000, 0) }).Walls);
            Assert.Equal(4000, wall.Length, 3);
        }

        [Fact]
        public void A_Closed_Rectangle_Room_Of_Walls_Traces_Four_Closed_Corners()
        {
            List<Segment2> faces = Rect(0, 0, 5000, 4000);
            faces.AddRange(Rect(200, 200, 4800, 3800));

            List<TracedWall> walls = WallTrace.Trace(faces).Walls;
            Assert.Equal(4, walls.Count);
            Assert.All(walls, w => Assert.Equal(200, w.Thickness, 3));
            var ends = walls.SelectMany(w => new[] { w.Start, w.End }).ToList();
            Assert.All(ends, e => Assert.Equal(2, ends.Count(o => o.IsEqualTo(e, 0.01)))); // mỗi góc đúng hai đầu tường gặp nhau
        }

        [Fact]
        public void Tapered_Wall_Inside_A_Wall_Hatch_Becomes_A_Free_Region()
        {
            // Mặt trong y = 300 thẳng, mặt ngoài xiên y = 0 → 280 dọc 6000 (dày 300 → 20): không dải dày đều, hatch tường phủ đúng hình.
            var faces = new List<Segment2> { S(0, 300, 6000, 300), S(0, 0, 6000, 280), S(0, 0, 0, 300), S(6000, 280, 6000, 300) };
            var area = new List<Vector2> { new Vector2(0, 0), new Vector2(6000, 280), new Vector2(6000, 300), new Vector2(0, 300) };

            WallTraceResult result = WallTrace.Trace(faces, null, new[] { area });

            Assert.Empty(result.Walls);
            List<Vector2> region = Assert.Single(result.Regions);
            Assert.Equal(Math.Abs(Polyline2.SignedArea(area)), Math.Abs(Polyline2.SignedArea(region)), 0);
        }

        [Fact]
        public void Real_Partner_Plan_Traces_Walls_With_The_Drawn_Thicknesses()
        {
            List<Segment2> faces = SampleFaces.Select(f => S(f[0], f[1], f[2], f[3])).ToList();
            List<Vector2> doors = SampleDoors.Select(d => new Vector2(d[0], d[1])).ToList();

            List<IReadOnlyList<Vector2>> areas = SampleAreas.Select(a => (IReadOnlyList<Vector2>)Enumerable.Range(0, a.Length / 2).Select(i => new Vector2(a[2 * i], a[(2 * i) + 1])).ToList()).ToList();

            WallTraceResult result = WallTrace.Trace(faces, doors, areas);

            string? dump = Environment.GetEnvironmentVariable("TPA_TRACE_OUT");
            if (!string.IsNullOrEmpty(dump))
            {
                File.WriteAllLines(dump!, result.Walls.Select(w => string.Join(",", new[] { w.Start.X, w.Start.Y, w.End.X, w.End.Y, w.Thickness }
                    .Select(v => v.ToString("0.###", CultureInfo.InvariantCulture))))
                    .Concat(result.Regions.Select(r => "R," + string.Join(";", r.Select(p => p.X.ToString("0.###", CultureInfo.InvariantCulture) + " " + p.Y.ToString("0.###", CultureInfo.InvariantCulture)))))
                    .Concat(result.Unused.Select(u => "U," + string.Join(",", new[] { u.Start.X, u.Start.Y, u.End.X, u.End.Y }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture))))));
            }

            Assert.NotEmpty(result.Walls);
            Assert.All(result.Walls, w => Assert.InRange(w.Thickness, WallTrace.MinThickness, WallTrace.MaxThickness));
            // Tường sau dày 200 dọc y 114799.749..114999.749 (mặt trong gãy ở các vách) → một tường liền tim y 114899.749.
            Assert.Contains(result.Walls, w => Math.Abs(w.Thickness - 200) < 0.01 && Math.Abs(w.Start.Y - 114899.749) < 0.01 && w.Length > 4000);
            // Tường mặt tiền vát (mặt ngoài xiên 107719.749 → 108049.716) = tường vùng tự do, bám đúng nét.
            Assert.Contains(result.Regions, r => r.Min(p => p.Y) < 107720 && Math.Abs(Polyline2.SignedArea(r)) > 2000000);
            int facade = result.Regions.FindIndex(r => r.Min(p => p.Y) < 107720);
            Assert.NotEmpty(result.RegionAreas[facade]); // biết hatch nào sinh ra vùng → giữ hatch đó
            // Vách dày 100 x 115249.24..115349.24 từ y 112099.907 lên tường sau.
            Assert.Contains(result.Walls, w => Math.Abs(w.Thickness - 100) < 0.01 && Math.Abs(w.Start.X - 115299.24) < 0.01);
        }

        [Fact]
        public void Real_Partner_Plan_Becomes_Tool_Walls_That_Cover_The_Partner_Hatch()
        {
            // Cả đường X2 như lệnh (dò → tường + tường vùng tự do → nối góc → vùng gộp) trên file thật: vùng tool phủ hatch tường đối tác, chỉ hở vài mẩu ở chỗ tường
            // đối tác vẽ gãy khúc (thử 01/12: trước đó mặt tiền vát + góc L tường ngắn + đầu tường biên bị cụt bỏ trống ~3,6 m²). TPA_TRACE_PIPE = file → ghi ra để vẽ xem.
            List<Segment2> faces = SampleFaces.Select(f => S(f[0], f[1], f[2], f[3])).ToList();
            List<Vector2> doors = SampleDoors.Select(d => new Vector2(d[0], d[1])).ToList();
            List<IReadOnlyList<Vector2>> areas = SampleAreas.Select(a => (IReadOnlyList<Vector2>)Enumerable.Range(0, a.Length / 2).Select(i => new Vector2(a[2 * i], a[(2 * i) + 1])).ToList()).ToList();
            WallTraceResult result = WallTrace.Trace(faces, doors, areas);
            WallTemplate Template(double thickness) => new WallTemplate
            {
                Thickness = thickness, Justification = WallJustification.Center, ManualHeight = true, ManualHeightValue = 3200, Finishes = new WallFinishes(),
            };
            List<Wall> walls = result.Walls.Select(w => Template(w.Thickness).CreateWall(new[] { w.Start, w.End }, false, WallTestData.NewSettings())).ToList();
            foreach (List<Vector2> region in result.Regions)
            {
                Wall free = Template(200).CreateWall(new[] { region[0], region[1] }, false, WallTestData.NewSettings());
                WallFree.Apply(free, region);
                walls.Add(free);
            }

            string? order = Environment.GetEnvironmentVariable("TPA_TRACE_SEED");
            for (int i = 0; i < walls.Count; i++)
            {
                walls[i].Id = (order == "rev" ? walls.Count - i : i).ToString("000", CultureInfo.InvariantCulture); // mã cố định: tường cùng dày chọn tường chính theo mã
            }

            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins.TryGetValue(wall.Id, out WallJoins? j) ? j : new WallJoins();
            }

            List<WallRegion> regions = WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
            string? dump = Environment.GetEnvironmentVariable("TPA_TRACE_PIPE");
            if (!string.IsNullOrEmpty(dump))
            {
                string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
                string Loop(IEnumerable<Vector2> points) => string.Join(";", points.Select(p => F(p.X) + " " + F(p.Y)));
                File.WriteAllLines(dump!, faces.Select(f => "F," + Loop(new[] { f.Start, f.End }))
                    .Concat(areas.Select(a => "A," + Loop(a)))
                    .Concat(result.Walls.Select(w => "W," + Loop(new[] { w.Start, w.End }) + "," + F(w.Thickness)))
                    .Concat(regions.SelectMany(r => r.Loops.Select(l => "G," + Loop(l.Points))))
                    .Concat(result.Regions.Select(r => "R," + Loop(r)))
                    .Concat(new[] { "N,lines " + result.RegionsFromLines }));
            }

            Assert.Empty(joins.Invalid);
            // Mặt tiền vát + gờ trên đỉnh cột góc phải. (Trước 02/12 "hộp trong tường sau" là hatch ĐẶC đen che nét chồng ra ngoài tường — không phải tường.)
            Assert.Equal(2, walls.Count(w => w.IsFree));
            bool InTool(Vector2 p) => regions.Any(r => PolygonClip.Contains(r.Outer.Points, p) && !r.Loops.Skip(1).Any(h => PolygonClip.Contains(h.Points, p)));
            // Ảnh người dùng 02/12: (1) hatch đen che nét 121347..121691 không thành hộp lồi dưới tường sau.
            Assert.DoesNotContain(result.Regions, r => r.Any(p => p.X > 121340 && p.X < 121700 && p.Y < 114790));
            Assert.False(InTool(new Vector2(121500, 114600)));
            // (2) hốc 100 × 100 giữa gờ chữ L và cột góc phải (126649..126749 × 108199..108299) vẫn TRỐNG; gờ trên đỉnh cột vẫn là tường.
            Assert.False(InTool(new Vector2(126699, 108249)));
            Assert.True(InTool(new Vector2(126849, 108349)));
            // (3) vùng tự do không chồng lên vách 100 (115249..115349) — vách là tường thường suốt chiều cao, cửa dời trên vách không còn hatch vùng tự do.
            Assert.DoesNotContain(result.Regions, r => PolygonClip.Contains(r, new Vector2(115299, 109000)));
            Assert.All(result.Regions, r => Assert.All(r, p => Assert.True(Math.Abs(p.X - Math.Round(p.X - 0.24) - 0.24) < 1e-6 || Math.Abs(p.Y - Math.Round(p.Y - 0.749) - 0.749) < 1e-6,
                $"đỉnh vùng tự do lệch lưới 1 mm: {p}")));
            // Nắn nét (01/12, ảnh người dùng): không còn bề dày lẻ do nét xiên / lệch dưới mm (201,388 · 199,838 · 100,56) → mọi tường dày số tròn 5 mm.
            Assert.All(result.Walls, w => Assert.True(Math.Abs(w.Thickness - (Math.Round(w.Thickness / 5) * 5)) < 1e-6, w.ToString()));
            Assert.True(result.Adjusted > 0);
            // Lưới 1 mm (người dùng 02/12: "không còn phần thập phân"): mặt tường thẳng trục nằm đúng gốc …,24 (X) / …,749 (Y) + số nguyên mm.
            foreach (TracedWall wall in result.Walls)
            {
                bool horizontal = Math.Abs(wall.Start.Y - wall.End.Y) < 1e-9, vertical = Math.Abs(wall.Start.X - wall.End.X) < 1e-9;
                if (horizontal || vertical)
                {
                    double face = (horizontal ? wall.Start.Y - 0.749 : wall.Start.X - 0.24) - (wall.Thickness / 2);
                    Assert.True(Math.Abs(face - Math.Round(face)) < 1e-6, $"mặt tường lệch lưới: {wall}");
                }
            }
            // Không mẩu mỏng (răng 1,4 × 50 ở cột trục 2/B): không cặp cạnh song song nào của vùng gộp cách nhau dưới 5 mm.
            foreach (WallRegion region in regions)
            {
                foreach (WallRegionLoop loop in region.Loops)
                {
                    List<Segment2> edges = Polyline2.Segments(loop.Points, true).Where(e => e.Length > 1).ToList();
                    for (int i = 0; i < edges.Count; i++)
                    {
                        for (int j = i + 1; j < edges.Count; j++)
                        {
                            if (Math.Abs(edges[i].Direction.Cross(edges[j].Direction)) > 0.01)
                            {
                                continue;
                            }

                            double gap = Math.Abs((edges[j].Start - edges[i].Start).Dot(edges[i].LeftNormal));
                            double a = edges[j].Start.Dot(edges[i].Direction) - edges[i].Start.Dot(edges[i].Direction);
                            double b = edges[j].End.Dot(edges[i].Direction) - edges[i].Start.Dot(edges[i].Direction);
                            double overlap = Math.Min(edges[i].Length, Math.Max(a, b)) - Math.Max(0, Math.Min(a, b));
                            Assert.False(gap > 1e-3 && gap < 5 && overlap > 1, $"mẩu mỏng {gap:0.###} × {overlap:0} ở {edges[i].Start}");
                        }
                    }
                }
            }

            // Hở = điểm lưới 10 mm nằm trong hatch đối tác mà ngoài mọi vùng tool (trong biên ngoài, không trong lỗ).
            double uncovered = 0;
            var holes = new List<Vector2>();
            foreach (IReadOnlyList<Vector2> area in areas.Where(a => !(a.Min(p => p.X) > 121340 && a.Max(p => p.X) < 121700))) // bỏ hatch đen che nét
            {
                for (double x = area.Min(p => p.X) + 5; x < area.Max(p => p.X); x += 10)
                {
                    for (double y = area.Min(p => p.Y) + 5; y < area.Max(p => p.Y); y += 10)
                    {
                        var p = new Vector2(x, y);
                        if (PolygonClip.Contains(area, p) && !regions.Any(r => PolygonClip.Contains(r.Outer.Points, p) && !r.Loops.Skip(1).Any(h => PolygonClip.Contains(h.Points, p))))
                        {
                            uncovered += 100;
                            holes.Add(p);
                        }
                    }
                }
            }

            // Còn lại chỉ là mép mặt tiền vát lệch ≤ 0,05 mm (hatch kéo theo nét đã làm tròn lưới 1 mm) — điểm lấy mẫu sát mép.
            Assert.True(uncovered < 1000, $"hở {uncovered:0} mm² tại " + string.Join(" ", holes.Take(6)));
        }

        [Fact]
        public void A_Hatch_Patch_Without_Wall_Lines_Around_It_Does_Not_Become_A_Wall()
        {
            // Tường 200 + hatch đặc (che nét) chồng ra ngoài 300 mm dưới tường, không nét nào bao → chỉ một tường, không vùng tự do (ảnh người dùng 02/12: hộp lồi dưới tường).
            var faces = new List<Segment2> { S(0, 0, 4000, 0), S(0, 200, 4000, 200) };
            var areas = new List<IReadOnlyList<Vector2>>
            {
                new List<Vector2> { P(0, 0), P(4000, 0), P(4000, 200), P(0, 200) },
                new List<Vector2> { P(1500, -300), P(1850, -300), P(1850, 100), P(1500, 100) },
            };

            WallTraceResult result = WallTrace.Trace(faces, null, areas);

            Assert.Single(result.Walls);
            Assert.Empty(result.Regions);
        }

        [Fact]
        public void A_Region_With_A_Hole_Is_Cut_Through_The_Hole_Into_Pieces_That_Keep_It_Empty()
        {
            // Vùng tự do 2000 × 600 có hốc 100 × 100 (ảnh 02/12: hốc cạnh cột bị lấp vì chỉ lấy biên ngoài) → các mảnh không lỗ, hợp lại đúng diện tích, hốc nằm ngoài mọi mảnh.
            var region = new SourcedRegion(new SourcedLoop(new List<Vector2> { P(0, 0), P(2000, 0), P(2000, 600), P(0, 600) }),
                new List<SourcedLoop> { new SourcedLoop(new List<Vector2> { P(900, 250), P(900, 350), P(1000, 350), P(1000, 250) }) });

            List<SourcedRegion> pieces = WallTrace.SplitHoles(region);

            Assert.True(pieces.Count >= 2);
            Assert.All(pieces, p => Assert.Empty(p.Holes));
            Assert.Equal(2000 * 600 - 100 * 100, pieces.Sum(p => p.Area), 3);
            Assert.DoesNotContain(pieces, p => PolygonClip.Contains(p.Outer.Points, P(950, 300)));
        }

        [Fact]
        public void A_Long_Face_Running_Along_Several_Walls_Counts_As_Covered()
        {
            var walls = new List<TracedWall> { new TracedWall(P(0, 100), P(3000, 100), 200), new TracedWall(P(3000, 150), P(6000, 150), 100) };
            var region = new List<Vector2> { P(6000, 0), P(8000, 0), P(8000, 200), P(6000, 200) };

            Assert.True(WallTrace.Covered(walls, S(0, 200, 6000, 200))); // mặt ngoài liền hai tường
            Assert.False(WallTrace.Covered(walls, S(0, 200, 7000, 200))); // chạy ra ngoài
            Assert.True(WallTrace.Covered(walls, new[] { region }, S(0, 200, 8000, 200), 2)); // tiếp qua vùng tự do
        }

        [Fact]
        public void Slightly_Skewed_Face_Lines_Give_One_Wall_Not_Two_Stacked()
        {
            // Mặt trong xiên 1,1 mm trên 5100 mm (file thật): hai dải đo ở hai trung điểm lệch bề dày 1,2 mm → trước ra hai tường chồng nhau.
            var faces = new List<Segment2> { S(0, 0, 5100, 0), S(0, 100, 5100, 101.12), S(0, 0, 0, 100), S(5100, 0, 5100, 101.12) };

            WallTraceResult result = WallTrace.Trace(faces);

            Assert.Single(result.Walls);
        }

        [Fact]
        public void A_Skewed_Partner_Face_Is_Erased_Because_It_Was_Snapped_Onto_The_Wall()
        {
            // Thử AutoCAD 01/12: mặt trong tường sau xiên 2,8 mm / 6,6 m — tường tool dày đúng 200 nhưng nét gốc còn lại (đầu xa lệch quá dung sai so với tường đã nắn).
            var faces = new List<Segment2> { S(0, 200, 6600, 200), S(0, 0, 6600, -2.776), S(0, 0, 0, 200), S(6600, -2.776, 6600, 200) };

            WallTraceResult result = WallTrace.Trace(faces);

            TracedWall wall = Assert.Single(result.Walls);
            Assert.Equal(200, wall.Thickness, 6);
            Assert.True(WallTrace.Covered(result.Walls, faces[1])); // 16/12: lệch ≤ 4 mm = trùng (Tolerance.Draft)
            Assert.True(WallTrace.Covered(result.Walls, result.Snapped(faces[1])));
        }

        [Fact]
        public void A_Strip_Half_Outside_The_Wall_Hatch_Is_Not_A_Wall()
        {
            // Nét mặt tường y = 0 ghép với nét gờ y = 200 nhưng hatch tường chỉ phủ y 100..200 (file thật 01/12: gờ bên cạnh tường).
            var faces = new List<Segment2> { S(0, 0, 1000, 0), S(0, 200, 1000, 200) };
            var area = new List<Vector2> { P(0, 100), P(1000, 100), P(1000, 200), P(0, 200) };

            Assert.Empty(WallTrace.Trace(faces, null, new[] { area }).Walls);
        }

        // Dữ liệu thật: file ABC_MB_T1_XREF.dwg (người dùng 30/11), layer tường DPG_A_TƯỜNG — LINE + cạnh polyline.
        private static readonly double[][] SampleFaces =
        {
            new[] { 126749.240, 108299.749, 126649.240, 108299.749 },
            new[] { 126649.240, 108299.749, 126649.238, 108199.721 },
            new[] { 126949.265, 108399.749, 126549.241, 108399.749 },
            new[] { 126549.241, 108399.749, 126549.238, 108199.722 },
            new[] { 119299.240, 110949.907, 119200.932, 110949.907 },
            new[] { 119300.932, 111849.907, 119200.932, 111849.907 },
            new[] { 115249.240, 108147.716, 115249.240, 108154.669 },
            new[] { 110449.240, 110567.749, 113449.240, 110567.749 },
            new[] { 113449.240, 110567.749, 113449.240, 110567.749 },
            new[] { 113449.240, 110567.749, 113549.240, 110567.749 },
            new[] { 113549.240, 110567.749, 113549.240, 110367.749 },
            new[] { 113549.240, 110367.749, 113449.240, 110367.749 },
            new[] { 113449.240, 110367.749, 113449.240, 110467.749 },
            new[] { 113449.240, 110467.749, 110449.240, 110467.749 },
            new[] { 110249.240, 111200.175, 110249.240, 109420.155 },
            new[] { 110249.240, 109420.155, 110449.240, 109420.155 },
            new[] { 110449.240, 109420.155, 110449.240, 111200.175 },
            new[] { 110449.240, 111200.175, 110249.240, 111200.175 },
            new[] { 121949.142, 114796.973, 115349.240, 114799.749 },
            new[] { 115349.240, 114799.749, 115349.240, 112099.907 },
            new[] { 115349.240, 112099.907, 115249.240, 112099.907 },
            new[] { 115249.240, 112099.907, 115249.240, 114799.749 },
            new[] { 115249.240, 114799.749, 110449.240, 114799.749 },
            new[] { 110449.240, 114799.749, 110449.240, 114000.175 },
            new[] { 110449.240, 114000.175, 110249.240, 114000.175 },
            new[] { 110249.240, 114000.175, 110249.240, 114999.749 },
            new[] { 110249.240, 114999.749, 127149.240, 114999.749 },
            new[] { 127149.240, 114999.749, 127149.240, 114649.749 },
            new[] { 127149.240, 114649.749, 127049.240, 114649.749 },
            new[] { 127049.240, 114649.749, 127049.240, 114899.749 },
            new[] { 127049.240, 114899.749, 121949.142, 114898.629 },
            new[] { 110449.240, 108267.749, 111449.240, 108267.749 },
            new[] { 111449.240, 108267.749, 111449.240, 108067.749 },
            new[] { 110449.240, 108367.749, 111549.240, 108367.749 },
            new[] { 111549.240, 108367.749, 111549.240, 108067.749 },
            new[] { 119199.240, 110949.907, 119299.240, 110949.907 },
            new[] { 119299.240, 110949.907, 119299.240, 108199.845 },
            new[] { 119299.240, 108199.845, 126949.240, 108199.845 },
            new[] { 126949.240, 108199.845, 126949.240, 108049.716 },
            new[] { 126949.240, 108049.716, 110249.240, 107719.749 },
            new[] { 110249.240, 107719.749, 110249.240, 108520.155 },
            new[] { 110249.240, 108520.155, 110449.240, 108520.155 },
            new[] { 110449.240, 108520.155, 110449.240, 108067.749 },
            new[] { 110449.240, 108067.749, 115249.240, 108067.749 },
            new[] { 115249.240, 108067.749, 115249.240, 110949.907 },
            new[] { 115249.240, 110949.907, 115349.240, 110949.907 },
            new[] { 115349.240, 110949.907, 115349.240, 108099.716 },
            new[] { 115349.240, 108099.716, 119199.240, 108099.716 },
            new[] { 119199.240, 108099.716, 119199.240, 110949.907 },
            new[] { 113549.240, 109567.964, 113549.240, 108067.749 },
            new[] { 113449.240, 109568.179, 113449.240, 108067.749 },
            new[] { 115349.240, 112099.887, 115349.240, 112199.887 },
            new[] { 115349.240, 112199.887, 119199.320, 112199.957 },
            new[] { 119199.320, 112199.957, 119199.320, 112799.406 },
            new[] { 119199.320, 112799.406, 119299.240, 112799.406 },
            new[] { 119299.240, 112799.406, 119299.240, 112099.907 },
            new[] { 119299.240, 112099.907, 115349.240, 112099.887 },
            new[] { 113549.240, 109567.964, 113449.240, 109568.179 },
            new[] { 122949.142, 114898.629, 122949.142, 114599.025 },
            new[] { 122949.142, 114599.025, 122049.142, 114599.025 },
            new[] { 123049.142, 114898.629, 123049.142, 114499.025 },
            new[] { 123049.142, 114499.025, 121949.142, 114499.025 },
            new[] { 121949.142, 114898.629, 121949.142, 114499.025 },
            new[] { 122049.142, 114898.629, 122049.142, 114599.025 },
            new[] { 119199.240, 111849.907, 119299.240, 111849.907 },
            new[] { 119299.240, 111849.907, 119299.240, 112099.907 },
            new[] { 119299.240, 112099.907, 119199.240, 112099.907 },
            new[] { 119199.240, 112099.907, 119199.240, 111849.907 },
            new[] { 115249.240, 112099.907, 115349.240, 112099.907 },
            new[] { 115349.240, 112099.907, 115349.240, 111849.907 },
            new[] { 115349.240, 111849.907, 115249.240, 111849.907 },
            new[] { 115249.240, 111849.907, 115249.240, 112099.907 },
            new[] { 115249.240, 110567.749, 114649.240, 110567.749 },
            new[] { 114649.240, 110567.749, 114649.240, 110467.749 },
            new[] { 114649.240, 110467.749, 115249.240, 110467.749 },
            new[] { 115249.240, 110467.749, 115249.240, 110567.749 },
            new[] { 127249.240, 113749.749, 127249.240, 112399.749 },
            new[] { 127249.240, 112399.749, 124227.551, 112399.749 },
            new[] { 124227.551, 112399.749, 124227.551, 112399.749 },
            new[] { 124227.551, 112399.749, 122949.142, 112399.749 },
            new[] { 122949.142, 112399.749, 122949.142, 112600.179 },
            new[] { 127149.265, 108149.559, 127149.265, 109749.856 },
            new[] { 127149.265, 109749.856, 126949.265, 109749.856 },
            new[] { 126949.265, 109749.856, 126949.265, 108149.559 },
            new[] { 126949.265, 108149.559, 127149.265, 108149.559 },
            new[] { 127149.240, 112399.749, 127149.269, 111649.856 },
            new[] { 126949.457, 111649.856, 126949.376, 112399.749 },
            new[] { 127149.240, 114999.749, 127749.243, 114999.749 },
            new[] { 126949.457, 111649.856, 127149.269, 111649.856 },
            new[] { 127379.397, 114999.749, 127749.243, 114999.749 },
            new[] { 127749.243, 114999.749, 127749.243, 114799.749 },
            new[] { 122949.142, 112600.179, 123049.142, 112600.179 },
            new[] { 123049.142, 112600.179, 123049.142, 112499.749 },
            new[] { 127049.240, 112499.749, 123049.142, 112499.749 },
            new[] { 127049.240, 113749.749, 127249.240, 113749.749 },
            new[] { 127049.240, 112499.749, 127049.240, 113749.749 },
            new[] { 122949.142, 113500.025, 122949.142, 114499.025 },
            new[] { 123049.142, 113499.810, 123049.142, 114499.025 },
            new[] { 122949.142, 113500.025, 123049.142, 113500.025 },
            new[] { 128349.082, 112399.749, 128349.082, 113599.749 },
            new[] { 128149.082, 112399.749, 128149.082, 113399.749 },
            new[] { 128349.082, 113599.749, 127949.082, 113599.749 },
            new[] { 128149.082, 113399.749, 127949.082, 113399.749 },
            new[] { 128349.082, 112399.749, 128149.082, 112399.749 },
            new[] { 127149.240, 108249.716, 128349.082, 108249.716 },
            new[] { 128349.082, 108249.716, 128349.082, 108049.716 },
            new[] { 128349.082, 108049.716, 127149.240, 108049.716 },
            new[] { 127149.240, 108049.716, 127149.240, 108249.716 },
            new[] { 127149.240, 114999.749, 127749.243, 114999.749 },
            new[] { 127749.243, 114999.749, 127749.243, 114799.749 },
            new[] { 127749.243, 114799.749, 127249.240, 114799.749 },
            new[] { 127249.240, 114799.749, 127249.240, 114649.749 },
            new[] { 127249.240, 114649.749, 127149.240, 114649.749 },
            new[] { 116338.932, 109713.333, 115894.955, 109508.756 },
            new[] { 115894.955, 109508.756, 115854.915, 109596.028 },
            new[] { 115854.915, 109596.028, 115843.288, 109379.407 },
            new[] { 115843.288, 109379.407, 115803.247, 109466.679 },
            new[] { 115803.247, 109466.679, 115337.262, 109252.883 },
            new[] { 127949.082, 113399.749, 127949.082, 113599.749 },
            new[] { 126749.240, 114749.749, 125849.240, 114749.749 },
            new[] { 125849.240, 114749.749, 125849.240, 114899.749 },
            new[] { 126749.240, 114849.749, 125949.240, 114849.749 },
            new[] { 125949.240, 114849.749, 125949.240, 114899.749 },
        };

        // Điểm chèn block cửa (layer cửa đi / NH-CUA DI).
        private static readonly double[][] SampleDoors =
        {
            new[] { 115349.240, 110949.907 },
            new[] { 119199.240, 110949.907 },
            new[] { 110248.722, 108520.155 },
            new[] { 113549.240, 110367.749 },
            new[] { 126929.127, 109586.450 },
            new[] { 122949.142, 112600.179 },
            new[] { 127149.240, 113749.749 },
            new[] { 110349.240, 114000.175 },
            new[] { 110349.240, 111200.175 },
        };

        // Vòng hatch tường ERAS-HATCH (ANSI31) của cùng file.
        private static readonly double[][] SampleAreas =
        {
            new[] { 126749.240, 108299.749, 126949.265, 108299.749, 126949.265, 108399.749, 126549.241, 108399.749, 126549.238, 108199.722, 126649.238, 108199.721, 126649.240, 108299.749 },
            new[] { 110449.240, 111200.175, 110249.240, 111200.175, 110249.240, 109420.155, 110449.240, 109420.155 },
            new[] { 113549.240, 110519.749, 113449.240, 110567.749, 110449.240, 110567.749, 110449.240, 110467.749, 113449.240, 110467.749, 113449.240, 110319.749, 113549.240, 110319.749 },
            new[] { 113549.240, 109519.964, 113449.240, 109520.179, 113449.240, 108067.749, 113549.240, 108067.749 },
            new[] { 127049.240, 114899.749, 127049.240, 114649.749, 127149.240, 114649.749, 127149.240, 114999.749, 110249.240, 114999.749, 110249.240, 114000.175, 110449.240, 114000.175, 110449.240, 114899.749, 115249.240, 114899.749, 115249.240, 112099.907, 115349.240, 112099.907, 115349.240, 114899.749, 121949.142, 114898.629 },
            new[] { 110499.240, 114899.749, 110499.240, 114799.749, 114899.240, 114799.749, 114899.240, 114899.749 },
            new[] { 115349.240, 114898.629, 115349.240, 114799.749, 119199.240, 114798.130, 119199.240, 114898.629 },
            new[] { 119599.240, 114898.629, 119599.240, 114797.961, 121949.142, 114796.973, 121949.142, 114898.629 },
            new[] { 121691.709, 114511.727, 121691.709, 114890.327, 121347.909, 114890.327, 121347.909, 114511.727 },
            new[] { 123049.142, 114499.025, 123049.142, 114899.749, 122949.142, 114899.749, 122949.142, 114599.025, 122049.142, 114599.025, 122049.142, 114899.749, 121949.142, 114899.749, 121949.142, 114499.025 },
            new[] { 127149.240, 114999.749, 127149.240, 114649.749, 127249.240, 114649.749, 127249.240, 114799.749, 127749.243, 114799.749, 127749.243, 114999.749 },
            new[] { 119299.240, 112099.907, 119199.240, 112099.907, 119199.240, 111849.907, 119299.240, 111849.907 },
            new[] { 119299.240, 112798.406, 119199.320, 112798.406, 119199.320, 112199.957, 115349.240, 112199.887, 115349.240, 112099.887, 119199.240, 112099.907, 119199.240, 112099.907, 119299.240, 112099.907 },
            new[] { 115349.240, 112099.887, 115349.240, 112099.887, 115249.240, 112099.907, 115249.240, 111849.907, 115349.240, 111849.907 },
            new[] { 115349.240, 110949.907, 115249.240, 110949.907, 115249.240, 108067.749, 110449.240, 108067.749, 110449.240, 108520.155, 110249.240, 108520.155, 110249.240, 107719.749, 126949.240, 108049.716, 126949.240, 108199.845, 119299.240, 108199.845, 119299.240, 110949.907, 119199.240, 110949.907, 119199.240, 108099.716, 115349.240, 108099.716 },
            new[] { 115249.240, 110567.749, 114649.240, 110567.749, 114649.240, 110467.749, 115249.240, 110467.749 },
            new[] { 127249.240, 112399.749, 127249.240, 113749.749, 127049.240, 113749.749, 127049.240, 112499.749, 123049.142, 112499.749, 123049.142, 112600.179, 122949.142, 112600.179, 122949.142, 112399.749, 124227.551, 112399.749 },
            new[] { 126949.457, 111649.856, 127149.269, 111649.856, 127149.240, 112399.749, 126949.376, 112399.749 },
            new[] { 127949.082, 113599.749, 127949.082, 113399.749, 128149.082, 113399.749, 128149.082, 112399.749, 128349.082, 112399.749, 128349.082, 113599.749 },
            new[] { 127149.265, 108249.716, 127149.265, 108169.559, 127149.240, 108049.716, 128349.082, 108049.716, 128349.082, 108249.716 },
            new[] { 126949.265, 108149.559, 127149.240, 108149.559, 127149.240, 108249.716, 127149.265, 109749.856, 126949.265, 109749.856 },
            new[] { 123049.142, 114528.025, 122949.142, 114528.025, 122949.142, 113500.025, 123049.142, 113500.025 },
            new[] { 111549.240, 108367.749, 110449.240, 108367.749, 110449.240, 108267.749, 111449.240, 108267.749, 111449.240, 108067.749, 111549.240, 108067.749 },
            new[] { 125949.240, 114849.749, 125949.240, 114899.749, 125849.240, 114899.749, 125849.240, 114749.749, 126749.240, 114749.749, 126749.240, 114849.749 },
        };
    }
}
