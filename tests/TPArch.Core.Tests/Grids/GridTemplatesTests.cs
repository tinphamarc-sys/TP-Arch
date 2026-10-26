using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Mẫu nhanh, dãy tên, nét CAD → trục (G2).</summary>
    public class GridTemplatesTests
    {
        [Fact]
        public void Every_Template_Builds_A_Clean_Grid()
        {
            foreach (GridTemplate template in GridTemplates.All)
            {
                GridSystem system = template.Build();
                GridLayoutResult layout = GridLayout.Compute(system);

                Assert.Empty(system.Validate());
                Assert.Empty(layout.Errors);
                Assert.DoesNotContain(GridLint.Check(system, layout), i => i.IsError);
                Assert.True(layout.Nodes.Count >= 4, template.Name);
                Assert.Same(template, GridTemplates.Find(template.Id));
            }
        }

        [Fact]
        public void Template_Shapes_Are_Right()
        {
            GridLayoutResult parallelogram = GridLayout.Compute(GridTemplates.Find("parallelogram")!.Build());
            LaidOutAxis one = parallelogram.Axes.First(a => a.Name == "1");
            Assert.Equal(75, Angles.ToDegrees(one.Curve.TangentAt(0).Angle), 6);

            GridSystem circle = GridTemplates.Find("circle")!.Build();
            LaidOutAxis ring = GridLayout.Compute(circle).Axes.First(a => a.Name == "A");
            Assert.Equal(2 * Math.PI, ring.Curve.Sweep, 6);

            GridSystem rounded = GridTemplates.Find("rounded")!.Build();
            GridLayoutResult laid = GridLayout.Compute(rounded);
            Curve2 arc = laid.Axes.First(a => a.Name == "E").Curve;
            Assert.Equal(0, new Vector2(10800, 7200).DistanceTo(arc.Center), 6);
            Assert.True(laid.Axes.First(a => a.Name == "5").Curve.DistanceTo(new Vector2(14400, 7200)) < 1e-6); // cung chạm trục 5

            Assert.NotSame(GridTemplates.All[0].Build().Axes[0].Id, GridTemplates.All[0].Build().Axes[0].Id);
            Assert.NotEqual(GridTemplates.All[0].Build().Axes[0].Id, GridTemplates.All[0].Build().Axes[0].Id); // mã mới mỗi lần
        }

        [Fact]
        public void Name_Sequences()
        {
            Assert.Equal(new[] { "9", "10", "11" }, GridNameSequence.From("9", 3));
            Assert.Equal(new[] { "Y", "Z", "AA" }, GridNameSequence.From("Y", 3));
            Assert.Equal(new[] { "X1", "X2" }, GridNameSequence.From("X1", 2));
            Assert.Equal(new[] { "2a", "2b" }, GridNameSequence.From("2a", 2));
            Assert.Equal(new[] { "A'", "B'" }, GridNameSequence.From("A'", 2));
            Assert.Equal(24, GridNameSequence.LetterIndex("AA"));
            Assert.Null(GridNameSequence.LetterIndex("I"));
            Assert.True(GridNameSequence.IsSequence(new[] { "A", "B", "C" }));
            Assert.False(GridNameSequence.IsSequence(new[] { "A", "C" }));

            GridSystem system = GridTestData.Rectangle();
            Assert.Equal("6", GridNameSequence.NextNumber(system));
            Assert.Equal("E", GridNameSequence.NextLetter(system));
            Assert.Equal("2a", GridNameSequence.SubName(system, "2"));
            system.Axes.Add(new GridAxisDef { Name = "2a" });
            Assert.Equal("2b", GridNameSequence.SubName(system, "2"));
        }

        [Fact]
        public void Polyline_Splits_Into_Lines_And_Arcs()
        {
            var points = new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000) };
            List<Curve2> curves = GridCurves.FromPolyline(points, new[] { 0, 1.0, 0 }, closed: false);

            Assert.Equal(2, curves.Count);
            Assert.False(curves[0].IsArc);
            Curve2 half = curves[1]; // bulge 1 = nửa đường tròn, ngược chiều kim đồng hồ
            Assert.True(half.IsArc);
            Assert.Equal(500, half.Radius, 6);
            Assert.Equal(Math.PI, half.Sweep, 6);
            Assert.Equal(0, half.Center.DistanceTo(new Vector2(1000, 500)), 6);
            Assert.Equal(0, half.Start.DistanceTo(points[1]), 6);

            Curve2 clockwise = GridCurves.FromBulge(new Vector2(0, 0), new Vector2(2000, 0), -Math.Tan(Math.PI / 8)); // 90°, cùng chiều kim đồng hồ
            Assert.Equal(Math.PI / 2, clockwise.Sweep, 6);
            Assert.True(clockwise.Center.Y < 0 || clockwise.Center.Y > 0);
            Assert.Equal(clockwise.Radius, clockwise.Center.DistanceTo(new Vector2(0, 0)), 6);
            Assert.Equal(clockwise.Radius, clockwise.Center.DistanceTo(new Vector2(2000, 0)), 6);
            Assert.True(clockwise.PointAt(0.5).Y > 0); // cùng chiều kim đồng hồ đi từ (0,0) → (2000,0): võng lên trên

            Assert.Equal(3, GridCurves.FromPolyline(points, null, closed: true).Count);
        }

        [Fact]
        public void Import_From_Cad_Lines_Keeps_World_Position()
        {
            var curves = new List<Curve2>();
            for (int i = 0; i < 4; i++)
            {
                curves.Add(Curve2.Line(new Vector2(5000 + (i * 3600.3), 2000), new Vector2(5000 + (i * 3600.3), 12000)));
            }

            for (int j = 0; j < 3; j++)
            {
                curves.Add(Curve2.Line(new Vector2(4000, 3000 + (j * 4200)), new Vector2(17000, 3000 + (j * 4200))));
            }

            curves.Add(Curve2.Line(new Vector2(4000, 0), new Vector2(17000, 13000))); // nét xiên lẻ

            PlacedGrid placed = GridCurves.Import(curves, null, out List<GridSuggestion> suggestions)!;

            Assert.Equal(2, suggestions.Count);
            Assert.Equal("2 nhóm song song, 1 trục lẻ", GridCurves.Describe(placed.System));
            GridLayoutResult world = placed.Layout();
            Assert.Empty(world.Errors);
            LaidOutNode first = world.Nodes.OrderBy(n => n.Point.X + n.Point.Y).First();
            Assert.Equal(5000, first.Point.X, 3);
            Assert.Equal(3000, first.Point.Y, 3);
            Assert.Null(GridCurves.Import(new List<Curve2>(), null, out _));
        }

        [Fact]
        public void From_World_Round_Trips()
        {
            GridSystem world = GridTestData.LWing();
            world.Axes.Add(new GridAxisDef { Name = "X1", Line = new List<double> { 100, 200, 3000, 4000 } });
            world.Axes.Add(new GridAxisDef { Name = "X2", Arc = new List<double> { 0, 0, 5000, 0, 1 } });
            world.Axes.Add(new GridAxisDef { Name = "X3", Pivot = GridAnchor.AtPoint(700, 800), Angle = 0.3 });

            PlacedGrid placed = PlacedGrid.FromWorld(world, new Vector2(1000, -500), 0.4);
            GridLayoutResult before = GridLayout.Compute(world);
            GridLayoutResult after = placed.Layout();

            Assert.Equal(before.Axes.Count, after.Axes.Count);
            for (int i = 0; i < before.Axes.Count; i++)
            {
                Assert.Equal(0, before.Axes[i].Curve.Start.DistanceTo(after.Axes[i].Curve.Start), 6);
                Assert.Equal(0, before.Axes[i].Curve.End.DistanceTo(after.Axes[i].Curve.End), 6);
            }

            Assert.Equal(0.4, placed.Angle, 12);
            Assert.Equal(world.Groups[0].Angle - 0.4, placed.System.Groups[0].Angle, 12);
        }
    }
}
