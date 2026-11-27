using System.Collections.Generic;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class Polyline2Tests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        [Fact]
        public void RemoveDuplicates_Drops_Repeated_Points()
        {
            List<Vector2> result = Polyline2.RemoveDuplicates(new[] { P(0, 0), P(0, 0), P(3000, 0) }, false);
            Assert.Equal(2, result.Count);
        }

        [Fact]
        public void RemoveDuplicates_Closed_Drops_Last_Equal_To_First()
        {
            List<Vector2> result = Polyline2.RemoveDuplicates(new[] { P(0, 0), P(10, 0), P(10, 10), P(0, 0) }, true);
            Assert.Equal(3, result.Count);
        }

        [Fact]
        public void Length_Closed_Includes_Closing_Segment()
        {
            var square = new[] { P(0, 0), P(1000, 0), P(1000, 1000), P(0, 1000) };
            Assert.Equal(3000, Polyline2.Length(square, false), 6);
            Assert.Equal(4000, Polyline2.Length(square, true), 6);
        }

        [Fact]
        public void SignedArea_Ccw_Is_Positive()
        {
            var square = new[] { P(0, 0), P(1000, 0), P(1000, 1000), P(0, 1000) };
            Assert.Equal(1e6, Polyline2.SignedArea(square), 6);
        }

        [Fact]
        public void Offset_L_Shape_Mitres_Corner()
        {
            var l = new[] { P(0, 0), P(4000, 0), P(4000, 3000) };

            List<Vector2> left = Polyline2.Offset(l, false, 100, 1e9);
            List<Vector2> right = Polyline2.Offset(l, false, -100, 1e9);

            Assert.True(left[1].IsEqualTo(P(3900, 100)));
            Assert.True(right[1].IsEqualTo(P(4100, -100)));
            Assert.True(left[0].IsEqualTo(P(0, 100)));
            Assert.True(left[2].IsEqualTo(P(3900, 3000)));
        }

        [Fact]
        public void Offset_Collinear_Points_Uses_Offset_Point()
        {
            var straight = new[] { P(0, 0), P(2000, 0), P(5000, 0) };
            List<Vector2> left = Polyline2.Offset(straight, false, 50, 1e9);
            Assert.True(left[1].IsEqualTo(P(2000, 50)));
        }

        [Fact]
        public void Offset_Sharp_Angle_Falls_Back_When_Miter_Too_Long()
        {
            // Góc rất nhọn: điểm giao của hai mép xa đỉnh → không nối vát.
            var spike = new[] { P(0, 0), P(5000, 0), P(0, 100) };
            List<Vector2> left = Polyline2.Offset(spike, false, 100, 1000);
            Assert.True(left[1].DistanceTo(P(5000, 0)) <= 1000 + 1e-6);
        }

        [Fact]
        public void Offset_Closed_Square_Inwards()
        {
            var square = new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) };
            List<Vector2> inner = Polyline2.Offset(square, true, 100, 1e9);

            Assert.True(inner[0].IsEqualTo(P(100, 100)));
            Assert.Equal(3800.0 * 2800.0, Polyline2.SignedArea(inner), 3);
        }

        [Fact]
        public void Touches_Box_By_Segment_Even_When_All_Vertices_Are_Outside()
        {
            var wall = new List<Vector2> { new Vector2(0, 5000), new Vector2(12000, 5000), new Vector2(12000, 0), new Vector2(0, 0) }; // tường bao nhà
            Assert.True(Polyline2.TouchesBox(wall, true, new Vector2(1780, -2800), new Vector2(10960, 4930))); // khung quanh phòng P3 — đoạn dưới đi qua
            Assert.False(Polyline2.TouchesBox(wall, true, new Vector2(2000, 1000), new Vector2(3000, 2000))); // khung lọt giữa, không đoạn nào qua
            Assert.True(Polyline2.TouchesBox(new List<Vector2> { new Vector2(2500, 1500) }, false, new Vector2(2000, 1000), new Vector2(3000, 2000)));
            Assert.False(Polyline2.TouchesBox(new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0) }, false, new Vector2(2000, -10), new Vector2(3000, 10)));
        }

        [Fact]
        public void RemoveLoops_Cuts_Small_Flipped_Loop()
        {
            // Hình vuông 1000 có nút thắt nhỏ ở cạnh trên (hai đỉnh đổi chỗ — như cạnh ngắn nới xa bị lật).
            var polygon = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(450, 1000), new Vector2(550, 1100), new Vector2(550, 1000),
                new Vector2(450, 1100), new Vector2(0, 1000),
            };

            List<Vector2> clean = Polyline2.RemoveLoops(polygon);

            Assert.False(TPArch.Core.Interior.RoomGeometry.FindSelfIntersection(clean, out _));
            Assert.True(Polyline2.SignedArea(clean) >= 1000 * 1000 - 1);
        }

        [Fact]
        public void RemoveLoops_Keeps_Simple_Polygon()
        {
            var square = new List<Vector2> { new Vector2(0, 0), new Vector2(10, 0), new Vector2(10, 10), new Vector2(0, 10) };

            Assert.Equal(4, Polyline2.RemoveLoops(square).Count);
        }

        [Fact]
        public void RemoveLoops_Clockwise_Input_Keeps_Big_Loop()
        {
            var polygon = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(450, 1000), new Vector2(550, 1100), new Vector2(550, 1000),
                new Vector2(450, 1100), new Vector2(0, 1000),
            };
            polygon.Reverse();

            List<Vector2> clean = Polyline2.RemoveLoops(polygon);

            Assert.True(System.Math.Abs(Polyline2.SignedArea(clean)) >= 1000 * 1000 - 1);
        }
    }
}
