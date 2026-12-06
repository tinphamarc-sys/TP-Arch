using System;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Chỗ đặt lưới v2, lưu tpa.grid v2, chuyển ngược cho bảng lưới cũ, migration khung công trình (spec grid-v2, G1b).</summary>
    public class PlacedGridTests
    {
        private static AxisGrid V1(double ox = 1000, double oy = 2000, double angle = 0.3)
        {
            AxisGrid grid = AxisGrid.Default();
            grid.OriginX = ox;
            grid.OriginY = oy;
            grid.Angle = angle;
            grid.OverhangBottom = 2500;
            return grid;
        }

        [Fact]
        public void Placed_Layout_Matches_V1_Geometry()
        {
            AxisGrid v1 = V1();
            GridShape expected = GridGeometry.Compute(v1, 300);

            GridShape actual = PlacedGrid.FromAxisGrid(v1).Layout(300).ToShape(1);

            Assert.Equal(expected.Lines.Count, actual.Lines.Count);
            foreach (Segment2 line in expected.Lines)
            {
                Assert.Contains(actual.Lines, l => (l.Start.DistanceTo(line.Start) < 0.01 && l.End.DistanceTo(line.End) < 0.01)
                    || (l.Start.DistanceTo(line.End) < 0.01 && l.End.DistanceTo(line.Start) < 0.01));
            }

            Assert.Equal(expected.Bubbles.Count, actual.Bubbles.Count);
            foreach ((Vector2 center, string name) in expected.Bubbles)
            {
                Assert.Contains(actual.Bubbles, b => b.Name == name && b.Center.DistanceTo(center) < 0.01);
            }
        }

        [Fact]
        public void Storage_V1_Block_Becomes_Placement_Plus_Local_Grid()
        {
            DataEnvelope old = GridStorage.Serializer.Wrap(V1());

            PlacedGrid placed = PlacedGridStorage.Serializer.Unwrap(old);
            PlacedGrid back = PlacedGridStorage.Serializer.Unwrap(PlacedGridStorage.Serializer.Wrap(placed));

            Assert.Equal(1000, placed.OriginX, 6);
            Assert.Equal(0.3, placed.Angle, 9);
            Assert.Equal(new[] { 0.0, 0.0 }, placed.System.Groups[0].Anchor!.Point);
            Assert.Equal(PlacedGridStorage.CurrentVersion, PlacedGridStorage.Serializer.Wrap(placed).SchemaVersion);
            Assert.Equal(placed.System.Axes.Select(a => a.Id), back.System.Axes.Select(a => a.Id));
        }

        [Fact]
        public void To_Axis_Grid_Round_Trips_V1_Form()
        {
            AxisGrid v1 = V1(0, 0, 0);

            AxisGrid? back = GridMigration.ToAxisGrid(GridMigration.FromAxisGrid(v1));

            Assert.NotNull(back);
            Assert.Equal(v1.Vertical.Select(a => a.Name), back!.Vertical.Select(a => a.Name));
            Assert.Equal(v1.VerticalPositions, back.VerticalPositions);
            Assert.Equal(v1.HorizontalPositions, back.HorizontalPositions);
            Assert.Equal(2500, back.OverhangBottom);
            Assert.Null(back.OverhangTop);
            Assert.Equal(v1.Overhang, back.Overhang);
        }

        [Fact]
        public void To_Axis_Grid_Refuses_Skewed_Or_Extra_Axes()
        {
            GridSystem system = GridMigration.FromAxisGrid(V1(0, 0, 0));
            system.Groups[0].Angle += 0.2; // nhóm dọc xiên
            Assert.Null(GridMigration.ToAxisGrid(system));

            GridSystem extra = GridMigration.FromAxisGrid(V1(0, 0, 0));
            extra.Axes.Add(new GridAxisDef { Id = "2a", Name = "2a", Ref = "v1-v1", Offset = 1200 });
            Assert.Null(GridMigration.ToAxisGrid(extra));
        }

        [Fact]
        public void Placed_To_Axis_Grid_Keeps_Origin_And_Angle()
        {
            AxisGrid v1 = V1();

            AxisGrid? back = PlacedGrid.FromAxisGrid(v1).ToAxisGrid();

            Assert.NotNull(back);
            Assert.Equal(v1.OriginX, back!.OriginX, 6);
            Assert.Equal(v1.OriginY, back.OriginY, 6);
            Assert.Equal(v1.Angle, back.Angle, 9);
            Assert.Equal(v1.VerticalPositions.Select(x => x - v1.OriginX), back.VerticalPositions.Select(x => System.Math.Round(x - back.OriginX, 6)));
        }

        [Fact]
        public void Default_Mark_Position_Uses_Nodes_For_Skewed_Grid()
        {
            GridSystem skewed = GridMigration.FromAxisGrid(V1(0, 0, 0));
            skewed.Groups[0].Angle += 0.2;
            Assert.Null(GridMigration.ToAxisGrid(skewed));

            Vector2 mark = ViewRules.DefaultMarkPosition(skewed);
            (Vector2 min, Vector2 max) = ViewRules.GridBounds(skewed, 0);

            Assert.True(mark.X > min.X && mark.X < max.X && mark.Y > min.Y && mark.Y < max.Y);
        }

        [Fact]
        public void Transform_Moves_And_Rotates_Placement()
        {
            var placed = new PlacedGrid(new GridSystem(), 1000, 0, 0);

            PlacedGrid moved = placed.Transform(p => new Vector2(-p.Y, p.X)); // xoay 90° quanh gốc

            Assert.Equal(0, moved.OriginX, 6);
            Assert.Equal(1000, moved.OriginY, 6);
            Assert.Equal(Math.PI / 2, moved.Angle, 6);
        }

        [Fact]
        public void Project_Schema_1_Grid_Migrates_To_Grid_System()
        {
            const string json = "{\"info\":{\"name\":\"Nhà A\"},\"levels\":[],\"grid\":{\"originX\":0,\"originY\":0,"
                + "\"vertical\":[{\"name\":\"1\",\"spacing\":0},{\"name\":\"2\",\"spacing\":3000}],"
                + "\"horizontal\":[{\"name\":\"A\",\"spacing\":0},{\"name\":\"B\",\"spacing\":4200}],\"overhang\":1500,\"bubbleBothEnds\":true,\"angle\":0}}";

            ProjectModel project = ProjectStorage.Serializer.Unwrap(new DataEnvelope(ProjectStorage.DataType, 1, json));

            Assert.Equal("Nhà A", project.Info.Name);
            Assert.Equal(new[] { "1", "2", "A", "B" }, project.Grid.Axes.Select(a => a.Name));
            Assert.Equal(new[] { 3000.0 }, project.Grid.FindGroup(GridMigration.VerticalGroupId)!.Spacings);
            Assert.Equal(ProjectStorage.CurrentVersion, ProjectStorage.Serializer.Wrap(project).SchemaVersion);
        }
    }
}
