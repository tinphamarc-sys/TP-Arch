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
    /// <summary>Vách chung của hai phòng là MỘT bức tường trong dữ liệu (26/12): đoạn vẽ / chép trùng khít tường đang có thì dùng chung tường đó, hình trên bản vẽ không đổi.</summary>
    public class WallDuplicatesTests
    {
        private static Wall Make(string id, bool closed, string justification, params double[] xy)
        {
            var template = new WallTemplate { Thickness = 100, Justification = justification, ManualHeight = true, ManualHeightValue = 3000, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(Enumerable.Range(0, xy.Length / 2).Select(i => P(xy[2 * i], xy[(2 * i) + 1])).ToArray(), closed, NewSettings());
            wall.Id = id;
            wall.MaterialId = "brick";
            wall.LevelId = "L1";
            return wall;
        }

        /// <summary>Phòng kín, đường vẽ là chữ nhật đi ngược chiều kim đồng hồ: Right = vẽ theo mặt ngoài, Left = theo mặt trong.</summary>
        private static Wall Room(string id, double x0, double y0, double x1, double y1, string justification = WallJustification.Right) =>
            Make(id, true, justification, x0, y0, x1, y0, x1, y1, x0, y1);

        private static WallOpening Door(Wall wall, double x, double y, double width = 900, string hinge = OpeningHinge.Start, string swing = OpeningSwing.Left)
        {
            WallOpening door = WallOpening.CreateNew();
            door.Name = "D1";
            door.Width = width;
            door.Hinge = hinge;
            door.Swing = swing;
            door.Station = WallGripRules.FrameOf(wall).Project(P(x, y), out _);
            wall.Openings.Add(door);
            return door;
        }

        private static List<Wall> Joined(IEnumerable<Wall> walls)
        {
            List<Wall> all = walls.Select(WallStorage.Clone).ToList();
            WallJoinResult joins = WallJoiner.Compute(all);
            all.ForEach(w => w.Joins = joins.Joins[w.Id]);
            return all;
        }

        /// <summary>Vùng vẽ ra trên bản vẽ (đã nối góc).</summary>
        private static List<WallRegion> Regions(IEnumerable<Wall> walls) => WallRegions.Build(Joined(walls).Select(w => WallRegions.PieceOf(w, WallGeometry.Compute(w))));

        private static double Area(IEnumerable<WallRegion> regions) => regions.SelectMany(r => r.Loops).Sum(l => (l.IsHole ? -1 : 1) * Math.Abs(Polyline2.SignedArea(l.Points)));

        /// <summary>Tổng thân từng tường — bằng diện tích hình vẽ khi không có đoạn nào nằm hai lần.</summary>
        private static double Bodies(IEnumerable<Wall> walls) => Joined(walls).Sum(w => WallGeometry.Compute(w).HatchRegions.Sum(r => r.Select((l, i) => (i == 0 ? 1 : -1) * Math.Abs(Polyline2.SignedArea(l))).Sum()));

        /// <summary>Tường sau khi bỏ đoạn trùng.</summary>
        private static List<Wall> After(IReadOnlyList<Wall> fresh, IReadOnlyList<Wall> standing, WallDuplicateResult result) =>
            standing.Concat(fresh.Where(w => !result.Rest.ContainsKey(w.Id))).Select(w => result.Updated.TryGetValue(w.Id, out Wall? host) ? host : w).Concat(result.Rest.Values.SelectMany(r => r)).ToList();

        private static string Path(Wall wall) => string.Join(" ", wall.Path.Select(v => $"{v.X:0.#},{v.Y:0.#}")) + (wall.Closed ? " kin" : string.Empty);

        /// <summary>Hình cửa trên bản vẽ (nét + cung), không phụ thuộc cửa thuộc tường nào.</summary>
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
        [InlineData(WallJustification.Right, 4900)] // đường vẽ = mặt ngoài
        [InlineData(WallJustification.Center, 5000)]
        [InlineData(WallJustification.Left, 5100)] // đường vẽ = mặt trong
        public void Room_Copied_Beside_Itself_Shares_The_Wall_Between(string justification, double step)
        {
            Wall a = Room("a", 0, 0, 5000, 4000, justification), b = Room("b", step, 0, step + 5000, 4000, justification);
            List<WallRegion> before = Regions(new[] { a, b });

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Wall rest = Assert.Single(Assert.Single(result.Rest).Value);
            Assert.Equal("b", rest.Id);
            Assert.False(rest.Closed);
            Assert.Equal(4, rest.Path.Count);
            Assert.Empty(result.Updated);
            List<Wall> after = After(new[] { b }, new[] { a }, result);
            Assert.Single(Regions(after));
            Assert.Equal(Area(before), Area(Regions(after)), 0);
            Assert.Equal(Area(Regions(after)), Bodies(after), 0);
            Assert.True(b.Closed); // không sửa tường đưa vào
        }

        [Fact]
        public void Room_Mirrored_Over_Its_Own_Wall_Shares_It()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = WallStorage.Clone(a);
            b.Id = "b";
            WallTransform.Apply(b, p => P(9900 - p.X, p.Y), mirrored: true); // lật qua tim tường phải (4900…5000)

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Assert.False(Assert.Single(Assert.Single(result.Rest).Value).Closed);
            List<Wall> after = After(new[] { b }, new[] { a }, result);
            Assert.Equal(Area(Regions(after)), Bodies(after), 0);
        }

        [Fact]
        public void Room_At_Any_Angle_Shares_The_Wall()
        {
            Func<Vector2, Vector2> turn = p => P((p.X * Math.Cos(0.6)) - (p.Y * Math.Sin(0.6)) + 12345.6, (p.X * Math.Sin(0.6)) + (p.Y * Math.Cos(0.6)) - 987.6);
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 4900, 0, 9900, 4000);
            WallTransform.Apply(a, turn, false);
            WallTransform.Apply(b, turn, false);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Assert.False(Assert.Single(Assert.Single(result.Rest).Value).Closed);
            List<Wall> after = After(new[] { b }, new[] { a }, result);
            Assert.Equal(Area(Regions(after)), Bodies(after), 0);
        }

        [Theory]
        [InlineData(OpeningHinge.Start, OpeningSwing.Left)]
        [InlineData(OpeningHinge.Start, OpeningSwing.Right)]
        [InlineData(OpeningHinge.End, OpeningSwing.Left)]
        [InlineData(OpeningHinge.End, OpeningSwing.Right)]
        public void Door_In_The_Shared_Wall_Moves_To_The_Standing_Wall_And_Looks_The_Same(string hinge, string swing)
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 4900, 0, 9900, 4000);
            WallOpening door = Door(b, 4900, 1500, hinge: hinge, swing: swing), other = Door(b, 7000, 0);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Wall host = result.Updated["a"], rest = Assert.Single(result.Rest["b"]);
            Assert.Equal(door.Id, Assert.Single(host.Openings).Id);
            Assert.Equal(other.Id, Assert.Single(rest.Openings).Id);
            Assert.Equal(Symbol(b, door.Id), Symbol(host, door.Id));
            Assert.Equal(Symbol(b, other.Id), Symbol(rest, other.Id));
            Assert.Empty(a.Openings);

            // Chỗ cửa nay khoét thật: hai phòng thông nhau, trước đó tường phòng cũ lấp kín.
            List<WallRegion> regions = Regions(After(new[] { b }, new[] { a }, result));
            Assert.DoesNotContain(regions, r => WallRegions.Contains(r.Outer.Points, P(4950, 1500)) && !r.Loops.Skip(1).Any(h => WallRegions.Contains(h.Points, P(4950, 1500))));
            Assert.Contains(Regions(new[] { a, b }), r => WallRegions.Contains(r.Outer.Points, P(4950, 1500)) && !r.Loops.Skip(1).Any(h => WallRegions.Contains(h.Points, P(4950, 1500))));
        }

        [Fact]
        public void The_Same_Door_On_Both_Walls_Is_Kept_Once()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 4900, 0, 9900, 4000);
            WallOpening door = Door(a, 5000, 1500);
            Door(b, 4900, 1500);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Assert.Empty(result.Updated);
            Assert.Empty(Assert.Single(result.Rest["b"]).Openings);
            Assert.Equal(door.Id, Assert.Single(a.Openings).Id);
        }

        [Fact]
        public void A_Door_That_Hits_Another_Door_Leaves_Both_Walls_As_Drawn()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 4900, 0, 9900, 4000);
            Door(a, 5000, 1500);
            Door(b, 4900, 1900);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Assert.Empty(result.Rest);
            Assert.Empty(result.Updated);
        }

        [Fact]
        public void A_Wall_Completely_On_Another_Stays()
        {
            Wall a = Room("a", 0, 0, 5000, 4000);
            Assert.Empty(WallDuplicates.Resolve(new[] { Room("b", 0, 0, 5000, 4000) }, new[] { a }).Rest); // chép tại chỗ (rồi xoay)
            Assert.Empty(WallDuplicates.Resolve(new[] { Make("b", false, WallJustification.Left, 1000, 0, 3000, 0) }, new[] { a }).Rest);

            // Phòng lọt đúng giữa bốn phòng: cả bốn vách đều chung.
            Wall[] around = { Room("n", 0, 3900, 5000, 6000), Room("s", 0, -3000, 5000, 100), Room("w", -3000, 0, 100, 4000), Room("e", 4900, 0, 8000, 4000) };
            Assert.Empty(WallDuplicates.Resolve(new[] { a }, around).Rest);
        }

        [Fact]
        public void A_Wall_Drawn_On_From_Inside_A_Standing_Wall_Starts_At_Its_End()
        {
            Wall a = Make("a", false, WallJustification.Center, 0, 0, 4000, 0), b = Make("b", false, WallJustification.Center, 7000, 0, 3000, 0);

            Wall rest = Assert.Single(WallDuplicates.Resolve(new[] { b }, new[] { a }).Rest["b"]);

            Assert.Equal("7000,0 4000,0", Path(rest));
        }

        [Fact]
        public void A_Long_Wall_Over_A_Short_One_Becomes_Two_Pieces_And_Keeps_Its_Doors()
        {
            Wall a = Make("a", false, WallJustification.Center, 2000, 0, 4000, 0), b = Make("b", false, WallJustification.Center, 0, 0, 9000, 0);
            WallOpening left = Door(b, 1000, 0), middle = Door(b, 3000, 0), right = Door(b, 6000, 0);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            Assert.Equal(new[] { "4000,0 9000,0", "0,0 2000,0" }, result.Rest["b"].Select(Path));
            Assert.Equal("b", result.Rest["b"][0].Id);
            Assert.Equal(new[] { right.Id, left.Id }, result.Rest["b"].Select(w => Assert.Single(w.Openings).Id));
            Assert.Equal(middle.Id, Assert.Single(result.Updated["a"].Openings).Id);
            Assert.Equal(1000, result.Updated["a"].Openings[0].Station, 3);
        }

        [Fact]
        public void A_Line_That_Starts_Along_A_Wall_And_Turns_Away_Keeps_Only_The_Turn()
        {
            Wall a = Make("a", false, WallJustification.Center, 0, 0, 5000, 0), b = Make("b", false, WallJustification.Center, 0, 0, 3000, 0, 3000, 2000);

            Wall rest = Assert.Single(WallDuplicates.Resolve(new[] { b }, new[] { a }).Rest["b"]);

            Assert.Equal("3000,0 3000,2000", Path(rest));
        }

        [Theory]
        [InlineData(WallJustification.Left)]
        [InlineData(WallJustification.Center)]
        [InlineData(WallJustification.Right)]
        public void A_Long_Room_Against_Two_Rooms_Shares_Both_And_The_Wall_End_Between_Them(string justification)
        {
            // Hai phòng chồng nhau bên trái (vách ngang chung), phòng dài bên phải.
            Wall low = Room("low", 0, 0, 5000, 2000, justification), long1 = Room("b", 5000, 0, 9000, 4000, justification);
            double step = justification == WallJustification.Right ? 1900 : justification == WallJustification.Left ? 2100 : 2000;
            double beside = justification == WallJustification.Right ? 4900 : justification == WallJustification.Left ? 5100 : 5000;
            Wall high = Room("high", 0, step, 5000, 4000, justification);
            WallTransform.Apply(long1, p => P(p.X + beside - 5000, p.Y), false);

            WallDuplicateResult first = WallDuplicates.Resolve(new[] { high }, new[] { low });
            Assert.Single(first.Rest["high"]);
            List<Wall> standing = After(new[] { high }, new[] { low }, first);
            WallDuplicateResult result = WallDuplicates.Resolve(new[] { long1 }, standing);

            Assert.Equal(4, Assert.Single(result.Rest["b"]).Path.Count);
            List<Wall> after = After(new[] { long1 }, standing, result);
            Assert.Equal(Area(Regions(standing.Concat(new[] { long1 }))), Area(Regions(after)), 0);
            Assert.Equal(Area(Regions(after)), Bodies(after), 0);
        }

        [Fact]
        public void A_Longer_Room_Keeps_The_Part_That_Sticks_Out()
        {
            Wall a = Room("a", 0, 0, 5000, 4000, WallJustification.Left), b = Room("b", 5100, 0, 9000, 6000, WallJustification.Left);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });

            // Phòng a đi tới mặt ngoài y = 4100: đoạn còn lại bắt đầu đúng ở đó, không chồng lên ô góc của phòng a.
            Assert.Equal("5100,0 9000,0 9000,6000 5100,6000 5100,4100", Path(Assert.Single(result.Rest["b"])));
        }

        [Fact]
        public void Rooms_Copied_In_A_Row_Share_Every_Wall()
        {
            Wall a = Room("a", 0, 0, 5000, 4000);
            Wall[] copies = Enumerable.Range(1, 4).Select(i => Room("c" + i, 4900 * i, 0, (4900 * i) + 5000, 4000)).ToArray();

            WallDuplicateResult result = WallDuplicates.Resolve(copies, new[] { a });

            Assert.Equal(4, result.Rest.Count);
            List<Wall> after = After(copies, new[] { a }, result);
            Assert.Equal(Area(Regions(after)), Bodies(after), 0);
            Assert.Equal(6, Assert.Single(Regions(after)).Loops.Count);

            Assert.Single(WallDuplicates.Resolve(copies, new[] { a }, among: false).Rest); // chỉ so với tường đang có
        }

        [Fact]
        public void Door_Of_A_Copy_In_A_Row_Goes_To_The_Copy_Before()
        {
            Wall a = Room("a", 0, 0, 5000, 4000), b = Room("b", 4900, 0, 9900, 4000), c = Room("c", 9800, 0, 14800, 4000);
            WallOpening first = Door(b, 4900, 1500), second = Door(c, 9800, 1500);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b, c }, new[] { a });

            Assert.Equal(first.Id, Assert.Single(result.Updated["a"].Openings).Id);
            Assert.Equal(second.Id, Assert.Single(Assert.Single(result.Rest["b"]).Openings).Id);
            Assert.Empty(Assert.Single(result.Rest["c"]).Openings);
        }

        [Fact]
        public void Only_The_Same_Kind_Of_Wall_Is_Shared()
        {
            Wall a = Room("a", 0, 0, 5000, 4000);
            void Stays(Action<Wall> change)
            {
                Wall b = Room("b", 4900, 0, 9900, 4000);
                change(b);
                WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { a });
                Assert.Empty(result.Rest);
                Assert.Empty(result.Updated);
            }

            Stays(b => b.Height = 1200);
            Stays(b => b.BaseElevation = 300);
            Stays(b => b.MaterialId = "concrete");
            Stays(b => b.LevelId = "L2");
            Stays(b => b.NoJoin = true);
            Stays(b => b.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0));
            Stays(b => b.Path.ForEach(v => v.X += 2)); // lệch 2 mm: người dùng cố ý hay lỡ tay, hình vẽ là phần hợp
            Stays(b =>
            {
                b.TypeId = "khac";
                a.TypeId = "gach";
            });
            a.TypeId = string.Empty;
            Assert.Single(WallDuplicates.Resolve(new[] { Room("b", 4900, 0, 9900, 4000) }, new[] { a }).Rest);
            a.NoJoin = true;
            Assert.Empty(WallDuplicates.Resolve(new[] { Room("b", 4900, 0, 9900, 4000) }, new[] { a }).Rest);
        }

        [Fact]
        public void Plaster_Seen_From_Both_Rooms_Is_The_Same_Wall()
        {
            Wall Plastered(string id, double x)
            {
                Wall wall = Room(id, x, 0, x + 5000, 4000);
                wall.Finishes.Left = new WallFinish(FinishType.Inner, 15, true, 0);
                wall.Finishes.Right = new WallFinish(FinishType.Outer, 20, true, 0);
                return wall;
            }

            Wall b = Plastered("b", 4900);
            Door(b, 4900, 1500);
            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, new[] { Plastered("a", 0) });

            Assert.Single(result.Rest["b"]);
            Assert.Single(result.Updated["a"].Openings);
        }

        [Fact]
        public void A_Room_Of_Single_Walls_Shares_As_Well()
        {
            // Phòng cũ vẽ bằng bốn tường rời: đầu tường không có ô góc, sau khi bỏ đoạn trùng góc phải tự nối lại.
            Wall[] standing =
            {
                Make("s", false, WallJustification.Center, 0, 0, 5000, 0), Make("e", false, WallJustification.Center, 5000, 0, 5000, 4000),
                Make("n", false, WallJustification.Center, 5000, 4000, 0, 4000), Make("w", false, WallJustification.Center, 0, 4000, 0, 0),
            };
            Wall b = Room("b", 5000, 0, 10000, 4000, WallJustification.Center);

            WallDuplicateResult result = WallDuplicates.Resolve(new[] { b }, standing);

            Assert.False(Assert.Single(result.Rest["b"]).Closed);
            List<Wall> after = After(new[] { b }, standing, result);
            Assert.Equal((10100 * 4100) - (2 * 4900 * 3900), Area(Regions(after)), 0);
            Assert.Equal(Area(Regions(after)), Bodies(after), 0);

            // Chỉ một bức đứng riêng dài đúng cạnh phòng.
            WallDuplicateResult alone = WallDuplicates.Resolve(new[] { b }, new[] { standing[1] });
            Assert.Single(alone.Rest["b"]);
            Assert.Equal((5100 * 4100) - (4900 * 3900), Area(Regions(After(new[] { b }, new[] { standing[1] }, alone))), 0);
        }

        [Fact]
        public void Curved_Walls_Stay_And_Broken_Walls_Do_Not_Stop_The_Command()
        {
            Wall a = Make("a", false, WallJustification.Center, 0, 0, 5000, 0), bent = Make("b", false, WallJustification.Center, 0, 0, 5000, 0);
            a.Path[0].Bulge = bent.Path[0].Bulge = 0.4;
            Assert.Empty(WallDuplicates.Resolve(new[] { bent }, new[] { a }).Rest);

            Wall broken = Make("x", false, WallJustification.Center, 0, 0, 5000, 0);
            broken.Path.Clear();
            Assert.Empty(WallDuplicates.Resolve(new[] { broken, Make("c", false, WallJustification.Center, 0, 900, 5000, 900) }, new[] { broken, a }).Rest);
            Assert.Throws<ArgumentNullException>(() => WallDuplicates.Resolve(null!, new[] { a }));
            Assert.Throws<ArgumentNullException>(() => WallDuplicates.Resolve(new[] { a }, null!));
        }
    }
}
