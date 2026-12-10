using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class PartnerRoomsTests
    {
        private static Segment2 S(double x0, double y0, double x1, double y1) => new Segment2(new Vector2(x0, y0), new Vector2(x1, y1));

        private static PartnerOpening Box(double x0, double y0, double x1, double y1) =>
            new PartnerOpening(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) });

        /// <summary>
        /// Hai phòng 4000 × 3000 (mặt trong) cạnh nhau, tường 200 vẽ hai mặt bằng nét rời như file đối tác. Tường giữa (x 4000–4200) có cửa đi y 1000–1900; tường trái
        /// (x −200–0) có cửa sổ y 1000–2500, block cửa sổ chỉ phủ nửa ngoài tường (x −200 → −100).
        /// </summary>
        private static PartnerOutline TwoRooms()
        {
            var o = new PartnerOutline();
            o.Walls.AddRange(new[]
            {
                // Ngoài bao: x −200..8400, y −200..3200; trong phòng 1: 0..4000, phòng 2: 4200..8200.
                S(-200, -200, 8400, -200), S(8400, -200, 8400, 3200), S(8400, 3200, -200, 3200),
                S(-200, 3200, -200, 2500), S(-200, 1000, -200, -200), // mặt ngoài tường trái, hở cửa sổ
                S(0, 0, 4000, 0), S(4000, 3000, 0, 3000), S(0, 3000, 0, 2500), S(0, 1000, 0, 0), // phòng 1, mặt trong tường trái hở cửa sổ
                S(4000, 0, 4000, 1000), S(4000, 1900, 4000, 3000), // tường giữa mặt trái, hở cửa
                S(4200, 0, 4200, 1000), S(4200, 1900, 4200, 3000), // tường giữa mặt phải
                S(4200, 0, 8200, 0), S(8200, 0, 8200, 3000), S(8200, 3000, 4200, 3000),
                S(-200, 1000, 0, 1000), S(-200, 2500, 0, 2500), S(4000, 1000, 4200, 1000), S(4000, 1900, 4200, 1900), // má ô
            });
            PartnerOpening door = Box(3300, 1000, 4900, 1900); // cửa đi: cánh quét hai bên
            door.Block = "CUA_D";
            PartnerOpening window = Box(-200, 1000, -100, 2500); // cửa sổ: chỉ phủ nửa ngoài
            window.Block = "CUA_S";
            o.Openings.Add(door);
            o.Openings.Add(window);
            return o;
        }

        [Fact]
        public void FindRoom_Closes_Door_And_Window_Gaps()
        {
            List<Vector2>? room = PartnerRooms.FindRoom(TwoRooms(), new Vector2(2000, 1500));

            Assert.NotNull(room);
            Assert.Equal(4000 * 3000, Polyline2.SignedArea(room!), 0);
            Assert.All(room!, p => Assert.InRange(p.X, -0.01, 4000.01));
        }

        [Fact]
        public void FindRoom_Second_Room_Is_Separate()
        {
            List<Vector2>? room = PartnerRooms.FindRoom(TwoRooms(), new Vector2(6000, 1500));

            Assert.NotNull(room);
            Assert.Equal(4000 * 3000, Polyline2.SignedArea(room!), 0);
            Assert.All(room!, p => Assert.InRange(p.X, 4199.99, 8200.01));
        }

        [Fact]
        public void FindRoom_Without_Opening_Blocks_Closes_By_Auto_Gaps()
        {
            PartnerOutline outline = TwoRooms();
            outline.Blocks.AddRange(outline.Openings); // người dùng 28/11: cửa đi / cửa sổ trên layer chưa chỉ → phòng vẫn phải kín
            outline.Openings.Clear();

            List<Vector2>? room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500));

            Assert.NotNull(room);
            Assert.Equal(4000 * 3000, Polyline2.SignedArea(room!), 0);
        }

        [Fact]
        public void AutoGaps_Take_Window_Block_On_Other_Layer_As_Opening()
        {
            PartnerOutline outline = TwoRooms();
            PartnerOpening window = outline.Openings[1];
            outline.Openings.RemoveAt(1);
            outline.Blocks.Add(window); // cửa sổ trên layer chưa chỉ
            outline.Blocks.Add(Box(1000, 2700, 1800, 2950)); // tủ sát tường — không vắt qua khe nào

            List<PartnerAutoGap> gaps = PartnerRooms.AutoGaps(outline);

            Assert.Equal(2, gaps.Count); // mặt trong + mặt ngoài tường trái
            Assert.All(gaps, g => Assert.Same(window, g.Block));
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            Assert.Equal(4000 * 3000, Polyline2.SignedArea(room), 0);
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            var types = new List<PartnerOpeningType> { new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Window, Height = 1400, Sill = 900, Code = "S1" } };
            PartnerRooms.PlaceOpenings(walls, outline, types, new List<PartnerOpening>());
            WallOpening placed = walls.SelectMany(w => w.Openings).Single(o => o.Name == "S1");
            Assert.Equal(1500, placed.Width, 6);
        }

        [Fact]
        public void AutoGaps_Cover_Gap_With_Two_Blocks_And_Mark_Twin()
        {
            var outline = new PartnerOutline();
            outline.Walls.AddRange(new[] { S(0, 0, 0, 1000), S(0, 3800, 0, 5000), S(-200, 0, -200, 1000), S(-200, 3800, -200, 5000) }); // hai mặt tường, hở 2800
            outline.Blocks.Add(Box(-200, 1000, -100, 2400)); // hai cửa sổ liền nhau (thử 28/11)
            outline.Blocks.Add(Box(-200, 2400, -100, 3800));

            List<PartnerAutoGap> gaps = PartnerRooms.AutoGaps(outline);

            Assert.Equal(2, gaps.Count);
            Assert.All(gaps, g => Assert.NotNull(g.Block));
            Assert.All(gaps, g => Assert.True(g.Twin));
            Assert.All(gaps, g => Assert.Equal(2, g.Covering.Count)); // cả hai cửa sổ đều là cửa khi chép nền (28/11 — "sai layer cửa")
            outline.Blocks.RemoveAt(1);
            Assert.All(PartnerRooms.AutoGaps(outline), g => Assert.Null(g.Block)); // phủ nửa khe → không phải block của khe
        }

        [Fact]
        public void FindRoom_Keeps_Only_Needed_Empty_Gaps()
        {
            var outline = new PartnerOutline();
            outline.Walls.AddRange(new[]
            {
                S(0, 0, 4000, 0), S(4000, 0, 4000, 3000), S(4000, 3000, 0, 3000), S(0, 3000, 0, 2500), S(0, 2000, 0, 0), // tường trái hở 500 (một nét)
                S(0, 1000, 1500, 1000), S(2500, 1000, 4000, 1000), // vách một nét, lối 1000 vào hốc dưới
            });

            List<Vector2>? room = PartnerRooms.FindRoom(outline, new Vector2(2000, 2000));

            Assert.NotNull(room);
            Assert.Equal(4000 * 3000, System.Math.Abs(Polyline2.SignedArea(room!)), 0); // khép chỗ hở tường trái, KHÔNG khép lối vào hốc
        }

        [Fact]
        public void AutoGaps_Skip_Gap_Crossed_By_Wall()
        {
            var outline = new PartnerOutline();
            outline.Walls.AddRange(new[] { S(0, 0, 1000, 0), S(2000, 0, 3000, 0), S(1500, -500, 1500, 500) });

            Assert.Empty(PartnerRooms.AutoGaps(outline));
        }

        [Fact]
        public void FindRoom_Keeps_Open_Plan_Whole_When_Already_Closed()
        {
            var outline = new PartnerOutline();
            outline.Walls.AddRange(new[]
            {
                S(0, 0, 8000, 0), S(8000, 0, 8000, 3000), S(8000, 3000, 0, 3000), S(0, 3000, 0, 0),
                S(3000, 0, 3000, 1000), S(3000, 2000, 3000, 3000), // vách lửng, lối đi 1000 không có block
            });

            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(1500, 1500))!;

            Assert.Equal(8000 * 3000, System.Math.Abs(Polyline2.SignedArea(room)), 0); // khe trống chỉ dùng khi vùng còn hở
        }

        [Fact]
        public void FindRoom_Uses_Empty_Gaps_Only_When_Open()
        {
            var outline = new PartnerOutline();
            outline.Walls.AddRange(new[]
            {
                S(0, 0, 4000, 0), S(4000, 0, 4000, 3000), S(4000, 3000, 0, 3000), S(0, 3000, 0, 2000), S(0, 1000, 0, 0), // tường trái hở 1000, không có block
            });

            List<Vector2>? room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500));

            Assert.NotNull(room);
            Assert.Equal(4000 * 3000, System.Math.Abs(Polyline2.SignedArea(room!)), 0);
        }

        [Fact]
        public void Bridges_Join_Collinear_Ends_Inside_Opening_Only()
        {
            PartnerOutline outline = TwoRooms();

            List<Segment2> bridges = PartnerRooms.Bridges(outline.Walls, outline.Openings);

            Assert.Equal(4, bridges.Count); // hai mặt tường giữa + hai mặt tường trái
            Assert.All(bridges, b => Assert.True(b.Direction.Cross(new Vector2(0, 1)) < 1e-9 && System.Math.Abs(b.Direction.X) < 1e-9));
            Assert.Contains(bridges, b => System.Math.Abs(b.Start.X) < 1e-9 && System.Math.Abs(b.Length - 1500) < 1e-6);
        }

        [Fact]
        public void Bridges_Ignore_Gap_Shorter_Than_Minimum()
        {
            var walls = new List<Segment2> { S(0, 0, 1000, 0), S(1100, 0, 2000, 0) };
            var openings = new List<PartnerOpening> { Box(900, -100, 1200, 100) };

            Assert.Empty(PartnerRooms.Bridges(walls, openings));
        }

        [Fact]
        public void Opening_Grown_Follows_Rotated_Box()
        {
            var box = new PartnerOpening(new[] { new Vector2(0, 0), new Vector2(0, 100), new Vector2(-50, 100), new Vector2(-50, 0) });

            List<Vector2> grown = box.Grown(10);

            Assert.Equal(new Vector2(10, -10).X, grown[0].X, 6);
            Assert.Equal(-10, grown[0].Y, 6);
            Assert.Equal(-60, grown[2].X, 6);
            Assert.Equal(110, grown[2].Y, 6);
        }

        [Fact]
        public void Thickness_Takes_Nearest_Parallel_Face_Outside()
        {
            var walls = new List<Segment2> { S(0, -200, 4000, -200), S(0, -450, 4000, -450), S(0, 300, 4000, 300) };

            // Cạnh dưới phòng đi trái → phải (ngược chiều kim): ngoài phòng ở phía dưới.
            Assert.Equal(200, PartnerRooms.Thickness(new Vector2(0, 0), new Vector2(4000, 0), walls)!.Value, 6);
        }

        [Fact]
        public void Thickness_Null_When_No_Face_In_Range()
        {
            var walls = new List<Segment2> { S(0, -900, 4000, -900), S(0, -20, 4000, -20), S(5000, -200, 6000, -200) };

            Assert.Null(PartnerRooms.Thickness(new Vector2(0, 0), new Vector2(4000, 0), walls));
        }

        [Fact]
        public void Walls_One_Per_Edge_Outside_With_Measured_Thickness()
        {
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;

            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 150, "L1");

            Assert.Equal(4, walls.Count);
            Assert.All(walls, w =>
            {
                Assert.True(PartnerRooms.IsPartnerWall(w));
                Assert.Equal(WallJustification.Left, w.Justification);
                Assert.Equal(200, w.Thickness, 6);
                Assert.Equal("L1", w.LevelId);
                Assert.True(w.Hatch); // mặt cắt: tường cắt có hatch gạch (28/11 — "mất hatch")
                Assert.Equal(ConstructionMaterials.Brick, w.MaterialId);
            });
            var faces = new DeployWallFaces(walls);
            List<Vector2> ccw = Polyline2.SignedArea(room) < 0 ? Enumerable.Reverse(room).ToList() : room;
            Assert.All(faces.Margins(ccw), m => Assert.Equal(200, m, 6)); // mặt ngoài tường ngầm trùng mặt ngoài nét đối tác
        }

        [Fact]
        public void Walls_Use_Fallback_When_Not_Measured()
        {
            List<Vector2> square = new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };

            // Mặt trong vẽ đủ 4 cạnh nhưng không có mặt ngoài → bề dày dự phòng.
            List<Wall> walls = PartnerRooms.Walls("p", square, Polyline2.Segments(square, true), 0, string.Empty);

            Assert.Equal(4, walls.Count);
            Assert.All(walls, w => Assert.Equal(PartnerRooms.FallbackThickness, w.Thickness, 6));
        }

        [Fact]
        public void OnEdge_Counts_Overlapping_Lines_Once()
        {
            // Hai nét trùng nhau phủ 30% cạnh: vẫn là cạnh hở.
            var lines = new List<Segment2> { S(0, 0, 300, 0), S(0, 0, 300, 0) };

            Assert.False(PartnerRooms.OnEdge(new Vector2(0, 0), new Vector2(1000, 0), lines));
            Assert.True(PartnerRooms.OnEdge(new Vector2(0, 0), new Vector2(1000, 0), new List<Segment2> { S(0, 0, 300, 0), S(250, 0, 600, 0) }));
        }

        [Fact]
        public void Walls_Skip_Open_Edge_Without_Wall_Line()
        {
            // Bấm góc qua chỗ thông (cạnh trái không có nét tường nào): không bịa tường ở cạnh đó.
            List<Vector2> square = new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            var lines = new List<Segment2> { S(0, 0, 1000, 0), S(1000, 0, 1000, 1000), S(1000, 1000, 0, 1000), S(0, -200, 1000, -200) };

            List<Wall> walls = PartnerRooms.Walls("p", square, lines, 150, string.Empty);

            Assert.Equal(3, walls.Count);
            Assert.Contains(walls, w => System.Math.Abs(w.Thickness - 200) < 1e-6);
            Assert.DoesNotContain(walls, w => w.Path[0].X == 0 && w.Path[1].X == 0);
        }

        [Fact]
        public void Heights_Apply_Sets_Current_And_Above()
        {
            ProjectModel project = ProjectRules.FromLegacy(new TPArch.Core.Settings.LevelSettings { WallBaseElevation = 0, UpperSlabElevation = 3600, BeamDepth = 400 });

            string error = PartnerHeights.Apply(project, 450, 3300);

            Assert.Equal(string.Empty, error);
            Assert.Equal(450, project.CurrentLevel!.Elevation, 6);
            Assert.Equal(3300, ProjectRules.StoreyHeight(project, project.CurrentLevel!)!.Value, 6);
            Assert.Equal((450, 3300), PartnerHeights.Current(project));
        }

        [Fact]
        public void Heights_Apply_Adds_Roof_When_Top_Level()
        {
            var project = new ProjectModel();
            var level = new BuildingLevel("Tầng 1", 0);
            project.Levels.Add(level);
            project.CurrentLevelId = level.Id;

            Assert.Equal(string.Empty, PartnerHeights.Apply(project, 0, 3200));

            Assert.Equal(2, project.Levels.Count);
            Assert.Equal(ProjectRules.RoofName, project.Levels[1].Name);
            Assert.Equal(3200, project.Levels[1].Elevation, 6);
        }

        [Fact]
        public void Heights_Apply_Refuses_Crossing_Next_Level()
        {
            var project = new ProjectModel();
            project.Levels.AddRange(new[] { new BuildingLevel("Tầng 1", 0), new BuildingLevel("Tầng 2", 3300), new BuildingLevel("Tầng 3", 6600) });
            project.CurrentLevelId = project.Levels[0].Id;

            string error = PartnerHeights.Apply(project, 0, 7000);

            Assert.NotEqual(string.Empty, error);
            Assert.Equal(3300, project.Levels[1].Elevation, 6); // không sửa gì
        }

        [Theory]
        [InlineData(3300, 2700, 50, true)]
        [InlineData(1500, 1200, 50, false)]
        [InlineData(3300, 3300, 50, false)]
        [InlineData(3300, 2700, 400, false)]
        public void Heights_Validate(double storey, double ceiling, double finish, bool ok) =>
            Assert.Equal(ok, PartnerHeights.Validate(storey, ceiling, finish).Length == 0);

        [Fact]
        public void Validate_Partner_Room_Keeps_Short_Column_Jog()
        {
            // Phòng 4000 × 3000 có gờ cột nhô 40 mm ở góc (file mẫu: 49,9 mm) (thử file mẫu 27/11).
            var room = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2960), new Vector2(3960, 2960), new Vector2(3960, 3000), new Vector2(0, 3000),
            };

            Assert.NotEmpty(TPArch.Core.Interior.RoomGeometry.Validate(room, true));
            Assert.Empty(TPArch.Core.Interior.RoomGeometry.Validate(room, true, null, PartnerRooms.MinEdge));
        }

        [Fact]
        public void Boundary_Around_Column_Jog_Does_Not_Self_Intersect()
        {
            // Phòng có gờ cột 50 mm, tường ngầm dày 200 + nét đứt cách 75 (file mẫu 27/11: XCLIP báo InvalidInput vì đường bao tự cắt).
            var room = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 2950), new Vector2(3950, 2950), new Vector2(3950, 3000), new Vector2(0, 3000),
            };
            var faces = new DeployWallFaces(PartnerRooms.Walls("p", room, Polyline2.Segments(room, true), 200, string.Empty));

            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(room, 0, 75, faces);

            Assert.False(TPArch.Core.Interior.RoomGeometry.FindSelfIntersection(outline, out _));
            Assert.All(outline, p => Assert.InRange(p.X, -275.01, 4275.01));
        }

        [Fact]
        public void PlaceOpenings_Puts_Door_And_Window_On_Room_Walls()
        {
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            var types = new List<PartnerOpeningType>
            {
                new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Height = 2100, Sill = 0, Code = "D1" },
                new PartnerOpeningType { Block = "cua_s", Kind = PartnerOpeningType.Window, Height = 1500, Sill = 900, Code = "S1" },
            };
            var unknown = new List<PartnerOpening>();

            int placed = PartnerRooms.PlaceOpenings(walls, outline, types, unknown);

            Assert.Equal(2, placed);
            Assert.Empty(unknown);
            WallOpening d = walls.SelectMany(w => w.Openings).Single(o => o.Name == "D1");
            Assert.Equal(900, d.Width, 6);
            Assert.Equal(2100, d.Height, 6);
            WallOpening s = walls.SelectMany(w => w.Openings).Single(o => o.Name == "S1");
            Assert.Equal(1500, s.Width, 6);
            Assert.Equal(900, s.SillHeight, 6);
            Assert.Equal("window", s.DoorTypeId);
            List<RoomOpening> seen = RoomDeployRules.Openings(new Room { Boundary = room.Select(p => new RoomVertex(p.X, p.Y)).ToList() }, walls);
            Assert.Equal(2, seen.Count); // triển khai phòng thấy đủ hai ô cửa
        }

        [Fact]
        public void AutoGaps_Skip_Gap_Running_Over_Short_Collinear_Wall_Piece()
        {
            // Thử 28/11 ("cửa trùng nhau"): nét tường bị chia ở 1000 (chỗ giao tường khác), đoạn 1000–1250 còn là tường; ô cửa thật 1250–2150. Khe 1000–2150 vắt qua đoạn
            // tường 250 không được nhận (trước đây chỉ xét 3 điểm 1/4, 1/2, 3/4 nên lọt → hai cửa 1150 + 900 chồng nhau).
            var outline = new PartnerOutline();
            outline.Walls.AddRange(new[] { S(0, 0, 0, 1000), S(0, 1000, 0, 1250), S(0, 2150, 0, 3000) });

            List<PartnerAutoGap> gaps = PartnerRooms.AutoGaps(outline);

            PartnerAutoGap gap = Assert.Single(gaps);
            Assert.Equal(900, gap.Gap.Length, 6);
        }

        [Fact]
        public void PlaceOpenings_One_Opening_Per_Place_On_Wall()
        {
            // Ô bấm 2 mép chồng lên khe ô cửa đã có → chỉ MỘT cửa (khe ô cửa đứng trước) — không vẽ hai cửa chồng nhau trên mặt cắt (28/11).
            PartnerOutline outline = TwoRooms();
            outline.Manual.Add(new PartnerManualOpening { Ax = 4000, Ay = 800, Bx = 4000, By = 1900, Kind = PartnerOpeningType.Door, Height = 2100, Code = "D9" });
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            var types = new List<PartnerOpeningType> { new PartnerOpeningType { Block = "CUA_D", Code = "D1" }, new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Skip } };

            PartnerRooms.PlaceOpenings(walls, outline, types, new List<PartnerOpening>());

            WallOpening door = Assert.Single(walls.SelectMany(w => w.Openings));
            Assert.Equal("D1", door.Name);
        }

        [Fact]
        public void PlaceOpenings_Gap_Across_Split_Edge_Placed_Once()
        {
            // Cạnh phải phòng chia hai đoạn thẳng hàng (đỉnh thừa ở y = 1400 — như gờ 50 mm của file mẫu), khe cửa 1000–1900 vắt qua cả hai: chỉ MỘT cửa.
            PartnerOutline outline = TwoRooms();
            var room = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 1400), new Vector2(4000, 3000), new Vector2(0, 3000) };
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            var types = new List<PartnerOpeningType> { new PartnerOpeningType { Block = "CUA_D", Code = "D1" }, new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Skip } };

            int placed = PartnerRooms.PlaceOpenings(walls, outline, types, new List<PartnerOpening>());

            Assert.Equal(1, placed);
            Assert.Single(walls.SelectMany(w => w.Openings));
        }

        [Fact]
        public void PlaceOpenings_Reports_Unknown_Block_And_Skips_Skip_Type()
        {
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            var types = new List<PartnerOpeningType> { new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Skip } };
            var unknown = new List<PartnerOpening>();

            int placed = PartnerRooms.PlaceOpenings(walls, outline, types, unknown);

            Assert.Equal(1, placed); // cửa đi chưa biết mẫu → đặt mặc định; mẫu "bỏ qua" → không đặt
            PartnerOpening missing = Assert.Single(unknown);
            Assert.Equal("CUA_D", missing.Block);
        }

        [Theory]
        [InlineData("WIN_01", "", PartnerOpeningType.Window)]
        [InlineData("", "A-CUA SO", PartnerOpeningType.Window)]
        [InlineData("D1_plan", "DPG_A_Cửa đi", PartnerOpeningType.Door)]
        [InlineData("cửa sổ lùa", "", PartnerOpeningType.Window)]
        public void OpeningType_Guess(string block, string layer, string expected) => Assert.Equal(expected, PartnerOpeningType.Guess(block, layer));

        [Fact]
        public void OpeningType_NextCode_Uses_Highest_Of_Patterns_And_Manual()
        {
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Kind = PartnerOpeningType.Door, Code = "D1" });
            settings.OpeningTypes.Add(new PartnerOpeningType { Kind = PartnerOpeningType.Window, Code = "S1" });
            var hand = new PartnerManualOpening { Kind = PartnerOpeningType.Door, Code = "D3" }; // D2 đã bỏ — không cấp lại D3
            settings.ManualOpenings.Add(hand);

            Assert.Equal("D4", PartnerOpeningType.NextCode(settings, PartnerOpeningType.Door));
            Assert.Equal("S2", PartnerOpeningType.NextCode(settings, PartnerOpeningType.Window));
            Assert.Equal("D2", PartnerOpeningType.NextCode(settings, PartnerOpeningType.Door, hand));
        }

        [Fact]
        public void Manual_Opening_Kind_Change_Does_Not_Reuse_Pattern_Code()
        {
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "B", Kind = PartnerOpeningType.Door, Code = "D1" });
            settings.ManualOpenings.Add(new PartnerManualOpening { Kind = PartnerOpeningType.Window, Code = "S1" });

            Assert.True(PartnerOpeningEdits.Apply(settings, "k", PartnerRooms.ManualPrefix + "0", new PartnerOpeningPatch { Kind = PartnerOpeningType.Door }));

            Assert.Equal("D2", settings.ManualOpenings[0].Code);
        }

        [Theory]
        [InlineData(2400, 0, 2400.0)]
        [InlineData(2400, 900, 1500.0)]
        [InlineData(900, 900, null)]
        [InlineData(800, 900, null)]
        public void Height_From_Top_Keeps_The_Sill(double top, double sill, double? height)
        {
            // 09/12: ô Đỉnh trên mini panel cửa — cao = đỉnh − bậu; đỉnh không cao hơn bậu → không áp.
            Assert.Equal(height, PartnerOpeningEdits.HeightFromTop(top, sill));
        }

        [Fact]
        public void Rename_Manual_Opening_Code()
        {
            var settings = new PartnerBaseSettings();
            settings.ManualOpenings.Add(new PartnerManualOpening { Kind = PartnerOpeningType.Door, Code = "D3" });

            Assert.True(PartnerOpeningEdits.Apply(settings, "k", PartnerRooms.ManualPrefix + "0", new PartnerOpeningPatch { Code = " CD1 " }));
            Assert.Equal("CD1", settings.ManualOpenings[0].Code);
            Assert.False(PartnerOpeningEdits.Apply(settings, "k", PartnerRooms.ManualPrefix + "0", new PartnerOpeningPatch { Code = "CD1" }));
            Assert.False(PartnerOpeningEdits.Apply(settings, "k", PartnerRooms.ManualPrefix + "0", new PartnerOpeningPatch { Code = "" }));
            Assert.Equal("CD1", PartnerOpeningEdits.Current(settings, "k", PartnerRooms.ManualPrefix + "0").Code);
        }

        [Fact]
        public void Rename_Shared_Pattern_Renames_The_Size_Code_Of_That_Width()
        {
            var settings = new PartnerBaseSettings();
            var type = new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Code = "D1" };
            settings.OpeningTypes.Add(type);

            // Chưa tách mã theo cỡ → đổi mã mẫu.
            Assert.True(PartnerOpeningEdits.Apply(settings, "k", "CUA_D", new PartnerOpeningPatch { Code = "DA" }, 900));
            Assert.Equal("DA", type.Code);

            // Đã tách theo cỡ: 900 = DA (mã mẫu), 800 = D2 → đổi 800 chỉ đổi cỡ đó; đổi 900 đổi cả mã mẫu.
            type.Sizes = new List<PartnerSizeCode> { new PartnerSizeCode { Width = 900, Code = "DA" }, new PartnerSizeCode { Width = 800, Code = "D2" } };
            Assert.True(PartnerOpeningEdits.Apply(settings, "k", "CUA_D", new PartnerOpeningPatch { Code = "DB" }, 800));
            Assert.Equal("DB", type.CodeFor(800));
            Assert.Equal("DA", type.CodeFor(900));
            Assert.True(PartnerOpeningEdits.Apply(settings, "k", "CUA_D", new PartnerOpeningPatch { Code = "DC" }, 900));
            Assert.Equal("DC", type.CodeFor(900));
            Assert.Equal("DC", type.Code);
            Assert.Equal("DB", type.CodeFor(800));
            Assert.Equal("DC", PartnerOpeningEdits.Current(settings, "k", "CUA_D", 900).Code);
        }

        [Fact]
        public void Rename_Own_Opening_Gives_Only_That_Opening_A_Code()
        {
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Height = 2200, Code = "D1" });
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            Assert.True(PartnerRooms.TryParseOpeningId(walls.SelectMany(w => w.Openings).Single(o => o.Name == "D1").Id, settings, out string key, out _));

            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { Own = true }));
            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { Code = "DX" }));

            Assert.Equal("D1", settings.OpeningTypes[0].Code); // mẫu giữ mã
            Assert.Equal("DX", PartnerOpeningEdits.Current(settings, key, "CUA_D").Code);
            walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            Assert.Single(walls.SelectMany(w => w.Openings), o => o.Name == "DX");

            // Dữ liệu cũ (không có "code") đọc được, mã riêng lưu được.
            PartnerBaseSettings back = JsonCodec.Deserialize<PartnerBaseSettings>(JsonCodec.Serialize(settings));
            Assert.Equal("DX", back.OpeningOverrides[0].Code);
        }

        [Fact]
        public void Override_Changes_Only_That_Opening()
        {
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Height = 2200, Code = "D1" });
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Window, Height = 1400, Sill = 900, Code = "S1" });
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            WallOpening door = walls.SelectMany(w => w.Openings).Single(o => o.Name == "D1");
            Assert.StartsWith(PartnerRooms.OpeningIdPrefix, door.Id);
            Assert.Equal("CUA_D", door.TypeId);
            Assert.True(PartnerRooms.TryParseOpeningId(door.Id, settings, out string key, out string block));
            Assert.Equal("CUA_D", block);

            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { Own = true, Height = 2400 }));
            Assert.Equal(2200, settings.OpeningTypes[0].Height, 6); // mẫu giữ nguyên
            Assert.True(PartnerOpeningEdits.Current(settings, key, "CUA_D").Own);

            walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            Assert.Equal(2400, walls.SelectMany(w => w.Openings).Single(o => o.Name == "D1").Height, 6);

            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { Own = false }));
            Assert.Empty(settings.OpeningOverrides);
        }

        [Fact]
        public void Door_Sample_Goes_To_The_Type_Or_Only_That_Opening_And_Reaches_Wall_Openings()
        {
            // spec walls/door-views.md câu 1: chọn mẫu → mọi ô cùng mẫu block (Đồng bộ) hoặc chỉ ô đó (Riêng); ô cửa trên tường ngầm mang mẫu để mặt cắt vẽ block.
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Height = 2200, Code = "D1" });
            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            Assert.True(PartnerRooms.TryParseOpeningId(walls.SelectMany(w => w.Openings).Single(o => o.Name == "D1").Id, settings, out string key, out _));
            var sample = new DoorSample { View = DoorViewKind.Elevation, Width = 900, Height = 2200 };

            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { SampleView = DoorViewKind.Elevation, Sample = sample }));
            Assert.False(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { SampleView = DoorViewKind.Elevation, Sample = sample }));
            Assert.NotNull(settings.OpeningTypes[0].Style!.Sample(DoorViewKind.Elevation));
            Assert.NotNull(PartnerOpeningEdits.Current(settings, key, "CUA_D").Style.Sample(DoorViewKind.Elevation));
            walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            Assert.NotNull(walls.SelectMany(w => w.Openings).Single(o => o.Name == "D1").Style.Sample(DoorViewKind.Elevation));

            // Riêng: ô này đổi vị trí trong tường + bỏ mẫu mặt đứng, kiểu giữ nguyên.
            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { Own = true, DepthPlacement = DoorDepthPlacement.Center }));
            Assert.Equal(DoorDepthPlacement.Center, settings.OpeningOverrides[0].Style!.DepthPlacement);
            Assert.Equal(DoorDepthPlacement.Open, settings.OpeningTypes[0].Style!.DepthPlacement);
            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { SampleView = DoorViewKind.Elevation, Sample = null }));
            Assert.Null(settings.OpeningOverrides[0].Style!.Sample(DoorViewKind.Elevation));
            Assert.NotNull(settings.OpeningTypes[0].Style!.Sample(DoorViewKind.Elevation));

            // Về Đồng bộ rồi bỏ mẫu của kiểu → kiểu không còn mẫu (JSON gọn, null).
            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { Own = false }));
            Assert.True(PartnerOpeningEdits.Apply(settings, key, "CUA_D", new PartnerOpeningPatch { SampleView = DoorViewKind.Elevation, Sample = null }));
            Assert.Null(settings.OpeningTypes[0].Style);
        }

        [Fact]
        public void Same_Block_With_Different_Widths_Gets_Separate_Codes()
        {
            // Người dùng 30/11: "cùng quét 1 mẫu cửa đi nhưng trên mặt bằng 2 cửa này có 2 kích thước khác nhau vd 800 và 900 thì phải tách 2 mã khác nhau d1 và d2".
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Code = "D1" });
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Window, Code = "S1" });
            var widths = new List<(string Block, double Width)> { ("CUA_D", 900), ("CUA_D", 899.63), ("CUA_D", 800), ("CUA_S", 1200) };

            Assert.True(PartnerOpeningCodes.Assign(settings, widths));
            Assert.False(PartnerOpeningCodes.Assign(settings, widths)); // mã đã cấp giữ nguyên

            PartnerOpeningType door = settings.OpeningTypes[0];
            Assert.Equal("D1", door.CodeFor(900)); // cỡ nhiều ô nhất giữ mã của mẫu
            Assert.Equal("D1", door.CodeFor(899.63));
            Assert.Equal("D2", door.CodeFor(800));
            Assert.Equal("S1", settings.OpeningTypes[1].CodeFor(1200));
            Assert.True(PartnerOpeningCodes.Assign(settings, widths.Concat(new[] { ("CUA_D", 1150.0) })));
            Assert.Equal("D3", door.CodeFor(1150));
            Assert.Equal("D1", PartnerOpeningEdits.Current(settings, "k", "CUA_D").Code);
            Assert.Equal("D2", PartnerOpeningEdits.Current(settings, "k", "CUA_D", 800).Code);
        }

        [Fact]
        public void Library_Style_Replaces_All_Samples_And_Placement_Then_Transform_Flips_One()
        {
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Code = "D1" });
            var library = new OpeningStyle { DepthPlacement = DoorDepthPlacement.Center };
            library.SetSample(DoorViewKind.Elevation, new DoorSample { View = DoorViewKind.Elevation, Width = 900, Height = 2100, Shapes = new List<DoorSampleShape>
            {
                DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(0, 0), 0), new BulgePoint(new Vector2(100, 0), 0), new BulgePoint(new Vector2(100, 2100), 0) }, true),
            } });
            library.SetSample(DoorViewKind.Section, new DoorSample { View = DoorViewKind.Section, Width = 60, Height = 2100 });

            Assert.True(PartnerOpeningEdits.Apply(settings, "k", "CUA_D", new PartnerOpeningPatch { LibraryStyle = library }));
            OpeningStyle style = settings.OpeningTypes[0].Style!;
            Assert.Equal(2, style.Samples.Count);
            Assert.Equal(DoorDepthPlacement.Center, style.DepthPlacement);

            Assert.True(PartnerOpeningEdits.Apply(settings, "k", "CUA_D", new PartnerOpeningPatch { SampleView = DoorViewKind.Elevation, SampleTransform = DoorSampleTransform.FlipX }));
            Assert.Equal(800, settings.OpeningTypes[0].Style!.Sample(DoorViewKind.Elevation)!.Shapes[0].Points()[0].Min(p => p.Point.X), 6);
        }

        [Fact]
        public void Opening_Id_Carries_The_Width_And_Still_Parses_Old_Ids()
        {
            string id = PartnerRooms.OpeningId("100;200", "CUA_D", 799.6);

            Assert.True(PartnerRooms.TryParseOpeningId(id, null, out string key, out string block, out double width));
            Assert.Equal("100;200", key);
            Assert.Equal("CUA_D", block);
            Assert.Equal(800, width, 6);
            Assert.True(PartnerRooms.TryParseOpeningId(id, null, out key, out block)); // cách đọc cũ bỏ qua bề rộng
            Assert.Equal("CUA_D", block);
            Assert.True(PartnerRooms.TryParseOpeningId(PartnerRooms.OpeningId("100;200", "CUA_D"), null, out _, out block, out width));
            Assert.Equal(0, width);
            Assert.Equal("100;200", PartnerRooms.CanonicalKey(new[] { new Segment2(new Vector2(100, 100), new Vector2(100, 300)), new Segment2(new Vector2(300, 100), new Vector2(300, 300)) }));
        }

        [Fact]
        public void Lintel_Toggles_Default_By_Kind_And_Reach_Wall_Openings()
        {
            // Spec deploy-components câu 4: cửa sổ mặc định đà trên + dưới, cửa đi chỉ đà trên; nút trên panel cửa nền đối tác → mẫu (Đồng bộ) / ô (Riêng).
            PartnerOutline outline = TwoRooms();
            List<Vector2> room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500))!;
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_D", Kind = PartnerOpeningType.Door, Height = 2200, Code = "D1" });
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "CUA_S", Kind = PartnerOpeningType.Window, Height = 1400, Sill = 900, Code = "S1" });
            Assert.True(PartnerOpeningEdits.Current(settings, "k", "CUA_D").LintelTop);
            Assert.False(PartnerOpeningEdits.Current(settings, "k", "CUA_D").LintelBottom);
            Assert.True(PartnerOpeningEdits.Current(settings, "k", "CUA_S").LintelBottom);

            Assert.True(PartnerOpeningEdits.Apply(settings, "k", "CUA_S", new PartnerOpeningPatch { LintelBottom = false }));
            Assert.False(PartnerOpeningEdits.Apply(settings, "k", "CUA_S", new PartnerOpeningPatch { LintelBottom = false }));
            Assert.False(settings.OpeningTypes[1].LintelBottom);

            List<Wall> walls = PartnerRooms.Walls("p1", room, outline.Walls, 200, string.Empty);
            PartnerRooms.PlaceOpenings(walls, outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            Assert.All(walls.SelectMany(w => w.Openings).Where(o => o.Name == "S1"), o => Assert.False(o.LintelBottom));
            Assert.All(walls.SelectMany(w => w.Openings).Where(o => o.Name == "D1"), o => Assert.Null(o.LintelTop));
        }

        [Fact]
        public void Shared_Edit_Changes_Pattern_And_Code_Follows_Kind()
        {
            var settings = new PartnerBaseSettings();
            settings.OpeningTypes.Add(new PartnerOpeningType { Block = "B", Kind = PartnerOpeningType.Door, Height = 2200, Code = "D1" });

            Assert.True(PartnerOpeningEdits.Apply(settings, "0;0", "B", new PartnerOpeningPatch { Kind = PartnerOpeningType.Window }));

            Assert.Equal(PartnerOpeningType.Window, settings.OpeningTypes[0].Kind);
            Assert.Equal("S1", settings.OpeningTypes[0].Code);
            Assert.False(PartnerOpeningEdits.Apply(settings, "0;0", "B", new PartnerOpeningPatch { Kind = PartnerOpeningType.Window }));
        }

        [Fact]
        public void Manual_Opening_Closes_Room_And_Becomes_Opening()
        {
            PartnerOutline outline = TwoRooms();
            outline.Openings.Clear(); // không có block cửa: phòng hở sang phòng bên
            outline.Manual.Add(new PartnerManualOpening { Ax = 4000, Ay = 1000, Bx = 4000, By = 1900, Kind = PartnerOpeningType.Door, Height = 2100, Code = "D9" });
            outline.Manual.Add(new PartnerManualOpening { Ax = 4200, Ay = 1000, Bx = 4200, By = 1900, Kind = PartnerOpeningType.Door, Height = 2100, Code = "D9" });
            outline.Manual.Add(new PartnerManualOpening { Ax = 0, Ay = 1000, Bx = 0, By = 2500, Kind = PartnerOpeningType.Window, Height = 1500, Sill = 900, Code = "S9" });
            outline.Manual.Add(new PartnerManualOpening { Ax = -200, Ay = 1000, Bx = -200, By = 2500, Kind = PartnerOpeningType.Window, Height = 1500, Sill = 900, Code = "S9" });

            List<Vector2>? room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500));

            Assert.NotNull(room);
            Assert.Equal(4000 * 3000, Polyline2.SignedArea(room!), 0);
            List<Wall> walls = PartnerRooms.Walls("p1", room!, outline.Walls, 200, string.Empty);
            Assert.Equal(2, PartnerRooms.PlaceOpenings(walls, outline, new List<PartnerOpeningType>(), new List<PartnerOpening>()));
        }

        [Fact]
        public void OpeningId_RoundTrips_Block_And_Manual()
        {
            var settings = new PartnerBaseSettings();
            settings.ManualOpenings.Add(new PartnerManualOpening { Ax = 0, Ay = 0, Bx = 0, By = 900 });
            string manualKey = PartnerRooms.OpeningKey(settings.ManualOpenings[0].Gap);

            Assert.True(PartnerRooms.TryParseOpeningId(PartnerRooms.OpeningId("1200;-40", "CUA D"), settings, out string key, out string block));
            Assert.Equal("1200;-40", key);
            Assert.Equal("CUA D", block);
            Assert.Equal(PartnerRooms.OpeningIdPrefix + manualKey, PartnerRooms.OpeningId(manualKey, PartnerRooms.ManualPrefix + "0"));
            Assert.True(PartnerRooms.TryParseOpeningId(PartnerRooms.OpeningId(manualKey, PartnerRooms.ManualPrefix + "0"), settings, out key, out block));
            Assert.Equal(PartnerRooms.ManualPrefix + "0", block);
            Assert.False(PartnerRooms.TryParseOpeningId("nen:o:5;5", settings, out _, out _)); // ô tay đã xóa
            Assert.False(PartnerRooms.TryParseOpeningId("abc", settings, out _, out _));
        }

        [Fact]
        public void Manual_Opening_Skip_Removes_It()
        {
            var settings = new PartnerBaseSettings();
            settings.ManualOpenings.Add(new PartnerManualOpening { Code = "D1" });

            Assert.True(PartnerOpeningEdits.Apply(settings, "k", PartnerRooms.ManualPrefix + "0", new PartnerOpeningPatch { Kind = PartnerOpeningType.Skip }));

            Assert.Empty(settings.ManualOpenings);
        }

        [Fact]
        public void Settings_RoundTrip_And_Defaults()
        {
            var settings = new PartnerBaseSettings { HeightsSet = true, CeilingHeight = 2600 };
            settings.WallLayers.Add("A-TUONG");
            settings.OpeningLayers.Add("A-CUA");

            PartnerBaseSettings back = PartnerBaseStorage.Serializer.Unwrap(PartnerBaseStorage.Serializer.Wrap(settings));

            Assert.True(back.HasLayers);
            Assert.True(PartnerBaseSettings.Contains(back.WallLayers, "a-tuong"));
            Assert.Equal(2600, back.CeilingHeight, 6);
            Assert.Equal(50, back.FloorFinish, 6);
            Assert.Empty(back.ColumnLayers);
            Assert.False(new PartnerBaseSettings().HasLayers);
        }
    }
}
