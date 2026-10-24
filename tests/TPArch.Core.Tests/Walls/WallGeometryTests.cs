using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallGeometryTests
    {
        [Fact]
        public void Left_Justified_Path_Is_Left_Edge()
        {
            WallShape shape = WallGeometry.Compute(Straight(4500, 110, WallJustification.Left));

            Assert.Equal(0, shape.LeftEdge[0].Y, 6);
            Assert.Equal(-110, shape.RightEdge[0].Y, 6);
            Assert.Equal(-55, shape.Axis[0].Y, 6);
        }

        [Fact]
        public void Center_Justified_Splits_Thickness()
        {
            WallShape shape = WallGeometry.Compute(Straight(4500, 110, WallJustification.Center));

            Assert.Equal(55, shape.LeftEdge[1].Y, 6);
            Assert.Equal(-55, shape.RightEdge[1].Y, 6);
            Assert.Equal(0, shape.Axis[1].Y, 6);
        }

        [Fact]
        public void Right_Justified_Path_Is_Right_Edge()
        {
            WallShape shape = WallGeometry.Compute(Straight(4500, 200, WallJustification.Right));

            Assert.Equal(200, shape.LeftEdge[0].Y, 6);
            Assert.Equal(0, shape.RightEdge[0].Y, 6);
        }

        [Fact]
        public void L_Shape_Center_Corners()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000) }, false, NewSettings());

            WallShape shape = WallGeometry.Compute(wall);

            Assert.True(shape.RightEdge[1].IsEqualTo(P(4100, -100)));
            Assert.True(shape.LeftEdge[1].IsEqualTo(P(3900, 100)));
            Assert.Equal(2, shape.EndCaps.Count);
        }

        [Fact]
        public void Closed_Rectangle_Has_Two_Loops_And_Ring_Area()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) }, true, NewSettings());

            WallShape shape = WallGeometry.Compute(wall);

            Assert.Equal(2, shape.HatchLoops.Count);
            Assert.Equal(4200.0 * 3200.0, System.Math.Abs(TPArch.Core.Geometry.Polyline2.SignedArea(shape.HatchLoops[0])), 3);
            Assert.Empty(shape.EndCaps);
            Assert.Equal((4200.0 * 3200.0) - (3800.0 * 2800.0), shape.PlanArea, 3);
        }

        [Fact]
        public void Open_Wall_Hatch_Area_Is_Length_Times_Thickness()
        {
            WallShape shape = WallGeometry.Compute(Straight(4500, 200, WallJustification.Center));
            Assert.Equal(4500.0 * 200.0, shape.PlanArea, 3);
        }

        [Fact]
        public void Finish_Lines_Sit_Outside_Edges()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center);
            wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
            wall.Finishes.Right = new WallFinish(FinishType.Outer, 20, true, 0);

            WallShape shape = WallGeometry.Compute(wall);

            Assert.Equal(115, shape.LeftFinish![0].Y, 6);
            Assert.Equal(-120, shape.RightFinish![0].Y, 6);
        }

        [Fact]
        public void No_Finish_Gives_Null_Lines()
        {
            WallShape shape = WallGeometry.Compute(Straight(3000, 110, WallJustification.Left));
            Assert.Null(shape.LeftFinish);
            Assert.Null(shape.RightFinish);
        }
    }
}
