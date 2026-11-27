using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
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
            o.Openings.Add(Box(3300, 1000, 4900, 1900)); // cửa đi: cánh quét hai bên
            o.Openings.Add(Box(-200, 1000, -100, 2500)); // cửa sổ: chỉ phủ nửa ngoài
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
        public void FindRoom_Without_Openings_Leaks_Into_Neighbour()
        {
            PartnerOutline outline = TwoRooms();
            outline.Openings.Clear();

            List<Vector2>? room = PartnerRooms.FindRoom(outline, new Vector2(2000, 1500));

            Assert.True(room is null || Polyline2.SignedArea(room) > 4000 * 3000 + 1);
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
                Assert.False(w.Hatch);
            });
            var faces = new DeployWallFaces(walls);
            List<Vector2> ccw = Polyline2.SignedArea(room) < 0 ? Enumerable.Reverse(room).ToList() : room;
            Assert.All(faces.Margins(ccw), m => Assert.Equal(200, m, 6)); // mặt ngoài tường ngầm trùng mặt ngoài nét đối tác
        }

        [Fact]
        public void Walls_Use_Fallback_When_Not_Measured()
        {
            List<Vector2> square = new List<Vector2> { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };

            List<Wall> walls = PartnerRooms.Walls("p", square, new List<Segment2>(), 0, string.Empty);

            Assert.All(walls, w => Assert.Equal(PartnerRooms.FallbackThickness, w.Thickness, 6));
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
