using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class CeilingEditRulesTests
    {
        private static List<Vector2> Square(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        [Fact]
        public void Explode_Then_Join_Gives_Back_Closed_Loop()
        {
            List<Vector2> zone = Square(600, 600, 3400, 2400);
            List<Segment2> edges = CeilingEditRules.Explode(zone, true);
            Assert.Equal(4, edges.Count);

            // Thứ tự / chiều lộn xộn như nét rời trong bản vẽ.
            var shuffled = new List<Segment2> { edges[2], new Segment2(edges[0].End, edges[0].Start), edges[3], edges[1] };
            var joined = Assert.Single(CeilingEditRules.Join(shuffled, CeilingEditRules.ZoneJoinGap));
            Assert.True(joined.Closed);
            Assert.Equal(4, joined.Points.Count);
            Assert.Equal(4, joined.Members.Count);
            foreach (Vector2 corner in zone)
            {
                Assert.Contains(joined.Points, p => p.DistanceTo(corner) < 1e-6);
            }
        }

        [Fact]
        public void Join_Closes_Corners_When_One_Edge_Was_Moved_Alone()
        {
            // Cạnh phải bị MOVE ra 300 (không kéo cạnh kề): ghép lại → cạnh trên / dưới kéo dài tới cạnh mới.
            List<Segment2> edges = CeilingEditRules.Explode(Square(0, 0, 2000, 1000), true);
            edges[1] = new Segment2(edges[1].Start + new Vector2(300, 0), edges[1].End + new Vector2(300, 0));
            var joined = Assert.Single(CeilingEditRules.Join(edges, CeilingEditRules.ZoneJoinGap));

            Assert.True(joined.Closed);
            Assert.Contains(joined.Points, p => p.DistanceTo(new Vector2(2300, 0)) < 1e-6);
            Assert.Contains(joined.Points, p => p.DistanceTo(new Vector2(2300, 1000)) < 1e-6);
        }

        [Fact]
        public void Join_Merges_Broken_Collinear_Pieces_And_Keeps_Open_Chain()
        {
            // Khe LED: hai đoạn nối nhau + một đoạn bị BREAK thành 2 thẳng hàng.
            var pieces = new List<Segment2>
            {
                new Segment2(new Vector2(0, 0), new Vector2(1000, 0)),
                new Segment2(new Vector2(1000, 0), new Vector2(1000, 400)),
                new Segment2(new Vector2(1000, 400), new Vector2(1000, 800)),
            };
            var chain = Assert.Single(CeilingEditRules.Join(pieces, CeilingEditRules.LedJoinGap));

            Assert.False(chain.Closed);
            Assert.Equal(3, chain.Points.Count); // đỉnh giữa đoạn thẳng hàng bị bỏ
            Assert.Equal(new Vector2(1000, 800), chain.Points[2]);
        }

        [Fact]
        public void Shift_Edge_Keeps_Corners_Closed()
        {
            List<Vector2> moved = CeilingEditRules.ShiftEdge(Square(0, 0, 2000, 1000), true, 1, new Vector2(-200, 0));

            Assert.Equal(new Vector2(1800, 0), moved[1]);
            Assert.Equal(new Vector2(1800, 1000), moved[2]);
            Assert.Equal(new Vector2(0, 0), moved[0]);

            // Polyline mở: đầu tự do dời thẳng.
            var led = new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 800) };
            List<Vector2> shifted = CeilingEditRules.ShiftEdge(led, false, 0, new Vector2(0, 100));
            Assert.Equal(new Vector2(0, 100), shifted[0]);
            Assert.Equal(new Vector2(1000, 100), shifted[1]);
        }

        [Fact]
        public void Edge_Dims_Measure_Outward_To_Nearest_Parallel_Line_In_Real_Mm()
        {
            // Phòng 4000 × 3000 (mặt hoàn thiện), vùng lùi 600 / 600 / 400 / 500; toạ độ giấy hệ số 2 (1 mm thật = 2 đơn vị).
            const double k = 2;
            List<Vector2> room = Square(0, 0, 4000 * k, 3000 * k);
            List<Vector2> zone = Square(600 * k, 500 * k, 3600 * k, 2600 * k);
            List<Segment2> walls = CeilingEditRules.Explode(room, true);

            List<TempDim> dims = CeilingEditRules.EdgeDims(zone, true, walls, k);

            Assert.Equal(4, dims.Count);
            Assert.Equal(500, dims.Single(d => d.Segment == 0).Value, 3); // cạnh dưới → tường dưới
            Assert.Equal(400, dims.Single(d => d.Segment == 1).Value, 3); // cạnh phải → tường phải
            Assert.Equal(400, dims.Single(d => d.Segment == 2).Value, 3);
            Assert.Equal(600, dims.Single(d => d.Segment == 3).Value, 3);

            // Nét trần khác gần hơn (khe rèm cách tường phải 200) → dim cạnh phải tới nét khe.
            var curtain = new Segment2(new Vector2(3800 * k, 0), new Vector2(3800 * k, 3000 * k));
            TempDim right = CeilingEditRules.EdgeDims(zone, true, walls.Concat(new[] { curtain }), k).Single(d => d.Segment == 1);
            Assert.Equal(200, right.Value, 3);

            // Gõ 300 → cạnh dời 100 mm thật (200 đơn vị) về phía khe.
            Vector2 move = CeilingEditRules.MoveFor(right, 300, k);
            Assert.Equal(-200, move.X, 6);
            Assert.Equal(0, move.Y, 6);
        }

        [Fact]
        public void Edge_Dims_Of_Open_Line_Pick_Nearer_Side()
        {
            List<Segment2> walls = CeilingEditRules.Explode(Square(0, 0, 4000, 3000), true);
            var led = new List<Vector2> { new Vector2(500, 2700), new Vector2(3500, 2700) };

            TempDim dim = Assert.Single(CeilingEditRules.EdgeDims(led, false, walls, 1));
            Assert.Equal(300, dim.Value, 3); // tường trên (300) gần hơn tường dưới (2700)
        }
    }
}
