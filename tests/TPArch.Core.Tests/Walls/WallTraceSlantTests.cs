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
    /// <summary>Chuẩn hóa xref lượt 5 (ảnh người dùng 02/12): tường đổi bề dày ở chỗ giao, tường xiên gặp tường thẳng, tường xiên vẽ hai mặt không song song.</summary>
    public class WallTraceSlantTests
    {
        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(new Vector2(x0, y0), new Vector2(x1, y1));

        /// <summary>Như lệnh: tường dò được + tường vùng tự do → nối góc → vùng gộp.</summary>
        private static List<WallRegion> Build(WallTraceResult result, out WallJoinResult joins)
        {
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

            for (int i = 0; i < walls.Count; i++)
            {
                walls[i].Id = i.ToString("000", CultureInfo.InvariantCulture);
            }

            joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins.TryGetValue(wall.Id, out WallJoins? j) ? j : new WallJoins();
            }

            return WallRegions.Build(walls.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
        }

        private static bool Inside(List<WallRegion> regions, Vector2 p) =>
            regions.Any(r => PolygonClip.Contains(r.Outer.Points, p) && !r.Loops.Skip(1).Any(h => PolygonClip.Contains(h.Points, p)));

        [Fact]
        public void Thick_Wall_Turning_Thin_Right_Where_A_Wall_Meets_It_Closes_The_Corner()
        {
            // Ảnh 1–2: tường 200 phía trên, 100 phía dưới (phẳng mặt ngoài x = 0), tường ngang 100 chạm đúng chỗ đổi bề dày. Trước: hai tường dọc nối nhau ở giữa (y = 25),
            // tường ngang dừng ở mặt tường 200 → hở góc 100 × 25.
            var faces = new List<Segment2>
            {
                S(0, -3000, 0, 3000), S(200, 100, 200, 3000), S(100, -3000, 100, 0), S(200, 100, 3000, 100), S(100, 0, 3000, 0),
                S(0, 3000, 200, 3000), S(0, -3000, 100, -3000), S(3000, 0, 3000, 100),
            };

            WallTraceResult result = WallTrace.Trace(faces);
            List<WallRegion> regions = Build(result, out WallJoinResult joins);

            Assert.Empty(joins.Invalid);
            TracedWall thick = Assert.Single(result.Walls, w => Math.Abs(w.Thickness - 200) < 1e-6);
            Assert.Equal(0, Math.Min(thick.Start.Y, thick.End.Y), 3); // tường 200 đi QUA chỗ giao tới đầu tường 100
            Assert.True(Inside(regions, new Vector2(150, 25)), "góc giữa tường 200, tường 100 và tường ngang phải kín");
            Assert.True(Inside(regions, new Vector2(150, 75)));
            Assert.True(Inside(regions, new Vector2(50, -50)));
            Assert.False(Inside(regions, new Vector2(150, -50))); // dưới tường ngang, cạnh tường 100: trống
        }

        [Fact]
        public void Slanted_Wall_Met_By_A_Straight_Wall_Stays_One_Wall()
        {
            // Ảnh 5–6: tường xiên 200 (lệch 3,8°) bị vách 100 nằm ngang chạm vào mặt trong. Trước: sai số chỗ giao tính như vuông góc → tường xiên cắt đôi, khe thành vùng tự do
            // chéo qua tường.
            Vector2 d = new Vector2(0.0665, 0.9978).Normalized(), n = new Vector2(d.Y, -d.X);
            Vector2 F(double side, double t) => (n * side) + (d * t);
            double TAt(double side, double y) => (y - (n.Y * side)) / d.Y;
            var faces = new List<Segment2>
            {
                new Segment2(F(-100, -3000), F(-100, 3000)),
                new Segment2(F(100, -3000), F(100, TAt(100, -50))),
                new Segment2(F(100, TAt(100, 50)), F(100, 3000)),
                new Segment2(F(100, TAt(100, -50)), new Vector2(2000, -50)),
                new Segment2(F(100, TAt(100, 50)), new Vector2(2000, 50)),
                S(2000, -50, 2000, 50),
            };

            WallTraceResult result = WallTrace.Trace(faces);
            List<WallRegion> regions = Build(result, out WallJoinResult joins);

            Assert.Empty(joins.Invalid);
            Assert.Empty(result.Regions);
            TracedWall slanted = Assert.Single(result.Walls, w => Math.Abs(w.Thickness - 200) < 1e-6);
            Assert.True(slanted.Length > 5990, slanted.ToString());
            TracedWall stub = Assert.Single(result.Walls, w => Math.Abs(w.Thickness - 100) < 1e-6);
            Assert.Equal(0, Math.Min(stub.Start.X, stub.End.X), 0); // vách kéo tới tim tường xiên
            Assert.True(Inside(regions, new Vector2(0, 0)));
            Assert.True(Inside(regions, new Vector2(150, 0)));
        }

        [Fact]
        public void Slanted_Wall_With_Two_Not_Quite_Parallel_Faces_Is_A_Straight_Wall()
        {
            // Ảnh 7: đối tác vẽ hai mặt tường xiên lệch nhau 0,23° (dày 200 → 188 dọc 3 m) → trước không thành tường (vùng tự do), cửa sổ trên đó không chuẩn hóa được.
            WallTraceResult result = WallTrace.Trace(new[] { S(0, 0, 3000, 0), S(0, 200, 3000, 191) });

            TracedWall wall = Assert.Single(result.Walls);
            Assert.InRange(wall.Thickness, 193, 196); // bề dày giữa đoạn (~194, làm tròn 5 mm khi sát)
            Assert.Equal(3000, wall.Length, 0);
            Assert.InRange((wall.Start.Y + wall.End.Y) / 2, 96, 98.5); // tim giữa hai mặt ở giữa đoạn

            // Lệch nhiều hơn (dày 200 → 150) vẫn không ghép.
            Assert.Empty(WallTrace.Trace(new[] { S(0, 0, 3000, 0), S(0, 200, 3000, 150) }).Walls);
        }

        [Fact]
        public void Real_Partner_Plan_With_A_Slanted_Facade_Traces_Clean_Walls()
        {
            // File thật người dùng gửi 02/12 (lượt 5) — cả 4 chỗ trong ảnh.
            var faces = new List<Segment2>();
            var doors = new List<Vector2>();
            var areas = new List<IReadOnlyList<Vector2>>();
            double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);
            using (Stream stream = typeof(WallTraceSlantTests).Assembly.GetManifestResourceStream(
                typeof(WallTraceSlantTests).Assembly.GetManifestResourceNames().Single(n => n.EndsWith("partner-slanted-plan.txt", StringComparison.Ordinal)))!)
            using (var reader = new StreamReader(stream))
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] p = line.Split(',');
                    if (p[0] == "F" && p[5] == "0")
                    {
                        faces.Add(S(D(p[1]), D(p[2]), D(p[3]), D(p[4])));
                    }
                    else if (p[0] == "D")
                    {
                        doors.Add(new Vector2(D(p[1]), D(p[2])));
                    }
                    else if (p[0] == "A")
                    {
                        areas.Add(Enumerable.Range(0, (p.Length - 1) / 2).Select(i => new Vector2(D(p[1 + (2 * i)]), D(p[2 + (2 * i)]))).ToList());
                    }
                }
            }

            WallTraceResult result = WallTrace.Trace(faces, doors, areas);
            List<WallRegion> regions = Build(result, out WallJoinResult joins);

            Assert.Empty(joins.Invalid);
            // (1) tường 200 → 100 ở chỗ tường ngang chạm (−7199..−7099 × −3329..−3304 trước hở).
            Assert.True(Inside(regions, new Vector2(-7150, -3315)));
            // (2) cùng kiểu ở tường dọc phải cửa D3 (−6780..−6680 × −15550..−15500 trước hở).
            Assert.True(Inside(regions, new Vector2(-6730, -15525)));
            // (3) tường xiên liền qua chỗ vách cửa D4 chạm vào; không còn vùng tự do chéo qua tường.
            Assert.DoesNotContain(result.Regions, r => PolygonClip.Contains(r, new Vector2(-18943, -14150)));
            Assert.Contains(result.Walls, w => Math.Abs(w.Thickness - 200) < 1e-6 && Math.Min(w.Start.Y, w.End.Y) < -16000 && Math.Max(w.Start.Y, w.End.Y) > -10000);
            // (4) các đoạn tường xiên giữa cửa sổ (hai mặt lệch 0,3–0,6°) là tường thường — cửa sổ đặt được.
            foreach (Vector2 p in new[] { new Vector2(-18240, -3000), new Vector2(-18340, -5300), new Vector2(-18410, -6300) })
            {
                Assert.DoesNotContain(result.Regions, r => PolygonClip.Contains(r, p));
                Assert.True(Inside(regions, p), $"đoạn tường xiên {p} phải là tường");
            }
        }
    }
}
