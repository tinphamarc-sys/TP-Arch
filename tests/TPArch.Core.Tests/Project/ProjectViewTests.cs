using System;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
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

        [Theory]
        [InlineData("+3.600", 250)]
        [InlineData("±0.000", 125)]
        [InlineData("?", 500)]
        public void A_Mark_Drawn_By_The_Tool_Is_Recognised_Until_The_User_Changes_It(string text, double height)
        {
            LevelMarkShape drawn = ViewRules.DefaultMark(text, height);
            Assert.True(ViewRules.IsToolMark(drawn));
            Assert.True(drawn.SameShape(ViewRules.DefaultMark(new string('8', text.Length), height))); // chữ khác, cùng độ dài: cùng hình
            Assert.False(drawn.SameShape(ViewRules.DefaultMark(text + "0", height)));
            Assert.False(drawn.SameShape(ViewRules.DefaultMark(text, height * 2)));

            LevelMarkShape longer = ViewRules.DefaultMark(text, height);
            longer.Lines[0] = new Segment2(longer.Lines[0].Start, longer.Lines[0].End + new Vector2(30, 0));
            Assert.False(ViewRules.IsToolMark(longer));

            LevelMarkShape lifted = ViewRules.DefaultMark(text, height);
            lifted.TextPosition += new Vector2(0, 5);
            Assert.False(ViewRules.IsToolMark(lifted));

            LevelMarkShape flat = ViewRules.DefaultMark(text, height);
            flat.Triangle[0] = new Vector2(0, 20);
            Assert.False(ViewRules.IsToolMark(flat));

            LevelMarkShape two = ViewRules.DefaultMark(text, height);
            two.Lines.Add(two.Lines[0]);
            Assert.False(ViewRules.IsToolMark(two));
        }

        [Fact]
        public void A_Title_Drawn_By_The_Tool_Is_Recognised_Until_The_User_Changes_It()
        {
            PlanTitleLayout Drawn() => ViewRules.PlanTitleLayout(new Vector2(-500, -700), new Vector2(9000, 8000), 250, "MẶT BẰNG TẦNG 1", "TL 1:100", 1200);
            Assert.True(ViewRules.IsToolTitle(Drawn()));
            Assert.Equal(4250, Drawn().TitleCenter.X, 9);
            Assert.Equal(-700 - 1200 - 1000, Drawn().TitleCenter.Y, 9);
            Assert.Equal(Drawn().Underline.Start.Y - 60, Drawn().SecondLine.Start.Y, 9);

            PlanTitleLayout elsewhere = ViewRules.PlanTitleAt(new Vector2(100, 200), 250, "MẶT BẰNG TẦNG 1", "TL 1:50");
            Assert.True(ViewRules.IsToolTitle(elsewhere));
            Assert.False(elsewhere.SameShape(Drawn()));

            PlanTitleLayout moved = Drawn();
            moved.ScaleCenter += new Vector2(300, 0);
            Assert.False(ViewRules.IsToolTitle(moved));

            PlanTitleLayout taller = Drawn();
            taller.TitleHeight = 600;
            Assert.False(ViewRules.IsToolTitle(taller));

            PlanTitleLayout wider = Drawn();
            wider.Underline = new Segment2(wider.Underline.Start, wider.Underline.End + new Vector2(100, 0));
            Assert.False(ViewRules.IsToolTitle(wider));
            Assert.False(ViewRules.IsToolTitle(new PlanTitleLayout()));

            PlanTitleLayout old = Drawn(); // bản vẽ trước 26/12: gạch chân 0,75 × cao mỗi chữ, ngắn hơn chữ hoa
            double half = ViewRules.EstimateWidth("MẶT BẰNG TẦNG 1", old.TitleHeight) / 2;
            old.Underline = new Segment2(new Vector2(old.TitleCenter.X - half, old.Underline.Start.Y), new Vector2(old.TitleCenter.X + half, old.Underline.Start.Y));
            Assert.True(ViewRules.IsToolTitle(old));
            Assert.False(old.SameShape(Drawn()));
        }

        [Fact]
        public void Title_Follows_The_Grid_Unless_The_User_Moved_It_Too()
        {
            var before = new BlockPose(new Vector2(1000, 2000));
            var after = new BlockPose(new Vector2(4000, 2500), Math.PI / 2);

            // Chưa ai dời tên: theo lưới.
            PlanarMap follow = ViewRules.TitleFollow(before, before, before, after)!;
            Assert.True(follow.Apply(before.At).DistanceTo(after.At) < 1e-6);
            Assert.True(follow.Apply(before.At + new Vector2(500, 0)).DistanceTo(after.At + new Vector2(0, 500)) < 1e-6);

            // Người dùng đã dời, phóng riêng từ trước: vẫn theo lưới, giữ đúng khoảng đã đặt.
            var placed = new BlockPose(new Vector2(1300, 1900), 0, 1.5, 1.5);
            follow = ViewRules.TitleFollow(placed, placed, before, after)!;
            Assert.True(follow.Apply(placed.At).DistanceTo(new Vector2(4100, 2800)) < 1e-6);
            Assert.Equal(1, follow.Factor, 9);
            Assert.False(follow.Mirrored);

            // Vừa dời tên cùng cả mặt bằng: đã ở đúng chỗ.
            Assert.Null(ViewRules.TitleFollow(after, before, before, after));

            // Lưới đứng yên, dời riêng tên: để yên.
            Assert.Null(ViewRules.TitleFollow(placed, before, before, before));

            // Bản vẽ cũ không có vân tay: theo lưới.
            Assert.NotNull(ViewRules.TitleFollow(before, null, before, after));
            Assert.Null(ViewRules.TitleFollow(before, null, before, before));
        }

        [Fact]
        public void Mark_Keeps_The_Size_The_User_Gave_It()
        {
            var mark = new LevelMark();
            Assert.Equal(1, ViewRules.MarkFactor(mark, 1, 1), 9); // bản vẽ cũ, mẫu của tool
            Assert.Equal(2, ViewRules.MarkFactor(mark, 2, -1), 9); // bản vẽ cũ, đã lật: đổi tỷ lệ thì chỉ nhân thêm
            Assert.Equal(1, ViewRules.MarkFactor(mark, 2, 0), 9);

            mark.DrawnScale = 2;
            Assert.Equal(1, ViewRules.MarkFactor(mark, 2, 7), 9); // người dùng phóng 3,5 lần: không đụng tới
            Assert.Equal(0.5, ViewRules.MarkFactor(mark, 1, 7), 9);

            mark.DrawnHeight = 250;
            mark.Scale = 50;
            LevelMark back = ViewStorage.LevelMarks.Unwrap(ViewStorage.LevelMarks.Wrap(mark));
            Assert.Equal(50, back.Scale, 9);
            Assert.Equal(2, back.DrawnScale, 9);
            Assert.Equal(250, back.DrawnHeight, 9);
            Assert.DoesNotContain("drawn", ViewStorage.LevelMarks.Wrap(new LevelMark()).Payload);
            Assert.DoesNotContain("scale", ViewStorage.LevelMarks.Wrap(new LevelMark()).Payload);
            Assert.DoesNotContain("drawn", ViewStorage.PlanViews.Wrap(new PlanView()).Payload);
        }

        [Fact]
        public void Custom_Mark_Scales_With_Drawing_Scale()
        {
            Assert.Equal(2, LevelMarkSymbol.InsertScale(50, 100), 9);
            Assert.Equal(1, LevelMarkSymbol.InsertScale(0, 100), 9);
        }
    }
}
