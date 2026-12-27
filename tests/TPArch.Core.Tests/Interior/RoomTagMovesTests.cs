using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Tag phòng đổi chỗ: chỉ chỉnh chữ, dời cả phòng, hay mang tên sang phòng khác (AGENTS mục 29, 37).</summary>
    public class RoomTagMovesTests
    {
        private sealed class Plan : IRoomSurroundings
        {
            public List<Segment2> Faces { get; } = new List<Segment2>();

            public List<Segment2> Cad { get; } = new List<Segment2>();

            public Func<Vector2, bool> Other { get; set; } = p => false;

            public List<Vector2>? Traced { get; set; }

            public List<string> Read { get; } = new List<string>();

            public RoomRegions Walls(string levelId)
            {
                Read.Add("tường");
                return new RoomRegions(Faces, 100);
            }

            public IReadOnlyList<Segment2> Lines(params IReadOnlyList<Vector2>[] areas)
            {
                Read.Add("nét");
                return Cad;
            }

            public List<Vector2>? Trace(Vector2 point)
            {
                Read.Add("dò");
                return Traced;
            }

            public bool Taken(Room room, Vector2 point) => Other(point);
        }

        private static List<Vector2> Box(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        private static IEnumerable<Segment2> Lines(List<Vector2> box) => Polyline2.Segments(box, true);

        private static IEnumerable<Segment2> House(double x0, double x1) => Lines(Box(x0, 0, x1, 4000)).Concat(Lines(Box(x0 - 100, -100, x1 + 100, 4100)));

        private static Room Bedroom(bool cad = false)
        {
            Room room = RoomRules.Create(Box(0, 0, 5000, 4000), new Vector2(3500, 2500), "P1", "Phòng ngủ");
            room.FixedBoundary = cad;
            room.CeilingZones = new List<CeilingZone> { new CeilingZone(new[] { new Vector2(1000, 1000), new Vector2(4000, 1000), new Vector2(4000, 3000) }, 100) };
            return room;
        }

        private static Func<Vector2, Vector2> Shift(double x, double y) => p => new Vector2(p.X + x, p.Y + y);

        private static void AssertBox(Room room, double x0, double x1) => Assert.True(RoomRules.SameBoundary(room.Points, Box(x0, 0, x1, 4000)));

        [Fact]
        public void Moving_The_Name_Inside_The_Room_Reads_Nothing()
        {
            var plan = new Plan();
            Room room = Bedroom();
            Assert.Equal(RoomTagResult.LabelOnly, RoomTagMoves.Apply(room, Shift(-1000, -500), false, true, plan));
            Assert.Equal(new Vector2(2500, 2000), room.Label);
            AssertBox(room, 0, 5000);
            Assert.Empty(plan.Read);
        }

        [Fact]
        public void Whole_Room_Moved_A_Little_Takes_Boundary_And_Ceiling_Along()
        {
            // Dời cả phòng 600: chỗ mới của tên vẫn nằm trong biên cũ, nhưng tường đã đi cùng.
            var plan = new Plan();
            plan.Faces.AddRange(House(600, 5600));
            Room room = Bedroom();
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, Shift(600, 0), false, false, plan));
            AssertBox(room, 600, 5600);
            Assert.Equal(1600, room.CeilingZones![0].Points[0].X, 6);
        }

        [Fact]
        public void Stretched_Room_Keeps_Its_Boundary_For_The_Wall_Step()
        {
            // STRETCH nửa phải: tường phải + tên sang 500, tường trái đứng yên. Biên do bước theo tường tính lại.
            var plan = new Plan();
            plan.Faces.AddRange(House(0, 5500));
            Room room = Bedroom();
            Assert.Equal(RoomTagResult.LabelOnly, RoomTagMoves.Apply(room, Shift(500, 0), false, false, plan));
            AssertBox(room, 0, 5000);
        }

        [Fact]
        public void Name_Dragged_Into_An_Empty_Room_Belongs_There()
        {
            var plan = new Plan();
            plan.Faces.AddRange(House(0, 5000).Concat(House(5100, 9100)));
            Room room = Bedroom();
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, Shift(3500, 0), false, true, plan));
            AssertBox(room, 5100, 9100);
        }

        [Fact]
        public void Name_Put_Beside_A_Small_Room_Does_Not_Steal_The_Corridor()
        {
            var plan = new Plan { Other = p => p.X > 5000 };
            plan.Faces.AddRange(House(0, 5000).Concat(House(5100, 9100)));
            Room room = Bedroom();
            Assert.Equal(RoomTagResult.LabelOnly, RoomTagMoves.Apply(room, Shift(3500, 0), false, true, plan));
            Assert.Equal(new Vector2(7000, 2500), room.Label);
            AssertBox(room, 0, 5000);

            // Chỉnh tiếp chỗ chữ đang để ngoài: vẫn là dời chữ.
            Assert.Equal(RoomTagResult.LabelOnly, RoomTagMoves.Apply(room, Shift(300, 200), false, true, plan));
            AssertBox(room, 0, 5000);
        }

        [Fact]
        public void Name_Dragged_Outside_The_House_Keeps_The_Area()
        {
            var plan = new Plan();
            plan.Faces.AddRange(House(0, 5000));
            Room room = Bedroom();
            Assert.Equal(RoomTagResult.Outside, RoomTagMoves.Apply(room, Shift(8000, 0), false, true, plan));
            Assert.Equal(new Vector2(11500, 2500), room.Label);
            AssertBox(room, 0, 5000);
        }

        [Fact]
        public void Turned_Mirrored_And_Scaled_Rooms_Are_Whole_Too()
        {
            var tag = new BlockPose(new Vector2(3500, 2500));
            foreach (BlockPose after in new[]
            {
                new BlockPose(new Vector2(-2500, 3500), Math.PI / 2),               // ROTATE 90 quanh gốc
                new BlockPose(new Vector2(-3500, 2500), 0, -1, 1),                   // MIRROR qua trục Y
                new BlockPose(new Vector2(5250, 3750), 0, 1.5, 1.5),                 // SCALE 1,5 quanh gốc
            })
            {
                Func<Vector2, Vector2> map = BlockPose.Map(tag, after);
                var plan = new Plan();
                plan.Faces.AddRange(House(0, 5000).Select(l => new Segment2(map(l.Start), map(l.End))));
                Room room = Bedroom();
                Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, map, false, false, plan));
                Assert.True(RoomRules.SameBoundary(room.Points, Box(0, 0, 5000, 4000).Select(map).ToList()));
            }
        }

        [Fact]
        public void Room_Drawn_With_Cad_Lines_Goes_With_Its_Lines()
        {
            var plan = new Plan();
            plan.Cad.AddRange(Lines(Box(600, 0, 5600, 4000)));
            Room room = Bedroom(cad: true);
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, Shift(600, 0), false, false, plan));
            AssertBox(room, 600, 5600);
            Assert.DoesNotContain("tường", plan.Read);

            // Dời riêng chữ trong phòng: không đọc gì.
            plan.Read.Clear();
            Assert.Equal(RoomTagResult.LabelOnly, RoomTagMoves.Apply(room, Shift(-500, 0), false, true, plan));
            Assert.Empty(plan.Read);
        }

        [Fact]
        public void Name_Of_A_Cad_Room_Dragged_To_Another_One_Is_Traced_There()
        {
            var plan = new Plan { Traced = Box(5100, 0, 8100, 4000) };
            plan.Cad.AddRange(Lines(Box(0, 0, 5000, 4000)).Concat(Lines(Box(5100, 0, 8100, 4000))));
            Room room = Bedroom(cad: true);
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, Shift(3000, 0), false, true, plan));
            AssertBox(room, 5100, 8100);

            // Không dò được (ngoài màn hình, vùng hở): phòng giữ biên thật của nó.
            plan.Traced = null;
            Assert.Equal(RoomTagResult.Outside, RoomTagMoves.Apply(room, Shift(9000, 0), false, true, plan));
            AssertBox(room, 5100, 8100);
        }

        [Fact]
        public void Boundary_Without_Any_Line_Follows_The_Name()
        {
            // Polyline biên đã xóa: vùng chỉ còn trong dữ liệu, đi theo tên như trước.
            Room room = Bedroom(cad: true);
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, Shift(9000, 0), false, true, new Plan()));
            AssertBox(room, 9000, 14000);
        }

        [Fact]
        public void Copied_Room_Carries_Everything_And_Copied_Name_Takes_The_New_Room()
        {
            var plan = new Plan();
            plan.Faces.AddRange(House(0, 5000).Concat(House(10000, 15000)));
            Room copy = Bedroom();
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(copy, Shift(10000, 0), true, false, plan));
            AssertBox(copy, 10000, 15000);
            Assert.Equal(11000, copy.CeilingZones![0].Points[0].X, 6);

            plan.Faces.AddRange(House(20000, 23000));
            Room name = Bedroom();
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(name, Shift(18000, 0), true, false, plan));
            AssertBox(name, 20000, 23000);

            // Dán vào chỗ chưa có tường: phòng giữ nguyên hình (09/12).
            Room lone = Bedroom();
            Assert.Equal(RoomTagResult.Outside, RoomTagMoves.Apply(lone, Shift(50000, 0), true, false, plan));
            AssertBox(lone, 50000, 55000);
        }

        [Theory]
        [InlineData(5100)] // ba cạnh trùng nét phòng bên, cạnh thứ tư nằm giữa phòng đó
        [InlineData(5500)]
        public void Copied_Name_Of_A_Cad_Room_Takes_The_Room_It_Lands_In(double shift)
        {
            var plan = new Plan { Traced = Box(5100, 0, 11100, 4000) };
            plan.Cad.AddRange(Lines(Box(0, 0, 5000, 4000)).Concat(Lines(Box(5100, 0, 11100, 4000))));
            Room copy = Bedroom(cad: true);
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(copy, Shift(shift, 0), true, true, plan));
            AssertBox(copy, 5100, 11100);
        }

        [Fact]
        public void Copied_Cad_Room_With_A_Door_Gap_Is_Not_Traced_Again()
        {
            var plan = new Plan();
            plan.Cad.AddRange(Lines(Box(10000, 0, 15000, 4000)).Skip(1).Concat(new[] { new Segment2(new Vector2(10000, 0), new Vector2(11000, 0)), new Segment2(new Vector2(11900, 0), new Vector2(15000, 0)) }));
            Room copy = Bedroom(cad: true);
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(copy, Shift(10000, 0), true, false, plan));
            AssertBox(copy, 10000, 15000);
            Assert.DoesNotContain("dò", plan.Read);
        }

        [Fact]
        public void Room_Whose_Wall_Was_Exploded_Moves_With_The_Loose_Lines()
        {
            var plan = new Plan();
            plan.Faces.AddRange(new[] { new Segment2(new Vector2(600, 0), new Vector2(5600, 0)), new Segment2(new Vector2(600, 4000), new Vector2(5600, 4000)) });
            plan.Cad.AddRange(new[] { new Segment2(new Vector2(600, 0), new Vector2(600, 4000)), new Segment2(new Vector2(5600, 0), new Vector2(5600, 4000)) });
            Room room = Bedroom();
            room.CadSides = true;
            Assert.Equal(RoomTagResult.Moved, RoomTagMoves.Apply(room, Shift(600, 0), false, false, plan));
            AssertBox(room, 600, 5600);
        }
    }
}
