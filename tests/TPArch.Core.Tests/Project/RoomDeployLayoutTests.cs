using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Bộ triển khai phòng TK2 (02/11): mặt bằng phòng, 4 mặt đứng nội thất từ mô hình chung, xếp hình, chọn lại cạnh khi biên đổi.</summary>
    public class RoomDeployLayoutTests
    {
        private static Room MakeRoom(params double[] xy)
        {
            var room = new Room { Id = "r1", Number = "P1", Name = "Phòng ngủ", CeilingHeight = 2800, FloorFinishThickness = 50 };
            room.Boundary = new List<RoomVertex>();
            for (int i = 0; i < xy.Length; i += 2)
            {
                room.Boundary.Add(new RoomVertex(xy[i], xy[i + 1]));
            }

            return room;
        }

        private static Wall MakeWall(double x0, double y0, double x1, double y1, double thickness = 200)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = 0;
            wall.Height = 3300;
            return wall;
        }

        private static WallOpening Opening(string name, double station, double width, double sill, double height)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Name = name;
            opening.Station = station;
            opening.Width = width;
            opening.SillHeight = sill;
            opening.Height = height;
            return opening;
        }

        /// <summary>Phòng 4000 × 3000 (lòng), tường 200 bao quanh; cửa D1 900 ở tường dưới (tâm x = 900), cửa sổ S1 1200 ở tường trên (tâm x = 2000, bậu 900).</summary>
        private static (RoomDeployInput Input, List<Wall> Walls) Box(bool withBeam = false)
        {
            Room room = MakeRoom(0, 0, 4000, 0, 4000, 3000, 0, 3000);
            Wall bottom = MakeWall(-100, -100, 4100, -100);
            bottom.Openings.Add(Opening("D1", 1000, 900, 0, 2200));
            Wall top = MakeWall(-100, 3100, 4100, 3100);
            top.Openings.Add(Opening("S1", 2100, 1200, 900, 1400));
            var walls = new List<Wall> { bottom, MakeWall(4100, -100, 4100, 3100), top, MakeWall(-100, 3100, -100, -100) };
            var input = new RoomDeployInput
            {
                Room = room,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3300,
                WallMargin = 200,
            };
            if (withBeam)
            {
                var beam = new List<Vector2> { new Vector2(-100, 1400), new Vector2(4100, 1400), new Vector2(4100, 1600), new Vector2(-100, 1600) };
                input.Solids.Add(new SectionSolid(SolidKinds.Beam, beam, 2900, 3300));
            }

            return (input, walls);
        }

        private static RoomViewDrawing View(RoomDeployDrawing drawing, string key) => drawing.Views.Single(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == key);

        [Fact]
        public void Rectangle_Room_Gets_Plan_And_Four_Elevations()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box().Input, new RoomDeploy(), 125);

            Assert.Equal(5, drawing.Views.Count);
            Assert.Equal(RoomViewDrawing.PlanKind, drawing.Views[0].Kind);
            Assert.Equal(new[] { "A", "B", "C", "D" }, drawing.Views.Skip(1).Select(v => v.Key));
            Assert.Equal("MẶT BẰNG P1 PHÒNG NGỦ", drawing.Views[0].Title);
            Assert.Equal("MẶT ĐỨNG A", View(drawing, "A").TitleLayout!.Title);
            Assert.Empty(drawing.Warnings);
        }

        [Fact]
        public void Elevation_Cuts_Side_Walls_And_Draws_Floor_And_Ceiling()
        {
            RoomViewDrawing a = View(RoomDeployRules.Build(Box().Input, new RoomDeploy(), 125), "A");

            // Hai tường hai bên bị cắt (tô đặc), đứng từ sàn tới đỉnh tường (3300 − cos sàn 0).
            Assert.True(a.Fills.Count >= 2);
            Assert.Contains(a.Fills, f => Math.Abs(f.Max(p => p.Y) - 3300) < 1 && Math.Abs(f.Min(p => p.Y)) < 1);
            Assert.Contains(a.Lines, l => l.Kind == DeployStroke.Cut && Math.Abs(l.Line.Start.Y) < 1e-6 && Math.Abs(l.Line.End.Y) < 1e-6 && Math.Abs(l.Line.Length - 4000) < 1);
            Assert.Contains(a.Lines, l => Math.Abs(l.Line.Start.Y - 2800) < 1e-6 && Math.Abs(l.Line.Length - 4000) < 1);
            Assert.Contains(a.Lines, l => Math.Abs(l.Line.Start.Y + 50) < 1e-6); // mặt sàn kết cấu dưới lớp hoàn thiện 50
        }

        [Fact]
        public void Elevation_Shows_Window_Code_Dims_And_Levels()
        {
            RoomViewDrawing a = View(RoomDeployRules.Build(Box().Input, new RoomDeploy(), 125), "A");

            Assert.Contains(a.Texts, t => t.Text == "S1");
            List<string> dims = a.Dims.Select(d => d.Text).ToList();
            Assert.Equal(2, a.Dims.Count(d => !d.Vertical && d.Text == "1400"));
            Assert.Contains(a.Dims, d => d.Vertical && d.Text == "1400"); // cao cửa sổ
            Assert.Contains("1200", dims);
            Assert.Contains("4000", dims);
            Assert.Contains("900", dims); // bậu
            Assert.Contains("500", dims); // đỉnh cửa sổ (2300) → trần (2800)
            Assert.Contains("2800", dims);
            Assert.Equal(new[] { "±0.000", "+2.800" }, a.Marks.Select(m => m.Cos));

            // Nhìn về phía bắc: tây (x = 0) ở bên trái → cửa sổ cách mép trái 1400.
            DimLine first = a.Dims.Where(d => !d.Vertical).OrderBy(d => Math.Min(d.A.X, d.B.X)).ThenBy(d => d.A.DistanceTo(d.B)).First();
            Assert.Equal("1400", first.Text);
        }

        [Fact]
        public void Door_Appears_Only_On_Its_Own_Elevation()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box().Input, new RoomDeploy(), 125);

            Assert.Contains(View(drawing, "C").Texts, t => t.Text == "D1");
            Assert.DoesNotContain(View(drawing, "A").Texts, t => t.Text == "D1");
            Assert.DoesNotContain(View(drawing, "B").Texts, t => t.Text == "D1" || t.Text == "S1");
        }

        [Fact]
        public void Hidden_Options_Remove_Dims_Codes_Levels_And_Titles()
        {
            var deploy = new RoomDeploy { ShowDims = false, ShowOpeningCodes = false, ShowLevels = false, ShowTitles = false };

            RoomViewDrawing a = View(RoomDeployRules.Build(Box().Input, deploy, 125), "A");

            Assert.Empty(a.Dims);
            Assert.Empty(a.Texts);
            Assert.Empty(a.Marks);
            Assert.Null(a.TitleLayout);
        }

        [Fact]
        public void Beam_Above_Ceiling_Is_Cut_In_Crossing_Elevation()
        {
            RoomViewDrawing b = View(RoomDeployRules.Build(Box(withBeam: true).Input, new RoomDeploy(), 125), "B");

            Assert.Contains(b.Fills, f => Math.Abs(f.Min(p => p.Y) - 2900) < 1 && Math.Abs(f.Max(p => p.Y) - 3300) < 1 && f.Max(p => p.X) - f.Min(p => p.X) < 201);
        }

        [Fact]
        public void Changing_Ceiling_And_Finish_Moves_Lines()
        {
            RoomDeployInput input = Box().Input;
            input.Room.CeilingHeight = 2600;
            input.Room.FloorFinishThickness = 100;
            input.Room.CeilingThickness = 15;

            RoomViewDrawing a = View(RoomDeployRules.Build(input, new RoomDeploy(), 125), "A");

            Assert.Contains(a.Lines, l => Math.Abs(l.Line.Start.Y - 2600) < 1e-6);
            Assert.Contains(a.Lines, l => l.Kind == DeployStroke.Hidden && Math.Abs(l.Line.Start.Y - 2615) < 1e-6);
            Assert.Contains(a.Lines, l => Math.Abs(l.Line.Start.Y + 100) < 1e-6);
            Assert.Contains(a.Dims, d => d.Text == "2600");
        }

        [Fact]
        public void Plan_Has_Dims_Clip_And_Elevation_Marker()
        {
            RoomViewDrawing plan = RoomDeployRules.Build(Box().Input, new RoomDeploy(), 125).Views[0];

            Assert.Contains(plan.Dims, d => d.Text == "4000");
            Assert.Contains(plan.Dims, d => d.Text == "3000");
            Assert.Single(plan.Circles);
            Assert.Equal(4, plan.Fills.Count); // 4 mũi tên A–D
            Assert.Equal(new Vector2(2000, 1500), plan.ModelOrigin);
            Assert.True(plan.Clip.Max(p => p.X) > 2000 + 200); // khung cắt nới ra ngoài mặt tường
            Assert.Equal(4, plan.Footprints.Count); // 4 tường cắt ở cao 1 m
        }

        [Fact]
        public void Around_Layout_Puts_Elevations_On_Their_Side_Without_Overlap()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box().Input, new RoomDeploy(), 125);
            RoomViewDrawing plan = drawing.Views[0];

            Assert.True(View(drawing, "A").PlacedMin.Y > plan.PlacedMax.Y);
            Assert.True(View(drawing, "B").PlacedMin.X > plan.PlacedMax.X);
            Assert.True(View(drawing, "C").PlacedMax.Y < plan.PlacedMin.Y);
            Assert.True(View(drawing, "D").PlacedMax.X < plan.PlacedMin.X);
            for (int i = 0; i < drawing.Views.Count; i++)
            {
                for (int j = i + 1; j < drawing.Views.Count; j++)
                {
                    RoomViewDrawing p = drawing.Views[i];
                    RoomViewDrawing q = drawing.Views[j];
                    bool overlap = p.PlacedMin.X < q.PlacedMax.X && q.PlacedMin.X < p.PlacedMax.X && p.PlacedMin.Y < q.PlacedMax.Y && q.PlacedMin.Y < p.PlacedMax.Y;
                    Assert.False(overlap, $"{p.Key} chồng {q.Key}");
                }
            }
        }

        [Fact]
        public void Row_Layout_Places_Views_Left_To_Right()
        {
            RoomDeployDrawing drawing = RoomDeployRules.Build(Box().Input, new RoomDeploy { Layout = RoomDeployLayouts.Row }, 125);

            for (int i = 1; i < drawing.Views.Count; i++)
            {
                Assert.True(drawing.Views[i].PlacedMin.X > drawing.Views[i - 1].PlacedMax.X);
            }
        }

        [Fact]
        public void Disabled_Elevation_Is_Skipped_And_Scenario_Plan_Added()
        {
            RoomDeployInput input = Box().Input;
            List<RoomDeployElevation> elevations = RoomDeployRules.DefaultElevations(RoomGeometry.Analyze(input.Room.Points));
            elevations[1].Enabled = false;
            var deploy = new RoomDeploy { Elevations = elevations, PlanTemplateIds = new List<string> { "t1", "gone" } };

            RoomDeployDrawing drawing = RoomDeployRules.Build(input, deploy, 125, new[] { ("t1", "Mặt bằng lát sàn") });

            Assert.DoesNotContain(drawing.Views, v => v.Key == "B");
            RoomViewDrawing scenario = drawing.Views.Single(v => v.Kind == RoomViewDrawing.ScenarioKind);
            Assert.Equal("t1", scenario.Key);
            Assert.StartsWith("MẶT BẰNG LÁT SÀN", scenario.Title);
            Assert.Contains(drawing.Warnings, w => w.Contains("kịch bản"));
            Assert.Equal(3, drawing.Views[0].Fills.Count); // ký hiệu chỉ còn 3 mũi tên
        }

        [Fact]
        public void Resolve_Keeps_Edge_Or_Repicks_By_Direction()
        {
            RoomAnalysis box = RoomGeometry.Analyze(MakeRoom(0, 0, 4000, 0, 4000, 3000, 0, 3000).Points);
            List<RoomDeployElevation> saved = RoomDeployRules.DefaultElevations(box);

            Assert.Equal(saved.Select(e => e.EdgeIndex), RoomDeployRules.ResolveElevations(box, saved).Select(e => e.EdgeIndex));
            Assert.Equal(4, RoomDeployRules.ResolveElevations(box, null).Count);

            // Biên mới thêm đỉnh → chỉ số cạnh đổi; mặt đứng A (nhìn lên) phải về đúng cạnh trên.
            RoomAnalysis moved = RoomGeometry.Analyze(MakeRoom(0, 0, 2000, -500, 4000, 0, 4000, 3000, 0, 3000).Points);
            var warnings = new List<string>();
            List<RoomDeployElevation> resolved = RoomDeployRules.ResolveElevations(moved, saved, warnings);
            RoomEdge topEdge = moved.Edges[resolved[0].EdgeIndex];
            Assert.Equal(3000, topEdge.Start.Y, 3);
            Assert.Equal(3000, topEdge.End.Y, 3);
        }

        [Fact]
        public void Resolve_Disables_When_No_Edge_Faces_Old_Direction()
        {
            RoomAnalysis triangle = RoomGeometry.Analyze(MakeRoom(0, 0, 4000, 0, 2000, 3000).Points);
            var saved = new List<RoomDeployElevation> { new RoomDeployElevation { Name = "B", EdgeIndex = 9, LookAngle = 0, Enabled = true } };
            var warnings = new List<string>();

            List<RoomDeployElevation> resolved = RoomDeployRules.ResolveElevations(triangle, saved, warnings);

            // Cạnh xiên phải có pháp tuyến ~33,7° so với hướng 0 → vẫn ≤ 45° → chọn được.
            Assert.True(resolved[0].Enabled);
            Assert.Single(warnings);

            // Nhìn thẳng lên: hai cạnh xiên lệch 56° → không cạnh nào → tắt.
            var north = new List<RoomDeployElevation> { new RoomDeployElevation { Name = "X", EdgeIndex = 9, LookAngle = Math.PI / 2, Enabled = true } };
            List<RoomDeployElevation> none = RoomDeployRules.ResolveElevations(triangle, north, warnings);
            Assert.False(none[0].Enabled);
        }

        [Fact]
        public void Openings_Found_With_Codes_And_Absolute_Heights()
        {
            (RoomDeployInput input, List<Wall> walls) = Box();
            walls[0].BaseElevation = 3300;
            walls[0].LevelId = "x";
            input.Room.LevelId = "y";

            List<RoomOpening> openings = RoomDeployRules.Openings(input.Room, walls, o => o.Name == "S1" ? "CS-01" : string.Empty);

            RoomOpening window = Assert.Single(openings); // tường dưới khác tầng → bỏ
            Assert.Equal("CS-01", window.Code);
            Assert.Equal(900, window.Bottom, 3);
            Assert.Equal(2300, window.Top, 3);
            Assert.Equal(2000, window.Center.X, 3);
            Assert.Equal(1200, window.A.DistanceTo(window.B), 3);
        }

        [Fact]
        public void Rotated_Room_Still_Gets_Four_Elevations_With_True_Lengths()
        {
            double a = 30 * Math.PI / 180;
            var corners = new[] { new Vector2(0, 0), new Vector2(5000, 0), new Vector2(5000, 3000), new Vector2(0, 3000) }
                .Select(p => new Vector2((p.X * Math.Cos(a)) - (p.Y * Math.Sin(a)), (p.X * Math.Sin(a)) + (p.Y * Math.Cos(a)))).ToList();
            Room room = MakeRoom(corners.SelectMany(p => new[] { p.X, p.Y }).ToArray());

            RoomDeployDrawing drawing = RoomDeployRules.Build(new RoomDeployInput { Room = room }, new RoomDeploy(), 125);

            Assert.Equal(5, drawing.Views.Count);
            Assert.Contains(drawing.Views[0].Dims, d => d.Text == "5000");
            Assert.Contains(View(drawing, "A").Dims, d => d.Text == "5000");
            Assert.Contains(View(drawing, "B").Dims, d => d.Text == "3000");
        }

        [Fact]
        public void Pentagon_Room_Draws_Elevations_For_Picked_Edges()
        {
            Room room = MakeRoom(0, 0, 5000, 0, 5000, 3000, 2500, 4500, 0, 3000);

            RoomDeployDrawing drawing = RoomDeployRules.Build(new RoomDeployInput { Room = room }, new RoomDeploy(), 125);

            Assert.Equal(1 + drawing.Elevations.Count(e => e.Enabled), drawing.Views.Count);
            Assert.All(drawing.Views.Where(v => v.Kind == RoomViewDrawing.ElevationKind), v => Assert.NotEmpty(v.Lines));
        }

        [Fact]
        public void Inward_Depth_Stops_At_Opposite_Wall()
        {
            List<Vector2> l = new[] { new Vector2(0, 0), new Vector2(6000, 0), new Vector2(6000, 2000), new Vector2(4000, 2000), new Vector2(4000, 4000), new Vector2(0, 4000) }.ToList();

            Assert.Equal(4000, RoomDeployRules.InwardDepth(l, new Vector2(2000, 4000), new Vector2(0, 1)), 3);
            Assert.Equal(2000, RoomDeployRules.InwardDepth(l, new Vector2(5000, 0), new Vector2(0, -1)), 3);
        }

        [Fact]
        public void Clip_Segment_Keeps_Inside_Part()
        {
            Segment2? clipped = RoomDeployRules.ClipSegment(new Segment2(new Vector2(-100, 50), new Vector2(200, 50)), 0, 100, 0, 100);

            Assert.NotNull(clipped);
            Assert.Equal(0, clipped!.Value.Start.X, 6);
            Assert.Equal(100, clipped.Value.End.X, 6);
            Assert.Null(RoomDeployRules.ClipSegment(new Segment2(new Vector2(-100, 150), new Vector2(200, 150)), 0, 100, 0, 100));
        }

        [Fact]
        public void Deploy_Json_Defaults_And_Round_Trip()
        {
            RoomDeploy empty = JsonCodec.Deserialize<RoomDeploy>("{}");
            Assert.Equal(50, empty.Scale);
            Assert.Equal(RoomDeployLayouts.Around, empty.Layout);
            Assert.True(empty.ShowDims && empty.ShowLevels && empty.ShowTitles && empty.ShowOpeningCodes);
            Assert.Empty(empty.Elevations);

            var deploy = new RoomDeploy
            {
                RoomId = "r1",
                Layout = RoomDeployLayouts.Row,
                Scale = 30,
                Elevations = new List<RoomDeployElevation> { new RoomDeployElevation { Name = "A", EdgeIndex = 2, LookAngle = 1.5, Enabled = false } },
                PlanTemplateIds = new List<string> { "t1" },
                SheetHandle = 42,
            };
            RoomDeploy back = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(deploy));

            Assert.Equal("r1", back.RoomId);
            Assert.Equal(RoomDeployLayouts.Row, back.Layout);
            Assert.Equal(30, back.Scale);
            Assert.False(back.Elevations[0].Enabled);
            Assert.Equal(2, back.Elevations[0].EdgeIndex);
            Assert.Equal("t1", back.PlanTemplateIds.Single());
            Assert.Equal(42, back.SheetHandle);
            Assert.True(RoomDeployStorage.IsDeploy(RoomDeployStorage.Serializer.Wrap(deploy)));
            Assert.Equal(string.Empty, ViewCategories.ForDataType(RoomDeployStorage.DataType)); // khung — không bị chép vào trích đoạn / kịch bản
        }

        [Fact]
        public void Section_Cutter_Max_Depth_Drops_Far_Solids()
        {
            var near = new SectionSolid(SolidKinds.Wall, new List<Vector2> { new Vector2(0, 1000), new Vector2(1000, 1000), new Vector2(1000, 1200), new Vector2(0, 1200) }, 0, 3000);
            var far = new SectionSolid(SolidKinds.Wall, new List<Vector2> { new Vector2(2000, 5000), new Vector2(3000, 5000), new Vector2(3000, 5200), new Vector2(2000, 5200) }, 0, 3000);

            SectionDrawing all = SectionCutter.Build(new Vector2(0, 0), new Vector2(4000, 0), true, new[] { near, far }, cut: false);
            SectionDrawing limited = SectionCutter.Build(new Vector2(0, 0), new Vector2(4000, 0), true, new[] { near, far }, cut: false, maxDepth: 2000);

            Assert.True(all.Beyond.Count > limited.Beyond.Count);
            Assert.All(limited.Beyond, l => Assert.True(Math.Max(l.Start.X, l.End.X) <= 1000 + 1));
        }
    }
}
