using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class WallGripTests
    {
        private static Wall WallWithDoor()
        {
            Wall wall = new WallTemplate { Thickness = 110 }.CreateWall(new[] { P(0, 0), P(5000, 0) }, false, NewSettings());
            wall.Openings.Add(new OpeningTemplate { Width = 900 }.CreateOpening(3000, OpeningHinge.Start, OpeningSwing.Left));
            return wall;
        }

        [Fact]
        public void MoveVertex_Start_Keeps_Door_In_Place()
        {
            Wall wall = WallWithDoor();

            Assert.True(WallGripRules.MoveVertex(wall, 0, P(-1000, 0)));

            Assert.Equal(-1000, wall.Path[0].X, 6);
            Assert.Equal(4000, wall.Openings[0].Station, 6);
        }

        [Fact]
        public void MoveVertex_End_Shortens_Wall()
        {
            Wall wall = WallWithDoor();

            WallGripRules.MoveVertex(wall, 1, P(4000, 0));

            Assert.Equal(4000, WallGripRules.FrameOf(wall).Total, 6);
            Assert.Equal(3000, wall.Openings[0].Station, 6);
        }

        [Fact]
        public void MoveOpening_Projects_And_Clamps()
        {
            Wall wall = WallWithDoor();
            string id = wall.Openings[0].Id;

            WallGripRules.MoveOpening(wall, id, P(1200, 800));
            Assert.Equal(1200, wall.Openings[0].Station, 6);

            WallGripRules.MoveOpening(wall, id, P(6000, 0));
            Assert.Equal(5000 - 450, wall.Openings[0].Station, 6);
        }
    }
}
