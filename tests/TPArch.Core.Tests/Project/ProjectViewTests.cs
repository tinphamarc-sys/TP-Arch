using System;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Khung mặt bằng + ký hiệu cos (P2c-3, spec docs/specs/project/README.md).</summary>
    public class ProjectViewTests
    {
        private static ProjectModel Townhouse()
        {
            var project = new ProjectModel { DefaultBeamDepth = 400 };
            project.Levels.AddRange(ProjectRules.Generate(0, new[] { 3600.0, 3600 }, -450));
            project.Grid = GridMigration.FromAxisGrid(Grid());
            return project;
        }

        private static AxisGrid Grid()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 4000.0, 4000 }, GridNames.Numbers(3));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 5000.0 }, GridNames.Letters(2));
            return grid;
        }

        private static BuildingLevel Level(ProjectModel project, string name) => project.Levels.Single(l => l.Name == name);

        [Fact]
        public void Plan_Title_Follows_Level_Name_Unless_Custom()
        {
            ProjectModel project = Townhouse();
            var view = new PlanView { LevelId = Level(project, "Tầng 2").Id };

            Assert.Equal("MẶT BẰNG TẦNG 2", ViewRules.PlanTitle(project, view));

            Level(project, "Tầng 2").Name = "Lửng";
            Assert.Equal("MẶT BẰNG LỬNG", ViewRules.PlanTitle(project, view));

            view.Title = "Mặt bằng bố trí nội thất";
            Assert.Equal("Mặt bằng bố trí nội thất", ViewRules.PlanTitle(project, view));

            Assert.EndsWith("(TẦNG ĐÃ XÓA)", ViewRules.PlanTitle(project, new PlanView { LevelId = "x" }));
        }

        [Fact]
        public void Mark_Text_Uses_Level_Elevation_Plus_Offset()
        {
            ProjectModel project = Townhouse();
            var mark = new LevelMark { LevelId = Level(project, "Tầng 2").Id, Offset = -50 };

            Assert.Equal("+3.550", ViewRules.MarkText(project, mark));

            Level(project, "Tầng 2").Elevation = 3900;
            Assert.Equal("+3.850", ViewRules.MarkText(project, mark));
            Assert.Null(ViewRules.MarkText(project, new LevelMark { LevelId = "x" }));
            Assert.Equal("+1.200", ViewRules.MarkText(project, new LevelMark { LevelId = string.Empty, Offset = 1200 })); // cos tự do (ADR-0025)
            Assert.Equal("TL 1:100", ViewRules.ScaleText(100));
        }

        [Fact]
        public void Default_Mark_Tip_At_Origin_Text_Above_Line()
        {
            LevelMarkShape shape = ViewRules.DefaultMark("+3.600", 250);

            Assert.Equal(Vector2.Zero, shape.Triangle[0]);
            double top = shape.Triangle.Max(p => p.Y);
            Assert.True(top > 0);
            Assert.True(shape.TextPosition.Y > top);
            Segment2 line = shape.Lines.Single();
            Assert.Equal(top, line.Start.Y, 6);
            Assert.True(line.End.X - line.Start.X >= ViewRules.EstimateWidth("+3.600", 250));
        }

        [Fact]
        public void Title_Sits_Centered_Below_Grid()
        {
            AxisGrid grid = Grid();
            grid.BubbleBothEnds = true;
            PlanTitleLayout layout = ViewRules.PlanTitleLayout(grid, 300, 250, "MẶT BẰNG TẦNG 1", "TL 1:100");
            var (min, _) = ViewRules.GridBounds(grid, 300);

            Assert.Equal(4000, layout.TitleCenter.X, 6); // lưới đối xứng → giữa trục 1 và 3
            Assert.True(layout.TitleCenter.Y + (layout.TitleHeight / 2) < min.Y);
            Assert.True(layout.ScaleCenter.Y < layout.Underline.Start.Y);
            Assert.Equal(500, layout.TitleHeight, 6);
        }

        [Fact]
        public void Default_Mark_Position_Is_First_Bay_Center_And_Contains_Respects_Rotation()
        {
            AxisGrid grid = Grid();
            Assert.Equal(new Vector2(2000, 2500), ViewRules.DefaultMarkPosition(grid));

            var origin = new Vector2(100, 100);
            double angle = Math.PI / 2;
            var inside = origin + new Vector2(-2500, 2000); // (2000, 2500) cục bộ, xoay 90°
            Assert.True(ViewRules.Contains(grid, 300, origin, angle, inside));
            Assert.False(ViewRules.Contains(grid, 300, origin, angle, origin + new Vector2(20000, 0)));
            Assert.True(ViewRules.PlanStep(grid, 300) > 8000);

            // Phép thử tính sẵn khung bao (G1b) cho cùng kết quả với Contains trên chỗ đặt lưới.
            PlacedGrid placed = PlacedGrid.FromAxisGrid(grid);
            placed.OriginX = origin.X;
            placed.OriginY = origin.Y;
            placed.Angle = angle;
            Func<Vector2, bool> test = ViewRules.Containment(placed, 300);
            Assert.True(test(inside));
            Assert.False(test(origin + new Vector2(20000, 0)));
            Assert.True(ViewRules.Contains(placed, 300, inside));
        }

        [Fact]
        public void Plan_View_Round_Trips_Through_Envelope()
        {
            var view = new PlanView { LevelId = "L2", Scale = 100, OriginX = 5, OriginY = 6, Angle = 0.5, GridHandle = 1234 };

            PlanView back = ViewStorage.PlanViews.Unwrap(ViewStorage.PlanViews.Wrap(view));

            Assert.Equal(view.Id, back.Id);
            Assert.Equal("L2", back.LevelId);
            Assert.Equal(1234, back.GridHandle);
            Assert.True(ViewStorage.IsPlanView(ViewStorage.PlanViews.Wrap(view)));
            Assert.False(ViewStorage.IsLevelMark(ViewStorage.PlanViews.Wrap(view)));
        }

        [Fact]
        public void Custom_Mark_Scales_With_Drawing_Scale()
        {
            Assert.Equal(2, LevelMarkSymbol.InsertScale(50, 100), 9);
            Assert.Equal(1, LevelMarkSymbol.InsertScale(0, 100), 9);
        }
    }
}
