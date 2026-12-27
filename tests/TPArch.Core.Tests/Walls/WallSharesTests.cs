using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>
    /// Vách chung nằm ở một phòng, phòng bên cắt hở ở đó. Sửa phòng này thì phòng kia phải đứng yên: xóa / dời phòng giữ vách → phòng bên lấy lại đoạn của mình, kèm cửa ở đó (26/12).
    /// </summary>
    public class WallSharesTests
    {
        private static Wall Make(string id, bool closed, string justification, params double[] xy)
        {
            var template = new WallTemplate { Thickness = 100, Justification = justification, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(Enumerable.Range(0, xy.Length / 2).Select(i => P(xy[2 * i], xy[(2 * i) + 1])).ToArray(), closed, NewSettings());
            wall.Id = id;
            wall.Name = id;
            wall.MaterialId = "brick";
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Phòng kín vẽ theo mặt trong (như lệnh vẽ tường mặc định).</summary>
        private static Wall Room(string id, double x0, double y0, double x1, double y1, string justification = WallJustification.Left) =>
            Make(id, true, justification, x0, y0, x1, y0, x1, y1, x0, y1);

        private static WallOpening Door(Wall wall, double x, double y, string hinge = OpeningHinge.Start, string swing = OpeningSwing.Left)
        {
            WallOpening door = WallOpening.CreateNew();
            door.Name = "D1";
            door.Width = 900;
            door.Hinge = hinge;
            door.Swing = swing;
            door.Station = WallGripRules.FrameOf(wall).Project(P(x, y), out _);
            wall.Openings.Add(door);
            return door;
        }

        /// <summary>Vẽ lần lượt, mỗi tường mới dùng chung tường đang có.</summary>
        private static List<Wall> Draw(params Wall[] walls)
        {
            var there = new List<Wall>();
            foreach (Wall wall in walls)
            {
                WallDuplicateResult result = WallDuplicates.Resolve(new[] { wall }, there);
                there = there.Select(w => result.Updated.TryGetValue(w.Id, out Wall? host) ? host : w).ToList();
                there.AddRange(result.Rest.TryGetValue(wall.Id, out List<Wall>? rest) ? rest : new List<Wall> { wall });
            }

            return there;
        }

        private static List<Wall> After(IEnumerable<Wall> walls, WallShareResult result) =>
            walls.Where(w => !result.Removed.Contains(w.Id)).Select(w => result.Updated.TryGetValue(w.Id, out Wall? whole) ? whole : w).ToList();

        private static List<WallRegion> Regions(IEnumerable<Wall> walls)
        {
            List<Wall> all = walls.Select(WallStorage.Clone).ToList();
            WallJoinResult joins = WallJoiner.Compute(all);
            all.ForEach(w => w.Joins = joins.Joins[w.Id]);
            return WallRegions.Build(all.Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));
        }

        private static double Area(IEnumerable<Wall> walls) => Regions(walls).SelectMany(r => r.Loops).Sum(l => (l.IsHole ? -1 : 1) * Math.Abs(Polyline2.SignedArea(l.Points)));

        /// <summary>Đường vẽ, tường kín bắt đầu ở góc nào cũng như nhau.</summary>
        private static string Path(Wall wall)
        {
            List<string> points = wall.Path.Select(v => $"{v.X:0.#},{v.Y:0.#}").ToList();
            if (!wall.Closed)
            {
                return string.Join(" ", points);
            }

            int first = points.IndexOf(points.OrderBy(p => p, StringComparer.Ordinal).First());
            return string.Join(" ", points.Skip(first).Concat(points.Take(first))) + " kin";
        }

        private static List<string> Symbol(Wall wall, string openingId)
        {
            Wall only = WallStorage.Clone(wall);
            only.Openings.RemoveAll(o => o.Id != openingId);
            OpeningSymbol symbol = Assert.Single(WallGeometry.Compute(only, _ => DoorSymbol.Door1).Symbols);
            string At(Vector2 p) => $"{p.X:0},{p.Y:0}";
            return symbol.Lines.Select(l => string.Join(" ", new[] { At(l.Start), At(l.End) }.OrderBy(x => x)))
                .Concat(symbol.Arcs.Select(a => $"cung {At(a.Center)} r{a.Radius:0}")).OrderBy(x => x).ToList();
        }

        [Theory]
        [InlineData(WallJustification.Left, 5100)]
        [InlineData(WallJustification.Center, 5000)]
        [InlineData(WallJustification.Right, 4900)]
        public void Erasing_The_Room_That_Holds_The_Shared_Wall_Leaves_The_Next_Room_Closed(string justification, double step)
        {
            Wall a = Room("a", 0, 0, 5000, 4000, justification), b = Room("b", step, 0, step + 5000, 4000, justification);
            List<Wall> both = Draw(a, b);
            Assert.False(both[1].Closed);

            WallShareResult result = WallShares.Restore(both.Skip(1).ToList(), both);

            Wall whole = Assert.Single(result.Updated).Value;
            Assert.Equal("b", whole.Id);
            Assert.Equal(Path(b), Path(whole));
            Assert.Null(whole.Shared);
            Assert.Empty(result.Removed);
            Assert.False(both[1].Closed); // không sửa tường đưa vào
        }

        [Fact]
        public void Erasing_The_Other_Room_Changes_Nothing()
        {
            List<Wall> both = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));

            Assert.False(WallShares.Restore(both.Take(1).ToList(), both).Any);
            Assert.False(WallShares.Restore(both, both).Any);
        }

        [Theory]
        [InlineData(OpeningHinge.Start, OpeningSwing.Left)]
        [InlineData(OpeningHinge.Start, OpeningSwing.Right)]
        [InlineData(OpeningHinge.End, OpeningSwing.Left)]
        [InlineData(OpeningHinge.End, OpeningSwing.Right)]
        public void The_Door_In_The_Shared_Wall_Stays_With_The_Room_That_Is_Left(string hinge, string swing)
        {
            List<Wall> both = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));
            WallOpening door = Door(both[0], 5000, 1500, hinge, swing);
            Door(both[0], 2000, 0);

            WallShareResult result = WallShares.Restore(both.Skip(1).ToList(), both);

            Wall whole = Assert.Single(result.Updated).Value;
            Assert.True(whole.Closed);
            Assert.Equal(door.Id, Assert.Single(whole.Openings).Id);
            Assert.Equal(Symbol(both[0], door.Id), Symbol(whole, door.Id));
        }

        [Fact]
        public void Erasing_Just_The_Partition_Opens_The_Rooms()
        {
            // Vách vẽ trước, phòng vẽ sau dựa vào vách: bấm vách rồi Delete là muốn bỏ vách.
            List<Wall> walls = Draw(Make("v", false, WallJustification.Center, 5050, -50, 5050, 4050), Room("b", 5100, 0, 10100, 4000));
            Assert.False(walls[1].Closed);

            Assert.False(WallShares.Restore(walls.Skip(1).ToList(), walls).Any);

            // Vách còn chạy tiếp ra ngoài phòng (tường dài): xóa tường dài thì phòng vẫn đủ mặt.
            walls = Draw(Make("v", false, WallJustification.Center, 5050, -3000, 5050, 6000), Room("b", 5100, 0, 10100, 4000));
            Assert.True(Assert.Single(WallShares.Restore(walls.Skip(1).ToList(), walls).Updated).Value.Closed);
        }

        [Fact]
        public void A_Room_Between_Two_Rooms_Gets_Back_Only_The_Side_That_Is_Gone()
        {
            Wall middle = Room("m", 5100, 0, 10100, 4000);
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("c", 10200, 0, 15200, 4000), middle);
            Assert.Equal(4, walls.Count); // phòng giữa còn hai mảnh: trên và dưới
            double before = Area(walls);

            List<Wall> now = walls.Where(w => w.Id != "a").ToList();
            WallShareResult result = WallShares.Restore(now, walls);

            Wall whole = Assert.Single(result.Updated).Value;
            Assert.Equal("m", whole.Id);
            Assert.False(whole.Closed); // bên phải vẫn dùng chung
            Assert.Single(result.Removed);
            List<Wall> after = After(now, result);
            Assert.Equal(2, after.Count);
            Assert.Equal(Area(new[] { Room("c", 10200, 0, 15200, 4000), middle }), Area(after), 0);
            Assert.True(before > Area(after));

            // Xóa nốt phòng bên phải: phòng giữa lại là phòng kín như lúc vẽ.
            now = after.Where(w => w.Id != "c").ToList();
            result = WallShares.Restore(now, after);
            Assert.Equal(Path(middle), Path(Assert.Single(result.Updated).Value));
        }

        [Fact]
        public void Both_Neighbours_Erased_At_Once()
        {
            Wall middle = Room("m", 5100, 0, 10100, 4000);
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("c", 10200, 0, 15200, 4000), middle);
            List<Wall> now = walls.Where(w => w.Id != "a" && w.Id != "c").ToList();

            WallShareResult result = WallShares.Restore(now, walls);

            Assert.Equal(Path(middle), Path(Assert.Single(After(now, result))));
        }

        [Fact]
        public void Four_Rooms_Around_A_Point()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 5100, 0, 10100, 4000), c = Room("c", 0, 4100, 5000, 8100), d = Room("d", 5100, 4100, 10100, 8100);
            List<Wall> walls = Draw(a, b, c, d);
            Assert.Equal(4, walls.Count);
            Assert.Equal(Area(new[] { a, b, c, d }), Area(walls), 0);

            foreach (string gone in new[] { "a", "b", "c", "d" })
            {
                List<Wall> now = walls.Where(w => w.Id != gone).ToList();
                List<Wall> after = After(now, WallShares.Restore(now, walls));
                Assert.Equal(Area(new[] { a, b, c, d }.Where(w => w.Id != gone)), Area(after), 0);
                Assert.Equal(Regions(new[] { a, b, c, d }.Where(w => w.Id != gone)).Sum(r => r.Loops.Count), Regions(after).Sum(r => r.Loops.Count));
            }
        }

        [Fact]
        public void A_Longer_Room_Gets_Back_The_Middle_Of_Its_Side()
        {
            Wall a = Room("a", 0, 1000, 5000, 3000), b = Room("b", 5100, 0, 10100, 4000);
            List<Wall> walls = Draw(a, b);
            Assert.Equal(6, walls[1].Path.Count);

            Assert.Equal(Path(b), Path(Assert.Single(WallShares.Restore(walls.Skip(1).ToList(), walls).Updated).Value));
        }

        [Fact]
        public void A_Wall_Drawn_On_From_Another_Gets_Its_First_Part_Back()
        {
            Wall a = Make("a", false, WallJustification.Center, 0, 0, 5000, 0, 5000, 3000), b = Make("b", false, WallJustification.Center, 3000, 0, 9000, 0);
            List<Wall> walls = Draw(a, b);
            Assert.True(walls[1].Path[0].X > 4900);

            Assert.Equal(Path(b), Path(Assert.Single(WallShares.Restore(walls.Skip(1).ToList(), walls).Updated).Value));
        }

        [Fact]
        public void Moving_The_Other_Room_Away_Or_Making_It_Smaller_Leaves_This_Room_Whole()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 5100, 0, 10100, 4000);
            List<Wall> walls = Draw(a, b);

            List<Wall> now = walls.Select(WallStorage.Clone).ToList();
            TempDimRules.Translate(now[0], P(-3000, 0));
            Assert.Equal(Path(b), Path(WallShares.Restore(now, walls).Updated["b"]));

            // Cạnh trên của phòng a hạ xuống: phần vách ở trên phải còn.
            now = walls.Select(WallStorage.Clone).ToList();
            Assert.Empty(TempDimRules.MoveWall(now[0], P(0, -1000), new[] { now[1] }, 2));
            WallShareResult result = WallShares.Restore(now, walls);
            Assert.Equal(Path(b), Path(result.Updated["b"]));
            WallDuplicateResult again = WallDuplicates.Resolve(new[] { result.Updated["b"] }, new[] { now[0] });
            Wall rest = Assert.Single(again.Rest["b"]);
            Assert.False(rest.Closed);
            Assert.Equal(Area(new[] { Room("x", 0, 0, 5000, 3000), b }), Area(new[] { now[0], rest }), 0);
        }

        [Fact]
        public void Pulling_The_Shared_Wall_Itself_Takes_Both_Rooms()
        {
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));
            List<Wall> now = walls.Select(WallStorage.Clone).ToList();

            Assert.Single(TempDimRules.MoveWall(now[0], P(500, 0), new[] { now[1] }, 1));

            Assert.False(WallShares.Restore(now, walls).Any);
            Assert.Equal(Area(new[] { Room("x", 0, 0, 5500, 4000), Room("y", 5600, 0, 10100, 4000) }), Area(now), 0);

            // Kéo xong vẫn nhớ đoạn dùng chung ở chỗ mới.
            Assert.Equal(Path(Room("y", 5600, 0, 10100, 4000)), Path(Assert.Single(WallShares.Restore(now.Skip(1).ToList(), now).Updated).Value));
        }

        [Fact]
        public void Making_This_Room_Longer_Continues_Its_Side()
        {
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));
            List<Wall> now = walls.Select(WallStorage.Clone).ToList();
            Wall b = now[1];
            int top = Enumerable.Range(0, b.Path.Count - 1).First(i => b.Path[i].Y == 4000 && b.Path[i + 1].Y == 4000);

            TempDimRules.MoveWall(b, P(0, 800), new[] { now[0] }, top);

            Assert.Equal(Path(Room("b", 5100, 0, 10100, 4800)), Path(WallShares.Restore(now, walls).Updated["b"]));
        }

        [Fact]
        public void An_End_The_User_Pulled_Away_Stays_Open()
        {
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));
            List<Wall> now = walls.Select(WallStorage.Clone).ToList();
            int end = now[1].Path[0].Y > 2000 ? 0 : now[1].Path.Count - 1;
            WallGripRules.MoveVertex(now[1], end, P(6500, 4000)); // chừa lối đi

            Assert.False(WallShares.Restore(now, walls).Any);
        }

        [Fact]
        public void A_Copy_Of_The_Open_Room_Is_A_Whole_Room_With_Its_Door()
        {
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));
            WallOpening door = Door(walls[0], 5000, 1500, OpeningHinge.End, OpeningSwing.Right);
            Door(walls[0], 2000, 0); // cửa ngoài của phòng bên trái: không theo

            WallShareResult result = WallShares.Detached(new[] { walls[1] }, new[] { walls[0] });

            Wall whole = Assert.Single(result.Updated).Value;
            Assert.Equal(Path(Room("b", 5100, 0, 10100, 4000)), Path(whole));
            Assert.Equal(door.Id, Assert.Single(whole.Openings).Id);
            Assert.Equal(Symbol(walls[0], door.Id), Symbol(whole, door.Id));
            Assert.False(walls[1].Closed); // không sửa tường đưa vào
            Assert.Equal(2, walls[0].Openings.Count);

            // Bản chép đặt sát bên phải: phòng gốc nhận cửa đó trên cạnh chung, vẫn hai phòng, một nét.
            Wall copy = WallEdits.Copy(whole, P(5100, 0));
            WallDuplicateResult next = WallDuplicates.Resolve(new[] { copy }, walls);
            Assert.False(Assert.Single(next.Rest[copy.Id]).Closed);
            Assert.Single(next.Updated["b"].Openings);
        }

        [Fact]
        public void Rooms_Copied_Together_Keep_Sharing_Their_Wall()
        {
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000), Room("c", 10200, 0, 15200, 4000));

            // Chọn b, c (bỏ a): b có lại vách trái của mình, c vẫn dùng chung vách với b.
            WallShareResult result = WallShares.Detached(walls.Skip(1).ToList(), walls.Take(1).ToList());
            Assert.Equal("b", Assert.Single(result.Updated).Key);
            Assert.False(WallShares.Detached(walls, new Wall[0]).Any);

            // Bản chép cả nhóm cũng nhớ vách chung như bản gốc.
            List<Wall> pair = walls.Take(2).Select(w => WallEdits.Copy(w, P(20000, 1000))).ToList();
            Assert.Equal(pair[1].Id, Assert.Single(WallShares.Restore(walls.Concat(pair.Skip(1)).ToList(), walls.Concat(pair).ToList()).Updated).Key);
        }

        [Fact]
        public void Turned_And_Mirrored_Rooms_Remember_The_Shared_Side()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 5100, 0, 10100, 4000);
            Func<Vector2, Vector2> turn = p => P((p.X * Math.Cos(0.6)) + (p.Y * Math.Sin(0.6)) + 12345.6, (p.X * Math.Sin(0.6)) - (p.Y * Math.Cos(0.6)) - 987.6);
            List<Wall> walls = Draw(a, b);
            walls.ForEach(w => WallTransform.Apply(w, turn, mirrored: true));
            WallTransform.Apply(b, turn, mirrored: true);

            Wall whole = Assert.Single(WallShares.Restore(walls.Skip(1).ToList(), walls).Updated).Value;

            Assert.True(whole.Closed);
            Assert.Equal(Area(new[] { b }), Area(new[] { whole }), 0);
        }

        [Fact]
        public void Pieces_Someone_Changed_Are_Not_Merged_Into_One()
        {
            Wall middle = Room("m", 5100, 0, 10100, 4000);
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("c", 10200, 0, 15200, 4000), middle);
            Wall piece = walls.Last();
            piece.Height = 2000; // người dùng hạ mảnh này

            List<Wall> now = walls.Where(w => w.Id != "a").ToList();
            WallShareResult result = WallShares.Restore(now, walls);

            Assert.Empty(result.Removed);
        }

        [Fact]
        public void The_Mark_Is_Saved_With_The_Wall_And_Follows_Its_Ends()
        {
            List<Wall> walls = Draw(Room("a", 0, 0, 5000, 4000), Room("b", 5100, 0, 10100, 4000));
            Wall open = WallStorage.Clone(walls[1]);
            Assert.Equal(2, open.Shared!.Count);
            Assert.Equal(open.SharedAt(true)!.Id, open.SharedAt(false)!.Id);
            Assert.Null(walls[0].Shared);

            SharedEnd start = open.SharedAt(true)!;
            WallMerge.Reverse(open);
            Assert.Same(start, open.SharedAt(false));

            WallSplitResult split = WallSplit.AtPoints(walls[1], P(10100, 2000), null);
            Assert.Equal(2, split.Pieces.Count);
            Assert.Equal(new[] { 1, 1 }, split.Pieces.Select(p => p.Shared!.Count));
            WallEditResult merged = WallMerge.Merge(split.Pieces[0], split.Pieces[1]);
            Assert.Equal(2, merged.Wall!.Shared!.Count);
            Assert.Null(WallEdits.Offset(walls[1], 500, P(7000, 2000)).Added[0].Shared);
        }
    }
}
