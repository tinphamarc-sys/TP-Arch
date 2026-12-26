using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>
    /// Thân tường cùng vật liệu CHỒNG lên nhau (chép phòng đè lên phòng cũ, vách trùng một đoạn, nút bốn phòng — AGENTS 29 / 37): vẽ đúng phần hợp, không có nét trong lòng tường,
    /// không tô kín cả phòng; tường nằm gọn trong tường khác có nét riêng để bấm / xóa.
    /// </summary>
    public class WallRegionOverlapTests
    {
        private static Wall Make(string id, bool closed, double thickness, params double[] xy)
        {
            var template = new WallTemplate
            {
                Thickness = thickness,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3000,
                Finishes = new WallFinishes(),
            };
            Wall wall = template.CreateWall(Enumerable.Range(0, xy.Length / 2).Select(i => P(xy[2 * i], xy[(2 * i) + 1])).ToArray(), closed, NewSettings());
            wall.Id = id;
            wall.MaterialId = "brick";
            wall.Hatch = true;
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Phòng khép kín, tim tường theo hình chữ nhật.</summary>
        private static Wall Room(string id, double x0, double y0, double x1, double y1, double thickness = 100) => Make(id, true, thickness, x0, y0, x1, y0, x1, y1, x0, y1);

        /// <summary>Nối góc như lệnh rồi gộp.</summary>
        private static List<WallRegion> Regions(params Wall[] walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            return WallRegions.Build(walls.Select(w =>
            {
                w.Joins = joins.Joins[w.Id];
                return WallRegions.PieceOf(w, WallGeometry.Compute(w));
            }));
        }

        private static double Area(WallRegion region) => region.Loops.Sum(l => (l.IsHole ? -1 : 1) * Math.Abs(Polyline2.SignedArea(l.Points)));

        /// <summary>Điểm nằm trong phần hatch tô.</summary>
        private static bool Filled(WallRegion region, double x, double y) =>
            WallRegions.Contains(region.Outer.Points, P(x, y)) && !region.Loops.Skip(1).Any(h => WallRegions.Contains(h.Points, P(x, y)));

        [Fact]
        public void Two_Rooms_On_One_Shared_Wall_Are_One_Outline_With_Two_Rooms()
        {
            WallRegion region = Assert.Single(Regions(Room("a", 0, 0, 5000, 4000), Room("b", 5000, 0, 10000, 4000)));

            Assert.Equal(3, region.Loops.Count);
            Assert.Equal((10100 * 4100) - (2 * 4900 * 3900), Area(region), 1);
            Assert.Equal(new[] { "a", "b" }, region.WallIds.OrderBy(x => x));
        }

        [Fact]
        public void Room_Copied_Along_Itself_Keeps_Every_Room_Open()
        {
            // Chép phòng dọc cạnh 3 m: trước đây hatch tô kín cả phòng giữa.
            WallRegion region = Assert.Single(Regions(Room("a", 0, 0, 5000, 4000), Room("b", 3000, 0, 8000, 4000)));

            Assert.Equal(4, region.Loops.Count);
            Assert.Equal((8100 * 4100) - ((2900 + 1900 + 2900) * 3900), Area(region), 1);
            Assert.False(Filled(region, 1500, 2000));
            Assert.False(Filled(region, 4000, 2000));
            Assert.False(Filled(region, 6500, 2000));
            Assert.True(Filled(region, 4000, 0));
        }

        [Fact]
        public void Wall_On_Top_Of_The_Same_Wall_Has_Its_Own_Outline()
        {
            List<WallRegion> regions = Regions(Room("a", 0, 0, 5000, 4000), Room("b", 0, 0, 5000, 4000));

            Assert.Equal(2, regions.Count);
            Assert.All(regions, r => Assert.Equal((5100 * 4100) - (4900 * 3900), Area(r), 1));
            Assert.Equal(new[] { "a", "b" }, regions.Select(r => Assert.Single(r.WallIds)).OrderBy(x => x));
        }

        [Fact]
        public void Room_Copied_A_Little_Beside_Itself_Is_One_Thicker_Outline()
        {
            WallRegion region = Assert.Single(Regions(Room("a", 0, 0, 5000, 4000), Room("b", 30, 0, 5030, 4000)));

            Assert.Equal(2, region.Loops.Count);
            Assert.Equal((5130 * 4100) - (4870 * 3900), Area(region), 1);
        }

        [Fact]
        public void Wall_Inside_A_Longer_Wall_Has_Its_Own_Outline()
        {
            List<WallRegion> regions = Regions(Make("a", false, 200, 0, 0, 6000, 0), Make("b", false, 200, 1000, 0, 3000, 0));

            Assert.Equal(new[] { 6000 * 200.0, 2000 * 200.0 }, regions.Select(r => Math.Round(Area(r), 1)));
            Assert.Equal(new[] { "a", "b" }, regions.Select(r => Assert.Single(r.WallIds)));
        }

        [Fact]
        public void Wall_Covered_By_Two_Walls_Together_Has_Its_Own_Outline()
        {
            List<WallRegion> regions = Regions(Make("a", false, 200, 0, 0, 3000, 0), Make("b", false, 200, 3000, 0, 6000, 0), Make("c", false, 200, 2000, 0, 4000, 0));

            Assert.Equal(new[] { 6000 * 200.0, 2000 * 200.0 }, regions.Select(r => Math.Round(Area(r), 1)));
            Assert.Equal(new[] { "c" }, regions[1].WallIds);
        }

        [Fact]
        public void Walls_On_One_Line_That_Overlap_Become_One_Long_Outline()
        {
            WallRegion region = Assert.Single(Regions(Make("a", false, 200, 0, 0, 4000, 0), Make("b", false, 200, 3000, 0, 7000, 0)));

            Assert.Equal(7000 * 200, Area(region), 1);
            Assert.Equal(new[] { "a", "b" }, region.WallIds.OrderBy(x => x));
        }

        [Theory]
        [InlineData(0)] // cùng tim
        [InlineData(50)] // phẳng một mặt
        public void Thicker_Wall_Over_A_Thinner_One_Shows_The_Union(double shift)
        {
            WallRegion region = Assert.Single(Regions(Make("a", false, 100, 0, 0, 4000, 0), Make("b", false, 200, 1000, shift, 2000, shift)));

            Assert.Single(region.Loops);
            Assert.Equal((4000 * 100) + (1000 * 100), Area(region), 1);
        }

        [Fact]
        public void Four_Rooms_Meeting_At_One_Corner_Have_No_Line_Inside_The_Walls()
        {
            // Phòng kín + hai phòng chữ C + phòng chữ L dựa vào nhau, chung một góc: nối góc L / T không gỡ hết phần chồng ở nút bốn tường.
            WallRegion region = Assert.Single(Regions(
                Room("a", 0, 0, 5000, 4000),
                Make("b", false, 100, 5000, 0, 10000, 0, 10000, 4000, 5000, 4000),
                Make("c", false, 100, 0, 4000, 0, 8000, 5000, 8000, 5000, 4000),
                Make("d", false, 100, 10000, 4000, 10000, 8000, 5000, 8000)));

            Assert.Equal(5, region.Loops.Count);
            Assert.Equal((10100 * 8100) - (4 * 4900 * 3900), Area(region), 1);
        }

        [Fact]
        public void Wall_That_Is_Set_Not_To_Trim_Keeps_Its_Own_Lines()
        {
            Wall b = Make("b", false, 200, 3000, -2000, 3000, 2000);
            b.NoJoin = true;
            List<WallRegion> regions = Regions(Make("a", false, 200, 0, 0, 6000, 0), b);

            Assert.Equal(new[] { 6000 * 200.0, 4000 * 200.0 }, regions.Select(r => Math.Round(Area(r), 1)));
        }

        [Fact]
        public void With_Trimming_Switched_Off_Every_Room_Keeps_Its_Own_Lines_And_Stays_Empty()
        {
            // Tắt "Tự động" trim giao: phòng chép đè lên phòng cũ là hai khung chồng nhau, mỗi khung hatch đúng thân của nó (không tô kín phòng giữa).
            List<WallRegion> regions = WallRegions.Build(new[] { Room("a", 0, 0, 5000, 4000), Room("b", 3000, 0, 8000, 4000), Room("c", 20000, 0, 24000, 4000) }.Select(w =>
            {
                WallShape shape = WallGeometry.Compute(w);
                shape.KeepApart = true;
                return WallRegions.PieceOf(w, shape);
            }));

            Assert.Equal(new[] { "a", "b", "c" }, regions.Select(r => Assert.Single(r.WallIds)).OrderBy(x => x));
            Assert.All(regions, r => Assert.Equal(2, r.Loops.Count));
            Assert.Equal((5100 * 4100) - (4900.0 * 3900), Area(regions.Single(r => r.WallIds.Contains("b"))), 1);
        }

        [Fact]
        public void Free_Wall_Over_Another_Wall_Shows_The_Union()
        {
            Wall free = Make("f", false, 200, 1000, 0, 2000, 0);
            WallFree.Reshape(free, new[] { P(1000, -100), P(2000, -100), P(2400, 400), P(1000, 400) });
            WallRegion region = Assert.Single(Regions(Make("a", false, 200, 0, 0, 6000, 0), free));

            // Phần ló lên trên mặt tường a: hình thang (cạnh dưới 1000…2160 ở y = 100, cạnh trên 1000…2400 ở y = 400).
            Assert.Equal((6000 * 200) + ((1160 + 1400) / 2.0 * 300), Area(region), 1);
        }

        [Fact]
        public void Different_Materials_Are_Never_Merged()
        {
            Wall b = Room("b", 3000, 0, 8000, 4000);
            b.MaterialId = "concrete";
            List<WallRegion> regions = Regions(Room("a", 0, 0, 5000, 4000), b);

            Assert.All(regions, r => Assert.Single(r.WallIds));
        }

        [Theory]
        [InlineData(100, 100)]
        [InlineData(200, 100)]
        [InlineData(100, 200)]
        [InlineData(220, 80)]
        public void Normal_Joints_Go_The_Old_Way(double main, double branch)
        {
            // L, T, X, nối thẳng, góc nhọn: các thân tường chỉ chạm cạnh → không cụm nào bị hợp lại.
            foreach (double degrees in new[] { 90.0, 60, 45, 120, 30 })
            {
                double c = Math.Cos(degrees * Math.PI / 180), s = Math.Sin(degrees * Math.PI / 180);
                foreach (Wall[] walls in new[]
                {
                    new[] { Make("a", false, main, 0, 0, 5000, 0), Make("b", false, branch, 0, 0, 4000 * c, 4000 * s) },
                    new[] { Make("a", false, main, -5000, 0, 5000, 0), Make("b", false, branch, 0, 0, 4000 * c, 4000 * s) },
                    new[] { Make("a", false, main, -5000, 0, 5000, 0), Make("b", false, branch, -4000 * c, -4000 * s, 4000 * c, 4000 * s) },
                    new[] { Make("a", false, main, -5000, 0, 0, 0), Make("b", false, main, 0, 0, 5000, 0), Make("c", false, branch, 0, 0, 4000 * c, 4000 * s) },
                })
                {
                    WallJoinResult joins = WallJoiner.Compute(walls);
                    List<WallRegionPiece> pieces = walls.Select(w =>
                    {
                        w.Joins = joins.Joins[w.Id];
                        return WallRegions.PieceOf(w, WallGeometry.Compute(w));
                    }).ToList();
                    WallRegionOverlap overlap = WallRegionOverlap.Resolve(pieces, p => WallRegions.LoopsOf(p), WallRegions.SnapTolerance);

                    Assert.True(overlap.Merged.Count == 0 && overlap.Covered.Count == 0, $"{main}/{branch} góc {degrees}: {string.Join(", ", walls.Select(w => w.Id))}");
                    Assert.Single(WallRegions.Build(pieces));
                }
            }
        }

        [Fact]
        public void Corner_Lying_Exactly_On_The_Other_Face_Is_Still_An_Overlap()
        {
            // Đỉnh của tường b nằm đúng mặt trên tường a rồi mới đi vào trong: hai cạnh không "cắt" nhau nhưng thân vẫn ăn vào nhau.
            WallRegionPiece a = Piece("a", P(0, 0), P(6000, 0), P(6000, 200), P(0, 200));
            WallRegionPiece b = Piece("b", P(2000, 120), P(2100, 120), P(2100, 200), P(2100, 2000), P(2000, 2000), P(2000, 200));
            WallRegion region = Assert.Single(WallRegions.Build(new[] { a, b }));

            Assert.Equal((6000 * 200) + (100 * 1800), Area(region), 1);
        }

        private static WallRegionPiece Piece(string id, params Vector2[] outline) =>
            new WallRegionPiece("k", id, new[] { (IReadOnlyList<IReadOnlyList<Vector2>>)new[] { (IReadOnlyList<Vector2>)outline } }, null, null);

        [Fact]
        public void Many_Walls_Stay_Fast()
        {
            // 20 dãy, mỗi dãy 20 phòng chép sát nhau chung vách (tầng nhà lớn): hợp các cụm trong thời gian chấp nhận được.
            Wall[] rooms = Enumerable.Range(0, 400).Select(i => Room("r" + i, i % 20 * 3000, i / 20 * 6000, ((i % 20) + 1) * 3000, (i / 20 * 6000) + 4000)).ToArray();
            List<WallRegionPiece> pieces = rooms.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))).ToList();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            List<WallRegion> regions = WallRegions.Build(pieces);
            watch.Stop();

            Assert.Equal(20, regions.Count);
            Assert.All(regions, r => Assert.Equal((60100.0 * 4100) - (20 * 2900.0 * 3900), Area(r), 0));
            Assert.True(watch.ElapsedMilliseconds < 3000, $"{watch.ElapsedMilliseconds} ms");
        }
    }
}
