using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    /// <summary>Hợp / trừ đa giác tổng quát (W5b — vùng trát = vỏ trát − lõi − cột).</summary>
    public class PolygonBooleanTests
    {
        private static SourcedLoop Rect(double x0, double y0, double x1, double y1, string source = "") =>
            new SourcedLoop(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) }, source);

        [Fact]
        public void Union_Of_Overlapping_Squares_Is_One_Region()
        {
            List<SourcedRegion> result = PolygonBoolean.Union(new[] { Rect(0, 0, 100, 100), Rect(50, 50, 150, 150) });

            SourcedRegion region = Assert.Single(result);
            Assert.Empty(region.Holes);
            Assert.Equal(17500, region.Area, 3);
        }

        [Fact]
        public void Union_Of_Touching_Rectangles_Merges_The_Shared_Edge()
        {
            List<SourcedRegion> result = PolygonBoolean.Union(new[] { Rect(0, 0, 100, 50, "a"), Rect(100, 0, 300, 50, "a") });

            SourcedRegion region = Assert.Single(result);
            Assert.Equal(4, region.Outer.Points.Count); // đỉnh thẳng hàng cùng nguồn đã gộp
            Assert.Equal(15000, region.Area, 3);
        }

        [Fact]
        public void Difference_Of_Inner_Square_Is_A_Ring()
        {
            List<SourcedRegion> result = PolygonBoolean.Difference(new[] { Rect(0, 0, 100, 100, "shell") }, new[] { Rect(10, 10, 90, 90, "core") });

            SourcedRegion ring = Assert.Single(result);
            SourcedLoop hole = Assert.Single(ring.Holes);
            Assert.Equal(10000 - 6400, ring.Area, 3);
            Assert.All(ring.Outer.Sources, s => Assert.Equal("shell", s));
            Assert.All(hole.Sources, s => Assert.Equal("core", s));
            Assert.True(hole.SignedArea < 0);
        }

        [Fact]
        public void Difference_With_A_Cutter_Sticking_Out_Removes_Only_The_Overlap()
        {
            List<SourcedRegion> result = PolygonBoolean.Difference(new[] { Rect(0, 0, 100, 100) }, new[] { Rect(50, -20, 150, 120) });

            SourcedRegion region = Assert.Single(result);
            Assert.Equal(5000, region.Area, 3);
        }

        [Fact]
        public void Difference_Sharing_An_Edge_Leaves_A_Notched_Region()
        {
            // Lõi chạm biên vỏ ở một cạnh (đầu tường không bọc vữa): kết quả là chữ U, không có lỗ.
            List<SourcedRegion> result = PolygonBoolean.Difference(new[] { Rect(0, 0, 100, 100) }, new[] { Rect(0, 10, 90, 90) });

            SourcedRegion region = Assert.Single(result);
            Assert.Empty(region.Holes);
            Assert.Equal(10000 - 7200, region.Area, 3);
        }

        [Fact]
        public void Difference_Splitting_Into_Two_Pieces()
        {
            List<SourcedRegion> result = PolygonBoolean.Difference(new[] { Rect(0, 0, 300, 100) }, new[] { Rect(100, -10, 200, 110) });

            Assert.Equal(2, result.Count);
            Assert.All(result, r => Assert.Equal(10000, r.Area, 3));
        }

        [Fact]
        public void Squares_Touching_At_A_Corner_Stay_Two_Regions()
        {
            List<SourcedRegion> union = PolygonBoolean.Union(new[] { Rect(0, 0, 100, 100), Rect(100, 100, 200, 200) });

            Assert.Equal(2, union.Count);
            Assert.All(union, r => Assert.Equal(10000, r.Area, 3));

            // Trừ để lại hai mảnh chạm nhau ở một đỉnh (chữ nhật trừ hai góc chéo).
            List<SourcedRegion> diff = PolygonBoolean.Difference(new[] { Rect(0, 0, 200, 200) }, new[] { Rect(100, 0, 200, 100), Rect(0, 100, 100, 200) });
            Assert.Equal(2, diff.Count);
            Assert.All(diff, r => Assert.Equal(10000, r.Area, 3));
        }

        [Fact]
        public void Near_Coincident_Edges_Leave_No_Sliver()
        {
            // Lõi lệch 0,3 mm so với hai cạnh đứng của vỏ (bản vẽ đối tác): dải 0,3 mm bên trái bị chập (không để vệt) → còn hai dải trên / dưới, dựng trọn.
            bool ok = PolygonBoolean.TryDifference(new[] { Rect(0, 0, 1000, 100) }, new[] { Rect(0.3, 10, 1000.3, 90.2) }, out List<SourcedRegion> result);

            Assert.True(ok);
            Assert.Equal(2, result.Count);
            Assert.InRange(result.Sum(r => r.Area), 19800 - 50, 19800 + 50);
        }

        [Fact]
        public void Oriented_Reverses_Points_And_Edge_Sources_Together()
        {
            var loop = new SourcedLoop(new[] { new Vector2(0, 0), new Vector2(0, 10), new Vector2(10, 10), new Vector2(10, 0) }, new[] { "w", "n", "e", "s" });

            SourcedLoop ccw = PolygonBoolean.Oriented(loop, outer: true);

            Assert.True(ccw.SignedArea > 0);
            // Cạnh (0,0)→(10,0) bây giờ là cạnh "s" đi ngược.
            int i = ccw.Points.FindIndex(p => p.X == 0 && p.Y == 0);
            Assert.Equal(new Vector2(10, 0), ccw.Points[(i + 1) % 4]);
            Assert.Equal("s", ccw.Sources[i]);
        }
    }
}
