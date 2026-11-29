using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    public class CurveBulgesTests
    {
        [Fact]
        public void Line_Gives_Two_Straight_Vertices()
        {
            List<BulgePoint> points = CurveBulges.Of(Curve2.Line(new Vector2(0, 0), new Vector2(0, 9000)), out bool closed);

            Assert.False(closed);
            Assert.Equal(2, points.Count);
            Assert.Equal(0, points[0].Bulge, 9);
            Assert.Equal(9000, points[1].Point.Y, 6);
        }

        [Fact]
        public void Quarter_Arc_Has_Bulge_Tan_Sweep_Over_Four()
        {
            Curve2 arc = Curve2.Arc(new Vector2(100, 200), 5000, 0, Math.PI / 2);
            List<BulgePoint> points = CurveBulges.Of(arc, out bool closed);

            Assert.False(closed);
            Assert.Equal(Math.Tan(Math.PI / 8), points[0].Bulge, 9);
            Assert.Equal(5100, points[0].Point.X, 6);
            Assert.Equal(100, points[1].Point.X, 6);
            Assert.Equal(5200, points[1].Point.Y, 6);
        }

        [Fact]
        public void Full_Circle_Is_Two_Closed_Half_Arcs()
        {
            Curve2 circle = Curve2.Arc(new Vector2(0, 0), 3000, 0, 2 * Math.PI);
            List<BulgePoint> points = CurveBulges.Of(circle, out bool closed);

            Assert.True(closed);
            Assert.True(CurveBulges.IsFullCircle(circle));
            Assert.Equal(2, points.Count);
            Assert.Equal(1, points[0].Bulge, 9);
            Assert.Equal(1, points[1].Bulge, 9);
            Assert.Equal(-3000, points[1].Point.X, 6);
        }
    }
}
