using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    /// <summary>G5b: nhận lại cung thật từ dây cung, diện tích / chu vi theo cung, bulge qua điểm / tiếp tuyến.</summary>
    public class ArcFitTests
    {
        private const double R = 5000;

        private static Vector2 P(double x, double y) => new Vector2(x, y);

        /// <summary>Hình quạt 90° (tâm, đầu cung, các điểm chia dây cung, cuối cung).</summary>
        private static List<Vector2> Sector()
        {
            var points = new List<Vector2> { P(0, 0) };
            points.AddRange(ArcFit.Densify(P(R, 0), P(0, R), Math.Tan(Math.PI / 8)));
            return points;
        }

        [Fact]
        public void Rectangle_Is_Unchanged()
        {
            var rectangle = new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) };
            List<BulgePoint> result = ArcFit.Compress(rectangle, true);
            Assert.Equal(4, result.Count);
            Assert.All(result, v => Assert.Equal(0, v.Bulge));
            Assert.Equal(12e6, ArcFit.Area(rectangle), 6);
            Assert.Equal(14000, ArcFit.Perimeter(rectangle), 6);
        }

        [Fact]
        public void Densified_Sector_Becomes_One_Arc_With_Exact_Area()
        {
            List<Vector2> sector = Sector();
            Assert.True(sector.Count > 20);

            List<BulgePoint> result = ArcFit.Compress(sector, true);
            Assert.Equal(3, result.Count);
            Assert.Equal(Math.Tan(Math.PI / 8), result[1].Bulge, 6);
            Assert.Equal(Math.PI * R * R / 4 / 1e6, ArcFit.Area(sector) / 1e6, 6);
            Assert.Equal((2 * R) + (Math.PI * R / 2), ArcFit.Perimeter(sector), 3);

            // Đa giác dây cung hụt diện tích (≈ 2/3 × võng × dài cung) — công thức cung thật bù lại.
            Assert.True(ArcFit.Area(sector) > Math.Abs(Polyline2.SignedArea(sector)));
        }

        [Fact]
        public void Full_Circle_Splits_Into_Arcs_With_Exact_Area()
        {
            var ring = ArcFit.Densify(P(R, 0), P(-R, 0), 1);
            ring.RemoveAt(ring.Count - 1);
            ring.AddRange(ArcFit.Densify(P(-R, 0), P(R, 0), 1));
            ring.RemoveAt(ring.Count - 1);

            List<BulgePoint> result = ArcFit.Compress(ring, true);
            Assert.InRange(result.Count, 2, 4);
            Assert.Equal(Math.PI * R * R / 1e6, ArcFit.Area(ring) / 1e6, 6);
            Assert.Equal(2 * Math.PI * R, ArcFit.Perimeter(ring), 3);
        }

        [Fact]
        public void Straight_Then_Arc_Then_Straight_Keeps_Straights()
        {
            var points = new List<Vector2> { P(-3000, 0) };
            points.AddRange(ArcFit.Densify(P(0, 0), P(R, R), Math.Tan(Math.PI / 8)));
            points.Add(P(R, R + 2000));
            List<BulgePoint> result = ArcFit.Compress(points, false);
            Assert.Equal(4, result.Count);
            Assert.Equal(0, result[0].Bulge);
            Assert.NotEqual(0, result[1].Bulge);
            Assert.Equal(0, result[2].Bulge);
            Assert.Equal(P(R, R + 2000), result[3].Point);
        }

        [Fact]
        public void Signed_Area_Respects_Direction()
        {
            List<Vector2> sector = Sector();
            double ccw = ArcFit.SignedArea(ArcFit.Compress(sector, true));
            sector.Reverse();
            double cw = ArcFit.SignedArea(ArcFit.Compress(sector, true));
            Assert.Equal(ccw, -cw, 3);
            Assert.True(ccw > 0);
        }

        [Fact]
        public void BulgeThrough_Quarter_And_Clockwise()
        {
            double h = R / Math.Sqrt(2);
            Assert.Equal(Math.Tan(Math.PI / 8), ArcFit.BulgeThrough(P(R, 0), P(h, h), P(0, R)), 9);
            Assert.Equal(-Math.Tan(Math.PI / 8), ArcFit.BulgeThrough(P(0, R), P(h, h), P(R, 0)), 9);
            Assert.Equal(1, ArcFit.BulgeThrough(P(R, 0), P(0, R), P(-R, 0)), 9); // nửa vòng
            Assert.Equal(0, ArcFit.BulgeThrough(P(0, 0), P(1000, 0), P(2000, 0)));
        }

        [Fact]
        public void Tangent_End_Tangent_And_Mid_Point()
        {
            double b = ArcFit.TangentBulge(P(0, 1), P(R, 0), P(0, R));
            Assert.Equal(Math.Tan(Math.PI / 8), b, 9);

            Vector2 end = ArcFit.EndTangent(P(R, 0), P(0, R), b);
            Assert.Equal(-1, end.X, 9);
            Assert.Equal(0, end.Y, 9);

            Vector2 mid = ArcFit.MidPoint(P(R, 0), P(0, R), b);
            Assert.Equal(R / Math.Sqrt(2), mid.X, 6);
            Assert.Equal(R / Math.Sqrt(2), mid.Y, 6);
            Assert.Equal(Math.PI * R / 2, ArcFit.SegmentLength(P(R, 0), P(0, R), b), 6);
        }

        [Fact]
        public void Densify_Keeps_Sagitta()
        {
            List<Vector2> points = ArcFit.Densify(P(R, 0), P(0, R), Math.Tan(Math.PI / 8));
            Assert.All(points, p => Assert.Equal(R, p.Length, 6));
            for (int i = 1; i < points.Count; i++)
            {
                Assert.InRange(R - ((points[i - 1] + points[i]) * 0.5).Length, 0, 0.5 + 1e-9);
            }
        }

        [Fact]
        public void Chains_Join_Touching_Segments_In_Order()
        {
            var segments = new[]
            {
                new Segment2(P(0, 0), P(10, 0)), new Segment2(P(10, 0), P(20, 5)), new Segment2(P(30, 0), P(40, 0)),
            };
            List<List<Vector2>> chains = Polyline2.Chains(segments);
            Assert.Equal(2, chains.Count);
            Assert.Equal(3, chains[0].Count);
            Assert.Equal(2, chains[1].Count);
        }
    }
}
