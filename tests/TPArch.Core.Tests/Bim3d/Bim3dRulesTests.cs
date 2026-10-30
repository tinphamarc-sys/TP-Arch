using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Bim3d;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Bim3d
{
    /// <summary>Lọc, kéo dời, vật liệu, mặt cắt có vật liệu, khai triển, bảng hoàn thiện (chặng M3 → M9).</summary>
    public class Bim3dRulesTests
    {
        private static BimElement Element(string category, string level = "L1", long handle = 1) => new BimElement
        {
            Handle = handle,
            Category = category,
            LevelId = level,
            TypeCode = "T220",
        };

        [Fact]
        public void Filter_Hides_Categories_Levels_Types_And_Isolates()
        {
            SceneFilter filter = SceneFilter.Default();
            Assert.False(filter.IsVisible(Element(BimCategories.Ceiling)));
            Assert.True(filter.IsVisible(Element(BimCategories.Wall)));

            filter.Levels.Add("L2");
            Assert.False(filter.IsVisible(Element(BimCategories.Wall)));
            filter.Levels.Clear();

            filter.HiddenTypes.Add(SceneFilter.TypeKey(Element(BimCategories.Wall)));
            Assert.False(filter.IsVisible(Element(BimCategories.Wall)));
            filter.HiddenTypes.Clear();

            BimElement inRoom = Element(BimCategories.Furniture);
            inRoom.RoomIds.Add("r1");
            filter.RoomId = "r1";
            Assert.True(filter.IsVisible(inRoom));
            Assert.False(filter.IsVisible(Element(BimCategories.Wall)));
            filter.RoomId = string.Empty;

            filter.Isolated.Add(5);
            Assert.True(filter.IsVisible(Element(BimCategories.Ceiling, handle: 5)));
            Assert.False(filter.IsVisible(Element(BimCategories.Wall)));

            SceneFilter copy = filter.Clone();
            Assert.Equal(new long[] { 5 }, copy.Isolated);
        }

        [Fact]
        public void Views_Round_Trip_Through_Envelope()
        {
            var set = new Bim3dViewSet();
            set.Views.Add(new Bim3dView { Name = "Tầng 1", Box = new SectionBox { Enabled = true, MaxZ = 3600 } });
            Bim3dViewSet back = Bim3dViewStorage.Serializer.Unwrap(Bim3dViewStorage.Serializer.Wrap(set));

            Assert.Equal("Tầng 1", back.Views.Single().Name);
            Assert.True(back.Views[0].Box.Enabled);
            Assert.Contains(BimCategories.Ceiling, back.Views[0].Filter.HiddenCategories);
        }

        [Fact]
        public void Drag_Snaps_To_Node_Then_Axis_Then_Rounds()
        {
            var nodes = new[] { new Vector2(0, 0), new Vector2(6000, 0) };
            var axes = new[] { new Segment2(new Vector2(0, -5000), new Vector2(0, 5000)) };

            SnapResult node = DragRules.Snap(new Vector2(5900, 80), nodes, axes, 200);
            Assert.Equal(new Vector2(6000, 0), node.Point);
            Assert.True(node.Snapped);

            SnapResult axis = DragRules.Snap(new Vector2(120, 2500), nodes, axes, 200);
            Assert.Equal(0, axis.Point.X, 6);
            Assert.Equal(2500, axis.Point.Y, 6);

            SnapResult free = DragRules.Snap(new Vector2(3333, 2224), nodes, axes, 200);
            Assert.False(free.Snapped);
            Assert.Equal(new Vector2(3330, 2220), free.Point);
        }

        [Fact]
        public void Drag_Becomes_World_Move_Or_Height_Edit()
        {
            var element = new BimElement
            {
                Handle = 9,
                Kind = BimKinds3d.Column,
                CanMove = true,
                Frame = new BimFrame(1000, 0, Math.PI / 2),
                HeightKey = BimEditKeys.Height,
                HeightValue = 3000,
                HeightBase = 3600,
            };

            BimEdit move = DragRules.FromDrag(element, new Vector2(500, 0), DragRules.HandleZ(element))!;
            Assert.Equal(0, move.MoveX, 6); // trục X lưới xoay 90° → Y thật
            Assert.Equal(500, move.MoveY, 6);

            BimEdit height = DragRules.FromDrag(element, Vector2.Zero, 3600 + 3300)!;
            Assert.Equal(BimEditKeys.Height, height.Key);
            Assert.Equal("3300", height.Value);
            Assert.Null(DragRules.FromDrag(element, Vector2.Zero, DragRules.HandleZ(element)));

            element.SlideDirection = new Vector2(1, 0);
            BimEdit slide = DragRules.FromDrag(element, new Vector2(300, 400), 0)!;
            Assert.Equal(0, slide.MoveX, 6);
            Assert.Equal(300, slide.MoveY, 6);

            (double z, string label) = DragRules.SnapElevation(3590, new[] { new BimLevel("L2", "Tầng 2", 3600) }, 100);
            Assert.Equal(3600, z);
            Assert.Contains("Tầng 2", label);
        }

        [Fact]
        public void Finish_Text_Finds_Material_By_Name_Size_Or_Keyword()
        {
            List<MaterialDefinition> materials = MaterialLibrary.DefaultFinishes();

            Assert.Equal("gach-600", MaterialLibrary.ForFinish(materials, "Gạch 600x600")!.Id);
            Assert.Equal("san-go", MaterialLibrary.ForFinish(materials, "sàn gỗ")!.Id);
            Assert.Equal("tran-thach-cao", MaterialLibrary.ForFinish(materials, "Trần thạch cao khung chìm")!.Id);
            Assert.Null(MaterialLibrary.ForFinish(materials, "abc"));
            Assert.Equal(0xFF102030u, MaterialLibrary.ParseColor("#102030", 0));
            Assert.Equal(7u, MaterialLibrary.ParseColor("xyz", 7));

            SurfacePattern grid = MaterialLibrary.Surface(MaterialLibrary.Find(materials, "op-gach"))!;
            Assert.Equal(SurfacePattern.GridKind, grid.Kind);
            Assert.Equal(300, grid.SizeX);
            Assert.Equal(600, grid.SizeY);
            Assert.Equal(SurfacePattern.LinesKind, MaterialLibrary.Surface(MaterialLibrary.Find(materials, "san-go"))!.Kind);
            Assert.Equal(400, MaterialLibrary.Surface(null, "Ốp gạch 400x800")!.SizeX);
            Assert.Equal(materials.Count, MaterialLibrary.Finishes(new ProjectSettings()).Count);
        }

        [Fact]
        public void Section_Solids_Carry_Materials_Finishes_And_Door_Panels()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(4000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            wall.MaterialId = "brick-fired";
            wall.Finishes.Left = new WallFinish { Type = FinishType.Inner, Thickness = 15, FullHeight = true };
            WallOpening door = WallOpening.CreateNew();
            door.Station = 2000;
            door.Width = 900;
            door.Height = 2200;
            wall.Openings.Add(door);

            Assert.All(SectionSolids.FromWall(wall), s => Assert.Equal("brick-fired", s.Material));
            SectionSolid finish = Assert.Single(SectionSolids.FromWallFinishes(wall));
            Assert.Equal(SolidKinds.Finish, finish.Kind);
            SectionSolid panel = Assert.Single(SectionSolids.FromOpenings(wall));
            Assert.Equal(SolidKinds.Door, panel.Kind);
            Assert.Equal(2200, panel.Top - panel.Bottom, 6);

            // Mặt cắt ngang qua tường: ô cắt mang vật liệu tường.
            List<SectionSolid> solids = SectionSolids.FromWall(wall).Concat(SectionSolids.FromWallFinishes(wall)).ToList();
            SectionDrawing drawing = SectionCutter.Build(new Vector2(500, -1000), new Vector2(500, 1000), true, solids);
            Assert.Contains(drawing.Cuts, c => c.Material == "brick-fired");
            Assert.Contains(drawing.Cuts, c => c.Kind == SolidKinds.Finish);

            // Giới hạn độ sâu: tường cách 5 m không vào.
            SectionDrawing near = SectionCutter.Build(new Vector2(0, -5000), new Vector2(4000, -5000), true, solids, false, 1000);
            Assert.Empty(near.Beyond);
            SectionDrawing far = SectionCutter.Build(new Vector2(0, -5000), new Vector2(4000, -5000), true, solids, false, 10000);
            Assert.NotEmpty(far.Faces);
        }

        private static (Room Room, List<SectionSolid> Solids) Bedroom()
        {
            Room room = RoomRules.Create(new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) }, new Vector2(2000, 1500), "P1", "Phòng ngủ");
            room.CeilingHeight = 2800;
            room.WallFinish = "Ốp gạch cao 2,7 m";
            room.FloorFinish = "Sàn gỗ";
            room.CeilingFinish = "Trần thạch cao";
            Wall south = Wall.CreateNew();
            south.Path = new List<WallVertex> { new WallVertex(0, -100), new WallVertex(4000, -100) };
            south.Thickness = 200;
            south.Justification = WallJustification.Center;
            south.Height = 3300;
            south.Finishes.Left = new WallFinish { Type = FinishType.Inner, Thickness = 15, FullHeight = true };
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Height = 2200;
            south.Openings.Add(door);
            var solids = SectionSolids.FromWall(south).Concat(SectionSolids.FromWallFinishes(south)).Concat(SectionSolids.FromOpenings(south)).ToList();
            solids.Add(SectionSolids.FromFurniture(new Furniture { Name = "Tủ áo", Key = "wardrobe", Width = 1800, Depth = 600 }, new Vector2(3000, 0), 0, 0));
            return (room, solids);
        }

        [Fact]
        public void Interior_Elevation_Shows_Wall_Finish_Door_And_Furniture()
        {
            (Room room, List<SectionSolid> solids) = Bedroom();
            List<(int Edge, Vector2 A, Vector2 B)> faces = InteriorElevationRules.Faces(room);
            Assert.Equal(4, faces.Count);
            (int edge, _, _) = faces.First(f => Math.Abs(f.A.Y) < 1 && Math.Abs(f.B.Y) < 1); // cạnh phía nam

            InteriorLayout layout = InteriorElevationRules.Build(room, edge, "A", solids, MaterialLibrary.DefaultFinishes());

            Assert.Equal(4000, layout.Width, 3);
            Assert.Equal(2800, layout.Height, 3);
            Assert.Single(layout.Openings);
            Assert.Single(layout.Furniture);
            InteriorSurface surface = Assert.Single(layout.Surfaces);
            Assert.Equal(SurfacePattern.GridKind, surface.Pattern!.Kind);
            Assert.NotEmpty(InteriorElevationRules.PatternLines(surface));
            Assert.All(layout.Lines, l => Assert.True(l.Start.Y >= -0.01 && l.End.Y <= 2800.01));
            Assert.Contains(layout.Notes, n => n.StartsWith("TƯỜNG", StringComparison.Ordinal));
            Assert.Contains("MẶT A", layout.Title);
            Assert.Equal(2, InteriorElevationRules.SwingLines(layout.Openings[0]).Count);
            Assert.Equal("AA", InteriorElevationRules.FaceName(26));
        }

        [Fact]
        public void Finish_Schedule_Groups_Areas_By_Finish()
        {
            Room a = RoomRules.Create(new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) }, new Vector2(1, 1), "P1", "Ngủ");
            Room b = RoomRules.Create(new[] { new Vector2(0, 0), new Vector2(2000, 0), new Vector2(2000, 2000), new Vector2(0, 2000) }, new Vector2(1, 1), "P2", "WC");
            a.FloorFinish = b.FloorFinish = "Gạch 600×600";
            a.CeilingFinish = "Trần thạch cao";
            b.CeilingFinish = "Không trần";
            a.CeilingHeight = b.CeilingHeight = 3000;
            a.WallFinish = "Sơn nước";

            List<FinishScheduleRow> rows = FinishScheduleRules.Rows(new[] { a, b });

            FinishScheduleRow floor = Assert.Single(rows, r => r.Part == FinishScheduleRules.Floor);
            Assert.Equal(16, floor.Area, 6);
            Assert.Equal(new[] { "P1", "P2" }, floor.Rooms);
            Assert.Single(rows, r => r.Part == FinishScheduleRules.Ceiling);
            Assert.Equal(42, Assert.Single(rows, r => r.Part == FinishScheduleRules.Wall).Area, 6);

            var schedule = new RoomSchedule { Kind = RoomSchedule.FinishKind };
            Assert.StartsWith("BẢNG HOÀN THIỆN", RoomScheduleRules.Table(new[] { a, b }, schedule).Title);
        }

        [Fact]
        public void Furniture_V1_Migrates_With_Default_Height()
        {
            var envelope = new DataEnvelope(FurnitureStorage.DataType, 1, JsonCodec.Serialize(new Furniture { Key = "fridge", Width = 700, Depth = 700 }));

            Furniture furniture = FurnitureStorage.Serializer.Unwrap(envelope);

            Assert.Equal(0, furniture.Height);
            Assert.Equal(1800, furniture.EffectiveHeight);
            Assert.Equal(2, FurnitureStorage.Serializer.Wrap(furniture).SchemaVersion);
        }
    }
}
