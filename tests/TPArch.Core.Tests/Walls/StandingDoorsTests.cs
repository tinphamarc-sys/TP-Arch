using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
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

        private static BimFingerprint Block(double x, double y, double rotation = 0, double sx = 1, double sy = 1) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = sx, ScaleY = sy };

        private static WallOpening InWall(Wall wall, string hinge, string swing, double station = 2000)
        {
            var opening = new WallOpening { Id = "cua-1", Name = "D1", TypeId = "kieu-1", Station = station, Width = 900, Height = 2200, Hinge = hinge, Swing = swing };
            wall.Openings.Add(opening);
            return opening;
        }

        private static void SameShape(IEnumerable<Vector2> expected, IEnumerable<Vector2> actual)
        {
            List<Vector2> a = expected.ToList(), b = actual.ToList();
            Assert.NotEmpty(a);
            Assert.Equal(a.Count, b.Count);
            Assert.All(a, p => Assert.Contains(b, q => q.IsEqualTo(p, 0.01)));
        }

        [Theory]
        [InlineData(OpeningHinge.Start, OpeningSwing.Left, false)]
        [InlineData(OpeningHinge.End, OpeningSwing.Left, false)]
        [InlineData(OpeningHinge.Start, OpeningSwing.Right, false)]
        [InlineData(OpeningHinge.End, OpeningSwing.Right, false)]
        [InlineData(OpeningHinge.Start, OpeningSwing.Left, true)]
        [InlineData(OpeningHinge.End, OpeningSwing.Right, true)]
        public void Door_Moved_To_A_Parallel_Wall_Looks_The_Same_And_Keeps_Its_Id(string hinge, string swing, bool reversed)
        {
            Wall from = W(0, 0, 6000, 0, 110), to = W(0, 3000, 6000, 3000, 110);
            WallOpening door = InWall(from, hinge, swing);
            if (reversed)
            {
                to.Path.Reverse();
            }

            LooseDoor loose = StandingDoors.Loosen(from, door, null, Block(2000, 0), Block(2500, 3000))!;

            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(new[] { to }, loose.Door, loose.Placed, out _, turn: true));
            Assert.Equal("cua-1", Assert.Single(to.Openings).Id);
            SameShape(Shape(from).Select(p => p + new Vector2(500, 3000)), Shape(to));
        }

        [Fact]
        public void Pasted_Door_Lands_Under_The_Cursor_Even_If_The_Original_Moved_After_The_Copy()
        {
            Wall from = W(0, 0, 6000, 0, 110), to = W(0, 3000, 6000, 3000, 110);
            WallOpening door = InWall(from, OpeningHinge.Start, OpeningSwing.Left);
            door.Station = 4500; // chép lúc cửa ở 2000, rồi dời cửa gốc

            LooseDoor loose = StandingDoors.Loosen(from, door, null, Block(2000, 0), Block(2500, 3000))!;

            Assert.True(loose.At.IsEqualTo(new Vector2(2500, 3000), 1e-6));
            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(new[] { to }, loose.Door, loose.Placed, out _, turn: true));
            Assert.Equal(2500, Assert.Single(to.Openings).Station, 6);
        }

        [Theory]
        [InlineData(30, 1, 1)]
        [InlineData(180, 1, 1)]
        [InlineData(0, -1, 1)]
        [InlineData(0, 1, -1)]
        [InlineData(75, -1, 1)]
        [InlineData(75, 1, -1)]
        public void Loose_Door_Stands_Exactly_Where_The_Block_Was_Turned_Or_Mirrored(double degrees, double sx, double sy)
        {
            Wall wall = W(0, 0, 6000, 0, 110);
            WallOpening door = InWall(wall, OpeningHinge.End, OpeningSwing.Left);
            BimFingerprint drawn = Block(2000, 0), now = Block(2600, 700, degrees * Math.PI / 180, sx, sy);

            LooseDoor loose = StandingDoors.Loosen(wall, door, null, drawn, now)!;

            SameShape(Shape(wall).Select(BimPose.Map(drawn, now)), Shape(loose.Placed));
            Assert.Equal(sx * sy < 0, loose.Mirrored);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Door_Dragged_Onto_A_Wall_Across_Turns_With_It(bool reversed)
        {
            Wall from = W(0, 0, 6000, 0, 110), to = W(8000, -3000, 8000, 3000, 110);
            WallOpening door = InWall(from, OpeningHinge.Start, OpeningSwing.Left);
            if (reversed)
            {
                to.Path.Reverse();
            }

            LooseDoor loose = StandingDoors.Loosen(from, door, null, Block(2000, 0), Block(8000, 500))!;
            Assert.Equal(StandingAttach.NotOnWall, StandingDoors.Attach(new[] { to }, loose.Door, loose.Placed, out _)); // cửa đứng riêng không tự quay

            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(new[] { to }, loose.Door, loose.Placed, out _, turn: true));
            SameShape(Shape(from).Select(p => new Vector2(8000, 500) + (p - new Vector2(2000, 0)).PerpendicularLeft()), Shape(to));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(0.4)]
        [InlineData(-0.4)]
        [InlineData(45)]
        [InlineData(90)]
        [InlineData(135)]
        [InlineData(180)]
        [InlineData(270)]
        public void Dragged_Across_And_Back_Ends_As_It_Started(double degrees)
        {
            double angle = degrees * Math.PI / 180;
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            Vector2 far = u * 9000, v = u.PerpendicularLeft();
            Wall from = W(0, 0, u.X * 6000, u.Y * 6000, 110), to = W(far.X - (v.X * 3000), far.Y - (v.Y * 3000), far.X + (v.X * 3000), far.Y + (v.Y * 3000), 110);
            WallOpening door = InWall(from, OpeningHinge.End, OpeningSwing.Right);
            List<Vector2> before = Shape(from);
            Vector2 at = u * 2000;

            LooseDoor there = StandingDoors.Loosen(from, door, null, Block(at.X, at.Y, angle), Block(far.X, far.Y, angle))!;
            from.Openings.Clear();
            StandingDoors.Attach(new[] { to }, there.Door, there.Placed, out _, turn: true);
            (Vector2 point, double direction) = OpeningObjects.Anchor(to, to.Openings[0])!.Value;
            LooseDoor back = StandingDoors.Loosen(to, to.Openings[0], null, Block(point.X, point.Y, direction), Block(at.X, at.Y, direction))!;
            to.Openings.Clear();
            StandingDoors.Attach(new[] { from }, back.Door, back.Placed, out _, turn: true);

            SameShape(before, Shape(from));
        }

        [Theory]
        [InlineData(0, true)] // kéo về đúng chỗ cũ
        [InlineData(40, true)] // trong bề dày tường, lệch tay
        [InlineData(-40, true)]
        [InlineData(120, false)] // đứng sát tường là cố ý
        [InlineData(-120, false)]
        public void Pulled_Out_Door_Attaches_Again_Only_Inside_The_Wall(double away, bool attached)
        {
            Wall wall = W(0, 0, 6000, 0, 110);
            LooseDoor loose = StandingDoors.Loosen(wall, InWall(wall, OpeningHinge.Start, OpeningSwing.Left), null, Block(2000, 0), Block(2300, away))!;
            wall.Openings.Clear();

            StandingAttach result = StandingDoors.Attach(new[] { wall }, loose.Door, loose.Placed, out _, inside: true);

            Assert.Equal(attached ? StandingAttach.Attached : StandingAttach.NotOnWall, result);
            Assert.Equal(attached ? 1 : 0, wall.Openings.Count);
        }

        [Theory]
        [InlineData(OpeningSwing.Left, 10)] // mở lên trên, thân đã dời xuống dưới tường 160 → dời thêm 10 xuống
        [InlineData(OpeningSwing.Right, -10)]
        public void Pulled_Out_In_Two_Steps_Counts_The_Hand_Depth(string swing, double into)
        {
            Wall wall = W(0, 0, 6000, 0, 110);
            WallOpening door = InWall(wall, OpeningHinge.Start, swing);
            door.Depth = 160; // còn là cửa của tường (≤ nửa bề dày ngoài mặt tường)
            Vector2 moved = new Vector2(2000, -into);
            OpeningSyncResult result = OpeningSync.Apply(wall, door,
                new[] { new FieldChange { Field = ChangeFields.Position, Label = "Vị trí" } }, Block(2000, 0), Block(moved.X, moved.Y), Array.Empty<DoorType>());
            Assert.True(result.Detached);

            LooseDoor loose = StandingDoors.Loosen(wall, door, result.Wanted, Block(2000, 0), Block(moved.X, moved.Y))!;
            wall.Openings.Clear();

            Assert.Equal(160, loose.Door.Opening.Depth); // hình giữ đúng chỗ người dùng kéo tới
            Assert.Equal(StandingAttach.NotOnWall, StandingDoors.Attach(new[] { wall }, loose.Door, loose.Placed, out _, inside: true));
        }

        [Fact]
        public void Parallel_Wall_Wins_Over_A_Closer_Wall_Across()
        {
            Wall from = W(0, 0, 6000, 0, 110);
            LooseDoor loose = StandingDoors.Loosen(from, InWall(from, OpeningHinge.Start, OpeningSwing.Left), null, Block(2000, 0), Block(3000, 2980))!;
            var walls = new[] { W(3000, 0, 3000, 6000, 110), W(0, 3000, 6000, 3000, 110) };

            Assert.Equal(StandingAttach.Attached, StandingDoors.Attach(walls, loose.Door, loose.Placed, out int host, turn: true));
            Assert.Equal(1, host);
        }

        [Fact]
        public void Hand_Depth_Survives_Only_On_A_Wall_Of_The_Same_Thickness()
        {
            Wall from = W(0, 0, 6000, 0, 200), same = W(0, 3000, 6000, 3000, 200), thinner = W(0, 3000, 6000, 3000, 110);
            WallOpening door = InWall(from, OpeningHinge.Start, OpeningSwing.Left);
            door.Depth = 40;
            LooseDoor loose = StandingDoors.Loosen(from, door, null, Block(2000, 0), Block(2000, 3000))!;

            StandingDoors.Attach(new[] { same }, loose.Door, loose.Placed, out _, turn: true);
            StandingDoors.Attach(new[] { thinner }, loose.Door, loose.Placed, out _, turn: true);

            Assert.Equal(40, same.Openings[0].Depth);
            Assert.Null(thinner.Openings[0].Depth);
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
