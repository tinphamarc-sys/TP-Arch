using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class DeployDimCoverTests
    {
        private static readonly Vector2 X = new Vector2(1, 0);

        private static DimSpan Horizontal(double from, double to, double row = 0) => new DimSpan(new Vector2(from, -500), new Vector2(to, -500), X, new Vector2((from + to) / 2, row));

        private static List<int>? Overlap(double from, double to, List<DimSpan> others) =>
            DeployDimCover.Overlap(new Vector2(from, 0), new Vector2(to, 0), new Vector2((from + to) / 2, 0), others);

        [Fact]
        public void User_Split_Dims_On_The_Row_Block_The_Tool_Dim()
        {
            // Hành lang T3 (thử 16/12): dim tool 2700 (0..2700) mà người dùng đã tự dim 300 · 1200 · 450 · 450 từ 300 tới 2700 cùng hàng.
            var others = new List<DimSpan> { Horizontal(300, 600), Horizontal(600, 1800), Horizontal(1800, 2250), Horizontal(2250, 2700) };

            Assert.Equal(new[] { 0, 1, 2, 3 }, Overlap(0, 2700, others));
        }

        [Fact]
        public void Merged_User_Dim_Blocks_Every_Tool_Dim_Under_It()
        {
            var others = new List<DimSpan> { Horizontal(0, 2700) };

            Assert.NotNull(Overlap(0, 300, others));
            Assert.NotNull(Overlap(300, 1500, others));
        }

        [Fact]
        public void Touching_End_To_End_Is_Not_An_Overlap()
        {
            // Dim tool kề dim người dùng (chung mốc, kể cả bắt điểm lệch 3 mm) → vẫn vẽ.
            var others = new List<DimSpan> { Horizontal(0, 1003), Horizontal(2997, 4000) };

            Assert.Null(Overlap(1000, 3000, others));
        }

        [Fact]
        public void Snap_Error_Under_Four_Millimetres_Is_The_Same_Row()
        {
            var others = new List<DimSpan> { Horizontal(3, 1002, row: 3) };
            var otherRow = new List<DimSpan> { Horizontal(0, 2000, row: 6) };

            Assert.NotNull(Overlap(0, 2000, others));
            Assert.Null(Overlap(0, 2000, otherRow));
        }

        [Fact]
        public void Other_Direction_Does_Not_Block()
        {
            var vertical = new List<DimSpan> { new DimSpan(new Vector2(0, 0), new Vector2(0, 2700), new Vector2(0, 1), new Vector2(0, 0)) };

            Assert.Null(Overlap(0, 2700, vertical));
            Assert.Null(Overlap(0, 2700, new List<DimSpan>()));
        }

        [Fact]
        public void Reversed_Tool_Dim_And_Opposite_User_Dim_Still_Match()
        {
            var others = new List<DimSpan> { new DimSpan(new Vector2(2700, -500), new Vector2(0, -500), new Vector2(-1, 0), new Vector2(0, 0)) };

            Assert.NotNull(DeployDimCover.Overlap(new Vector2(2700, 0), new Vector2(0, 0), new Vector2(1350, 0), others));
        }
    }
}
