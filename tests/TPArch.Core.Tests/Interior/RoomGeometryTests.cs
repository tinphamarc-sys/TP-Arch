using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Hình học phòng cho Triển khai phòng (TK1, 02/11): kiểm tra polyline, phân tích cạnh / tâm / dạng, gợi ý 4 mặt đứng.</summary>
    public class RoomGeometryTests
    {
        private static List<Vector2> P(params double[] xy)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < xy.Length; i += 2)
            {
                list.Add(new Vector2(xy[i], xy[i + 1]));
            }

            return list;
        }

        private static List<Vector2> Rotate(IEnumerable<Vector2> points, double degrees)
        {
            double a = degrees * Math.PI / 180;
            return points.Select(p => new Vector2((p.X * Math.Cos(a)) - (p.Y * Math.Sin(a)), (p.X * Math.Sin(a)) + (p.Y * Math.Cos(a)))).ToList();
        }

        [Fact]
        public void Valid_Rectangle_Has_No_Errors()
        {
            Assert.Empty(RoomGeometry.Validate(P(0, 0, 4000, 0, 4000, 3000, 0, 3000), true));
        }

        [Fact]
        public void Open_Polyline_Is_Rejected_But_Coincident_End_Counts_As_Closed()
        {
            Assert.Contains("chưa khép kín", RoomGeometry.Validate(P(0, 0, 4000, 0, 4000, 3000, 0, 3000), false).Single());
            Assert.Empty(RoomGeometry.Validate(P(0, 0, 4000, 0, 4000, 3000, 0, 3000, 0, 0), false));
        }

        [Fact]
        public void Self_Intersecting_Bowtie_Is_Rejected()
        {
            List<string> errors = RoomGeometry.Validate(P(0, 0, 4000, 3000, 4000, 0, 0, 3000), true);

            Assert.Contains(errors, e => e.Contains("tự cắt"));
        }

        [Fact]
        public void Short_Edge_And_Tiny_Area_Are_Reported()
        {
            Assert.Contains(RoomGeometry.Validate(P(0, 0, 4000, 0, 4000, 3000, 4020, 3000, 0, 3000), true), e => e.Contains("Cạnh 3"));
            Assert.Contains(RoomGeometry.Validate(P(0, 0, 200, 0, 200, 200, 0, 200), true), e => e.Contains("quá nhỏ"));
            Assert.Contains("ít nhất 3", RoomGeometry.Validate(P(0, 0, 4000, 0), true).Single());
        }

        [Fact]
        public void Rectangle_Analysis_Gives_Area_Perimeter_Centroid_And_Four_Elevations()
        {
            RoomAnalysis a = RoomGeometry.Analyze(P(0, 0, 4000, 0, 4000, 3000, 0, 3000));

            Assert.Equal(12e6, a.Area, 1);
            Assert.Equal(14000, a.Perimeter, 3);
            Assert.Equal(2000, a.Centroid.X, 3);
            Assert.Equal(1500, a.Centroid.Y, 3);
            Assert.Equal(RoomShape.Rectangle, a.Shape);
            Assert.Equal(new[] { "A", "B", "C", "D" }, a.Elevations.Select(e => e.Name));

            // A = tường trên (y = 3000), B = phải (x = 4000), C = dưới, D = trái
            RoomEdge top = a.Edges[a.Elevations[0].EdgeIndex];
            Assert.Equal(3000, top.Start.Y, 3);
            Assert.Equal(3000, top.End.Y, 3);
            Assert.Equal(4000, a.Edges[a.Elevations[1].EdgeIndex].Start.X, 3);
            Assert.Equal(0, a.Edges[a.Elevations[2].EdgeIndex].Start.Y, 3);
            Assert.Equal(0, a.Edges[a.Elevations[3].EdgeIndex].Start.X, 3);
            Assert.Equal(1, a.Elevations[0].Look.Y, 6);
        }

        [Fact]
        public void Clockwise_Input_Is_Normalized_To_Counter_Clockwise()
        {
            RoomAnalysis a = RoomGeometry.Analyze(P(0, 0, 0, 3000, 4000, 3000, 4000, 0));

            Assert.True(Polyline2.SignedArea(a.Points) > 0);
            Assert.All(a.Edges, e => Assert.True(RegionFinderContains(a.Points, e.Mid - (e.Outward * 10))));
        }

        [Fact]
        public void Rotated_Room_Keeps_Its_Own_Axis()
        {
            RoomAnalysis a = RoomGeometry.Analyze(Rotate(P(0, 0, 5000, 0, 5000, 3000, 0, 3000), 30));

            Assert.Equal(30 * Math.PI / 180, a.AxisAngle, 6);
            Assert.Equal(RoomShape.Rectangle, a.Shape);
            Assert.Equal(4, a.Elevations.Count);
            Assert.Equal(5000, a.Edges[a.Elevations[0].EdgeIndex].Length, 3);
        }

        [Fact]
        public void L_Shaped_Room_Picks_Longest_Wall_Per_Side()
        {
            // Chữ L: 6000 × 4000 bỏ góc trên phải 2000 × 2000
            RoomAnalysis a = RoomGeometry.Analyze(P(0, 0, 6000, 0, 6000, 2000, 4000, 2000, 4000, 4000, 0, 4000));

            Assert.Equal(RoomShape.Orthogonal, a.Shape);
            Assert.Equal(6, a.Edges.Count);
            Assert.Equal(20e6, a.Area, 1);
            Assert.Equal(4, a.Elevations.Count);
            Assert.Equal(4000, a.Edges[a.Elevations[0].EdgeIndex].Length, 3); // trên: y = 4000 dài 4000 (> y = 2000 dài 2000)
            Assert.Equal(4000, a.Edges[a.Elevations[3].EdgeIndex].Length, 3); // trái
            Assert.Equal(6000, a.Edges[a.Elevations[2].EdgeIndex].Length, 3); // dưới
        }

        [Fact]
        public void Pentagon_Is_A_Polygon_And_Every_Pick_Faces_Its_Side()
        {
            RoomAnalysis a = RoomGeometry.Analyze(P(0, 0, 5000, 0, 5000, 3000, 2500, 4500, 0, 3000));

            Assert.Equal(RoomShape.Polygon, a.Shape);
            Assert.Equal(5, a.Edges.Count);
            Assert.All(a.Elevations, pick => Assert.True(a.Edges[pick.EdgeIndex].Outward.Dot(pick.Look) >= Math.Cos(Math.PI / 4) - 1e-9));
        }

        [Fact]
        public void Arc_Edge_Is_Kept_As_Arc_With_True_Length()
        {
            // Phòng 4000 × 3000, cạnh trên là cung lồi lên (bulge = tan(θ/4), nửa đường tròn → bulge −1 khi đi từ phải sang trái)
            List<Vector2> pts = RoomGeometry.Densify(P(0, 0, 4000, 0, 4000, 3000, 0, 3000), new[] { 0, 0, 1.0, 0 });
            RoomAnalysis a = RoomGeometry.Analyze(pts);

            Assert.Equal(RoomShape.Curved, a.Shape);
            RoomEdge arc = a.Edges.Single(e => e.IsArc);
            Assert.InRange(arc.Length, (Math.PI * 2000) - 5, (Math.PI * 2000) + 5);
            double expected = 12e6 + (Math.PI * 2000 * 2000 / 2);
            Assert.InRange(a.Area, expected * 0.999, expected * 1.001);
        }

        [Fact]
        public void User_Can_Pick_Any_Edge_As_Elevation()
        {
            RoomAnalysis a = RoomGeometry.Analyze(P(0, 0, 6000, 0, 6000, 2000, 4000, 2000, 4000, 4000, 0, 4000));
            int inner = a.Edges.Single(e => Math.Abs(e.Start.Y - 2000) < 1 && Math.Abs(e.End.Y - 2000) < 1).Index;

            RoomElevationPick pick = RoomGeometry.PickEdge(a, "E", inner);

            Assert.Equal("E", pick.Name);
            Assert.Equal(0, pick.Side);
            Assert.Throws<ArgumentOutOfRangeException>(() => RoomGeometry.PickEdge(a, "X", 99));
        }

        [Fact]
        public void Label_Point_Is_Inside_Even_For_U_Shape()
        {
            // Chữ U mở lên: tâm hình học rơi vào khoảng trống giữa hai cánh
            List<Vector2> u = P(0, 0, 6000, 0, 6000, 5000, 4000, 5000, 4000, 1000, 2000, 1000, 2000, 5000, 0, 5000);

            Vector2 label = RoomGeometry.LabelPoint(u);

            Assert.False(RegionFinderContains(u, Polyline2.Centroid(u)));
            Assert.True(RegionFinderContains(u, label));
            Assert.Equal(new Vector2(2000, 1500), RoomGeometry.LabelPoint(P(0, 0, 4000, 0, 4000, 3000, 0, 3000)));
        }

        [Fact]
        public void Polyline_Centroid_Matches_Slab_Rule()
        {
            List<Vector2> pts = P(0, 0, 6000, 0, 6000, 2000, 4000, 2000, 4000, 4000, 0, 4000);

            Assert.Equal(TPArch.Core.Components.SlabRules.Centroid(pts), Polyline2.Centroid(pts));
        }

        private static bool RegionFinderContains(IReadOnlyList<Vector2> polygon, Vector2 p) => TPArch.Core.Components.RegionFinder.Contains(polygon, p);

        [Fact]
        public void Axis_Follows_Most_Wall_Length_Not_One_Long_Slanted_Edge()
        {
            // Phòng chữ L trên xref ABC (04/12, "DIM LỖI"): cạnh dài nhất là tường ngoài xiên 1,13° → trước đây cả bộ dim xiên theo; trục chính phải theo phương vuông góc chiếm đa số.
            List<Vector2> room = P(-6230, 3274, -6230, 674, -2280, 674, -2280, -3327, 4970, -3184, 4970, -3125, 5370, -3125, 5370, 874, 1370, 874, 1370, 2973, 370, 2973, 370, 3274);

            RoomAnalysis a = RoomGeometry.Analyze(room);

            Assert.Equal(0, a.AxisAngle, 9);
        }
    }
}
