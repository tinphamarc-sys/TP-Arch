using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Cửa đứng riêng (23/12 — spec walls/door-free-place.md câu 2, phần 3): đặt chỗ trống, tường vẽ đi qua sau thì tự gắn.</summary>
    public class StandingDoorsTests
    {
        private static Wall W(double x1, double y1, double x2, double y2, double thickness = 200)
        {
            Wall wall = Wall.CreateNew();
            wall.Name = "T";
            wall.Path = new List<WallVertex> { new WallVertex(x1, y1), new WallVertex(x2, y2) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.Height = 3300;
            return wall;
        }

        private static FreeDoor Door(double width = 900) => FreeDoor.CreateNew(
            new WallOpening { Id = "cua-1", Name = "D1", TypeId = "kieu-1", Width = width, Height = 2200, Hinge = OpeningHinge.Start, Swing = OpeningSwing.Left }, 110);

        private static Wall At(FreeDoor door, double x, double y, double angle = 0) => FreeDoors.Placed(door, new Vector2(x, y), angle, 1, 1, 0x20);

        /// <summary>Mọi điểm hình cửa (nét + cung) — so hình trước / sau khi gắn.</summary>
        private static List<Vector2> Shape(Wall wall)
        {
            OpeningSymbol symbol = WallGeometry.Compute(wall, _ => DoorSymbol.Door1).Symbols.Single();
            return symbol.Arcs.Select(a => a.Center).Concat(symbol.Arcs.Select(a => a.Center + (new Vector2(Math.Cos((a.StartAngle + a.EndAngle) / 2), Math.Sin((a.StartAngle + a.EndAngle) / 2)) * a.Radius))).ToList();
        }

        [Fact]
        public void Wall_Drawn_Through_The_Door_Takes_It_And_Keeps_Id_And_Type()
        {
            FreeDoor door = Door();
            var walls = new List<Wall> { W(0, 5000, 6000, 5000), W(0, 0, 6000, 0) };

            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(walls, door, At(door, 2000, 30), out int host));

            Assert.Equal(1, host);
            WallOpening opening = Assert.Single(walls[1].Openings);
            Assert.Equal("cua-1", opening.Id);
            Assert.Equal("kieu-1", opening.TypeId);
            Assert.Equal(2000, opening.Station, 6);
            Assert.Equal(900, opening.Width);
            Assert.Empty(walls[0].Openings);
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(0, true)]
        [InlineData(Math.PI / 2, false)]
        [InlineData(Math.PI / 2, true)]
        [InlineData(Math.PI, false)]
        [InlineData(-Math.PI / 2, false)]
        public void Hinge_And_Swing_Stay_Where_The_User_Sees_Them(double angle, bool reversed)
        {
            FreeDoor door = Door();
            Wall placed = At(door, 0, 0, angle);
            bool vertical = Math.Abs(Math.Cos(angle)) < 0.5;
            Wall wall = vertical ? W(0, -3000, 0, 3000, 110) : W(-3000, 0, 3000, 0, 110);
            if (reversed)
            {
                wall.Path.Reverse();
            }

            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(new[] { wall }, door, placed, out _));

            List<Vector2> before = Shape(placed), after = Shape(wall);
            Assert.NotEmpty(before);
            Assert.Equal(before.Count, after.Count);
            Assert.All(before, p => Assert.Contains(after, q => q.IsEqualTo(p, 0.01)));
        }

        [Fact]
        public void Wall_Across_Beside_Or_Ending_Before_The_Door_Leaves_It_Alone()
        {
            FreeDoor door = Door();
            Wall placed = At(door, 2000, 0);
            var walls = new[] { W(2000, -3000, 2000, 3000), W(0, 400, 6000, 400), W(-3000, 0, 1900, 0) };

            Assert.Equal(StandingAttach.NotOnWall, StandingDoors.Attach(walls, door, placed, out int host));
            Assert.Equal(-1, host);
            Assert.All(walls, w => Assert.Empty(w.Openings));
        }

        [Fact]
        public void No_Room_Keeps_The_Door_Standing()
        {
            FreeDoor door = Door();
            Wall shortWall = W(0, 0, 6000, 0);
            Assert.Equal(StandingAttach.NoRoom, StandingDoors.Attach(new[] { shortWall }, door, At(door, 200, 0), out _)); // quá đầu tường

            Wall taken = W(0, 0, 6000, 0);
            taken.Openings.Add(new WallOpening { Id = "khac", Station = 2500, Width = 900, Height = 2200 });
            Assert.Equal(StandingAttach.NoRoom, StandingDoors.Attach(new[] { taken }, door, At(door, 2000, 0), out _)); // chồng cửa khác
            Assert.Single(taken.Openings);
        }

        [Fact]
        public void Copy_Of_An_Attached_Door_Gets_Its_Own_Id()
        {
            FreeDoor door = Door();
            Wall wall = W(0, 0, 6000, 0);

            StandingDoors.Attach(new[] { wall }, door, At(door, 1500, 0), out _);
            StandingDoors.Attach(new[] { wall }, door, At(door, 4000, 0), out _);

            Assert.Equal(2, wall.Openings.Select(o => o.Id).Distinct().Count());
        }

        [Fact]
        public void Closest_Of_Two_Overlapping_Walls_Wins()
        {
            FreeDoor door = Door();
            var walls = new[] { W(0, 90, 6000, 90), W(0, 10, 6000, 10) };

            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(walls, door, At(door, 2000, 0), out int host));
            Assert.Equal(1, host);
        }

        [Fact]
        public void Carrier_And_Spot_Cover_Exactly_The_Opening()
        {
            Wall wall = StandingDoors.Carrier(new Vector2(1000, 500), Math.PI / 2, 900, 110);
            OpeningSpot spot = StandingDoors.Spot(900);

            Assert.True(new Vector2(wall.Path[0].X, wall.Path[0].Y).IsEqualTo(new Vector2(1000, 50), 1e-6));
            Assert.Equal(110, wall.Thickness);
            Assert.True(spot.Valid);
            Assert.Equal(0, spot.StartClearance);
            Assert.Equal(0, spot.EndClearance);
            Assert.Equal(OpeningHinge.Start, OpeningPlacementSolver.NearHinge(spot, false)); // F đảo sang End
        }
    }
}
