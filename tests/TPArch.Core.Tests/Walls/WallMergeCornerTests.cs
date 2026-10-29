using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Gộp tường + bo / vát góc tường (spec docs/specs/walls/wall-split.md).</summary>
    public class WallMergeCornerTests
    {
        private static Wall Path(string justification, params (double X, double Y)[] points)
        {
            Wall wall = Straight(1000, 200, justification);
            wall.Path = points.Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.TypeId = "T200";
            return wall;
        }

        private static WallOpening Door(string name, double station, string swing = OpeningSwing.Left) =>
            new WallOpening { Id = Guid.NewGuid().ToString("D"), Name = name, Station = station, Width = 900, Height = 2200, Swing = swing };

        private static void AssertVertex(double x, double y, WallVertex v) => Assert.True(Math.Abs(v.X - x) < 0.01 && Math.Abs(v.Y - y) < 0.01, $"({v.X}, {v.Y}) ≠ ({x}, {y})");

        [Fact]
        public void MergeAll_Joins_Chain_In_Any_Order_And_Skips_Loose_Walls()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall c = Path(WallJustification.Left, (6000, 0), (9000, 0));
            Wall b = Path(WallJustification.Left, (3000, 0), (6000, 0));
            Wall loose = Path(WallJustification.Left, (0, 5000), (2000, 5000));

            JoinAllResult result = WallMerge.MergeAll(new[] { a, c, b, loose });

            Assert.True(result.Ok, result.Error);
            Assert.Equal(a.Id, result.Wall!.Id);
            Assert.Equal(new[] { b.Id, c.Id }.OrderBy(x => x), result.Joined.OrderBy(x => x));
            Assert.Equal(1, result.Skipped);
            Assert.Equal(9000, result.Wall.Path.Max(v => v.X), 3);
            Assert.False(WallMerge.MergeAll(new[] { a, loose }).Ok);
        }

        [Fact]
        public void Collinear_Walls_Merge_Into_One_Straight_Wall()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall b = Path(WallJustification.Left, (3000, 0), (7000, 0));
            b.Openings.Add(Door("D1", 1000));

            WallEditResult result = WallMerge.Merge(a, b);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(2, result.Wall!.Path.Count);
            AssertVertex(0, 0, result.Wall.Path[0]);
            AssertVertex(7000, 0, result.Wall.Path[1]);
            Assert.Equal(a.Id, result.Wall.Id);
            Assert.Equal(4000, Assert.Single(result.Wall.Openings).Station, 3);
        }

        [Fact]
        public void Opposite_Wall_Is_Reversed_Keeping_Its_Side_And_Door_Swing()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Wall b = Path(WallJustification.Right, (7000, 0), (3000, 0)); // cùng phía thân tường (dưới) nhưng vẽ ngược
            b.Openings.Add(Door("D1", 1000, OpeningSwing.Left)); // tâm (6000, 0)

            WallEditResult result = WallMerge.Merge(a, b);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(WallJustification.Left, result.Wall!.Justification);
            WallOpening door = Assert.Single(result.Wall.Openings);
            Assert.Equal(6000, door.Station, 3);
            Assert.Equal(OpeningSwing.Right, door.Swing);
        }

        [Fact]
        public void Merge_Refuses_Other_Side_Type_Or_Gap()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (3000, 0));
            Assert.False(WallMerge.Merge(a, Path(WallJustification.Left, (7000, 0), (3000, 0))).Ok); // thân tường khác phía
            Wall other = Path(WallJustification.Left, (3000, 0), (6000, 0));
            other.TypeId = "T100";
            Assert.False(WallMerge.Merge(a, other).Ok);
            Assert.False(WallMerge.Merge(a, Path(WallJustification.Left, (3100, 0), (6000, 0))).Ok);
        }

        [Fact]
        public void L_Walls_Merge_And_Two_Halves_Close_The_Loop()
        {
            Wall a = Path(WallJustification.Left, (0, 0), (5000, 0));
            Wall b = Path(WallJustification.Left, (5000, 0), (5000, 4000));
            WallEditResult l = WallMerge.Merge(a, b);
            Assert.Equal(3, l.Wall!.Path.Count);
            Assert.False(l.Wall.Closed);

            Wall c = Path(WallJustification.Left, (0, 0), (5000, 0), (5000, 5000));
            Wall d = Path(WallJustification.Left, (5000, 5000), (0, 5000), (0, 0));
            WallEditResult loop = WallMerge.Merge(c, d);
            Assert.True(loop.Ok, loop.Error);
            Assert.True(loop.Wall!.Closed);
            Assert.Equal(4, loop.Wall.Path.Count);
        }

        [Theory]
        [InlineData(WallJustification.Left, 1000)]   // đường vẽ = mặt trong (rẽ trái, mép trái)
        [InlineData(WallJustification.Right, 1200)]  // đường vẽ = mặt ngoài → bán kính đường vẽ = 1000 + 200
        [InlineData(WallJustification.Center, 1100)]
        public void Fillet_Uses_Inner_Face_Radius(string justification, double cut)
        {
            Wall wall = Path(justification, (0, 0), (5000, 0), (5000, 5000));
            WallEditResult result = WallCorner.Fillet(wall, 1, 1000);

            Assert.True(result.Ok, result.Error);
            List<WallVertex> path = result.Wall!.Path;
            Assert.Equal(4, path.Count);
            AssertVertex(5000 - cut, 0, path[1]);
            AssertVertex(5000, cut, path[2]);
            Assert.Equal(Math.Tan(Math.PI / 8), path[1].Bulge, 6); // rẽ trái 90° → cung 90° ngược chiều kim
            WallArc arc = WallPath.ArcOf(path[1], path[2])!;
            Assert.Equal(cut, arc.Radius, 3);
        }

        [Theory]
        [InlineData(WallJustification.Left, 600)]
        [InlineData(WallJustification.Right, 1000)] // 600 + 2 × 200 / sin 90°
        public void Chamfer_Uses_Inner_Face_Distance(string justification, double cut)
        {
            Wall wall = Path(justification, (0, 0), (5000, 0), (5000, 5000));
            WallEditResult result = WallCorner.Chamfer(wall, 1, 600);

            Assert.True(result.Ok, result.Error);
            AssertVertex(5000 - cut, 0, result.Wall!.Path[1]);
            AssertVertex(5000, cut, result.Wall.Path[2]);
            Assert.Equal(0, result.Wall.Path[1].Bulge);
        }

        [Fact]
        public void Corner_Too_Big_Or_Not_A_Corner_Is_Refused_And_Doors_Stay()
        {
            Wall wall = Path(WallJustification.Left, (0, 0), (5000, 0), (5000, 2000));
            Assert.False(WallCorner.Fillet(wall, 1, 3000).Ok);
            Assert.False(WallCorner.Fillet(wall, 0, 500).Ok);
            Assert.Equal(3, WallCorner.Fillet(wall, 1, 0).Wall!.Path.Count); // R = 0: góc vuông, giữ nguyên

            wall.Openings.Add(Door("D1", 2000));
            wall.Openings.Add(Door("D2", 4800));
            WallEditResult result = WallCorner.Chamfer(wall, 1, 500);
            Assert.True(result.Ok, result.Error);
            Assert.Equal(2000, result.Wall!.Openings[0].Station, 3);
            Assert.Contains(result.Notes, n => n.Contains("D2"));
            Assert.Equal(1, WallCorner.NearestCorner(wall, new Vector2(4800, 300), out double d));
            Assert.True(d < 400);
        }
    }
}
