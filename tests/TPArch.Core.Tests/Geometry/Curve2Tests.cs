using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Geometry
{
    /// <summary>Đường cong dùng chung cho trục, tường cong, dầm cong (spec grid-v2 mục Hình học 1–2).</summary>
    public class Curve2Tests
    {
        private static readonly Vector2 O = Vector2.Zero;

        [Fact]
        public void Line_Point_Tangent_Length()
        {
            Curve2 line = Curve2.Line(new Vector2(0, 0), new Vector2(3000, 4000));

            Assert.Equal(5000, line.Length, 6);
            Assert.True(line.PointAt(0.5).IsEqualTo(new Vector2(1500, 2000)));
            Assert.True(line.TangentAt(0.3).IsEqualTo(new Vector2(0.6, 0.8), 1e-9));
        }

        [Fact]
        public void Arc_Quarter_Has_Expected_Length_And_Ends()
        {
            Curve2 arc = Curve2.Arc(O, 6000, 0, Math.PI / 2);

            Assert.Equal(6000 * Math.PI / 2, arc.Length, 6);
            Assert.True(arc.Start.IsEqualTo(new Vector2(6000, 0)));
            Assert.True(arc.End.IsEqualTo(new Vector2(0, 6000)));
            Assert.True(arc.TangentAt(0).IsEqualTo(new Vector2(0, 1), 1e-9));
        }

        [Fact]
        public void Arc_Closest_Parameter_Inside_And_Outside_Sweep()
        {
            Curve2 arc = Curve2.Arc(O, 1000, 0, Math.PI / 2);

            Assert.Equal(0.5, arc.ClosestParameter(new Vector2(2000, 2000)), 9);
            Assert.Equal(0, arc.ClosestParameter(new Vector2(1000, -500)), 9);
            Assert.Equal(1, arc.ClosestParameter(new Vector2(-500, 1000)), 9);
        }

        [Fact]
        public void Offset_Positive_Moves_Left()
        {
            Curve2 line = Curve2.Line(new Vector2(0, 0), new Vector2(1000, 0)).Offset(200);
            Curve2 arc = Curve2.Arc(O, 1000, 0, Math.PI).Offset(200);

            Assert.True(line.Start.IsEqualTo(new Vector2(0, 200)));
            Assert.Equal(800, arc.Radius, 9); // cung ngược chiều kim đồng hồ: trái = vào tâm
        }

        [Fact]
        public void Tessellate_Keeps_Chord_Error_Under_Limit()
        {
            Curve2 arc = Curve2.Arc(O, 6000, 0, Math.PI / 2);
            IReadOnlyList<Vector2> points = arc.Tessellate(2);

            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector2 mid = (points[i] + points[i + 1]) / 2;
                Assert.True(6000 - mid.Length <= 2 + 1e-6);
            }

            Assert.True(points[0].IsEqualTo(arc.Start));
            Assert.True(points[points.Count - 1].IsEqualTo(arc.End));
        }

        [Fact]
        public void Bounds_Of_Arc_Include_Extreme_Point()
        {
            (Vector2 min, Vector2 max) = Curve2.Arc(O, 1000, Math.PI / 4, Math.PI / 2).Bounds();

            Assert.Equal(1000, max.Y, 6); // đi qua 90°
            Assert.Equal(-Math.Sqrt(0.5) * 1000, min.X, 6);
        }

        [Fact]
        public void Sub_Line_And_Arc()
        {
            Assert.True(Curve2.Line(O, new Vector2(1000, 0)).Sub(0.25, 0.75).Start.IsEqualTo(new Vector2(250, 0)));
            Assert.Equal(Math.PI / 4, Curve2.Arc(O, 1000, 0, Math.PI).Sub(0.25, 0.5).Sweep, 9);
        }

        [Fact]
        public void Intersect_Line_Line()
        {
            var hits = CurveIntersect.Between(Curve2.Line(new Vector2(-1000, 0), new Vector2(1000, 0)), Curve2.Line(new Vector2(0, -1000), new Vector2(0, 1000)));

            Assert.Single(hits);
            Assert.True(hits[0].Point.IsEqualTo(O));
            Assert.Equal(0.5, hits[0].Ta, 9);
        }

        [Fact]
        public void Intersect_Parallel_Lines_Is_Empty()
        {
            Assert.Empty(CurveIntersect.Between(Curve2.Line(O, new Vector2(1000, 0)), Curve2.Line(new Vector2(0, 100), new Vector2(1000, 100))));
        }

        [Fact]
        public void Intersect_Line_Arc_Two_Points_Filtered_By_Sweep()
        {
            Curve2 arc = Curve2.Arc(O, 1000, 0, Math.PI); // nửa trên
            Curve2 line = Curve2.Line(new Vector2(-2000, 500), new Vector2(2000, 500));

            Assert.Equal(2, CurveIntersect.Between(line, arc).Count);
            Assert.Empty(CurveIntersect.Between(Curve2.Line(new Vector2(-2000, -500), new Vector2(2000, -500)), arc));
        }

        [Fact]
        public void Intersect_Arc_Arc()
        {
            Curve2 a = Curve2.Arc(O, 1000, 0, 2 * Math.PI);
            Curve2 b = Curve2.Arc(new Vector2(1000, 0), 1000, 0, 2 * Math.PI);
            var hits = CurveIntersect.Between(a, b);

            Assert.Equal(2, hits.Count);
            Assert.All(hits, h => Assert.Equal(500, h.Point.X, 6));
        }

        [Fact]
        public void Line_Circle_Tangent_Gives_One_Point()
        {
            Assert.Single(CurveIntersect.LineCircle(new Vector2(-2000, 1000), Vector2.UnitX, O, 1000));
        }

        [Fact]
        public void Angles_Normalize_And_Near()
        {
            Assert.Equal(Math.PI / 2, Angles.Normalize(-3 * Math.PI / 2), 12);
            Assert.Equal(-Math.PI / 2, Angles.Near(3 * Math.PI / 2, 0), 12);
        }

        [Fact]
        public void Arc_Rejects_Bad_Input()
        {
            Assert.Throws<ArgumentException>(() => Curve2.Arc(O, 0, 0, 1));
            Assert.Throws<ArgumentException>(() => Curve2.Arc(O, 100, 0, 0));
            Assert.Throws<ArgumentException>(() => Curve2.Line(O, O));
        }

        [Fact]
        public void Parameter_Of_Point_Before_Arc_Start_Is_Negative()
        {
            Curve2 arc = Curve2.Arc(O, 1000, 0, Math.PI / 2);

            Assert.True(arc.ParameterOf(new Vector2(Math.Cos(-0.1), Math.Sin(-0.1)) * 1000) < 0);
            Assert.Equal(new[] { 0.0, 1.0 }, new[] { arc.ParameterOf(arc.Start), arc.ParameterOf(arc.End) }.Select(t => Math.Round(t, 9)));
        }
    }
}
