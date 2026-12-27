using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Trích đoạn (P2c-4, spec docs/specs/project/README.md "Trích đoạn").</summary>
    public class DetailViewTests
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
        public void Small_Region_Keeps_Only_Axes_Crossing_It()
        {
            var axes = DetailRules.ClipAxes(Grid(), new Vector2(4000, 2500), 0, 3000, 2000);

            ClippedAxis only = Assert.Single(axes);
            Assert.Equal("2", only.Name);
            Assert.True(only.Vertical);
            Assert.Equal(0, only.Line.Start.X, 6);
            Assert.Equal(2000, only.Line.Vector.Length, 6); // cắt đúng chiều cao vùng
        }

        [Fact]
        public void Layout_Magnifies_But_Dims_Show_Real_Distances()
        {
            var view = new DetailView { Name = "TĐ1", CenterX = 4000, CenterY = 2500, Width = 9000, Height = 6000, PlanScale = 100, DetailScale = 25 };
            var axes = DetailRules.ClipAxes(Grid(), view.Center, 0, view.Width, view.Height);
            Assert.Equal(5, axes.Count);

            DetailLayout layout = DetailRules.Layout(view, axes, 250, 300, "TL 1:25");

            Assert.Equal(4, view.Magnification, 9);
            Assert.Equal(new[] { "4000", "4000", "8000", "5000" }, layout.Dims.Select(d => d.Text).ToArray());
            Assert.Equal(-16000, layout.Dims[0].A.X, 6); // trục 1 ở x = −4000 thật → −16000 sau phóng
            Assert.Equal(36000, layout.Border[0].Vector.Length, 6); // viền = 9000 × 4
            Assert.Equal(5, layout.Bubbles.Count);
            Assert.All(layout.Bubbles.Where(b => b.Name.Length == 1 && char.IsDigit(b.Name[0])), b => Assert.True(b.Center.Y < -12000));
            Assert.Equal("TRÍCH ĐOẠN TĐ1", layout.Title.Title);
            Assert.True(layout.Title.TitleCenter.Y < layout.Dims.Min(d => d.A.Y));
        }

        [Fact]
        public void Rotated_Region_Uses_Local_Frame()
        {
            AxisGrid grid = Grid();
            grid.Angle = System.Math.PI / 2;
            Vector2 center = DetailRules.ToWorld(new Vector2(4000, 2500), Vector2.Zero, grid.Angle);

            var axes = DetailRules.ClipAxes(grid, center, grid.Angle, 3000, 2000);

            Assert.Equal("2", Assert.Single(axes).Name);
            Assert.Equal(4, DetailRules.Corners(center, grid.Angle, 3000, 2000).Count);
        }

        [Fact]
        public void Next_Name_And_Clip()
        {
            Assert.Equal("TĐ1", DetailRules.NextName(new string[0]));
            Assert.Equal("TĐ4", DetailRules.NextName(new[] { "TĐ1", "TĐ3", "khác" }));
            Assert.False(DetailRules.Clip(new Vector2(-10, 5), new Vector2(10, 5), 2, 2, out _));
            Assert.True(DetailRules.Clip(new Vector2(-10, 0), new Vector2(10, 0), 2, 2, out Segment2 s));
            Assert.Equal(4, s.Vector.Length, 9);
        }

        [Theory]
        [InlineData(100, 25)]
        [InlineData(50, 10)]
        [InlineData(75, 15)]
        [InlineData(200, 50)]
        [InlineData(1000, 100)]
        [InlineData(3, 1)]
        [InlineData(0, 1)]
        public void First_Detail_Gets_An_Even_Scale(double plan, double expected)
        {
            Assert.Equal(expected, DetailRules.NewScale(new DetailView[0], plan));
        }

        [Fact]
        public void New_Detail_Keeps_The_Last_Used_Scale()
        {
            var drawn = new[] { new DetailView { DetailScale = 20 }, new DetailView { DetailScale = 5 }, new DetailView { DetailScale = 0 } };
            Assert.Equal(5, DetailRules.NewScale(drawn, 100));
        }

        [Fact]
        public void Detail_Round_Trips()
        {
            var view = new DetailView { Name = "TĐ2", Width = 3000, Height = 2000, DetailScale = 20, BoundaryHandle = 77 };
            DetailView back = DetailStorage.Details.Unwrap(DetailStorage.Details.Wrap(view));
            Assert.Equal("TĐ2", back.Name);
            Assert.Equal(20, back.DetailScale, 9);
            Assert.Equal(77, back.BoundaryHandle);
            Assert.True(DetailStorage.IsDetail(DetailStorage.Details.Wrap(view)));
        }

        [Fact]
        public void Frame_Scale_Uses_Plan_Scale_Else_Default()
        {
            Assert.Equal(100, DetailRules.FrameScale(new DetailView { PlanScale = 100, DetailScale = 25 }, 50), 6);
            Assert.Equal(50, DetailRules.FrameScale(new DetailView { PlanScale = 0 }, 50), 6);
            Assert.Equal(100, DetailRules.FrameScale(new DetailView { PlanScale = 0 }, 0), 6);
        }

        [Fact]
        public void Dim_Length_Factor_Undoes_Magnification()
        {
            Assert.Equal(0.25, DetailRules.DimLengthFactor(new DetailView { PlanScale = 100, DetailScale = 25 }), 6);
            Assert.Equal(0.5, DetailRules.DimLengthFactor(new DetailView { PlanScale = 50, DetailScale = 25 }), 6);
            Assert.Equal(1, DetailRules.DimLengthFactor(new DetailView { PlanScale = 0 }), 6);
        }

        [Fact]
        public void Copy_Ratio_Makes_Copied_Text_Frame_Sized()
        {
            // Mặt bằng 1:100, trích đoạn 1:25 trong khung 1:100: phóng 4 → chữ chép thu 0,25 → cỡ như mặt bằng.
            var view = new DetailView { PlanScale = 100, DetailScale = 25 };
            Assert.Equal(0.25, DetailRules.CopyRatio(view, 100), 6);
            Assert.Equal(1, DetailRules.CopyRatio(view, 100) * view.Magnification, 6);

            // Tầng 1:50 nhưng khung 1:100: chữ chép (cỡ 1:50) sau phóng phải bằng cỡ 1:100.
            Assert.Equal(2, DetailRules.CopyRatio(view, 50) * view.Magnification, 6);
            Assert.Equal(1, DetailRules.CopyRatio(new DetailView { PlanScale = 0 }, 100), 6);
        }
    }
}
