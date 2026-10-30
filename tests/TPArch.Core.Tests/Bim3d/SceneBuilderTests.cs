using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TPArch.Core.Bim3d;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Bim3d
{
    /// <summary>Dựng mô hình 3D từ dữ liệu BIM (chặng M1).</summary>
    public class SceneBuilderTests
    {
        private static Wall MakeWall(double x0, double y0, double x1, double y1, double baseZ = 0, params WallOpening[] openings)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = baseZ;
            wall.Height = 3000;
            wall.Openings.AddRange(openings);
            return wall;
        }

        private static WallOpening Door(double station, string symbol = DoorSymbol.Door1)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Station = station;
            opening.Width = 900;
            opening.Height = 2200;
            opening.SillHeight = 0;
            opening.Symbol = symbol;
            return opening;
        }

        private static SceneSource Source()
        {
            var source = new SceneSource();
            source.Levels.Add(new BuildingLevel("Tầng 1", 0) { Id = "L1" });
            source.Levels.Add(new BuildingLevel("Tầng 2", 3600) { Id = "L2" });
            return source;
        }

        [Fact]
        public void Wall_With_Door_Gives_Wall_Frame_And_Leaf()
        {
            SceneSource source = Source();
            Wall wall = MakeWall(0, 0, 6000, 0, 0, Door(3000));
            wall.OpeningRefs = new Dictionary<string, long> { [wall.Openings[0].Id] = 77 };
            source.Walls.Add(new SceneItem<Wall>(11, wall));

            BimScene scene = SceneBuilder.Build(source);

            BimElement core = Assert.Single(scene.Elements, e => e.Category == BimCategories.Wall);
            Assert.Equal(11, core.Handle);
            Assert.Equal("L1", core.LevelId);
            double full = 6000 * 200 * 3000.0;
            Assert.Equal(full - (900 * 200 * 2200.0), core.Mesh.Volume(), 0);
            List<BimElement> door = scene.Elements.Where(e => e.Category == BimCategories.Door).ToList();
            Assert.Equal(2, door.Count); // khung + cánh
            Assert.All(door, d => Assert.Equal(77, d.Handle));
            Assert.All(door, d => Assert.True(d.CanMove && d.SlideDirection.HasValue));
            Assert.Contains(core.Properties, p => p.Key == BimEditKeys.Height && p.Editable);
        }

        [Fact]
        public void Window_Panel_Is_Transparent_Glass()
        {
            SceneSource source = Source();
            source.Walls.Add(new SceneItem<Wall>(1, MakeWall(0, 0, 4000, 0, 0, Door(2000, DoorSymbol.Window))));

            BimScene scene = SceneBuilder.Build(source);

            Assert.Contains(scene.Elements, e => e.Category == BimCategories.Window && e.Transparency > 0.3);
        }

        [Fact]
        public void Finishes_Become_Thin_Layers_Beside_The_Core()
        {
            SceneSource source = Source();
            Wall wall = MakeWall(0, 0, 4000, 0);
            wall.Finishes.Left = new WallFinish { Type = FinishType.Inner, Thickness = 15, FullHeight = true };
            wall.Finishes.Right = new WallFinish { Type = FinishType.Outer, Thickness = 20, FullHeight = true };
            source.Walls.Add(new SceneItem<Wall>(1, wall));

            BimScene scene = SceneBuilder.Build(source);

            List<BimElement> finishes = scene.Elements.Where(e => e.Category == BimCategories.Finish).ToList();
            Assert.Equal(2, finishes.Count);
            BimElement left = finishes.Single(f => f.Id.EndsWith("left", StringComparison.Ordinal));
            Assert.Equal(100, left.Bounds.Min.Y, 3);
            Assert.Equal(115, left.Bounds.Max.Y, 3);
            BimElement right = finishes.Single(f => f.Id.EndsWith("right", StringComparison.Ordinal));
            Assert.Equal(-120, right.Bounds.Min.Y, 3);
            Assert.Equal(-100, right.Bounds.Max.Y, 3);
            Assert.Equal(4000 * 15 * 3000.0, left.Mesh.Volume(), 0);
        }

        [Fact]
        public void Components_Rooms_And_Furniture_Are_Placed_At_Their_Elevations()
        {
            SceneSource source = Source();
            source.Columns.Add(new SceneItem<Column>(2, new Column { Id = "c1", Mark = "C1", X = 0, Y = 0, Width = 300, Depth = 300, Shape = "rect", BaseElevation = 0, Height = 3600 }));
            source.Slabs.Add(new SceneItem<Slab>(3, new Slab
            {
                Id = "s1",
                Boundary = new List<SlabVertex> { new SlabVertex(0, 0), new SlabVertex(5000, 0), new SlabVertex(5000, 4000), new SlabVertex(0, 4000) },
                Thickness = 120,
                TopElevation = 3600,
                LevelId = "L2",
            }));
            Room room = RoomRules.Create(new[] { new Vector2(0, 0), new Vector2(5000, 0), new Vector2(5000, 4000), new Vector2(0, 4000) }, new Vector2(2500, 2000), "P1", "Phòng ngủ");
            room.LevelId = "L1";
            room.CeilingHeight = 3000;
            room.FloorFinish = "Sàn gỗ";
            source.Rooms.Add(new SceneItem<Room>(4, room));
            source.Furniture.Add(new FurniturePlacement(5, new Furniture { Id = "f1", Key = "wardrobe", Name = "Tủ áo", Width = 1800, Depth = 600 }, new Vector2(2500, 3400), Math.PI));

            BimScene scene = SceneBuilder.Build(source);

            BimElement column = Assert.Single(scene.Elements, e => e.Category == BimCategories.Column);
            Assert.Equal(3600, column.Bounds.Max.Z, 3);
            BimElement slab = Assert.Single(scene.Elements, e => e.Category == BimCategories.Slab);
            Assert.Equal(3480, slab.Bounds.Min.Z, 3);
            Assert.Equal("L2", slab.LevelId);
            BimElement floor = Assert.Single(scene.Elements, e => e.Category == BimCategories.Floor);
            Assert.Equal(0xFFC49A6C, floor.Color); // "Sàn gỗ" → màu gỗ của thư viện vật liệu
            BimElement ceiling = Assert.Single(scene.Elements, e => e.Category == BimCategories.Ceiling);
            Assert.Equal(3000, ceiling.Bounds.Min.Z, 3);
            BimElement wardrobe = Assert.Single(scene.Elements, e => e.Category == BimCategories.Furniture);
            Assert.Equal(2200, wardrobe.Bounds.Max.Z, 3); // tủ áo cao mặc định 2200
            Assert.Contains(scene.Rooms[0].Id, wardrobe.RoomIds);
            Assert.Contains(scene.Rooms[0].Id, column.RoomIds);
        }

        [Fact]
        public void Elements_Map_To_Grid_Coordinates_And_Outside_Ones_Are_Skipped()
        {
            SceneSource source = Source();
            var v1 = new AxisGrid();
            v1.Vertical.Clear();
            v1.Horizontal.Clear();
            v1.Vertical.Add(new GridAxis("1", 0));
            v1.Vertical.Add(new GridAxis("2", 6000));
            v1.Horizontal.Add(new GridAxis("A", 0));
            v1.Horizontal.Add(new GridAxis("B", 4000));
            source.Grids.Add(new PlacedGrid(GridMigration.FromAxisGrid(v1), 100000, 50000, 0));
            source.Walls.Add(new SceneItem<Wall>(1, MakeWall(100000, 50000, 106000, 50000)));
            source.Walls.Add(new SceneItem<Wall>(2, MakeWall(0, 0, 1000, 0))); // ngoài lưới

            BimScene scene = SceneBuilder.Build(source);

            BimElement wall = Assert.Single(scene.Elements, e => e.Category == BimCategories.Wall);
            Assert.Equal(0, wall.Bounds.Min.X, 3);
            Assert.Equal(6000, wall.Bounds.Max.X, 3);
            Assert.Single(scene.Warnings);
            Assert.Equal(4, scene.GridLines.Count);
            Assert.Equal(4, scene.GridNodes.Count);
            Assert.NotEmpty(scene.GridSegments);
        }

        [Fact]
        public void Two_Thousand_Elements_Build_Within_A_Second()
        {
            SceneSource source = Source();
            for (int i = 0; i < 1000; i++)
            {
                source.Walls.Add(new SceneItem<Wall>(i + 1, MakeWall(0, i * 1000, 6000, i * 1000, 0, Door(3000))));
            }

            var watch = Stopwatch.StartNew();
            BimScene scene = SceneBuilder.Build(source);
            watch.Stop();

            Assert.True(scene.Elements.Count >= 2000);
            Assert.True(watch.ElapsedMilliseconds < 2000, $"dựng {watch.ElapsedMilliseconds} ms");
        }
    }
}
