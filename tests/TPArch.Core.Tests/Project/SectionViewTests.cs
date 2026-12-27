using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Khung mặt cắt (P2c-5, spec docs/specs/project/README.md "Khung mặt cắt").</summary>
    public class SectionViewTests
    {
        /// <summary>Trục dọc 1/2/3 tại x = 0 / 4000 / 8000, trục ngang A/B tại y = 0 / 5000.</summary>
        private static AxisGrid Grid()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 4000.0, 4000 }, GridNames.Numbers(3));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 5000.0 }, GridNames.Letters(2));
            return grid;
        }

        [Fact]
        public void Cut_Crosses_Axes_At_Real_Stations_And_Skips_Parallel_Ones()
        {
            var crossings = SectionRules.AxisCrossings(Grid(), new Vector2(-1000, 2500), new Vector2(9000, 2500));

            Assert.Equal(new[] { "1", "2", "3" }, crossings.Select(c => c.Name).ToArray());
            Assert.Equal(new[] { 1000.0, 5000, 9000 }, crossings.Select(c => System.Math.Round(c.Station, 6)).ToArray());
        }

        [Fact]
        public void Looking_Right_Mirrors_Drawing_X()
        {
            Assert.Equal(1000, SectionRules.DrawingX(1000, 10000, lookLeft: true), 9);
            Assert.Equal(9000, SectionRules.DrawingX(1000, 10000, lookLeft: false), 9);
        }

        [Fact]
        public void Layout_Has_Level_Lines_Axis_Dims_And_Storey_Dims()
        {
            var view = new SectionView { Name = "A", StartX = -1000, StartY = 2500, EndX = 9000, EndY = 2500 };
            var crossings = SectionRules.AxisCrossings(Grid(), view.Start, view.End);
            var levels = ProjectRules.Generate(0, new[] { 3600.0, 3300 }, -450);

            SectionLayout layout = SectionRules.Layout(view, crossings, levels, 250, 300, "TL 1:100");

            Assert.Equal(new[] { "-0.450", "±0.000", "+3.600", "+6.900" }, layout.Levels.Select(l => l.Cos).ToArray());
            Assert.Single(layout.Levels, l => l.IsZero);
            Assert.Equal(3, layout.Axes.Count);
            Assert.Equal(new[] { "4000", "4000", "8000", "450", "3600", "3300", "7350" }, layout.Dims.Select(d => d.Text).ToArray());
            Assert.Equal(7, layout.Dims.Select(d => d.Between).Distinct().Count()); // mỗi dim một tên: vẽ lại vẫn nhận ra
            Assert.Equal("MẶT CẮT A-A", layout.Title.Title);
            Assert.True(layout.Title.TitleCenter.Y < layout.Dims.Where(d => !d.Vertical).Min(d => d.A.Y));
            Assert.All(layout.Bubbles, b => Assert.True(b.Center.Y < -450));
        }

        [Fact]
        public void Scale_Of_Uses_Own_Else_Default_Else_100()
        {
            Assert.Equal(50, SectionRules.ScaleOf(new SectionView { Scale = 50 }, 100), 6);
            Assert.Equal(75, SectionRules.ScaleOf(new SectionView(), 75), 6);
            Assert.Equal(100, SectionRules.ScaleOf(new SectionView(), 0), 6);
        }

        [Fact]
        public void Own_Scale_Is_Zero_When_Equal_To_Default()
        {
            Assert.Equal(0, SectionRules.OwnScale(100, 100), 6);
            Assert.Equal(50, SectionRules.OwnScale(50, 100), 6);
            Assert.Equal(0, SectionRules.OwnScale(100, 0), 6);
            Assert.Equal(0, SectionRules.OwnScale(0, 100), 6);
        }

        /// <summary>Hình mới theo tỷ lệ của hình cùng loại vẽ gần nhất; hình đó theo Cài đặt thì hình mới cũng theo.</summary>
        [Fact]
        public void A_New_View_Takes_The_Scale_Of_The_Last_One_Of_Its_Kind()
        {
            var drawn = new[] { new SectionView { Scale = 25 }, new SectionView { Scale = 50 }, new SectionView { Scale = 100, Kind = SectionKinds.Elevation } };
            Assert.Equal((50, 100), (SectionRules.NewScale(drawn, false), SectionRules.NewScale(drawn, true)));
            Assert.Equal(0, SectionRules.NewScale(drawn.Take(2), true));
            Assert.Equal(0, SectionRules.NewScale(drawn.Append(new SectionView()), false));
        }

        [Fact]
        public void Names_And_Round_Trip()
        {
            Assert.Equal("A", SectionRules.NextName(new string[0]));
            Assert.Equal("C", SectionRules.NextName(new[] { "A", "b" }));

            var view = new SectionView { Name = "B", LookLeft = false, CutHandle = 9 };
            SectionView back = SectionStorage.Sections.Unwrap(SectionStorage.Sections.Wrap(view));
            Assert.False(back.LookLeft);
            Assert.Equal(9, back.CutHandle);
            Assert.True(SectionStorage.IsSection(SectionStorage.Sections.Wrap(view)));
            Assert.False(SectionStorage.IsCut(SectionStorage.Sections.Wrap(view)));
        }
    }
}
