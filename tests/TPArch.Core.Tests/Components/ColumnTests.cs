using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    public class ColumnTests
    {
        [Fact]
        public void Defaults_Have_Fixed_Ids_And_Valid_Codes()
        {
            List<ColumnType> first = ColumnRules.Defaults();
            List<ColumnType> second = ColumnRules.Defaults();

            Assert.Equal(first.Select(t => t.Id), second.Select(t => t.Id));
            Assert.Empty(ColumnRules.Validate(first));
            // Quy chuẩn 07/11: tiết diện thông dụng nhà ở, bước 50 mm.
            Assert.Equal(new[] { "C200", "C200x300", "C250", "C300", "C300x400", "D300" }, first.Select(t => t.Code));
            Assert.All(first, t => Assert.Equal(0, t.Width % 50, 6));
            Assert.All(first, t => Assert.Equal(0, t.Depth % 50, 6));
        }

        [Fact]
        public void NextCode_Follows_Section_And_Skips_Used()
        {
            List<ColumnType> types = ComponentFixtures.Columns();

            Assert.Equal("C220-2", ColumnRules.NextCode(types, ColumnShape.Rectangle, 220, 220));
            Assert.Equal("C250x400", ColumnRules.NextCode(types, ColumnShape.Rectangle, 250, 400));
            Assert.Equal("D400", ColumnRules.NextCode(types, ColumnShape.Round, 400, 0));
        }

        [Fact]
        public void Validate_Reports_Empty_Duplicate_And_Bad_Size()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            types[1].Code = "c220";
            types[2].Width = 0;

            IReadOnlyList<string> errors = ColumnRules.Validate(types);

            Assert.Contains(errors, e => e.Contains("trùng"));
            Assert.Contains(errors, e => e.Contains("> 0"));
            Assert.NotEmpty(ColumnRules.Validate(new List<ColumnType>()));
        }

        [Fact]
        public void Duplicate_Gets_New_Id_And_Code()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            ColumnType copy = ColumnRules.Duplicate(types, types[0]);

            Assert.NotEqual(types[0].Id, copy.Id);
            Assert.Equal("C220-2", copy.Code);
        }

        [Fact]
        public void ApplyTo_Copies_Section_Keeps_Place()
        {
            List<ColumnType> types = ComponentFixtures.Columns();
            Column column = ColumnRules.Create(types[0], new Vector2(1000, 2000), Math.PI / 2, "1-A");
            column.Height = 3600;

            bool changed = ColumnRules.ApplyTo(types[3], column);

            Assert.True(changed);
            Assert.Equal(ColumnShape.Round, column.Shape);
            Assert.Equal(300, column.Width);
            Assert.Equal(300, column.Depth);
            Assert.Equal(1000, column.X);
            Assert.Equal(2000, column.Y);
            Assert.Equal(3600, column.Height);
            Assert.Equal("1-A", column.Mark);
            Assert.False(ColumnRules.ApplyTo(types[3], column));
        }

        [Fact]
        public void Corners_Are_Rotated_About_Center()
        {
            Column column = ColumnRules.Create(ComponentFixtures.Columns()[1], new Vector2(100, 100), Math.PI / 2, string.Empty);

            List<Vector2> corners = ColumnRules.Corners(column);

            // 220 × 300 xoay 90° → bề ngang 300, bề cao 220.
            Assert.Equal(300, corners.Max(p => p.X) - corners.Min(p => p.X), 6);
            Assert.Equal(220, corners.Max(p => p.Y) - corners.Min(p => p.Y), 6);
            Assert.Equal(100, corners.Average(p => p.X), 6);
            Assert.Equal(100, corners.Average(p => p.Y), 6);
        }

        [Fact]
        public void Quantities_Rectangle_And_Round()
        {
            Column rect = ColumnRules.Create(ComponentFixtures.Columns()[1], Vector2.Zero, 0, string.Empty);
            rect.Height = 3000;
            Column round = ColumnRules.Create(ComponentFixtures.Columns()[3], Vector2.Zero, 0, string.Empty);
            round.Height = 1000;

            Assert.Equal(0.22 * 0.3 * 3, ColumnRules.ConcreteVolume(rect), 9);
            Assert.Equal(2 * (0.22 + 0.3) * 3, ColumnRules.FormworkArea(rect), 9);
            Assert.Equal(Math.PI * 0.3 * 0.3 / 4, ColumnRules.ConcreteVolume(round), 9);
            Assert.Equal(Math.PI * 0.3, ColumnRules.FormworkArea(round), 9);
        }

        [Fact]
        public void ApplyLevel_Sets_Height_Only_When_By_Level()
        {
            Column column = ColumnRules.Create(ComponentFixtures.Columns()[0], Vector2.Zero, 0, string.Empty);
            ColumnRules.ApplyLevel(column, "L1", 0, 3600);
            Assert.Equal(3600, column.Height);
            Assert.Equal("L1", column.LevelId);

            column.HeightByLevel = false;
            column.Height = 2500;
            ColumnRules.ApplyLevel(column, "L2", 3600, 7200);
            Assert.Equal(2500, column.Height);
            Assert.Equal(3600, column.BaseElevation);
        }

        [Fact]
        public void GridNodes_Named_By_Axes_And_Rotated()
        {
            AxisGrid grid = AxisGrid.Default(); // trục 1–4 nhịp 3600, A–C nhịp 4500
            List<GridNode> nodes = ColumnRules.GridNodes(grid);

            Assert.Equal(12, nodes.Count);
            GridNode b3 = nodes.Single(n => n.Name == "3-B");
            Assert.Equal(7200, b3.Point.X, 6);
            Assert.Equal(4500, b3.Point.Y, 6);

            grid.OriginX = 1000;
            grid.Angle = Math.PI / 2;
            GridNode a2 = ColumnRules.GridNodes(grid).Single(n => n.Name == "2-A");
            // Trục 2 cách gốc 3600 theo X cục bộ → xoay 90° thành +Y.
            Assert.Equal(1000, a2.Point.X, 6);
            Assert.Equal(3600, a2.Point.Y, 6);
            Assert.Equal(Math.PI / 2, a2.Angle, 9);
        }

        [Fact]
        public void Nearest_And_InWindow()
        {
            List<GridNode> nodes = ColumnRules.GridNodes(AxisGrid.Default());

            GridNode? near = ColumnRules.Nearest(nodes, new Vector2(3700, 4400), 300);
            Assert.True(near.HasValue);
            Assert.Equal("2-B", near!.Value.Name);
            Assert.False(ColumnRules.Nearest(nodes, new Vector2(1800, 2200), 300).HasValue);

            List<GridNode> inside = ColumnRules.InWindow(nodes, new Vector2(-10, -10), new Vector2(3610, 4510));
            Assert.Equal(4, inside.Count);
            Assert.Contains(inside, n => n.Name == "1-A");
            Assert.Contains(inside, n => n.Name == "2-B");
        }

        [Fact]
        public void Occupied_Uses_Same_Place_Tolerance()
        {
            var centers = new[] { new Vector2(0, 0), new Vector2(3600, 0) };

            Assert.True(ColumnRules.Occupied(centers, new Vector2(0.5, 0)));
            Assert.False(ColumnRules.Occupied(centers, new Vector2(10, 0)));
        }

        [Fact]
        public void Column_Round_Trips_Through_Envelope()
        {
            Column column = ColumnRules.Create(ComponentFixtures.Columns()[3], new Vector2(5, 6), 1, "2-C");
            column.LevelId = "lvl";

            DataEnvelope envelope = ColumnStorage.Serializer.Wrap(column);
            Column back = ColumnStorage.Serializer.Unwrap(envelope);

            Assert.True(ColumnStorage.IsColumn(envelope));
            Assert.Equal(ColumnShape.Round, back.Shape);
            Assert.Equal("2-C", back.Mark);
            Assert.Equal(1, back.Rotation, 9);
            Assert.Equal("lvl", back.LevelId);
        }

        [Fact]
        public void Unknown_Shape_Reads_As_Rectangle()
        {
            Column back = JsonCodec.Deserialize<Column>("{\"id\":\"x\",\"shape\":\"hex\",\"width\":200,\"depth\":300}");

            Assert.Equal(ColumnShape.Rectangle, back.Shape);
            Assert.Equal(300, back.Depth);
        }

        [Fact]
        public void Old_Column_Data_Gets_Concrete_Material()
        {
            Column column = JsonCodec.Deserialize<Column>("{\"id\":\"x\",\"width\":220,\"depth\":220,\"hatchPattern\":\"ANSI31\"}");
            ColumnType type = JsonCodec.Deserialize<ColumnType>("{\"id\":\"t\",\"code\":\"C220\",\"hatchPattern\":\"AR-CONC\"}");

            Assert.Equal(TPArch.Core.Settings.ConstructionMaterials.Concrete, column.MaterialId);
            Assert.Equal(TPArch.Core.Settings.ConstructionMaterials.Concrete, type.MaterialId);
            Assert.All(ColumnRules.Defaults(), t => Assert.Equal(TPArch.Core.Settings.ConstructionMaterials.Concrete, t.MaterialId));
        }

        [Fact]
        public void ApplyTo_Copies_Material()
        {
            ColumnType type = ComponentFixtures.Columns()[0];
            type.MaterialId = "stone";
            var column = new Column { TypeId = type.Id };

            Assert.True(ColumnRules.ApplyTo(type, column));
            Assert.Equal("stone", column.MaterialId);
            Assert.Equal("stone", JsonCodec.Deserialize<Column>(JsonCodec.Serialize(column)).MaterialId);
        }

        [Fact]
        public void NormalizeAngle_And_Degrees()
        {
            Assert.Equal(0, ColumnRules.NormalizeAngle(2 * Math.PI), 9);
            Assert.Equal(3 * Math.PI / 2, ColumnRules.NormalizeAngle(-Math.PI / 2), 9);
            Assert.Equal(90, ColumnRules.Degrees(Math.PI / 2), 6);
            Assert.Equal(270, ColumnRules.Degrees(-Math.PI / 2), 6);
        }
    }
}
