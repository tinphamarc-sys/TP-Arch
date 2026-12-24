using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Tests.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>
    /// Len đi theo cửa (spec skirting.md "Len theo cửa"): phòng 4000 × 3000 (lòng), tường 200; tường dưới có cửa D1 rộng 900 (450 → 1350 dọc mặt tường), tường trên có cửa sổ S1.
    /// </summary>
    public class SkirtingDoorsTests
    {
        private static readonly Vector2[] Room = { V(0, 0), V(4000, 0), V(4000, 3000), V(0, 3000) };

        private static Vector2 V(double x, double y) => new Vector2(x, y);

        private static List<Wall> Box() => RoomDeployLayoutTests.Box().Walls.ToList();

        private static WallOpening Door(double station, double width = 900, double sill = 0)
        {
            WallOpening door = WallOpening.CreateNew();
            door.Station = station;
            door.Width = width;
            door.SillHeight = sill;
            door.Height = 2200;
            return door;
        }

        private static List<SkirtingSpot> Spots(IEnumerable<Wall> walls) => walls.Select(w => SkirtingSpot.Of(w)).ToList();

        private static CeilingMolding Len(string code = "L3") => CeilingMolding.Create(SkirtingProfiles.BuiltIn.First(p => p.Code == code), MoldingKinds.Plan, MoldingPlaces.Floor);

        private static List<SkirtingRun> Runs(IEnumerable<Vector2> path, bool closed, IEnumerable<Wall> walls) =>
            SkirtingRules.Cut(path.ToList(), closed, SkirtingRules.DoorGaps(walls)).Select(p => new SkirtingRun(Len(), p.Points, p.Closed)).ToList();

        /// <summary>Áp các việc phải làm lên danh sách khúc — như lệnh làm trên bản vẽ.</summary>
        private static List<SkirtingRun> Apply(List<SkirtingRun> runs, List<SkirtingChange> changes)
        {
            Assert.Equal(changes.Count(c => !c.Added), changes.Where(c => !c.Added).Select(c => c.Run).Distinct().Count()); // mỗi khúc cũ tối đa một việc
            var result = new List<SkirtingRun>();
            for (int i = 0; i < runs.Count; i++)
            {
                SkirtingChange? own = changes.SingleOrDefault(c => c.Run == i && !c.Added);
                if (own is null)
                {
                    result.Add(runs[i]);
                }
                else if (own.Piece != null)
                {
                    result.Add(new SkirtingRun(runs[i].Molding, own.Piece.Points, own.Piece.Closed));
                }
            }

            result.AddRange(changes.Where(c => c.Added).Select(c => new SkirtingRun(runs[c.Run].Molding, c.Piece!.Points, c.Piece.Closed)));
            return result;
        }

        private static List<SkirtingRun> After(List<SkirtingRun> runs, List<SkirtingSpot> before, List<Wall> walls) => Apply(runs, SkirtingDoors.Follow(runs, before, Spots(walls)));

        /// <summary>Len trên bản vẽ = đúng len vẽ mới theo cửa hiện tại (không tính thứ tự / điểm bắt đầu của đường kín).</summary>
        private static void SameAsDrawnNow(List<SkirtingRun> actual, IEnumerable<Vector2> path, bool closed, IEnumerable<Wall> walls)
        {
            List<SkirtingRun> expected = Runs(path, closed, walls);
            Assert.Equal(expected.Count, actual.Count);
            foreach (SkirtingRun e in expected)
            {
                Assert.Contains(actual, a => a.Closed == e.Closed && a.Points.Count == e.Points.Count && Same(a.Points, e.Points, e.Closed));
            }
        }

        private static bool Same(List<Vector2> a, List<Vector2> b, bool closed) =>
            Enumerable.Range(0, closed ? a.Count : 1).Any(shift => a.Select((_, i) => a[(i + shift) % a.Count]).Zip(b, (p, q) => p.IsEqualTo(q, 0.01)).All(x => x));

        [Theory]
        [InlineData(1500, 900)] // dời một khúc, chỗ mới chồng chỗ cũ
        [InlineData(3000, 900)] // dời hẳn sang bên
        [InlineData(1000, 1200)] // đổi rộng, giữ tâm
        [InlineData(1000, 700)]
        [InlineData(550, 900)] // cửa sát góc phòng (mép cửa = góc)
        [InlineData(3650, 900)] // sát góc bên kia
        public void Door_Moved_Or_Resized_Len_Follows(double station, double width)
        {
            List<Wall> walls = Box();
            List<SkirtingRun> runs = Runs(Room, true, walls);
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings[0].Station = station;
            walls[0].Openings[0].Width = width;

            Assert.True(SkirtingDoors.Moved(before, Spots(walls)));
            SkirtingChange change = Assert.Single(SkirtingDoors.Follow(runs, before, Spots(walls))); // vẫn một polyline, không thêm không xóa
            Assert.False(change.Added);
            List<SkirtingRun> after = After(runs, before, walls);
            SameAsDrawnNow(after, Room, true, walls);

            // dời về chỗ cũ → về đúng hình ban đầu
            List<SkirtingSpot> moved = Spots(walls);
            walls[0].Openings[0].Station = 1000;
            walls[0].Openings[0].Width = 900;
            SameAsDrawnNow(After(after, moved, walls), Room, true, walls);
        }

        [Fact]
        public void Door_Deleted_Closes_Loop_And_New_Door_Splits()
        {
            List<Wall> walls = Box();
            List<SkirtingRun> runs = Runs(Room, true, walls);
            List<SkirtingSpot> before = Spots(walls);
            WallOpening d1 = walls[0].Openings[0];
            walls[0].Openings.Clear();
            List<SkirtingRun> loop = After(runs, before, walls);
            SkirtingRun whole = Assert.Single(loop);
            Assert.True(whole.Closed);
            Assert.Equal(4, whole.Points.Count); // không còn đỉnh thừa ở hai má cửa cũ

            // cửa thêm sau khi đã có len: tường dưới + tường phải
            before = Spots(walls);
            walls[0].Openings.Add(d1);
            walls[1].Openings.Add(Door(1600));
            List<SkirtingChange> changes = SkirtingDoors.Follow(loop, before, Spots(walls));
            Assert.Equal(2, changes.Count);
            Assert.True(Assert.Single(changes, c => !c.Added).Piece!.Points.Count > changes.Single(c => c.Added).Piece!.Points.Count); // khúc dài giữ polyline cũ
            SameAsDrawnNow(Apply(loop, changes), Room, true, walls);

            // xóa một trong hai cửa → hai khúc nhập lại một, polyline kia xóa
            List<SkirtingRun> two = Apply(loop, changes);
            before = Spots(walls);
            walls[1].Openings.Clear();
            changes = SkirtingDoors.Follow(two, before, Spots(walls));
            Assert.Equal(2, changes.Count);
            Assert.Null(Assert.Single(changes, c => c.Piece is null).Piece);
            SameAsDrawnNow(Apply(two, changes), Room, true, walls);
        }

        [Fact]
        public void Door_Moves_To_Other_Wall()
        {
            List<Wall> walls = Box();
            List<SkirtingRun> runs = Runs(Room, true, walls);
            List<SkirtingSpot> before = Spots(walls);
            walls[2].Openings.Add(Door(3500, 800));
            walls[0].Openings.Clear();
            Assert.Single(SkirtingDoors.Follow(runs, before, Spots(walls)));
            SameAsDrawnNow(After(runs, before, walls), Room, true, walls);
        }

        [Fact]
        public void Both_Sides_Of_The_Wall_Follow()
        {
            // Hai phòng hai bên tường dưới, mỗi phòng một len.
            List<Wall> walls = Box();
            Vector2[] below = { V(0, -3000), V(4000, -3000), V(4000, -200), V(0, -200) };
            List<SkirtingRun> runs = Runs(Room, true, walls).Concat(Runs(below, true, walls)).ToList();
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings.Clear();
            List<SkirtingRun> after = After(runs, before, walls);
            Assert.Equal(2, after.Count);
            Assert.All(after, r => Assert.True(r.Closed && r.Points.Count == 4));
        }

        [Fact]
        public void Only_Doors_Count()
        {
            List<Wall> walls = Box();
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings[0].Hinge = OpeningHinge.End;
            walls[0].Openings[0].Height = 2400;
            walls[2].Openings[0].Station += 300; // cửa sổ
            walls[1].Openings.Add(Door(1500, 1200, 900)); // cửa sổ mới
            Assert.False(SkirtingDoors.Moved(before, Spots(walls)));
            Assert.Empty(SkirtingDoors.Follow(Runs(Room, true, walls), before, Spots(walls)));

            // cửa đi đổi thành cửa sổ (nâng bậu) → len chạy liền dưới cửa sổ
            List<SkirtingRun> runs = Runs(Room, true, walls);
            walls[0].Openings[0].SillHeight = 900;
            Assert.True(Assert.Single(After(runs, before, walls)).Closed);
        }

        [Fact]
        public void Adjacent_Doors_Share_One_Hole()
        {
            List<Wall> walls = Box();
            walls[0].Openings.Add(Door(1900)); // 1350 → 2250, sát D1: len không có khúc xen giữa
            List<SkirtingRun> runs = Runs(Room, true, walls);
            Assert.Equal(14000 - 1800, Polyline2.Length(Assert.Single(runs).Points, false), 6);
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings.RemoveAt(0);
            SameAsDrawnNow(After(runs, before, walls), Room, true, walls);
        }

        [Fact]
        public void Door_As_Wide_As_The_Wall()
        {
            // Phòng hẹp 900: cửa choán hết tường dưới, len chỉ còn từ góc tới góc.
            List<Wall> walls = Box();
            Vector2[] narrow = { V(450, 0), V(1350, 0), V(1350, 3000), V(450, 3000) };
            List<SkirtingRun> runs = Runs(narrow, true, walls);
            Assert.Equal(new[] { V(1350, 0), V(1350, 3000), V(450, 3000), V(450, 0) }, Assert.Single(runs).Points);
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings[0].Width = 700;
            SameAsDrawnNow(After(runs, before, walls), narrow, true, walls);

            walls[0].Openings.Clear();
            SameAsDrawnNow(After(runs, before, walls), narrow, true, walls);
        }

        [Fact]
        public void Clicked_Path_Follows_On_Both_Pieces()
        {
            List<Wall> walls = Box();
            Vector2[] line = { V(0, 0), V(4000, 0) };
            List<SkirtingRun> runs = Runs(line, false, walls);
            Assert.Equal(2, runs.Count);
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings[0].Station = 2500;
            SameAsDrawnNow(After(runs, before, walls), line, false, walls);

            walls[0].Openings.Clear();
            List<SkirtingChange> changes = SkirtingDoors.Follow(runs, before, Spots(walls));
            Assert.Equal(1, changes.Single(c => c.Piece != null).Run); // khúc dài hơn giữ polyline
            SkirtingRun all = Assert.Single(Apply(runs, changes));
            Assert.Equal(line, all.Points);
        }

        [Fact]
        public void User_Edits_Stay()
        {
            List<Wall> walls = Box();
            List<SkirtingSpot> before = Spots(walls);
            List<SkirtingRun> runs = Runs(Room, true, walls);
            List<Vector2> pts = runs[0].Points;
            pts[0] = V(1410, 0); // người dùng kéo đầu len lùi 60 (nẹp khuôn)
            walls[0].Openings.Clear();
            Assert.Empty(SkirtingDoors.Follow(runs, before, Spots(walls))); // không tự nối

            // dời cửa: chỗ mới vẫn cắt, chỗ cũ người dùng đã sửa thì để nguyên
            walls[0].Openings.Add(Door(3000));
            List<SkirtingRun> after = After(runs, before, walls);
            Assert.Equal(2, after.Count);
            Assert.Contains(after, r => r.Points[0].IsEqualTo(V(1410, 0)) && r.Points[r.Points.Count - 1].IsEqualTo(V(2450, 0)));

            // len người dùng kéo dài qua cửa: sửa cửa khác trên cùng tường không cắt lại chỗ đó
            var over = new List<SkirtingRun> { new SkirtingRun(Len(), Room.ToList(), true) };
            walls = Box();
            before = Spots(walls);
            walls[0].Openings.Add(Door(3000));
            SkirtingRun cut = Assert.Single(After(over, before, walls));
            Assert.Equal(14000 - 900, Polyline2.Length(cut.Points, false), 6);

            // len bẻ vào má cửa 60 (người dùng tự vẽ) → không nối thành khấc
            walls = Box();
            before = Spots(walls);
            runs = Runs(Room, true, walls);
            runs[0].Points.Insert(0, V(1350, -60));
            runs[0].Points.Add(V(450, -60));
            walls[0].Openings.Clear();
            Assert.Empty(SkirtingDoors.Follow(runs, before, Spots(walls)));
        }

        [Fact]
        public void No_Wall_Left_Keeps_Len()
        {
            List<Wall> walls = Box();
            List<SkirtingSpot> before = Spots(walls);
            List<SkirtingRun> runs = Runs(Room, true, walls);
            Assert.Empty(SkirtingDoors.Follow(runs, before, Spots(walls.Skip(1)))); // xóa cả tường có cửa

            foreach (WallVertex v in walls[0].Path)
            {
                v.Y -= 500; // dời tường đi chỗ khác, len đứng yên
            }

            Assert.Empty(SkirtingDoors.Follow(runs, before, Spots(walls)));
        }

        [Fact]
        public void Whole_Room_Moved_With_Len_Changes_Nothing()
        {
            List<Wall> walls = Box();
            List<SkirtingSpot> before = Spots(walls);
            List<SkirtingRun> runs = Runs(Room, true, walls).Select(r => new SkirtingRun(r.Molding, r.Points.Select(p => p + V(10000, 0)).ToList(), r.Closed)).ToList();
            foreach (WallVertex v in walls.SelectMany(w => w.Path))
            {
                v.X += 10000;
            }

            Assert.True(SkirtingDoors.Moved(before, Spots(walls)));
            Assert.Empty(SkirtingDoors.Follow(runs, before, Spots(walls)));
        }

        [Fact]
        public void Different_Len_On_Each_Side_Is_Not_Merged()
        {
            List<Wall> walls = Box();
            List<SkirtingSpot> before = Spots(walls);
            List<SkirtingRun> runs = Runs(new[] { V(0, 0), V(4000, 0) }, false, walls);
            runs[1] = new SkirtingRun(Len("L1"), runs[1].Points, false);
            walls[0].Openings.Clear();
            List<SkirtingRun> after = After(runs, before, walls);
            Assert.Equal(new[] { V(0, 0), V(1350, 0) }, after[0].Points); // khúc trái kéo tới khúc phải
            Assert.Equal(new[] { V(1350, 0), V(4000, 0) }, after[1].Points);

            // vẽ ngược chiều cũng vậy: không trùng nét, không hở
            runs[1] = new SkirtingRun(Len(), Enumerable.Reverse(Runs(new[] { V(0, 0), V(4000, 0) }, false, Box())[1].Points).ToList(), false);
            after = After(runs, before, walls);
            Assert.Equal(4000, after.Sum(r => Polyline2.Length(r.Points, false)), 6);
        }

        [Fact]
        public void Gap_Already_Filled_By_Another_Len_Is_Left_Alone()
        {
            List<Wall> walls = Box();
            List<SkirtingSpot> before = Spots(walls);
            List<SkirtingRun> runs = Runs(Room, true, walls);
            runs.Add(new SkirtingRun(Len(), new List<Vector2> { V(450, 0), V(1350, 0) }, false)); // người dùng tự vẽ bù
            walls[0].Openings.Clear();
            Assert.Empty(SkirtingDoors.Follow(runs, before, Spots(walls)));
        }

        [Fact]
        public void Free_Door_On_Cad_Lines()
        {
            // Cửa tự do trên tường chỉ là nét CAD: không có tường tool, tool trả lại nét tường khi cửa đi → len nối lại.
            Wall Carrier(double x) => new Wall { Path = new List<WallVertex> { new WallVertex(x - 450, -100), new WallVertex(x + 450, -100) }, Thickness = 200, Justification = WallJustification.Center, Openings = new List<WallOpening> { Door(450) } };
            var before = new List<SkirtingSpot> { SkirtingSpot.Of(Carrier(1000), true) };
            var after = new List<SkirtingSpot> { SkirtingSpot.Of(Carrier(2600), true) };
            List<SkirtingRun> runs = Runs(Room, true, new[] { Carrier(1000) });
            SameAsDrawnNow(Apply(runs, SkirtingDoors.Follow(runs, before, after)), Room, true, new[] { Carrier(2600) });
            Assert.True(Assert.Single(Apply(runs, SkirtingDoors.Follow(runs, before, new[] { SkirtingSpot.Empty }))).Closed);
        }

        [Fact]
        public void Door_Over_A_Short_Piece_Erases_It_And_Gives_It_Back()
        {
            List<Wall> walls = Box();
            walls[0].Openings.Add(Door(2100)); // 1550 → 2450: giữa hai cửa còn khúc len 200
            List<SkirtingRun> runs = Runs(Room, true, walls);
            Assert.Equal(2, runs.Count);
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings[1].Station = 1850; // 1300 → 2200: trùm khúc 200
            List<SkirtingChange> changes = SkirtingDoors.Follow(runs, before, Spots(walls));
            Assert.Contains(changes, c => c.Piece is null);
            List<SkirtingRun> after = Apply(runs, changes);
            SameAsDrawnNow(after, Room, true, walls);

            before = Spots(walls);
            walls[0].Openings[1].Station = 2100;
            SameAsDrawnNow(After(after, before, walls), Room, true, walls);
        }

        [Fact]
        public void Curved_Part_Of_The_Path_Is_Kept()
        {
            // Tường phải cong (nhiều dây cung ngắn): cửa ở tường dưới đổi → chỉ hai đầu ở cửa đổi, dây cung giữ nguyên.
            List<Vector2> path = new List<Vector2> { V(0, 0), V(4000, 0) };
            path.AddRange(Enumerable.Range(1, 30).Select(i => V(4000 + (400 * Math.Sin(Math.PI * i / 31)), 3000.0 * i / 31)));
            path.AddRange(new[] { V(4000, 3000), V(0, 3000) });
            List<Wall> walls = Box();
            List<SkirtingRun> runs = Runs(path, true, walls);
            List<SkirtingSpot> before = Spots(walls);
            walls[0].Openings.Clear();
            SkirtingRun loop = Assert.Single(After(runs, before, walls));
            Assert.True(loop.Closed);
            Assert.Equal(path.Count, loop.Points.Count);
        }
    }
}
