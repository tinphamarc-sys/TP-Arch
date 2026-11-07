using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class ConvexClipTests
    {
        private static Vector2 P(double x, double y) => new Vector2(x, y);

        private static IReadOnlyList<Vector2> Rect(double x0, double y0, double x1, double y1) => new[] { P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1) };

        [Fact]
        public void Outside_Removes_Part_Inside_Polygon()
        {
            List<Segment2> parts = ConvexClip.Outside(new Segment2(P(0, 0), P(1000, 0)), new[] { Rect(400, -50, 600, 50) }, 0.5, 1);

            Assert.Equal(2, parts.Count);
            Assert.Equal(399.5, parts[0].End.X, 6);
            Assert.Equal(600.5, parts[1].Start.X, 6);
        }

        [Fact]
        public void Outside_Removes_Line_On_Boundary()
        {
            List<Segment2> parts = ConvexClip.Outside(new Segment2(P(0, 50), P(1000, 50)), new[] { Rect(400, -50, 600, 50) }, 0.5, 1);

            Assert.Equal(2, parts.Count);
        }

        [Fact]
        public void Subtract_Square_From_Strip()
        {
            IReadOnlyList<IReadOnlyList<Vector2>> strip = new[] { Rect(0, 0, 1000, 200) };

            List<IReadOnlyList<IReadOnlyList<Vector2>>> result = ConvexClip.Subtract(strip, Rect(400, -100, 600, 300));

            Assert.Equal(2, result.Count);
            Assert.Equal(800.0 * 200.0, result.Sum(ConvexClip.RegionArea), 6);
        }

        [Fact]
        public void Subtract_Keeps_Hole_Parity()
        {
            IReadOnlyList<IReadOnlyList<Vector2>> ring = new[] { Rect(0, 0, 1000, 1000), Rect(100, 100, 900, 900) };

            List<IReadOnlyList<IReadOnlyList<Vector2>>> result = ConvexClip.Subtract(ring, Rect(-50, -50, 150, 150));

            double expected = (1000.0 * 1000.0) - (800.0 * 800.0) - ((150.0 * 150.0) - (50.0 * 50.0));
            Assert.Equal(expected, result.Sum(ConvexClip.RegionArea), 6);
        }

        [Fact]
        public void Subtract_Without_Overlap_Returns_Same_Region()
        {
            IReadOnlyList<IReadOnlyList<Vector2>> strip = new[] { Rect(0, 0, 1000, 200) };

            List<IReadOnlyList<IReadOnlyList<Vector2>>> result = ConvexClip.Subtract(strip, Rect(2000, 0, 2200, 200));

            Assert.Single(result);
            Assert.Same(strip, result[0]);
        }

        [Fact]
        public void Subtract_Concave_L_At_Corner()
        {
            // Chữ L (biên hatch tường góc), cột vuông ở góc ngoài.
            IReadOnlyList<Vector2> l = new[] { P(0, 0), P(1000, 0), P(1000, 1000), P(800, 1000), P(800, 200), P(0, 200) };

            List<IReadOnlyList<IReadOnlyList<Vector2>>> result = ConvexClip.Subtract(new[] { l }, Rect(800, 0, 1000, 200));

            Assert.Equal(Polyline2.SignedArea(l) - (200.0 * 200.0), result.Sum(ConvexClip.RegionArea), 6);
            Assert.All(result, r => Assert.True(ConvexClip.RegionArea(r) > 0));
        }
    }
}
