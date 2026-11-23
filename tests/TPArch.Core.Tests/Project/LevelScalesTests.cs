using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class LevelScalesTests
    {
        private static ProjectModel Project(double levelScale)
        {
            var project = new ProjectModel();
            project.Levels.Clear();
            project.Levels.Add(new BuildingLevel("Tầng 1", 0) { Scale = levelScale });
            return project;
        }

        [Fact]
        public void Level_Without_Own_Scale_Uses_Drawing_Scale()
        {
            ProjectModel project = Project(0);
            var settings = new ProjectSettings { DrawingScale = 50 };

            Assert.Equal(0, LevelScales.Own(project, project.Levels[0].Id));
            Assert.Equal(50, LevelScales.Of(project, settings, project.Levels[0].Id));
            Assert.Equal(50, LevelScales.Of(project, settings, "khong-co"));
            Assert.Equal(100, LevelScales.Of(null, null, null));
        }

        [Fact]
        public void Level_Own_Scale_Wins()
        {
            ProjectModel project = Project(100);
            var settings = new ProjectSettings { DrawingScale = 50 };

            Assert.Equal(100, LevelScales.Of(project, settings, project.Levels[0].Id));
        }

        [Fact]
        public void Level_Scale_Survives_Json_And_Old_Data_Defaults_To_Zero()
        {
            ProjectModel project = Project(75);
            BuildingLevel back = JsonCodec.Deserialize<BuildingLevel>(JsonCodec.Serialize(project.Levels[0]));
            Assert.Equal(75, back.Scale);

            BuildingLevel old = JsonCodec.Deserialize<BuildingLevel>("{\"id\":\"a\",\"name\":\"T1\",\"elevation\":0,\"beamDepth\":-1}");
            Assert.Equal(0, old.Scale);
            Assert.DoesNotContain("scale", JsonCodec.Serialize(new BuildingLevel("T", 0)));
        }

        [Fact]
        public void Plan_Scale_Uses_Level_Then_Old_View_Scale_Then_Settings()
        {
            ProjectModel project = Project(0);
            var settings = new ProjectSettings { DrawingScale = 50 };
            string id = project.Levels[0].Id;

            Assert.Equal(50, LevelScales.Plan(project, settings, id, 0));
            Assert.Equal(100, LevelScales.Plan(project, settings, id, 100)); // bản vẽ trước B6c: tỷ lệ ghi riêng trên khung mặt bằng
            Assert.Equal(0, LevelScales.PlanGrid(project, id, 0));
            Assert.Equal(100, LevelScales.PlanGrid(project, id, 100));

            project.Levels[0].Scale = 75;
            Assert.Equal(75, LevelScales.Plan(project, settings, id, 100));
            Assert.Equal(75, LevelScales.PlanGrid(project, id, 0));
        }

        [Fact]
        public void Keep_Stored_Restores_Scale_By_Id_And_Leaves_New_Levels()
        {
            ProjectModel stored = Project(100);
            var draft = new List<BuildingLevel> { stored.Levels[0].Clone(), new BuildingLevel("Tầng 2", 3600) { Scale = 30 } };
            draft[0].Scale = 0; // bản nháp cũ (vd. sau UNDO)

            LevelScales.KeepStored(draft, stored.Levels);

            Assert.Equal(100, draft[0].Scale);
            Assert.Equal(30, draft[1].Scale);
        }

        [Fact]
        public void Moved_Grid_Keeps_Scale()
        {
            var grid = new PlacedGrid(new GridSystem(), 0, 0, 0) { Scale = 100 };

            PlacedGrid moved = grid.Transform(p => p + new Vector2(500, 0));

            Assert.Equal(100, moved.Scale);
            Assert.Equal(500, moved.OriginX, 6);
        }

        [Fact]
        public void With_Same_Or_No_Scale_Returns_Same_Settings()
        {
            var settings = new ProjectSettings { DrawingScale = 50 };

            Assert.Same(settings, LevelScales.With(settings, 0));
            Assert.Same(settings, LevelScales.With(settings, 50));
        }

        [Fact]
        public void With_Other_Scale_Returns_Cached_Copy_And_Keeps_Original()
        {
            var settings = new ProjectSettings { DrawingScale = 50 };

            ProjectSettings scaled = LevelScales.With(settings, 100);

            Assert.NotSame(settings, scaled);
            Assert.Equal(100, scaled.DrawingScale);
            Assert.Equal(50, settings.DrawingScale);
            Assert.Same(scaled, LevelScales.With(settings, 100));
            Assert.Equal(SettingsRules.TextHeight(settings) * 2, SettingsRules.TextHeight(scaled), 6);
        }

        [Fact]
        public void For_Level_Uses_Level_Scale_Else_Same_Settings()
        {
            ProjectModel project = Project(100);
            project.Levels.Add(new BuildingLevel("Tầng 2", 3600));
            var settings = new ProjectSettings { DrawingScale = 50 };

            Assert.Equal(100, LevelScales.ForLevel(settings, project, project.Levels[0].Id).DrawingScale);
            Assert.Same(settings, LevelScales.ForLevel(settings, project, project.Levels[1].Id));
            Assert.Same(settings, LevelScales.ForLevel(settings, project, string.Empty));
            Assert.Same(settings, LevelScales.ForLevel(settings, null, project.Levels[0].Id));
        }

        [Fact]
        public void Working_Uses_Current_Level_Scale()
        {
            ProjectModel project = Project(100);
            project.Levels.Add(new BuildingLevel("Tầng 2", 3600));
            var settings = new ProjectSettings { DrawingScale = 50 };

            project.CurrentLevelId = project.Levels[0].Id;
            Assert.Equal(100, LevelScales.Working(settings, project).DrawingScale);
            project.CurrentLevelId = project.Levels[1].Id;
            Assert.Same(settings, LevelScales.Working(settings, project));
            Assert.Same(settings, LevelScales.Working(settings, null));
        }

        [Fact]
        public void Placed_Grid_Keeps_Scale_Through_Clone_With_And_Json()
        {
            var grid = new PlacedGrid(new GridSystem(), 10, 20, 0) { Scale = 100 };

            Assert.Equal(100, grid.Clone().Scale);
            Assert.Equal(100, grid.With(new GridSystem()).Scale);
            Assert.Equal(100, grid.ScaleOr(50));
            Assert.Equal(50, new PlacedGrid().ScaleOr(50));
            Assert.Equal(100, JsonCodec.Deserialize<PlacedGrid>(JsonCodec.Serialize(grid)).Scale);
        }

        [Fact]
        public void Fitting_View_Has_No_Hint()
        {
            // A3 ngang 1:50: vùng vẽ 369 × 215 mm giấy = 18450 × 10750.
            Assert.Equal(string.Empty, LevelScales.FitHint(18000, 10000, "A3", true, 50));
            Assert.Equal((null, null), LevelScales.Suggest(18000, 10000, "A3", true, 50));
        }

        [Fact]
        public void Too_Wide_View_Suggests_Bigger_Paper_Or_Coarser_Scale()
        {
            (string? paper, double? scale) = LevelScales.Suggest(20000, 5000, "A3", true, 50);

            Assert.Equal("A2", paper);
            Assert.Equal(75, scale);
            Assert.Equal("Không vừa khổ — chọn A2 hoặc 1:75", LevelScales.FitHint(20000, 5000, "A3", true, 50));
        }

        [Fact]
        public void Huge_View_Says_It_Does_Not_Fit_Without_Options()
        {
            Assert.Equal("Không vừa khổ nào ở tỷ lệ này", LevelScales.FitHint(1e7, 1e7, "A0", true, 200));
        }

        [Fact]
        public void Main_View_Prefers_Plan_Over_Detail_And_Ignores_Views_Outside()
        {
            var frameMin = new Vector2(0, 0);
            var frameMax = new Vector2(20000, 14000);
            var candidates = new List<SheetViewCandidate>
            {
                new SheetViewCandidate(SheetViewKinds.Detail, "td1", new Vector2(14000, 2000), new Vector2(19000, 8000)),
                new SheetViewCandidate(SheetViewKinds.Plan, "t1", new Vector2(1000, 1000), new Vector2(12000, 12000)),
                new SheetViewCandidate(SheetViewKinds.Plan, "t2", new Vector2(30000, 1000), new Vector2(40000, 12000)),
            };

            List<SheetViewCandidate> inside = SheetViews.Inside(frameMin, frameMax, candidates);
            SheetViewCandidate? main = SheetViews.Main(frameMin, frameMax, candidates);

            Assert.Equal(new[] { "t1", "td1" }, inside.ConvertAll(c => c.Id));
            Assert.Equal("t1", main!.Id);
            Assert.Null(SheetViews.Main(new Vector2(50000, 0), new Vector2(60000, 1000), candidates));
        }

        [Fact]
        public void Same_Kind_Prefers_Larger_View()
        {
            var candidates = new List<SheetViewCandidate>
            {
                new SheetViewCandidate(SheetViewKinds.Section, "nho", new Vector2(0, 0), new Vector2(100, 100)),
                new SheetViewCandidate(SheetViewKinds.Section, "lon", new Vector2(0, 0), new Vector2(1000, 1000)),
            };

            Assert.Equal("lon", SheetViews.Main(new Vector2(-10, -10), new Vector2(2000, 2000), candidates)!.Id);
        }

        [Fact]
        public void Corner_Around_Centers_Drawing_Area_On_Main_View()
        {
            var main = new SheetViewCandidate(SheetViewKinds.Plan, "t1", new Vector2(1000, 2000), new Vector2(9000, 8000));

            Vector2 corner = SheetViews.CornerAround(main, "A3", true, 50);
            (Vector2 areaMin, Vector2 areaMax) = TPArch.Core.Sheets.SheetFit.DrawingArea("A3", true, 50);
            Vector2 center = corner + ((areaMin + areaMax) / 2);

            Assert.Equal(5000, center.X, 6);
            Assert.Equal(5000, center.Y, 6);
        }
    }
}
