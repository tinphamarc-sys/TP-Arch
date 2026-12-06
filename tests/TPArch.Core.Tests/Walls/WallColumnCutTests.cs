using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallColumnCutTests
    {
        private static IReadOnlyList<Vector2> Square(double cx, double cy, double size) => new[]
        {
            P(cx - (size / 2), cy - (size / 2)), P(cx + (size / 2), cy - (size / 2)), P(cx + (size / 2), cy + (size / 2)), P(cx - (size / 2), cy + (size / 2)),
        };

        private static IEnumerable<Segment2> Lines(WallShape shape) =>
            shape.LeftEdgePieces.Concat(shape.RightEdgePieces).Concat(shape.LeftFinishPieces).Concat(shape.RightFinishPieces)
                .SelectMany(p => Polyline2.Segments(p.Points, p.Closed))
                .Concat(shape.EndCaps).Concat(shape.Jambs);

        /// <summary>Có nét nào đi QUA bên trong cột (điểm giữa đoạn nằm trong, cách biên &gt; 1 mm) không.</summary>
        private static bool AnyLineInside(WallShape shape, IReadOnlyList<Vector2> column)
        {
            double x0 = column.Min(p => p.X) + 1, x1 = column.Max(p => p.X) - 1, y0 = column.Min(p => p.Y) + 1, y1 = column.Max(p => p.Y) - 1;
            return Lines(shape).Any(s =>
            {
                for (int i = 1; i < 10; i++)
                {
                    Vector2 m = s.PointAt(i / 10.0);
                    if (m.X > x0 && m.X < x1 && m.Y > y0 && m.Y < y1)
                    {
                        return true;
                    }
                }

                return false;
            });
        }

        private static double HatchArea(WallShape shape) => shape.HatchRegions.Sum(ConvexClip.RegionArea);

        [Fact]
        public void Corner_Column_Removes_Edges_And_Hatch_Inside()
        {
            // Như ảnh 07/11: tường chữ L dày 220 (tim), cột 220 × 220 đúng ở góc.
            var template = new WallTemplate { Thickness = 220, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, -3000) }, false, NewSettings());
            WallShape shape = WallGeometry.Compute(wall);
            double before = HatchArea(shape);
            IReadOnlyList<Vector2> column = Square(4000, 0, 220);

            int cut = WallColumnCut.Apply(shape, new[] { column });

            Assert.Equal(1, cut);
            Assert.False(AnyLineInside(shape, column));
            Assert.Equal(before - (220.0 * 220.0), HatchArea(shape), 1);
            // Mép ngoài trùng mặt cột cũng bỏ (nét cột đã vẽ biên).
            Assert.DoesNotContain(Lines(shape), s => s.Start.Y > 109 && s.End.Y > 109 && Math.Min(s.Start.X, s.End.X) > 3891);
        }

        [Fact]
        public void Middle_Column_Splits_Edges_In_Two()
        {
            WallShape shape = WallGeometry.Compute(Straight(6000, 200, WallJustification.Center));
            IReadOnlyList<Vector2> column = Square(3000, 0, 300);

            WallColumnCut.Apply(shape, new[] { column });

            Assert.Equal(2, shape.LeftEdgePieces.Count);
            Assert.Equal(2, shape.RightEdgePieces.Count);
            Assert.False(AnyLineInside(shape, column));
            Assert.Equal((6000.0 - 300.0) * 200.0, HatchArea(shape), 1);
        }

        [Fact]
        public void Column_Away_From_Wall_Changes_Nothing()
        {
            WallShape shape = WallGeometry.Compute(Straight(6000, 200, WallJustification.Center));
            double before = HatchArea(shape);
            int regions = shape.HatchRegions.Count;

            Assert.Equal(0, WallColumnCut.Apply(shape, new[] { Square(3000, 2000, 300) }));
            Assert.Equal(1, shape.LeftEdgePieces.Count);
            Assert.Equal(regions, shape.HatchRegions.Count);
            Assert.Equal(before, HatchArea(shape), 6);
        }

        [Fact]
        public void Closed_Wall_Keeps_Ring_And_Removes_Corner_Column()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) }, true, NewSettings());
            WallShape shape = WallGeometry.Compute(wall);
            double before = shape.PlanArea;
            IReadOnlyList<Vector2> column = Square(0, 0, 300);

            WallColumnCut.Apply(shape, new[] { column });

            // Thân tường ở góc: [-100; 100]; cột [-150; 150] lòi ra ngoài 50 → phần chồng = 250² trừ góc lòng phòng 50².
            Assert.Equal(before - ((250.0 * 250.0) - (50.0 * 50.0)), HatchArea(shape), 1);
            Assert.False(AnyLineInside(shape, column));
            Assert.All(shape.LeftEdgePieces.Concat(shape.RightEdgePieces), p => Assert.False(p.Closed));
        }

        [Fact]
        public void Round_Column_Cuts_Hatch_By_Polygon_Area()
        {
            WallShape shape = WallGeometry.Compute(Straight(6000, 400, WallJustification.Center));
            double before = HatchArea(shape);
            IReadOnlyList<Vector2> circle = Enumerable.Range(0, 48).Select(i => 2 * Math.PI * i / 48)
                .Select(a => P(3000 + (150 * Math.Cos(a)), 150 * Math.Sin(a))).ToList();

            WallColumnCut.Apply(shape, new[] { circle });

            Assert.Equal(before - Math.Abs(Polyline2.SignedArea(circle)), HatchArea(shape), 1);
        }

        [Fact]
        public void Finish_Outside_Column_Is_Kept()
        {
            Wall wall = Straight(6000, 200, WallJustification.Center);
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            WallShape shape = WallGeometry.Compute(wall);
            int finishes = shape.LeftFinishPieces.Count;

            WallColumnCut.Apply(shape, new[] { Square(3000, 0, 200) });

            Assert.Equal(finishes, shape.LeftFinishPieces.Count);
            Assert.Equal(2, shape.LeftEdgePieces.Count);
        }

        [Fact]
        public void Same_Level_Rules()
        {
            Assert.True(WallColumnCut.SameLevel("L1", "L1"));
            Assert.True(WallColumnCut.SameLevel("", "L1"));
            Assert.True(WallColumnCut.SameLevel("L1", null));
            Assert.False(WallColumnCut.SameLevel("L1", "L2"));

            // Tường còn mã tầng tạm (vẽ trước khi có khung tầng), cột mã thật — cùng một sàn (xref KIMTON 04/12); hai mã tạm khác nhau vẫn là hai tầng.
            Assert.True(WallColumnCut.SameLevel("legacy-level-1", "0b003098-e22c-4e5b-9206-e0255705f277"));
            Assert.True(WallColumnCut.SameLevel("0b003098", "legacy-level-2"));
            Assert.False(WallColumnCut.SameLevel("legacy-level-1", "legacy-level-2"));
        }
    }
}
