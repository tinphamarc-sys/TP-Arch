using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Biên phòng dò lại sau khi tường đổi; tag đổi chỗ thì cả phòng đi cùng hay chỉ chữ đổi chỗ (AGENTS mục 29, 33, 37).</summary>
    public class RoomRegionsTests
    {
        private static List<Vector2> Box(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        private static List<Segment2> Lines(params List<Vector2>[] boxes) => boxes.SelectMany(b => Polyline2.Segments(b, true)).ToList();

        /// <summary>Phòng trong x0…x1 × 0…4000, tường 100: mặt trong + mặt ngoài.</summary>
        private static List<Segment2> House(double x0, double x1) => Lines(Box(x0, 0, x1, 4000), Box(x0 - 100, -100, x1 + 100, 4100));

        private static Room RoomAt(Vector2 label, List<Vector2> boundary) => RoomRules.Create(boundary, label, "P1", "Phòng ngủ");

        [Fact]
        public void Pulled_Wall_Gives_The_New_Area()
        {
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            List<Vector2>? found = new RoomRegions(House(0, 5500), 100).Of(room);
            Assert.NotNull(found);
            Assert.Equal(22e6, Polyline2.SignedArea(found!), 0);
        }

        [Fact]
        public void Wall_Pulled_Past_The_Tag_Keeps_The_Room()
        {
            // Kéo tường phải lấn qua tên phòng: chữ đứng ngoài nhà, phòng vẫn còn 0…2000.
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            List<Vector2>? found = new RoomRegions(House(0, 2000), 100).Of(room);
            Assert.NotNull(found);
            Assert.Equal(8e6, Polyline2.SignedArea(found!), 0);
        }

        [Fact]
        public void Partition_Pulled_Past_The_Tag_Keeps_Both_Rooms()
        {
            // Vách giữa A (0…5000) và B (5000…10000) kéo sang 3000: tên A (3500) nay đứng trong B.
            Room a = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000)), b = RoomAt(new Vector2(7500, 2500), Box(5000, 0, 10000, 4000));
            var regions = new RoomRegions(Lines(Box(0, 0, 3000, 4000), Box(3000, 0, 10000, 4000)), 100);
            Assert.Equal(12e6, Polyline2.SignedArea(regions.Of(a, new[] { b.Label })!), 0);
            Assert.Equal(28e6, Polyline2.SignedArea(regions.Of(b, new[] { a.Label })!), 0);

            // Bỏ hẳn vách: hai tên cùng một vùng, không bịa ra phòng.
            var open = new RoomRegions(House(0, 10000), 100);
            Assert.Equal(40e6, Polyline2.SignedArea(open.Of(a, new[] { b.Label })!), 0);
            Assert.Equal(40e6, Polyline2.SignedArea(open.Of(b, new[] { a.Label })!), 0);
        }

        [Fact]
        public void Room_Around_A_Core_Does_Not_Become_The_Core()
        {
            // Lõi thang giữa sàn, chiếm hơn 1/4 phòng và có tên riêng.
            Room office = RoomAt(new Vector2(1000, 1000), Box(0, 0, 20000, 20000)), core = RoomAt(new Vector2(10000, 10000), Box(5000, 4500, 15000, 15500));
            var regions = new RoomRegions(Lines(Box(0, 0, 20000, 20000), Box(5000, 4500, 15000, 15500)), 100);
            Assert.Equal(400e6, Polyline2.SignedArea(regions.Of(office, new[] { core.Label })!), 0);
            Assert.Equal(110e6, Polyline2.SignedArea(regions.Of(core, new[] { office.Label })!), 0);
        }

        [Fact]
        public void Following_Walls_Says_What_Happened_To_The_Room()
        {
            IReadOnlyList<Segment2> None() => new List<Segment2>();
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            Assert.Equal(RoomFollow.Same, new RoomRegions(House(0, 5000), 100).Follow(room, null, false, None));
            Assert.Equal(RoomFollow.Changed, new RoomRegions(House(0, 5500), 100).Follow(room, null, false, None));
            Assert.Equal(22, RoomRules.Area(room), 3);
            Assert.Equal(RoomFollow.Open, new RoomRegions(new List<Segment2>(), 100).Follow(room, null, false, None));
            Assert.Equal(22, RoomRules.Area(room), 3); // giữ biên đang có
        }

        [Fact]
        public void Room_Beside_A_Wall_The_User_Exploded_Stays_As_It_Is()
        {
            // Vách x = 5000 giữa hai phòng thành nét CAD: tường tool chỉ còn vòng ngoài 0…10000.
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            var regions = new RoomRegions(House(0, 10000), 100);
            var cad = new List<Segment2> { new Segment2(new Vector2(5000, 0), new Vector2(5000, 4000)) };
            Assert.Equal(RoomFollow.Held, regions.Follow(room, null, true, () => cad));
            Assert.True(room.CadSides);
            Assert.Equal(20, RoomRules.Area(room), 3);
            Assert.Equal(RoomFollow.Same, regions.Follow(room, null, false, () => cad)); // ⟳ về sau: vẫn thế, không báo gì
            Assert.Equal(20, RoomRules.Area(room), 3);

            // Người dùng xóa nốt nét đó: phòng theo tường còn lại.
            Assert.Equal(RoomFollow.Changed, regions.Follow(room, null, false, () => new List<Segment2>()));
            Assert.False(room.CadSides);
            Assert.Equal(40, RoomRules.Area(room), 3);
        }

        [Fact]
        public void Cupboard_Left_At_The_Old_Wall_Does_Not_Hold_The_Room()
        {
            // Kéo tường ra 500, tủ kê sát tường cũ ở lại: lưng tủ nằm đúng biên cũ nhưng không phải tường đã tách.
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            var cupboard = new List<Segment2> { new Segment2(new Vector2(5000, 500), new Vector2(5000, 3500)) };
            Assert.Equal(RoomFollow.Changed, new RoomRegions(House(0, 5500), 100).Follow(room, null, false, () => cupboard));
            Assert.Equal(22, RoomRules.Area(room), 3);
        }

        [Fact]
        public void Walls_Drawn_Again_Take_The_Room_Back()
        {
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            room.CadSides = true;
            Assert.Equal(RoomFollow.Changed, new RoomRegions(House(0, 5000), 100).Follow(room, null, false, () => new List<Segment2>()));
            Assert.False(room.CadSides);
            Assert.Equal(20, RoomRules.Area(room), 3);
        }

        [Fact]
        public void Same_Boundary_Ignores_The_First_Corner_And_The_Direction()
        {
            List<Vector2> box = Box(0, 0, 5000, 4000), turned = box.Skip(2).Concat(box.Take(2)).ToList();
            Assert.True(RoomRules.SameBoundary(box, turned));
            turned.Reverse();
            Assert.True(RoomRules.SameBoundary(box, turned));
            Assert.False(RoomRules.SameBoundary(box, Box(0, 0, 5001, 4000)));
            Assert.False(RoomRules.SameBoundary(box, new List<Vector2>()));
        }

        [Fact]
        public void Closet_Inside_An_Open_Room_Is_Not_The_Room()
        {
            Room room = RoomAt(new Vector2(3500, 2500), Box(0, 0, 5000, 4000));
            // Tường phải đã xóa (phòng hở), trong phòng có hộp kỹ thuật ngay chỗ dò dự phòng.
            var lines = new List<Segment2>
            {
                new Segment2(new Vector2(5000, 4000), new Vector2(0, 4000)), new Segment2(new Vector2(0, 4000), new Vector2(0, 0)), new Segment2(new Vector2(0, 0), new Vector2(5000, 0)),
            };
            lines.AddRange(Lines(Box(1000, 800, 1500, 1200)));
            Assert.Null(new RoomRegions(lines, 100).Of(room));
        }

        [Fact]
        public void Tag_Pulled_Out_Of_A_Small_Room_Still_Belongs_To_It()
        {
            Room room = RoomAt(new Vector2(9000, 2000), Box(0, 0, 1500, 4000));
            Vector2 seed = RoomRules.Seed(room);
            Assert.True(RoomRules.Covers(room, seed));
            Assert.Equal(1800d * 4000, Polyline2.SignedArea(new RoomRegions(House(0, 1800), 100).Of(room)!), 0);
            room.Label = new Vector2(700, 700);
            Assert.Equal(new Vector2(700, 700), RoomRules.Seed(room));
        }

        [Fact]
        public void Share_On_Lines_Allows_Doors_And_Gaps()
        {
            List<Vector2> room = Box(0, 0, 5000, 4000);
            Assert.Equal(1, RoomCarry.OnLines(room, Lines(room)), 6);
            var door = new List<Segment2>
            {
                new Segment2(new Vector2(0, 0), new Vector2(1500, 0)), new Segment2(new Vector2(2400, 0), new Vector2(5000, 0)), new Segment2(new Vector2(5000, 0), new Vector2(5000, 4000)),
                new Segment2(new Vector2(5000, 4000), new Vector2(0, 4000)), new Segment2(new Vector2(0, 4000), new Vector2(0, 0)),
            };
            Assert.InRange(RoomCarry.OnLines(room, door), 0.9, 0.99);
            Assert.True(RoomCarry.Stays(room, door));
            Assert.Equal(0, RoomCarry.OnLines(room, new List<Segment2>()));
            Assert.False(RoomCarry.Stays(Box(300, 300, 5300, 4300), door));
        }

        [Fact]
        public void Room_Moved_With_Its_Walls_Is_Told_From_A_Tag_Moved_Alone()
        {
            List<Vector2> before = Box(0, 0, 5000, 4000), after = Box(600, 0, 5600, 4000);
            Assert.True(RoomCarry.Whole(before, after, House(600, 5600)));    // cả phòng sang phải 600
            Assert.False(RoomCarry.Whole(before, after, House(0, 5000)));     // chỉ dời chữ
            // Chữ sang phòng bên y hệt: cả hai biên đều có nét thật → tường không đi đâu cả.
            Assert.False(RoomCarry.Whole(before, Box(5100, 0, 10100, 4000), House(0, 5000).Concat(House(5100, 10100)).ToList()));
        }

        [Fact]
        public void Exploded_Partition_Still_Holds_The_Room()
        {
            // Vách x = 5000 giữa hai phòng đã EXPLODE: mặt tường tool không còn, nét CAD còn (hở ở ô cửa 900).
            List<Vector2> room = Box(0, 0, 5000, 4000);
            List<Segment2> faces = Lines(Box(0, 0, 10000, 4000)), cad = new List<Segment2>
            {
                new Segment2(new Vector2(5000, 0), new Vector2(5000, 1500)), new Segment2(new Vector2(5000, 2400), new Vector2(5000, 4000)),
            };
            Assert.True(RoomCarry.HeldByCad(room, faces, cad));
            Assert.False(RoomCarry.HeldByCad(room, faces, new List<Segment2>()));                                     // vách bị xóa
            Assert.False(RoomCarry.HeldByCad(room, faces, Lines(Box(1000, 1000, 1500, 1500))));                       // nét CAD chỗ khác
            Assert.False(RoomCarry.HeldByCad(room, Lines(room), cad));                                                // mặt tường còn đủ: không phải việc của nét CAD
        }

        [Fact]
        public void Tag_Already_Outside_Only_Moves_The_Tag()
        {
            Room room = RoomAt(new Vector2(700, 2000), Box(0, 0, 1500, 4000));
            Assert.False(RoomRules.MoveTagInside(room, new Vector2(3000, 2000))); // ra khỏi phòng lần đầu: dò lại biên
            room.Label = new Vector2(3000, 2000);
            Assert.True(RoomRules.MoveTagInside(room, new Vector2(3000, 3000)));
            Assert.True(RoomRules.MoveTagInside(room, new Vector2(500, 500)));
            Assert.Equal(new Vector2(500, 500), room.Label);
        }

        [Fact]
        public void Wall_Face_Changes_Point_At_The_Rooms_Next_To_Them()
        {
            var changes = new WallFaceChanges();
            Wall wall = Line(0, 0, 5000, 0, "T1");
            changes.Note(wall, Line(0, 0, 5000, 0, "T1"));
            Assert.False(changes.Any); // mặt tường y nguyên (đổi cửa, màu…)

            changes.Note(wall, Line(0, 0, 5500, 0, "T1"));
            Assert.True(changes.Any);
            Room near = RoomAt(new Vector2(2500, 2000), Box(0, 50, 5000, 4000)), far = RoomAt(new Vector2(22500, 2000), Box(20000, 50, 25000, 4000));
            near.LevelId = far.LevelId = "T1";
            Assert.True(changes.Touches(near));
            Assert.False(changes.Touches(far));
            near.LevelId = "T2";
            Assert.False(changes.Touches(near)); // tầng khác
            changes.Clear();
            Assert.False(changes.Any);

            changes.Note(null, wall);
            Assert.True(changes.Any);
            changes.Clear();
            changes.Note(wall, null);
            Assert.True(changes.Any);
            changes.Clear();
            changes.Note(wall, Line(0, 0, 5000, 0, "T2"));
            Assert.True(changes.Any); // chuyển tầng

            near.LevelId = "T1";
            Assert.False(changes.Freed(near));
            changes.Free(wall);
            Assert.True(changes.Freed(near)); // tường vừa EXPLODE
            Assert.False(changes.Freed(far));
            changes.Clear();
            Assert.False(changes.Freed(near));
        }

        [Fact]
        public void Many_Changes_Are_Kept_As_One_Area_Per_Level()
        {
            var changes = new WallFaceChanges();
            for (int i = 0; i < 200; i++)
            {
                changes.Note(null, Line(i * 1000, 0, (i * 1000) + 900, 0, "T1"));
            }

            Room last = RoomAt(new Vector2(199500, 1500), Box(199000, 60, 200000, 3000));
            last.LevelId = "T1";
            Assert.True(changes.Touches(last));
        }

        private static Wall Line(double x0, double y0, double x1, double y1, string level)
        {
            var wall = new Wall { LevelId = level, Thickness = 100 };
            wall.Path.Add(new WallVertex(x0, y0));
            wall.Path.Add(new WallVertex(x1, y1));
            return wall;
        }
    }
}
