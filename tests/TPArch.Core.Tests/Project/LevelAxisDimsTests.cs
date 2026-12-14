using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>14/12: dim ảo giữa các trục cos, điểm kéo / nét gióng ở mép ngoài ký hiệu, tỷ lệ kiểu nét như lưới trục.</summary>
    public class LevelAxisDimsTests
    {
        private static readonly Vector2 Up = new Vector2(0, 1);

        private static LevelAxisEnds Axis(string id, double y, double x0 = 0, double x1 = 10000, double startReach = 0) =>
            new LevelAxisEnds(id, new Segment2(new Vector2(x0, y), new Vector2(x1, y)), false, false, startReach);

        [Fact]
        public void Dims_Go_To_Nearest_Level_Below_And_Above()
        {
            var axes = new List<LevelAxisEnds> { Axis("t1", 0), Axis("t2", 3600), Axis("t3", 6900), Axis("mai", 13600) };

            List<TempDim> dims = LevelAxisDims.For(axes, "t2", Up);

            Assert.Equal(2, dims.Count);
            TempDim below = dims.Single(d => d.Segment == LevelAxisDims.Below);
            TempDim above = dims.Single(d => d.Segment == LevelAxisDims.Above);
            Assert.Equal(3600, below.Value, 6);
            Assert.Equal("t1", below.Target);
            Assert.Equal(3300, above.Value, 6);
            Assert.Equal("t3", above.Target);
            Assert.Equal(new Vector2(5000, 3600), below.From); // giữa nét đang chọn
            Assert.Equal(new Vector2(5000, 0), below.To);
            Assert.Equal(new Vector2(5000, 6900), above.To);
        }

        [Fact]
        public void Top_And_Bottom_Levels_Get_One_Dim_And_Lone_Or_Skewed_Axis_None()
        {
            var axes = new List<LevelAxisEnds> { Axis("t1", 0), Axis("t2", 3600) };
            Assert.Equal(LevelAxisDims.Above, LevelAxisDims.For(axes, "t1", Up).Single().Segment);
            Assert.Equal(LevelAxisDims.Below, LevelAxisDims.For(axes, "t2", Up).Single().Segment);

            Assert.Empty(LevelAxisDims.For(new List<LevelAxisEnds> { Axis("t1", 0) }, "t1", Up));
            var skew = new List<LevelAxisEnds> { Axis("t1", 0), new LevelAxisEnds("x", new Segment2(new Vector2(0, 3000), new Vector2(1000, 4000)), false, false) };
            Assert.Empty(LevelAxisDims.For(skew, "t1", Up)); // nét xiên không phải trục cos song song
            Assert.Empty(LevelAxisDims.For(axes, "khong-co", Up));
        }

        [Fact]
        public void Axis_Drawn_Right_To_Left_Still_Knows_Below_From_Above()
        {
            var axes = new List<LevelAxisEnds> { Axis("t1", 0, 10000, 0), Axis("t2", 3600, 10000, 0), Axis("t3", 6900, 10000, 0) };
            List<TempDim> dims = LevelAxisDims.For(axes, "t2", Up);
            Assert.Equal("t1", dims.Single(d => d.Segment == LevelAxisDims.Below).Target);
            Assert.Equal("t3", dims.Single(d => d.Segment == LevelAxisDims.Above).Target);
        }

        [Fact]
        public void Typed_Gap_Moves_Only_The_Selected_Level()
        {
            var below = new TempDim(TempDimKind.WallSide, Vector2.Zero, Vector2.Zero, 3600, "t1", LevelAxisDims.Below);
            var above = new TempDim(TempDimKind.WallSide, Vector2.Zero, Vector2.Zero, 3300, "t3", LevelAxisDims.Above);

            Assert.Equal(3900, LevelAxisDims.NewCos(3600, below, 3900)!.Value, 6); // cách tầng dưới 3900 → lên 300
            Assert.Equal(3900, LevelAxisDims.NewCos(3600, above, 3000)!.Value, 6); // cách tầng trên 3000 → lên 300
            Assert.Null(LevelAxisDims.NewCos(3600, below, 0));
            Assert.Null(LevelAxisDims.NewCos(3600, below, -5));
        }

        [Fact]
        public void Reach_Is_How_Far_Mark_Sticks_Out_Past_Line_End()
        {
            var line = new Segment2(new Vector2(0, 0), new Vector2(10000, 0));
            // Ký hiệu đầu trái (vạch cos chạy sang trái 1205 mm ở 1/100), khung bao từ x −1205 tới 245.
            Assert.Equal(1205, LevelAxisDims.Reach(line, false, new Vector2(-1205, 0), new Vector2(245, 725)), 6);
            Assert.Equal(1205, LevelAxisDims.Reach(line, true, new Vector2(10000 - 245, 0), new Vector2(11205, 725)), 6);
            Assert.Equal(0, LevelAxisDims.Reach(line, false, new Vector2(100, 0), new Vector2(500, 500)), 6); // ký hiệu nằm trong nét → điểm kéo ở đầu nét
        }

        [Fact]
        public void Grip_And_Guide_Sit_At_Outer_Edge_Of_Mark()
        {
            var axes = new List<LevelAxisEnds> { Axis("t1", 0, startReach: 1205), Axis("t2", 3600, startReach: 1205), Axis("t3", 6900, startReach: 1205) };

            Assert.Equal(new Vector2(-1205, 3600), axes[1].Grip(false));
            Assert.Equal(new Vector2(10000, 3600), axes[1].Grip(true)); // đầu phải không ký hiệu → đầu nét
            Segment2 guide = LevelAxisAlignment.Guide(axes, "t2", false)!.Value;
            Assert.Equal(-1205, guide.Start.X, 6);
            Assert.Equal(-1205, guide.End.X, 6);
            Assert.Equal(0, System.Math.Min(guide.Start.Y, guide.End.Y), 6);
            Assert.Equal(6900, System.Math.Max(guide.Start.Y, guide.End.Y), 6);
            Assert.Equal(2, LevelAxisAlignment.Aligned(axes, "t2", false).Count - 1); // thẳng hàng vẫn theo đầu nét
        }

        [Fact]
        public void Linetype_Scale_Follows_Scale_Like_Grid_And_Old_Axes_Get_It_Once()
        {
            Assert.Equal(100, GridScales.LinetypeScale(100, 1), 6);
            Assert.Equal(50, GridScales.LinetypeScale(100, 2), 6);
            Assert.Equal(1, GridScales.LinetypeScale(0, 1), 6);

            Assert.True(LevelAxisRules.NeedsLinetypeFix(new LevelAxis { LayerVersion = 1 }));
            Assert.False(LevelAxisRules.NeedsLinetypeFix(new LevelAxis { LayerVersion = LevelAxisRules.LayerVersion }));
            Assert.False(LevelAxisRules.NeedsLayerFix(new LevelAxis { Cos = 0, LayerVersion = 1 }, onTextLayer: true)); // bản 1 đã chuyển layer — không chuyển lại
        }
    }
}
