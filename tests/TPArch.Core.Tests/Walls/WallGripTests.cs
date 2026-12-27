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

        [Fact]
        public void Dragging_An_End_Onto_The_Other_End_Closes_The_Wall()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(5000, 0), P(5000, 4000), P(0, 4000), P(0, 1500) }, false, NewSettings());
            wall.Openings.Add(new WallOpening { Id = "d", Station = 2000, Width = 900, Height = 2100 });

            Assert.False(WallGripRules.CloseLoop(wall));
            WallGripRules.MoveVertex(wall, 4, P(0, 0));

            Assert.True(WallGripRules.CloseLoop(wall));
            Assert.True(wall.Closed);
            Assert.Equal(4, wall.Path.Count);
            Assert.Equal(2000, wall.Openings[0].Station, 6);
            Assert.Empty(WallValidator.Validate(wall));
        }

        [Fact]
        public void Closing_A_Short_Gap_Moves_The_Corner_But_Not_The_Door()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(150, 0), P(5000, 0), P(5000, 4000), P(0, 4000), P(0, 120) }, false, NewSettings());
            wall.Openings.Add(new WallOpening { Id = "d", Station = 2000, Width = 900, Height = 2100 }); // tâm cửa x = 2150

            wall.NoJoin = true;
            Assert.False(WallGripRules.CloseLoop(wall, 200)); // tường tắt trim giao: chỉ khép khi hai đầu trùng nhau
            wall.NoJoin = false;
            Assert.True(WallGripRules.CloseLoop(wall, 200));

            Assert.Equal(0, wall.Path[0].X, 6);
            Assert.Equal(2150, wall.Openings[0].Station, 6);
        }
    }
}
