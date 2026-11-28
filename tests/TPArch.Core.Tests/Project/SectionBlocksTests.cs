using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>B5 (ADR-0022): mặt cắt phòng thành block nhóm — nét đo được, gốc block, đọc ngược sửa tay, băm nội dung.</summary>
    public class SectionBlocksTests
    {
        /// <summary>Phòng 4000 × 3000 lòng, tường 200; cửa D1 900 tường dưới (tâm x = 1000), cửa sổ S1 1200 tường trên (tâm x = 2100, bậu 900, cao 1400).</summary>
        private static RoomDeployInput Box()
        {
            var room = new Room { Id = "r1", Number = "P1", Name = "Phòng ngủ", CeilingHeight = 2800, FloorFinishThickness = 50 };
            room.Boundary = new List<RoomVertex> { new RoomVertex(0, 0), new RoomVertex(4000, 0), new RoomVertex(4000, 3000), new RoomVertex(0, 3000) };
            Wall Make(double x0, double y0, double x1, double y1)
            {
                Wall wall = Wall.CreateNew();
                wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
                wall.Thickness = 200;
                wall.Justification = WallJustification.Center;
                wall.Height = 3300;
                return wall;
            }

            WallOpening Opening(string name, double station, double width, double sill, double height)
            {
                WallOpening opening = WallOpening.CreateNew();
                opening.Name = name;
                opening.Station = station;
                opening.Width = width;
                opening.SillHeight = sill;
                opening.Height = height;
                return opening;
            }

            Wall bottom = Make(-100, -100, 4100, -100);
            bottom.Openings.Add(Opening("D1", 1100, 900, 0, 2200));
            Wall top = Make(-100, 3100, 4100, 3100);
            top.Openings.Add(Opening("S1", 2200, 1200, 900, 1400));
            var walls = new List<Wall> { bottom, Make(4100, -100, 4100, 3100), top, Make(-100, 3100, -100, -100) };
            return new RoomDeployInput
            {
                Room = room,
                Walls = walls,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3300,
                WallMargin = 200,
            };
        }

        /// <summary>Mặt cắt nhìn ra cạnh có cửa sổ S1 (cạnh trên, y = 3000).</summary>
        private static RoomViewDrawing WindowSection(RoomDeployInput input)
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(input, new RoomDeploy());
            return drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind)
                .Single(v => v.Polylines.Any(p => p.MeasureKey.StartsWith(SectionMeasures.Opening(input.Openings.Single(o => o.Code == "S1").OpeningId), StringComparison.Ordinal)));
        }

        private static List<SectionReading> Readings(RoomViewDrawing view, Func<string, double, double>? edit = null) =>
            view.Lines.Where(l => l.Measure.Length > 0).Select(l =>
            {
                Assert.True(SectionMeasures.TryParse(l.Measure, out string target, out double value));
                return (Target: target, Value: value);
            })
            .Concat(view.Polylines.Where(p => p.MeasureKey.Length > 0)
                .SelectMany(p => SectionMeasures.PolylineReadings(p.MeasureKey, p.Points, p.Closed).Select(r => (r.Target, Value: r.Expected))))
            .Select(x => new SectionReading(x.Target, x.Value, edit?.Invoke(x.Target, x.Value) ?? x.Value)).ToList();

        [Fact]
        public void Measure_Format_Parse_And_Split_Round_Trip()
        {
            string measure = SectionMeasures.Format(SectionMeasures.Opening("abc-1") + ":" + SectionMeasures.Left, 1234.5678);

            Assert.True(SectionMeasures.TryParse(measure, out string target, out double value));
            Assert.Equal("opening:abc-1:left", target);
            Assert.Equal(1234.568, value, 3);
            Assert.Equal(("opening", "abc-1", "left"), SectionMeasures.Split(target));
            Assert.Equal(("floor", "2", "top"), SectionMeasures.Split("floor:2:top"));
            Assert.Equal(("ceiling", string.Empty, string.Empty), SectionMeasures.Split(SectionMeasures.Ceiling));
            Assert.False(SectionMeasures.IsHorizontal(target));
            Assert.True(SectionMeasures.IsHorizontal("floor:2:top"));
            Assert.False(SectionMeasures.TryParse("khong-co-gia-tri", out _, out _));
        }

        [Fact]
        public void Section_Tags_Ceiling_Floor_Layers_And_Opening_Edges()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);
            string window = SectionMeasures.Opening(input.Openings.Single(o => o.Code == "S1").OpeningId);
            List<string> targets = Readings(view).Select(r => r.Target).ToList();

            Assert.Contains(SectionMeasures.Ceiling, targets);
            Assert.Contains("floor:0:top", targets);
            Assert.Contains("floor:0:bottom", targets);
            Assert.Contains(window + ":left", targets);
            Assert.Contains(window + ":right", targets);
            Assert.Contains(window + ":top", targets);
            Assert.Contains(window + ":bottom", targets);
            Assert.Equal(2800, Readings(view).Single(r => r.Target == SectionMeasures.Ceiling).Expected, 3);
            Assert.Equal(900, Readings(view).Single(r => r.Target == window + ":bottom").Expected, 3); // Y = bậu (cos sàn hoàn thiện = 0)
            Assert.NotNull(view.Mapping);
        }

        [Fact]
        public void Polyline_Readings_Follow_Each_Edge_And_Skip_Redrawn_Shapes()
        {
            // Ô cửa = polyline kín (28/11): grip đỉnh phải-trên (1000, 900) → (1100, 950): cạnh phải đọc X = 1100, cạnh trên đọc Y = 950; cạnh không đo (rỗng) bỏ qua.
            string key = string.Join("|", SectionMeasures.Format("opening:o1:bottom", 0), SectionMeasures.Format("opening:o1:right", 1000),
                SectionMeasures.Format("opening:o1:top", 900), string.Empty);
            var moved = new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1100, 950), new Vector2(0, 900) };

            List<SectionReading> readings = SectionMeasures.PolylineReadings(key, moved, true);

            Assert.Equal(3, readings.Count);
            Assert.Equal(0, readings.Single(r => r.Target == "opening:o1:bottom").Actual, 6);
            Assert.Equal(1100, readings.Single(r => r.Target == "opening:o1:right").Actual, 6);
            Assert.Equal(950, readings.Single(r => r.Target == "opening:o1:top").Actual, 6);
            Assert.Empty(SectionMeasures.PolylineReadings(key, moved.Take(3).ToList(), true)); // đối tác vẽ lại hình (ít đỉnh hơn) → không đoán
            Assert.Empty(SectionMeasures.PolylineReadings(string.Empty, moved, true));
        }

        [Fact]
        public void Opening_Top_Clipped_By_Ceiling_Is_Not_Measured()
        {
            RoomDeployInput input = Box();
            input.Room.CeilingHeight = 2000; // cửa sổ lên tới 2300 > trần
            RoomViewDrawing view = WindowSection(input);
            string window = SectionMeasures.Opening(input.Openings.Single(o => o.Code == "S1").OpeningId);

            Assert.DoesNotContain(Readings(view), r => r.Target == window + ":top");
            Assert.Contains(Readings(view), r => r.Target == window + ":bottom");
        }

        [Fact]
        public void Block_Origin_Is_First_Axis_At_Floor_Or_Room_Edge()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing noGrid = WindowSection(input);
            Assert.Equal(0, noGrid.BlockOrigin.Y, 6);
            Assert.True(noGrid.BlockOrigin.X > 0);

            input.Grid = TPArch.Core.Tests.Grids.GridTestData.Rectangle(); // trục 1 x = 0, trục 2 x = 3600
            RoomViewDrawing withGrid = WindowSection(input);
            List<double> axisXs = withGrid.Lines.Where(l => l.Kind == DeployStroke.Axis && Math.Abs(l.Line.Start.X - l.Line.End.X) < 1e-6).Select(l => l.Line.Start.X).ToList(); // trục đứng
            Assert.NotEmpty(axisXs);
            Assert.Equal(axisXs.Min(), withGrid.BlockOrigin.X, 6);
            Assert.Equal(0, withGrid.BlockOrigin.Y, 6);
        }

        [Fact]
        public void Unedited_Section_Reads_Back_No_Changes()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);

            SectionEdits edits = SectionReadBack.Read(Readings(view), input.Room, input.Openings, view.Mapping!);

            Assert.True(edits.IsEmpty);
            Assert.Empty(edits.Openings);
            Assert.False(edits.HasRoomChanges);
        }

        [Fact]
        public void Moved_Ceiling_Line_Changes_Ceiling_Height()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);

            SectionEdits edits = SectionReadBack.Read(Readings(view, (t, v) => t == SectionMeasures.Ceiling ? v - 100 : v), input.Room, input.Openings, view.Mapping!);

            Assert.Equal(2700, edits.CeilingHeight);
            Assert.Contains("Cao trần 2800 → 2700", edits.Changes);
            Room room = input.Room.Clone();
            Assert.True(edits.ApplyTo(room));
            Assert.Equal(2700, room.CeilingHeight);
        }

        [Fact]
        public void Moving_Only_Ceiling_Underside_Lowers_Ceiling_And_Keeps_Layer_Thickness()
        {
            RoomDeployInput input = Box();
            input.Room.CeilingThickness = 9; // một lớp trần 9 → không còn đường trần riêng, đáy lớp 1 = cao trần
            RoomViewDrawing view = WindowSection(input);
            string bottom = SectionMeasures.CeilingLayer(0) + ":" + SectionMeasures.Bottom;
            Assert.Contains(Readings(view), r => r.Target == bottom);

            SectionEdits edits = SectionReadBack.Read(Readings(view, (t, v) => t == bottom ? v - 100 : v), input.Room, input.Openings, view.Mapping!);

            Assert.Equal(2700, edits.CeilingHeight);
            Assert.Empty(edits.CeilingLayers); // lỗi thử AutoCAD 16/11: trước đây báo "lớp trần 1: 9 → 109"
        }

        [Fact]
        public void Moving_Ceiling_Layer_Top_Changes_Its_Thickness()
        {
            RoomDeployInput input = Box();
            input.Room.CeilingThickness = 9;
            RoomViewDrawing view = WindowSection(input);
            string top = SectionMeasures.CeilingLayer(0) + ":" + SectionMeasures.Top;

            SectionEdits edits = SectionReadBack.Read(Readings(view, (t, v) => t == top ? v + 21 : v), input.Room, input.Openings, view.Mapping!);

            Assert.Null(edits.CeilingHeight);
            Assert.Equal(30, edits.CeilingLayers[0]);
            Room room = input.Room.Clone();
            edits.ApplyTo(room);
            Assert.Equal(30, room.CeilingThickness);
        }

        [Fact]
        public void Moved_Floor_Layer_Bottom_Changes_Its_Thickness()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);

            SectionEdits edits = SectionReadBack.Read(Readings(view, (t, v) => t == "floor:0:bottom" ? v - 20 : v), input.Room, input.Openings, view.Mapping!);

            Assert.Equal(70, edits.FloorLayers[0]);
            Room room = input.Room.Clone();
            edits.ApplyTo(room);
            Assert.Equal(70, room.FloorFinishThickness); // phòng không có danh sách lớp → dày hoàn thiện
        }

        [Fact]
        public void Moved_Window_Edges_Change_Width_Position_Sill_And_Height()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);
            RoomOpening window = input.Openings.Single(o => o.Code == "S1");
            string id = SectionMeasures.Opening(window.OpeningId);

            // Mép phải +100 (rộng 1300, tâm dời 50); đáy −100 (bậu 800, cao 1500).
            SectionEdits edits = SectionReadBack.Read(Readings(view, (t, v) => t == id + ":right" ? v + 100 : t == id + ":bottom" ? v - 100 : v),
                input.Room, input.Openings, view.Mapping!);

            SectionOpeningEdit edit = Assert.Single(edits.Openings);
            Assert.Equal(window.WallId, edit.WallId);
            Assert.Equal(1300, edit.Width);
            Assert.Equal(800, edit.Sill);
            Assert.Equal(1500, edit.Height);
            Assert.NotNull(edit.Center);
            Assert.Equal(50, edit.Center!.Value.DistanceTo(window.Center), 1);
            Assert.Equal(window.Center.Y, edit.Center.Value.Y, 3); // dời dọc tường, vẫn nằm trên tường (đường cắt ở giữa phòng)
        }

        [Fact]
        public void Duplicated_Measured_Lines_Do_Not_Throw()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);
            List<SectionReading> readings = Readings(view, (t, v) => t == "floor:0:bottom" ? v - 20 : v);
            readings.AddRange(Readings(view)); // COPY / OFFSET trong REFEDIT: nét chép mang cùng thẻ

            SectionEdits edits = SectionReadBack.Read(readings, input.Room, input.Openings, view.Mapping!);

            Assert.Equal(70, edits.FloorLayers[0]); // nét đầu (đã dời) được lấy
        }

        [Fact]
        public void Deleted_Opening_Is_Ignored()
        {
            RoomDeployInput input = Box();
            RoomViewDrawing view = WindowSection(input);
            string id = SectionMeasures.Opening(input.Openings.Single(o => o.Code == "S1").OpeningId);

            SectionEdits edits = SectionReadBack.Read(Readings(view, (t, v) => t == id + ":right" ? v + 100 : v), input.Room, new List<RoomOpening>(), view.Mapping!);

            Assert.True(edits.IsEmpty);
        }

        [Fact]
        public void Generated_Hash_Changes_With_Model_And_Ignores_Annotations()
        {
            RoomDeployInput input = Box();
            string first = SectionBlockRules.GeneratedHash(WindowSection(input));
            Assert.Equal(first, SectionBlockRules.GeneratedHash(WindowSection(input)));

            RoomViewDrawing view = WindowSection(input);
            view.Dims.Clear();
            view.Symbols.Clear();
            view.Texts.Clear();
            Assert.Equal(first, SectionBlockRules.GeneratedHash(view));

            input.Room.CeilingHeight = 2900;
            Assert.NotEqual(first, SectionBlockRules.GeneratedHash(WindowSection(input)));
        }

        [Fact]
        public void Content_Hash_Ignores_Order_But_Not_Content()
        {
            Assert.Equal(SectionBlockRules.ContentHash(new[] { "a", "b" }), SectionBlockRules.ContentHash(new[] { "b", "a" }));
            Assert.NotEqual(SectionBlockRules.ContentHash(new[] { "a", "b" }), SectionBlockRules.ContentHash(new[] { "a", "b", "c" }));
        }

        [Fact]
        public void In_Block_Excludes_Axis_Frame_And_Preview()
        {
            Assert.False(SectionBlockRules.InBlock(new DeployLine(new Segment2(Vector2.Zero, new Vector2(1, 0)), DeployStroke.Axis)));
            Assert.False(SectionBlockRules.InBlock(new DeployLine(new Segment2(Vector2.Zero, new Vector2(1, 0)), DeployStroke.Cut, previewOnly: true)));
            Assert.True(SectionBlockRules.InBlock(new DeployLine(new Segment2(Vector2.Zero, new Vector2(1, 0)), DeployStroke.Hidden)));
            Assert.False(SectionBlockRules.InBlock(new DeployPolyline { Kind = DeployStroke.Frame }));
            Assert.False(SectionBlockRules.InBlock(new DeployHatch { PreviewOnly = true }));
        }

        [Fact]
        public void Group_Block_Data_Keeps_Section_Fields_And_Old_Data_Defaults()
        {
            var data = new GroupBlockData
            {
                Group = GroupBlockGroups.Walls,
                ViewKind = SectionBlockRules.Kind,
                DeployId = "d1",
                ViewKey = "A",
                ContentHash = "C",
                ModelHash = "M",
                Mapping = new SectionMapping(new Vector2(1, 2), new Vector2(0, 1), 10, 5000, 300),
            };

            GroupBlockData back = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(data));

            Assert.True(back.IsSection);
            Assert.Equal("d1", back.DeployId);
            Assert.Equal("A", back.ViewKey);
            Assert.Equal("M", back.ModelHash);
            Assert.Equal(300, back.Mapping!.Floor);
            Assert.Equal(new Vector2(1, 2) + (new Vector2(0, 1) * (10 + 5000 - 100)), back.Mapping.ToModel(100));

            GroupBlockData plan = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(new GroupBlockData { Group = GroupBlockGroups.Walls }));
            Assert.False(plan.IsSection);
            Assert.Equal(string.Empty, plan.ViewKind);
            Assert.Null(plan.Mapping);
        }
    }
}
