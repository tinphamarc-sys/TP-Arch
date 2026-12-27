using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Lật / phóng cả hệ lưới: hình bố trí của kết quả phải đúng bằng hình cũ đã lật / phóng, bóng tên theo đúng đầu của nó.</summary>
    public class GridReshapeTests
    {
        private static readonly PlanarMap Mirror = new PlanarMap(Vector2.Zero, Vector2.Zero, 0, 1, true);

        public static IEnumerable<object[]> Names() => new[] { "nhà phố", "chữ L", "quạt", "đủ thứ", "một trục", "cung một mình" }.Select(n => new object[] { n });

        internal static GridSystem Sample(string name)
        {
            switch (name)
            {
                case "chữ L":
                    return GridTestData.LWing();
                case "quạt":
                    return GridTestData.Fan();
                case "đủ thứ":
                    return Everything();
                case "một trục":
                    return new GridSystem { Overhang = 1500, Axes = { new GridAxisDef { Id = "a", Name = "1", Line = new List<double> { 100, 200, 900, 7300 } } } };
                case "cung một mình":
                {
                    var system = new GridSystem { Overhang = 1500 };
                    GridTestData.Radial(system, "fan", GridAnchor.AtPoint(500, 700), 20, new[] { 25.0, 40 }, "1", "2", "3");
                    GridTestData.Concentric(system, "arcs", "fan", new[] { 4000.0, 7000 }, "A", "B");
                    return system;
                }

                default:
                    return GridTestData.Rectangle();
            }
        }

        /// <summary>Lưới có đủ kiểu: trục phụ, trục cung phụ, trục xoay quanh nút, nét cố định thẳng / cung, đầu đặt tay, bóng riêng, bóng theo phía, cung có góc riêng.</summary>
        private static GridSystem Everything()
        {
            GridSystem system = GridTestData.Fan();
            system.FindGroup("arcs")!.A0 = 185 * GridTestData.Deg;
            system.FindGroup("arcs")!.A1 = 262 * GridTestData.Deg;
            string two = GridTestData.Id(system, "2"), b = GridTestData.Id(system, "B"), f = GridTestData.Id(system, "F");
            system.Axes.Add(new GridAxisDef { Id = "sub", Name = "2a", Ref = two, Offset = -1300 });
            system.Axes.Add(new GridAxisDef { Id = "subarc", Name = "F'", Ref = f, Offset = 700 });
            system.Axes.Add(new GridAxisDef { Id = "piv", Name = "P", Pivot = GridAnchor.AtNode(b, two), Angle = 37 * GridTestData.Deg });
            system.Axes.Add(new GridAxisDef { Id = "fix", Name = "L", Line = new List<double> { 2000, -800, 9000, 8400 } });
            system.Axes.Add(new GridAxisDef { Id = "arc", Name = "C1", Arc = new List<double> { 7000, 4000, 2500, 0.3, 2.1 } });
            GridAxisDef four = system.FindAxis(GridTestData.Id(system, "4"))!;
            four.StartMode = GridAxisDef.ManualMode;
            four.Start = -2600;
            four.Bubble = GridAxisDef.BubbleEnd;
            GridAxisDef g = system.FindAxis(GridTestData.Id(system, "G"))!;
            g.EndMode = GridAxisDef.ManualMode;
            g.End = 240 * GridTestData.Deg;
            g.Bubble = GridAxisDef.BubbleStart;
            system.BubbleSides = new List<GridBubbleSide>
            {
                new GridBubbleSide { Direction = Math.PI / 2, Show = false },
                new GridBubbleSide { Direction = 0, Show = true },
                new GridBubbleSide { Group = "arcs", End = true, Show = true },
                new GridBubbleSide { Group = "arcs", End = false, Show = false },
            };
            system.BubbleBothEnds = false;
            return system;
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Mirrored_Grid_Is_The_Mirror_Image(string name)
        {
            GridSystem source = Sample(name);
            AssertMapped(source, GridReshape.Mirrored(source), Mirror);
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Mirroring_Twice_Returns_To_The_Same_Shape(string name)
        {
            GridSystem source = Sample(name);
            GridSystem back = GridReshape.Mirrored(GridReshape.Mirrored(source));
            Assert.True(GridReshape.SameShape(source, back, 1e-6));
            Assert.Equal(source.Axes.Select(a => a.Id), back.Axes.Select(a => a.Id));
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Scaled_Grid_Is_The_Scaled_Image(string name)
        {
            GridSystem source = Sample(name);
            foreach (double factor in new[] { 0.5, 1.5, 10 })
            {
                AssertMapped(source, GridReshape.Scaled(source, factor), new PlanarMap(Vector2.Zero, Vector2.Zero, 0, factor));
            }
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void A_Placement_Is_The_Turned_Image_Of_Its_Grid(string name)
        {
            GridSystem source = Sample(name);
            foreach (double turn in new[] { 30.0, 90, 180, -120 })
            {
                var placed = new PlacedGrid(source, 4000, -700, turn * GridTestData.Deg);
                AssertMapped(source, placed.World(), new PlanarMap(Vector2.Zero, placed.Origin, placed.Angle));
            }
        }

        /// <summary>Lật cả lưới rồi thì phương X của lưới vẫn ở phía cũ (lệch không quá 90°): hình vẽ theo phương lưới — triển khai phòng — không lộn ngược.</summary>
        [Theory]
        [MemberData(nameof(Names))]
        public void Flipping_A_Placement_Does_Not_Turn_It_Half_Way_Round(string name)
        {
            foreach (double at in new[] { 0.0, 30, 90, 150, -60, 180 })
            {
                foreach (double axis in new[] { 90.0, 0, 45, 100, -20 }) // phương của đường soi gương
                {
                    var placed = new PlacedGrid(Sample(name), 1000, 500, at * GridTestData.Deg);
                    var flip = new PlanarMap(new Vector2(20000, 0), new Vector2(20000, 0), 2 * axis * GridTestData.Deg, 1, true);
                    PlacedGrid flipped = placed.Transform(flip);
                    AssertMapped(placed.World(), flipped.World(), flip);
                    Assert.InRange(Math.Abs(Angles.Near(flipped.Angle, placed.Angle) - placed.Angle), 0, (Math.PI / 2) + 1e-5);
                    PlacedGrid back = flipped.Transform(flip);
                    Assert.True(GridReshape.SameShape(placed.World(), back.World(), 1e-6));
                }
            }

            Assert.Equal(0, new PlacedGrid(Sample(name), 1000, 500, 0).Transform(new PlanarMap(Vector2.Zero, new Vector2(900, 0), Math.PI, 1, true)).Angle, 9);
        }

        [Fact]
        public void A_Mirrored_Grid_Still_Edits_Like_A_Grid()
        {
            // Lật xong vẫn là lưới có nhóm: đổi khoảng một trục thì các trục sau vẫn đi theo.
            GridSystem mirrored = GridReshape.Mirrored(GridTestData.LWing());
            string second = GridTestData.Id(mirrored, "2");
            Assert.Equal(3600, GridAxisEdits.Info(mirrored, second)!.Gap!.Value, 6);
            GridTableResult edited = GridAxisEdits.SetGap(mirrored, second, 4000);
            Assert.True(edited.Ok);
            Assert.Equal(400 + (4 * 3600), GridLayout.Compute(edited.System).Axis(GridTestData.Id(mirrored, "5"))!.Curve.Start.X, 6);
        }

        [Fact]
        public void Different_Shapes_Are_Told_Apart()
        {
            GridSystem a = GridTestData.Rectangle(), b = GridTestData.Rectangle();
            Assert.True(GridReshape.SameShape(a, b));
            b.FindGroup("v")!.Spacings[3] += 2;
            Assert.False(GridReshape.SameShape(a, b));
            Assert.False(GridReshape.SameShape(a, GridReshape.Scaled(a, 1.1)));
        }

        [Fact]
        public void Bad_Factor_Is_An_Argument_Error()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => GridReshape.Scaled(GridTestData.Rectangle(), 0));
            Assert.Throws<ArgumentNullException>(() => GridReshape.Mirrored(null!));
        }

        /// <summary>Mỗi trục của <paramref name="result"/> = ảnh của trục cùng mã trong <paramref name="source"/>; bóng tên hiện ở đúng những chỗ ảnh của bóng cũ.</summary>
        private static void AssertMapped(GridSystem source, GridSystem result, PlanarMap map)
        {
            GridLayoutResult before = GridLayout.Compute(source), after = GridLayout.Compute(result);
            Assert.Equal(before.Axes.Count, after.Axes.Count);
            foreach (LaidOutAxis old in before.Axes)
            {
                LaidOutAxis now = after.Axis(old.Id)!;
                Assert.Equal(old.Name, now.Name);
                Curve2 want = GridReshape.Map(old.Curve, map);
                string where = $"trục {old.Name}: cần {want.Start} → {want.End}, có {now.Curve.Start} → {now.Curve.End}";
                Assert.True(want.IsArc == now.Curve.IsArc && want.Start.DistanceTo(now.Curve.Start) < 0.02 && want.End.DistanceTo(now.Curve.End) < 0.02
                    && want.PointAt(0.5).DistanceTo(now.Curve.PointAt(0.5)) < 0.02, where);

                List<Vector2> bubbles = Bubbles(source, old).Select(map.Apply).ToList(), drawn = Bubbles(result, now);
                Assert.True(bubbles.Count == drawn.Count && bubbles.All(p => drawn.Any(q => q.DistanceTo(p) < 0.02)),
                    $"trục {old.Name}: bóng cần ở {string.Join(" ", bubbles)}, có {string.Join(" ", drawn)}");
            }
        }

        private static List<Vector2> Bubbles(GridSystem system, LaidOutAxis axis)
        {
            var points = new List<Vector2>();
            if (GridBubbles.Shows(system, axis, false))
            {
                points.Add(axis.Curve.Start);
            }

            if (GridBubbles.Shows(system, axis, true))
            {
                points.Add(axis.Curve.End);
            }

            return points;
        }
    }
}
