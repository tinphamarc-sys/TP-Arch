using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    public class DoorGripDragTests
    {
        private static readonly OpeningSnapOptions Step10 = new OpeningSnapOptions { Step = 10 };

        private static Wall NewWall(Vector2 a, Vector2 b, params double[] stations)
        {
            Wall wall = new WallTemplate { Thickness = 110 }.CreateWall(new[] { a, b }, false, NewSettings());
            foreach (double station in stations)
            {
                wall.Openings.Add(new OpeningTemplate { Width = 900 }.CreateOpening(station, OpeningHinge.Start, OpeningSwing.Left));
            }

            return wall;
        }

        private static Vector2 Center(DoorDrop drop) =>
            WallGripRules.PointAtStation(WallGripRules.FrameOf(drop.Host), drop.Opening.Station, drop.Host.CenterOffset)!.Value;

        [Fact]
        public void Slide_Stops_At_The_Next_Door_Then_Jumps_Over_It()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 2000, 5000);
            WallOpening moving = wall.Openings[1];

            WallGripRules.MoveOpening(wall, moving.Id, P(2400, 0));
            Assert.Equal(2900, moving.Station, 6); // sát mép phải cửa đứng yên

            WallGripRules.MoveOpening(wall, moving.Id, P(1900, 0));
            Assert.Equal(1100, moving.Station, 6); // con trỏ qua nửa bên kia → sang trái
            Assert.Empty(WallValidator.Validate(wall));
        }

        [Fact]
        public void Slide_Skips_A_Gap_That_Is_Too_Narrow()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 1000, 5000);
            WallOpening moving = wall.Openings[1];

            WallGripRules.MoveOpening(wall, moving.Id, P(200, 0)); // trái cửa kia chỉ còn 550

            Assert.Equal(1900, moving.Station, 6);
        }

        [Fact]
        public void Slide_On_A_Bent_Wall_Goes_Round_The_Corner()
        {
            Wall wall = new WallTemplate { Thickness = 110 }.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 4000) }, false, NewSettings());
            wall.Openings.Add(new OpeningTemplate { Width = 900 }.CreateOpening(2000, OpeningHinge.Start, OpeningSwing.Left));

            WallGripRules.MoveOpening(wall, wall.Openings[0].Id, P(4000, 100));

            Assert.Empty(WallValidator.Validate(wall));
            Assert.InRange(wall.Openings[0].Station, 4000 + 450, 4000 + 600); // sát nách, bên đoạn đứng
        }

        [Fact]
        public void No_Gap_Wide_Enough_Gives_Null()
        {
            Wall wall = NewWall(P(0, 0), P(1500, 0), 700);
            WallOpening other = new OpeningTemplate { Width = 900 }.CreateOpening(0, OpeningHinge.Start, OpeningSwing.Left);

            Assert.Null(WallGripRules.NearestFit(wall, other, 100));
        }

        [Fact]
        public void Far_From_Every_Wall_The_Door_Stands_At_The_Cursor()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 2000);

            DoorDrop drop = DoorGripDrag.Drop(wall, wall.Openings[0].Id, new List<Wall>(), P(3000, 2500), 100, Step10)!;

            Assert.True(drop.Standing);
            Assert.True(Center(drop).IsEqualTo(P(3000, 2500), 1e-6));
            Assert.True(drop.Shift.IsEqualTo(P(3000, 2500) - OpeningObjects.Anchor(wall, wall.Openings[0])!.Value.Point, 1e-6));
            Assert.Single(wall.Openings); // chỉ xem trước: tường gốc chưa đổi
        }

        [Fact]
        public void Near_Another_Wall_The_Door_Snaps_Onto_It_And_Keeps_Its_Side()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 2000);
            Wall other = NewWall(P(8000, 4000), P(0, 4000)); // vẽ ngược chiều

            DoorDrop drop = DoorGripDrag.Drop(wall, wall.Openings[0].Id, new[] { other }, P(3003, 4090), 100, Step10)!;

            Assert.False(drop.Standing);
            Assert.Equal(3000, Center(drop).X, 6); // tròn bước tính từ nách
            Assert.Equal(OpeningHinge.End, drop.Opening.Hinge); // hình trên bản vẽ giữ nguyên nên dữ liệu đổi đầu
            Assert.Equal(OpeningSwing.Right, drop.Opening.Swing);
            Assert.Empty(other.Openings); // chỉ xem trước
        }

        [Fact]
        public void Dropping_Gives_The_Same_Wall_And_Place_As_The_Preview()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 2000);
            Wall other = NewWall(P(6000, 1000), P(6000, 7000));

            DoorDrop drop = DoorGripDrag.Drop(wall, wall.Openings[0].Id, new[] { other }, P(6120, 3004), 100, Step10)!;

            FreeDoor door = FreeDoor.CreateNew(wall.Openings[0].Clone(), wall.Thickness);
            (Vector2 from, double angle) = OpeningObjects.Anchor(wall, wall.Openings[0])!.Value;
            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(new[] { other }, door, FreeDoors.Placed(door, from + drop.Shift, angle, 1, 1, 0), out int _, turn: true));
            WallOpening real = Assert.Single(other.Openings);
            Assert.Equal(drop.Opening.Station, real.Station, 6);
            Assert.Equal(drop.Opening.Hinge, real.Hinge);
            Assert.Equal(drop.Opening.Swing, real.Swing);
            Assert.Equal(2000, real.Station, 6);
        }

        [Fact]
        public void Over_A_Door_Of_The_Other_Wall_It_Goes_Next_To_It()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 2000);
            Wall other = NewWall(P(0, 4000), P(8000, 4000), 4000);

            DoorDrop drop = DoorGripDrag.Drop(wall, wall.Openings[0].Id, new[] { other }, P(4200, 4000), 100, Step10)!;

            Assert.False(drop.Standing);
            Assert.Equal(4900, drop.Opening.Station, 6);
        }

        [Fact]
        public void A_Full_Wall_Leaves_The_Door_Standing_At_The_Cursor()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0), 2000);
            Wall other = NewWall(P(0, 4000), P(1200, 4000), 600);

            DoorDrop drop = DoorGripDrag.Drop(wall, wall.Openings[0].Id, new[] { other }, P(700, 4000), 100, Step10)!;

            Assert.True(drop.Standing);
            Assert.True(Center(drop).IsEqualTo(P(700, 4000), 1e-6));
        }

        [Theory]
        [InlineData(110, 900, 20, 450)] // cửa đi: nửa bề rộng
        [InlineData(400, 900, 20, 600)] // tường dày: 1,5 lần
        [InlineData(110, 900, 500, 1000)] // thu nhỏ: theo sai số bấm
        public void Slide_Reach_Follows_Door_Wall_And_Zoom(double thickness, double width, double pick, double expected) =>
            Assert.Equal(expected, DoorGripDrag.SlideReach(thickness, width, pick), 6);

        [Fact]
        public void Distance_Is_Measured_From_The_Middle_Of_The_Wall_Body()
        {
            Wall wall = NewWall(P(0, 0), P(8000, 0));
            Vector2 middle = WallGripRules.PointAtStation(WallGripRules.FrameOf(wall), 3000, wall.CenterOffset)!.Value;

            Assert.Equal(700, DoorGripDrag.Distance(wall, middle + new Vector2(0, 700)), 6);
        }
    }
}
