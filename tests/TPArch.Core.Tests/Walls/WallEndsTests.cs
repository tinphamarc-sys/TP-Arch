using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallEndsTests
    {
        private static Wall Between(double x0, double y0, double x1, double y1)
        {
            Wall wall = Straight(1000, 100, WallJustification.Center);
            wall.Path[0].X = x0;
            wall.Path[0].Y = y0;
            wall.Path[1].X = x1;
            wall.Path[1].Y = y1;
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            return wall;
        }

        [Fact]
        public void Horizontal_Wall_Uses_Left_Right_And_Maps_Low_To_Left_End()
        {
            Wall drawnLeftward = Between(3000, 0, 0, 0);

            Assert.Equal(("Trái", "Phải"), WallEnds.Labels(drawnLeftward));
            Assert.False(WallEnds.StartIsLow(drawnLeftward));          // vẽ từ phải sang trái: điểm đầu là đầu phải

            WallEnds.SetCoat(drawnLeftward, low: true, on: false);      // tắt đầu Trái = điểm cuối đường vẽ
            Assert.True(drawnLeftward.NoEndCoat);
            Assert.False(drawnLeftward.NoStartCoat);
            Assert.False(WallEnds.CoatOn(drawnLeftward, low: true));
            Assert.True(WallEnds.CoatOn(drawnLeftward, low: false));
        }

        [Fact]
        public void Vertical_Wall_Uses_Bottom_Top()
        {
            Wall up = Between(0, 0, 0, 3000);

            Assert.Equal(("Dưới", "Trên"), WallEnds.Labels(up));
            Assert.True(WallEnds.StartIsLow(up));
            WallEnds.SetCoat(up, low: false, on: false);
            Assert.True(up.NoEndCoat);
        }

        [Fact]
        public void HasEndCoat_Needs_Open_Wall_With_Plaster()
        {
            Wall wall = Between(0, 0, 3000, 0);
            Assert.True(WallEnds.HasEndCoat(wall));

            wall.Finishes.Left = new WallFinish(FinishType.None, 15, true, 0);
            Assert.False(WallEnds.HasEndCoat(wall));
        }

        [Fact]
        public void Move_Grip_Sits_At_Middle_Of_Centerline_Unless_A_Door_Is_There()
        {
            Wall wall = Straight(4000, 200, WallJustification.Left);   // thân lệch trái đường vẽ: tim cách đường vẽ 100

            Vector2? grip = WallGripRules.MoveGripPoint(wall);
            Assert.NotNull(grip);
            Assert.Equal(2000, grip!.Value.X, 6);
            Assert.Equal(wall.CenterOffset, grip.Value.Y, 6);

            wall.Openings.Add(new WallOpening { Id = "d", Station = 2000, Width = 900 });
            Vector2? shifted = WallGripRules.MoveGripPoint(wall);
            Assert.True(System.Math.Abs(shifted!.Value.X - 2000) >= 450 + 200 - 1e-6); // ra ngoài mép cửa
            Assert.Equal(wall.CenterOffset, shifted.Value.Y, 6);
        }
    }
}
