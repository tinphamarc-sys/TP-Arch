using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallQuantitiesTests
    {
        [Fact]
        public void Masonry_Volume_Is_L_T_H()
        {
            WallQuantities q = WallQuantities.Compute(Straight(4500, 200, WallJustification.Center, 3600));
            Assert.Equal(3.24, WallQuantities.ToCubicMeters(q.MasonryVolume), 9);
        }

        [Fact]
        public void Full_Height_Finish_Uses_Wall_Height()
        {
            Wall wall = Straight(4500, 110, WallJustification.Left, 3200);
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);

            Assert.Equal(14.4, WallQuantities.ToSquareMeters(WallQuantities.Compute(wall).LeftFinishArea), 9);
        }

        [Fact]
        public void Partial_Finish_Uses_Finish_Height()
        {
            Wall wall = Straight(4500, 110, WallJustification.Left, 3200);
            wall.Finishes.Right = new WallFinish(FinishType.Outer, 15, false, 2700);

            Assert.Equal(12.15, WallQuantities.ToSquareMeters(WallQuantities.Compute(wall).RightFinishArea), 9);
        }

        [Fact]
        public void Finish_Height_Is_Capped_By_Wall_Height()
        {
            Assert.Equal(3200, WallQuantities.FinishHeight(new WallFinish(FinishType.Outer, 15, false, 4000), 3200), 9);
        }

        [Fact]
        public void Top_Finish_Is_L_Times_T()
        {
            Wall wall = Straight(4500, 110, WallJustification.Left);
            wall.Finishes.Top = new WallFinish(FinishType.Inner, 15, true, 0);

            Assert.Equal(0.495, WallQuantities.ToSquareMeters(WallQuantities.Compute(wall).TopFinishArea), 9);
        }

        [Fact]
        public void No_Finish_Is_Zero()
        {
            Assert.Equal(0, WallQuantities.Compute(Straight(4500, 110, WallJustification.Left)).TotalFinishArea);
        }

        [Fact]
        public void Length_Uses_Axis_Of_L_Shape()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Left, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000) }, false, NewSettings());

            WallQuantities q = WallQuantities.Compute(wall);

            // Vẽ từ mép trái: tim lệch 100 về bên phải → góc tim (4100, -100): 4100 + 3100.
            Assert.Equal(7200, q.Length, 6);
            Assert.Equal(2, q.SegmentLengths.Count);
        }
    }
}
