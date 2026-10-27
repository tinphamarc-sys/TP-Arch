using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;
using static TPArch.Core.Tests.Grids.GridTestData;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Bộ tính hình lưới v2 (spec docs/specs/project/grid-v2.md mục Hình học, ADR-0009).</summary>
    public class GridLayoutTests
    {
        private const double Precision = 0.01; // so hình v1 ↔ v2: ≤ 0,01 mm

        // ---------------------------------------------------------------- so hình v1 ↔ v2

        public static IEnumerable<object[]> V1Grids()
        {
            yield return new object[] { V1(0, 0, 0, true, 4, 3) };
            yield return new object[] { V1(1000, 2000, 0.3, true, 4, 3) };
            yield return new object[] { V1(-500, 700, -1.1, false, 5, 2) };
            yield return new object[] { V1(0, 0, 0.5, true, 3, 0) }; // chỉ trục dọc: chiều dài trục lẻ
            yield return new object[] { V1(200, 0, 0, false, 0, 4) }; // chỉ trục ngang
        }

        [Theory]
        [MemberData(nameof(V1Grids))]
        public void Migrated_V1_Grid_Draws_Exactly_Like_V1(AxisGrid v1)
        {
            const double radius = 400;
            GridShape expected = GridGeometry.Compute(v1, radius);
            GridShape actual = GridLayout.Compute(GridMigration.FromAxisGrid(v1), new GridLayoutOptions { BubbleRadius = radius }).ToShape(2);

            AssertSameSegments(expected.Lines, actual.Lines);
            AssertSameSegments(expected.WallLines, actual.WallLines);
            Assert.Equal(expected.Bubbles.Count, actual.Bubbles.Count);
            foreach ((Vector2 center, string name) in expected.Bubbles)
            {
                Assert.Contains(actual.Bubbles, b => b.Name == name && b.Center.DistanceTo(center) <= Precision);
            }
        }

        [Fact]
        public void Migrated_V1_Grid_Has_Every_Node_Of_V1()
        {
            AxisGrid v1 = V1(1000, 2000, 0.3, true, 4, 3);
            GridLayoutResult layout = GridLayout.Compute(GridMigration.FromAxisGrid(v1));

            Assert.Equal(12, layout.Nodes.Count);
            Assert.Contains(layout.Nodes, n => n.Name == "B-3");
            Assert.All(layout.Nodes, n => Assert.Matches("^[A-C]-[1-4]$", n.Name));
        }

        [Fact]
        public void Migration_Ids_Are_Deterministic()
        {
            AxisGrid v1 = V1(0, 0, 0, true, 4, 3);
            GridSystem a = GridMigration.FromAxisGrid(v1), b = GridMigration.FromAxisGrid(v1);

            Assert.Equal(a.Axes.Select(x => x.Id), b.Axes.Select(x => x.Id));
            Assert.Equal("v1-v0", a.Axes[0].Id);
            Assert.Equal(2, a.Groups.Count);
        }

        // ---------------------------------------------------------------- dạng lưới mẫu

        [Fact]
        public void Rectangle_Has_Nodes_Spans_And_Core_Lines()
        {
            GridLayoutResult layout = GridLayout.Compute(Rectangle());

            Assert.Empty(layout.Errors);
            Assert.Equal(20, layout.Nodes.Count);
            Assert.Equal((5 * 3) + (4 * 4), layout.Spans.Count);
            LaidOutAxis axis1 = layout.Axis("v:1")!;
            Assert.Equal(9000 + 3000, axis1.Curve.Length, 6);
            Assert.Equal(9000, axis1.Core!.Length, 6);
        }

        [Fact]
        public void Node_Key_Is_Axis_Pair_Without_Order()
        {
            GridLayoutResult layout = GridLayout.Compute(Rectangle());
            LaidOutNode? node = layout.Node(new GridNodeRef("v:3", "h:B"));

            Assert.NotNull(node);
            Assert.Equal("B-3", node!.Name);
            Assert.True(node.Point.IsEqualTo(new Vector2(7200, 3000), 1e-6));
            Assert.Same(node, layout.Node(new GridNodeRef("h:B", "v:3")));
        }

        [Fact]
        public void Parallelogram_75_Has_Skewed_Nodes()
        {
            var system = new GridSystem();
            Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 6000.0, 6000, 6000 }, "1", "2", "3", "4");
            Parallel(system, "h", GridAnchor.AtPoint(0, 0), 15, GridGroup.LeftSide, new[] { 7200.0, 7200 }, "A", "B", "C");
            GridLayoutResult layout = GridLayout.Compute(system);

            Assert.Equal(12, layout.Nodes.Count);
            // Trục B: qua điểm cách gốc 7200 theo pháp tuyến trái của phương 15°; giao trục 2 (x = 6000).
            Vector2 u = Angles.Direction(15 * Deg);
            Vector2 p = u.PerpendicularLeft() * 7200;
            Vector2 expected = p + (u * ((6000 - p.X) / u.X));
            Assert.True(layout.Node(new GridNodeRef("v:2", "h:B"))!.Point.IsEqualTo(expected, 1e-6));
        }

        [Fact]
        public void L_Wing_Is_Anchored_At_Node_And_Follows_Main_Block()
        {
            GridSystem system = LWing();
            GridLayoutResult before = GridLayout.Compute(system);

            Assert.Empty(before.Errors);
            Vector2 d5 = new Vector2(14400, 9000);
            Assert.True(before.Axis("wv:6")!.Curve.DistanceTo(d5) < 1e-6);
            Assert.True(before.Axis("wh:D'")!.Curve.DistanceTo(d5) < 1e-6);

            // Sửa khoảng trục 4–5 của khối chính (+600) → cả cánh dịch theo 600 theo X.
            system.Groups.Single(g => g.Id == "v").Spacings[3] = 4200;
            GridLayoutResult after = GridLayout.Compute(system);
            Vector2 shift = after.Axis("wv:7")!.Curve.Start - before.Axis("wv:7")!.Curve.Start;
            Assert.True(shift.IsEqualTo(new Vector2(600, 0), 1e-6));
        }

        [Fact]
        public void L_Wing_Axes_Do_Not_Run_Through_Main_Block()
        {
            GridLayoutResult layout = GridLayout.Compute(LWing());

            // Trục cánh chỉ kéo tới trục cánh (D', E) + đoạn thò, không kéo tới trục khối chính.
            Assert.Equal(3600, layout.Axis("wv:6")!.Core!.Length, 6);
            Assert.Equal(3600 + 3000, layout.Axis("wv:6")!.Curve.Length, 6);
            Assert.Equal(8400, layout.Axis("wh:E")!.Core!.Length, 6);
        }

        [Fact]
        public void Fan_With_Arcs_Has_Radial_Nodes()
        {
            GridLayoutResult layout = GridLayout.Compute(Fan());

            Assert.Empty(layout.Errors);
            Assert.Equal(20 + 12, layout.Nodes.Count);
            LaidOutNode node = layout.Node(new GridNodeRef("fan:10", "arcs:F"))!;
            Assert.True(node.Point.IsEqualTo(Angles.Direction(210 * Deg) * 8000, 1e-6));
            Assert.Equal("F-10", node.Name);

            LaidOutAxis ray = layout.Axis("fan:9")!;
            Assert.Equal(4000, ray.Core!.Length, 6);
            LaidOutAxis arc = layout.Axis("arcs:E")!;
            Assert.True(arc.Curve.IsArc);
            Assert.Equal(90 * Deg, arc.Core!.Sweep, 9);
            Assert.Equal((90 * Deg) + (2 * 1500 / 6000.0), arc.Curve.Sweep, 9);
        }

        [Fact]
        public void Full_Ring_Arc_Is_Closed_When_Sweep_Is_360()
        {
            var system = new GridSystem();
            Radial(system, "fan", GridAnchor.AtPoint(0, 0), 0, Enumerable.Repeat(30.0, 11).ToArray(), Enumerable.Range(1, 12).Select(i => i.ToString()).ToArray());
            GridGroup ring = Concentric(system, "ring", "fan", new[] { 5000.0 }, "A");
            ring.A0 = 0;
            ring.A1 = 2 * Math.PI;
            GridLayoutResult layout = GridLayout.Compute(system);

            Assert.Equal(2 * Math.PI, layout.Axis("ring:A")!.Curve.Sweep, 9);
            Assert.Equal(12, layout.Nodes.Count);
        }

        [Fact]
        public void Relative_Axis_2a_Follows_Its_Reference()
        {
            GridSystem system = Rectangle();
            system.Axes.Add(new GridAxisDef { Id = "2a", Name = "2a", Ref = "v:2", Offset = -1200 }); // trục dọc hướng lên: phải = âm
            GridLayoutResult before = GridLayout.Compute(system);

            Assert.Equal(3600 + 1200, before.Axis("2a")!.Curve.Start.X, 6);
            Assert.Equal(9000, before.Axis("2a")!.Core!.Length, 6); // kéo dài như trục 2

            system.Groups.Single(g => g.Id == "v").Spacings[0] = 4000;
            Assert.Equal(4000 + 1200, GridLayout.Compute(system).Axis("2a")!.Curve.Start.X, 6);
        }

        [Fact]
        public void Pivot_Axis_Rotates_About_Node_And_Crosses_Whole_Grid()
        {
            GridSystem system = Rectangle();
            system.Axes.Add(new GridAxisDef { Id = "x", Name = "X1", Pivot = GridAnchor.AtNode("h:A", "v:1"), Angle = 45 * Deg });
            GridLayoutResult layout = GridLayout.Compute(system);

            LaidOutAxis x = layout.Axis("x")!;
            Assert.True(x.Curve.DistanceTo(Vector2.Zero) < 1e-6);
            Assert.Contains(layout.Nodes, n => n.AxisIds.Contains("x") && n.Point.IsEqualTo(new Vector2(3600, 3600), 1e-6));
        }

        [Fact]
        public void Manual_End_Has_No_Overhang()
        {
            GridSystem system = Rectangle();
            GridAxisDef axis = system.Axes.Single(a => a.Id == "v:1");
            axis.EndMode = GridAxisDef.ManualMode;
            axis.End = 2000;
            GridLayoutResult layout = GridLayout.Compute(system);

            Assert.True(layout.Axis("v:1")!.Curve.End.IsEqualTo(new Vector2(0, 2000), 1e-6));
            Assert.True(layout.Axis("v:1")!.Curve.Start.IsEqualTo(new Vector2(0, -1500), 1e-6));
        }

        [Fact]
        public void Absolute_Line_Keeps_Its_Drawn_Ends()
        {
            var system = new GridSystem();
            system.Axes.Add(new GridAxisDef { Id = "x", Name = "X1", Line = new List<double> { 100, 100, 5100, 100 } });
            LaidOutAxis axis = GridLayout.Compute(system).Axis("x")!;

            Assert.True(axis.Curve.Start.IsEqualTo(new Vector2(100, 100)));
            Assert.True(axis.Curve.End.IsEqualTo(new Vector2(5100, 100)));
        }

        // ---------------------------------------------------------------- lỗi gắn

        [Fact]
        public void Anchor_Cycle_Is_Reported_And_Skipped()
        {
            var system = new GridSystem();
            Parallel(system, "g1", GridAnchor.AtNode("g2:A", "g2:B"), 90, GridGroup.RightSide, new[] { 3000.0 }, "1", "2");
            Parallel(system, "g2", GridAnchor.AtNode("g1:1", "g1:2"), 0, GridGroup.LeftSide, new[] { 3000.0 }, "A", "B");
            GridLayoutResult layout = GridLayout.Compute(system);

            Assert.Contains(layout.Errors, e => e.StartsWith("Vòng lặp gắn"));
            Assert.Empty(layout.Axes);
        }

        [Fact]
        public void Anchor_On_Parallel_Pair_Reports_No_Intersection()
        {
            GridSystem system = Rectangle();
            Parallel(system, "w", GridAnchor.AtNode("v:1", "v:2"), 30, GridGroup.LeftSide, new[] { 3000.0 }, "X", "Y");
            GridLayoutResult layout = GridLayout.Compute(system);

            Assert.Contains(layout.Errors, e => e.Contains("không cắt nhau"));
            Assert.Null(layout.Axis("w:X"));
            Assert.NotNull(layout.Axis("v:1")); // phần còn lại vẫn dựng
        }

        [Fact]
        public void Overlapping_Bubbles_Are_Pushed_Out_With_Leader()
        {
            var system = new GridSystem();
            Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 500.0 }, "1", "2");
            GridLayoutResult layout = GridLayout.Compute(system, new GridLayoutOptions { BubbleRadius = 400 });

            Assert.DoesNotContain(layout.Warnings, w => w.Contains("chồng nhau"));
            LaidOutAxis one = layout.Axes[0], two = layout.Axes[1];
            Assert.Empty(one.Leaders);
            Assert.Equal(2, two.Leaders.Count); // hai đầu đều bị đẩy
            foreach (Vector2 a in one.Bubbles)
            {
                Assert.All(two.Bubbles, b => Assert.True(a.DistanceTo(b) >= 800 - 1e-6));
            }

            // Đường gãy nối đúng đầu trục tới mép bóng.
            Segment2 leader = two.Leaders[0];
            Assert.Equal(0, leader.Start.DistanceTo(two.Curve.Start), 6);
            Assert.Equal(400, leader.End.DistanceTo(two.Bubbles[0]), 6);
        }

        [Fact]
        public void Fan_Axes_Have_Only_Outer_Bubble_By_Default()
        {
            GridSystem system = GridTestData.Fan();
            GridLayoutResult layout = GridLayout.Compute(system, new GridLayoutOptions { BubbleRadius = 300 });
            LaidOutAxis ray = layout.Axis(GridTestData.Id(system, "10"))!;
            Vector2 center = layout.Axis(GridTestData.Id(system, "E"))!.Curve.Center;

            Assert.Single(ray.Bubbles);
            Assert.True(ray.Bubbles[0].DistanceTo(center) > ray.Curve.Start.DistanceTo(center)); // ở đầu xa tâm
            Assert.Equal(2, layout.Axis(GridTestData.Id(system, "E"))!.Bubbles.Count); // cung vẫn hai đầu
        }

        // ---------------------------------------------------------------- khung bao

        [Fact]
        public void Bounds_Follow_Grid_Angle_And_Include_Bubbles()
        {
            AxisGrid v1 = V1(1000, 2000, 0.3, true, 4, 3);
            GridBounds bounds = GridLayout.Compute(GridMigration.FromAxisGrid(v1), new GridLayoutOptions { BubbleRadius = 400 }).Bounds!;

            Assert.Equal(0.3, bounds.Angle, 9);
            Assert.Equal(3600 + 3900 + 4200 + 3000 + 1600, bounds.Width, 6); // nhịp + 2 đoạn thò + 2 bóng tên
            Assert.Equal(4500 + 4000 + 3000 + 1600, bounds.Height, 6);
        }

        // ---------------------------------------------------------------- tiện ích

        private static AxisGrid V1(double x, double y, double angle, bool both, int vertical, int horizontal) => new AxisGrid
        {
            OriginX = x,
            OriginY = y,
            Angle = angle,
            BubbleBothEnds = both,
            Overhang = 1500,
            Vertical = GridSpacing.ToAxes(Enumerable.Range(0, Math.Max(vertical - 1, 0)).Select(i => 3600.0 + (i * 300)).ToList(), GridNames.Numbers(vertical)).Take(vertical).ToList(),
            Horizontal = GridSpacing.ToAxes(Enumerable.Range(0, Math.Max(horizontal - 1, 0)).Select(i => 4500.0 - (i * 500)).ToList(), GridNames.Letters(horizontal)).Take(horizontal).ToList(),
        };

        private static void AssertSameSegments(IReadOnlyList<Segment2> expected, IReadOnlyList<Segment2> actual)
        {
            Assert.Equal(expected.Count, actual.Count);
            foreach (Segment2 e in expected)
            {
                Assert.Contains(actual, a => AxisSplitter.Same(a, e, Precision));
            }
        }
    }
}
