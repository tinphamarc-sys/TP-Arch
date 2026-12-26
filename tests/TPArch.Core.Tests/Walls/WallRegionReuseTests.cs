using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Vẽ lại vùng tường mà dùng lại nét đang có (25/12, AGENTS 37): chọn đúng nét cũ, giữ đúng góc bắt đầu.</summary>
    public class WallRegionReuseTests
    {
        private static WallRegionLoop Loop(bool hole, params (double X, double Y, string Source)[] corners) =>
            new WallRegionLoop(corners.Select(c => P(c.X, c.Y)).ToList(), corners.Select(c => c.Source).ToList(), hole);

        /// <summary>Tường 1 đứng riêng, dài <paramref name="length"/>: mặt phải (dưới), đầu, mặt trái (trên), đầu.</summary>
        private static WallRegionLoop Bar(string id, double x, double y, double length) => Loop(false,
            (x, y, id + "|right"), (x + length, y, id + "|end"), (x + length, y + 100, id + "|left"), (x, y + 100, id + "|end"));

        private static WallRegionLoop Turn(WallRegionLoop loop, int by) => new WallRegionLoop(
            loop.Points.Skip(by).Concat(loop.Points.Take(by)).ToList(), loop.Sources.Skip(by).Concat(loop.Sources.Take(by)).ToList(), loop.IsHole, loop.Open);

        private static List<BulgePoint> Line(WallRegionLoop loop, Func<Vector2, Vector2>? map = null)
        {
            WallRegionLoop drawn = WallRegionEdits.Drawn(loop, out List<double> bulges);
            return drawn.Points.Select((p, i) => new BulgePoint(map is null ? p : map(p), bulges[i])).ToList();
        }

        private static WallRegionData Data(string key, params WallRegionLoop[] loops) => WallRegionData.From(new WallRegion(key, loops.ToList()), "L1");

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void Align_Starts_At_The_Same_Corner_Of_The_Wall(int turn)
        {
            WallRegionLoop old = Turn(Bar("a", 0, 0, 3000), 1); // nét cũ bắt đầu ở góc dưới phải
            WallRegionLoop fresh = WallRegionReuse.Align(Turn(Bar("a", 500, 700, 4000), turn), old);

            Assert.Equal(P(4500, 700), fresh.Points[0]); // vẫn góc dưới phải, dù tường đã dời và dài ra
            Assert.Equal("a|end", fresh.Sources[0]);
            Assert.Equal("a|right", fresh.Sources[3]);
        }

        [Fact]
        public void Align_Picks_The_Nearest_Of_Equal_Corners()
        {
            // Hai má cửa cùng nguồn: góc (mặt phải → đầu) có hai chỗ → lấy chỗ gần đỉnh đầu nét đang có.
            WallRegionLoop fresh = Loop(false, (0, 0, "a|right"), (1000, 0, "a|end"), (1000, 100, "a|left"), (0, 100, "a|end"),
                (0, 200, "a|right"), (3000, 200, "a|end"), (3000, 300, "a|left"), (0, 300, "a|end"));
            WallRegionLoop like = Loop(false, (1000, 0, "a|end"), (1000, 100, "a|left"), (0, 100, "a|end"), (0, 0, "a|right"));

            Assert.Equal(P(1000, 0), WallRegionReuse.Align(fresh, like).Points[0]);
            Assert.Equal(P(3000, 200), WallRegionReuse.Align(fresh, like, P(2900, 200)).Points[0]);
        }

        [Fact]
        public void Align_Of_Another_Wall_Uses_The_Nearest_Corner()
        {
            WallRegionLoop fresh = WallRegionReuse.Align(Bar("copy", 0, 5000, 3000), Turn(Bar("a", 0, 0, 3000), 2), P(3000, 5100));

            Assert.Equal(P(3000, 5100), fresh.Points[0]); // bản chép: mã tường mới, vẫn đúng đỉnh đầu của nét chép
            Assert.Equal("copy|left", fresh.Sources[0]);
        }

        /// <summary>Phòng một tường khép, cửa ở cạnh dưới (x 1000–1900): một nét chữ C 12 đỉnh, bắt đầu ở má phải mặt ngoài.</summary>
        private static WallRegionLoop RoomWithDoor() => Loop(false,
            (1900, -100, "t|left"), (5100, -100, "t|left"), (5100, 4100, "t|left"), (-100, 4100, "t|left"), (-100, -100, "t|left"), (1000, -100, "t|end"),
            (1000, 0, "t|right"), (0, 0, "t|right"), (0, 4000, "t|right"), (5000, 4000, "t|right"), (5000, 0, "t|right"), (1900, 0, "t|end"));

        /// <summary>Thêm cửa ở cạnh trên (x 2050–2950): mảnh bên phải.</summary>
        private static WallRegionLoop RightHalf() => Loop(false, (2950, 4100, "t|end"), (2950, 4000, "t|right"), (5000, 4000, "t|right"), (5000, 0, "t|right"), (1900, 0, "t|end"),
            (1900, -100, "t|left"), (5100, -100, "t|left"), (5100, 4100, "t|left"));

        [Fact]
        public void Align_Keeps_The_Numbers_Of_The_Corners_That_Stay()
        {
            Assert.Equal(new[] { P(1900, -100), P(5100, -100), P(5100, 4100) }, WallRegionReuse.Align(RightHalf(), RoomWithDoor()).Points.Take(3));

            // Đỉnh đầu nét cũ nằm ở mảnh bên kia: ba góc trong của mảnh này vẫn là đỉnh số 5, 6, 7.
            WallRegionLoop fresh = WallRegionReuse.Align(RightHalf(), Turn(RoomWithDoor(), 4));
            Assert.Equal(new[] { P(5000, 4000), P(5000, 0), P(1900, 0) }, fresh.Points.Skip(5));
        }

        [Fact]
        public void SameCorners_Finds_The_Corners_A_Dimension_Can_Keep()
        {
            WallRegionLoop old = RoomWithDoor();
            WallRegionLoop half = WallRegionReuse.Align(RightHalf(), old);
            Assert.Equal(new[] { 1, 2 }, Kept(WallRegionReuse.SameCorners(old.Points, old, half)));

            // Tường dày thêm 50 ra ngoài: mọi góc dời đi nhưng vẫn đúng số.
            var thicker = new WallRegionLoop(old.Points.Select(p => P(p.X < 0 ? p.X - 50 : p.X > 5000 ? p.X + 50 : p.X, p.Y < 0 ? p.Y - 50 : p.Y > 4000 ? p.Y + 50 : p.Y)).ToList(), old.Sources, false);
            Assert.Equal(Enumerable.Range(0, 12), Kept(WallRegionReuse.SameCorners(old.Points, old, thicker)));

            // Lệch một số: cùng tên mặt tường nhưng góc cũ giờ mang số khác.
            Assert.Empty(Kept(WallRegionReuse.SameCorners(old.Points, old, Turn(old, 1))));
        }

        [Fact]
        public void SameCorners_Without_Data_Goes_By_Place()
        {
            WallRegionLoop bar = Bar("a", 0, 0, 3000);
            var backwards = new List<Vector2> { bar.Points[0], bar.Points[3], bar.Points[2], bar.Points[1] };

            Assert.Equal(new[] { 0, 2 }, Kept(WallRegionReuse.SameCorners(backwards, null, bar)));
            Assert.Equal(new[] { 1, 2 }, Kept(WallRegionReuse.SameCorners(new[] { P(0, 0), P(3000, 0), P(3000, 100), P(2000, 200), P(0, 100) }, bar, bar))); // người dùng thêm một đỉnh
        }

        private static IEnumerable<int> Kept(bool[] same) => Enumerable.Range(0, same.Length).Where(i => same[i]);

        [Fact]
        public void Align_Leaves_Open_Lines_Alone()
        {
            var open = new WallRegionLoop(new List<Vector2> { P(0, 0), P(1000, 0) }, new List<string> { "a|left", string.Empty }, false, true);

            Assert.Same(open, WallRegionReuse.Align(open, open, P(1000, 0)));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        public void Fit_Accepts_A_Moved_Line_Whatever_Its_First_Corner(int turn)
        {
            WallRegionLoop loop = Bar("a", 0, 0, 3000);
            WallRegionLoop? fit = WallRegionReuse.Fit(loop, Line(Turn(loop, turn)), true, out bool reversed);

            Assert.NotNull(fit);
            Assert.False(reversed);
            Assert.Equal(loop.Points[turn], fit!.Points[0]);
            Assert.Equal(loop.Sources[turn], fit.Sources[0]);
        }

        [Fact]
        public void Fit_Knows_A_Mirrored_Line_Runs_Backwards()
        {
            WallRegionLoop loop = Bar("a", 0, 0, 3000);
            List<BulgePoint> mirrored = Line(Bar("a", 0, 0, 3000), p => P(3000 - p.X, p.Y));

            Assert.NotNull(WallRegionReuse.Fit(loop, mirrored, true, out bool reversed));
            Assert.True(reversed);
        }

        [Fact]
        public void Fit_Refuses_Another_Shape()
        {
            WallRegionLoop loop = Bar("a", 0, 0, 3000);

            Assert.Null(WallRegionReuse.Fit(loop, Line(Bar("a", 0, 0, 3001)), true, out _));
            Assert.Null(WallRegionReuse.Fit(loop, Line(loop), false, out _)); // nét đã hở
            Assert.Null(WallRegionReuse.Fit(loop, Line(loop).Take(3).ToList(), true, out _));
            Assert.Null(WallRegionReuse.Fit(loop, new List<BulgePoint>(), true, out _));
        }

        [Fact]
        public void Fit_Works_With_Arcs_Both_Ways()
        {
            // Tường vành khăn nửa vòng: hai cung + hai đầu.
            var points = new List<Vector2>();
            points.AddRange(Enumerable.Range(0, 49).Select(i => P(2000 * Math.Cos(Math.PI * i / 48), 2000 * Math.Sin(Math.PI * i / 48))));
            points.AddRange(Enumerable.Range(0, 49).Select(i => P(-1900 * Math.Cos(Math.PI * i / 48), 1900 * Math.Sin(Math.PI * i / 48))));
            var loop = new WallRegionLoop(points, points.Select((_, i) => i == 48 || i == 97 ? "a|end" : i < 48 ? "a|right" : "a|left").ToList(), false);
            List<BulgePoint> line = Line(loop);
            Assert.True(line.Count < 10); // có gom cung

            Assert.NotNull(WallRegionReuse.Fit(loop, line, true, out bool reversed));
            Assert.False(reversed);

            // Cùng hình đi ngược: đỉnh đảo thứ tự, cung đổi dấu và lùi một cạnh.
            var back = Enumerable.Range(0, line.Count).Select(i => new BulgePoint(line[(line.Count - i) % line.Count].Point, -line[line.Count - 1 - i].Bulge)).ToList();
            Assert.NotNull(WallRegionReuse.Fit(loop, back, true, out reversed));
            Assert.True(reversed);

            // Đỉnh đúng mà cung kéo phẳng → hình khác.
            Assert.Null(WallRegionReuse.Fit(loop, line.Select(v => new BulgePoint(v.Point, 0)).ToList(), true, out _));
        }

        [Fact]
        public void Match_Follows_The_Shared_Walls()
        {
            var old = new[] { Data("L1|brick|1", Bar("a", 0, 0, 3000)), Data("L1|brick|1", Bar("b", 0, 5000, 3000)) };
            var fresh = new[] { new WallRegion("L1|brick|1", new List<WallRegionLoop> { Bar("b", 0, 6000, 3000) }), new WallRegion("L1|brick|1", new List<WallRegionLoop> { Bar("a", 0, 5000, 3000) }) };

            Assert.Equal(new[] { (1, 1), (0, 0) }, WallRegionReuse.Match(fresh, old));
        }

        [Fact]
        public void Match_Of_A_Split_Region_Gives_The_Line_Once_And_The_Look_Twice()
        {
            // Một dải tường hai bức bị chia đôi: nửa lớn (chung nhiều mặt) lấy nét cũ, nửa kia vẽ nét mới theo kiểu nét cũ.
            WallRegionLoop joined = Loop(false, (0, 0, "a|right"), (3000, 0, "b|right"), (6000, 0, "b|end"), (6000, 100, "b|left"), (3000, 100, "a|left"), (0, 100, "a|end"));
            var fresh = new[]
            {
                new WallRegion("L1|brick|1", new List<WallRegionLoop> { Loop(false, (4000, 0, "b|right"), (6000, 0, "b|end"), (6000, 100, "b|left"), (4000, 100, "b|cut")) }),
                new WallRegion("L1|brick|1", new List<WallRegionLoop> { Loop(false, (0, 0, "a|right"), (3000, 0, "b|right"), (3200, 0, "b|end"), (3200, 100, "b|left"), (0, 100, "a|end")) }),
            };

            Assert.Equal(new[] { (-1, 0), (0, 0) }, WallRegionReuse.Match(fresh, new[] { Data("L1|brick|1", joined) }));
        }

        [Fact]
        public void Match_Keeps_Plaster_And_Core_Apart_And_Both_Faces_Apart()
        {
            // Phòng trát hai mặt cùng loại: nét trát ngoài và trong cùng các tường, khác mặt.
            WallRegionLoop outside = Loop(false, (0, 0, "a|right"), (100, 0, "a|right"), (100, 100, "a|right"));
            WallRegionLoop inside = Loop(false, (10, 10, "a|left"), (90, 10, "a|left"), (90, 90, "a|left"));
            string finish = WallRegions.FinishKeyOf(new Wall { LevelId = "L1" }, FinishType.Inner);
            var old = new[] { Data(finish, inside), Data(finish, outside), Data("L1|brick|1", Bar("a", 0, 0, 3000)) };
            var fresh = new[]
            {
                new WallRegion(finish, new List<WallRegionLoop> { outside }),
                new WallRegion(finish, new List<WallRegionLoop> { inside }),
                new WallRegion("L1|concrete|1", new List<WallRegionLoop> { Bar("a", 0, 0, 3000) }), // đổi vật liệu: vẫn nét của tường đó
            };

            Assert.Equal(new[] { (1, 1), (0, 0), (2, 2) }, WallRegionReuse.Match(fresh, old));
        }

        [Fact]
        public void Match_Of_A_New_Wall_Has_Nothing()
        {
            var old = new[] { Data("L1|brick|1", Bar("a", 0, 0, 3000)) };

            // Đứng chỗ khác, hoặc áp trọn một mặt vào tường đang có: không lấy nét, không lấy màu của tường kia.
            Assert.Equal(new[] { (-1, -1) }, WallRegionReuse.Match(new[] { new WallRegion("L1|brick|1", new List<WallRegionLoop> { Bar("new", 0, 900, 3000) }) }, old));
            Assert.Equal(new[] { (-1, -1) }, WallRegionReuse.Match(new[] { new WallRegion("L1|block|1", new List<WallRegionLoop> { Bar("new", 0, 100, 3000) }) }, old));
        }

        [Fact]
        public void Match_Of_Walls_With_New_Ids_Goes_By_Place()
        {
            // Phòng hai cửa = hai mảng của một tường kín; kéo một góc ở mảng phải → tường tách thành từng đoạn, mã cũ nằm ở một đoạn: mảng trái không đổi phải giữ nét của nó.
            var old = new[] { Data("L1|brick|1", Bar("ring", 0, 0, 1000)), Data("L1|brick|1", Bar("ring", 2000, 0, 3000)) };
            WallRegion left = new WallRegion("L1|brick|1", new List<WallRegionLoop> { Bar("piece", 0, 0, 1000) });
            WallRegion right = new WallRegion("L1|brick|1", new List<WallRegionLoop> { Bar("ring", 2000, 0, 3000) });
            WallRegion dragged = new WallRegion("L1|brick|1", new List<WallRegionLoop> { Loop(false, (2300, 0, "x|right"), (5000, 0, "x|end"), (5000, 100, "x|left"), (2000, 100, "x|end")) });

            Assert.Equal(new[] { (0, 0), (1, 1) }, WallRegionReuse.Match(new[] { left, right }, old));
            Assert.Equal(new[] { (1, 1), (0, 0) }, WallRegionReuse.Match(new[] { right, left }, old));
            Assert.Equal(new[] { (0, 0), (1, 1) }, WallRegionReuse.Match(new[] { left, dragged }, old)); // mảng bị kéo cũng còn gần y hệt
        }

        [Fact]
        public void SameCorners_Keeps_A_Corner_That_Stays_Although_The_Wall_Got_A_New_Id()
        {
            WallRegionLoop old = Bar("ring", 0, 0, 3000), fresh = Bar("piece", 0, 0, 3000), longer = Bar("piece", 0, 0, 3500);

            Assert.Equal(new[] { 0, 1, 2, 3 }, Kept(WallRegionReuse.SameCorners(old.Points, old, fresh)));
            Assert.Equal(new[] { 0, 3 }, Kept(WallRegionReuse.SameCorners(old.Points, old, longer)));
        }

        [Fact]
        public void MatchLoops_Pairs_Outer_With_Outer_And_Holes_By_Wall()
        {
            WallRegionLoop outer = Bar("a", 0, 0, 9000);
            WallRegionLoop left = Loop(true, (100, 10, "a|left"), (100, 90, "b|left"), (900, 90, "a|left"));
            WallRegionLoop right = Loop(true, (5000, 10, "c|left"), (5000, 90, "d|left"), (5900, 90, "c|left"));

            Assert.Equal(new[] { 0, 2, 1 }, WallRegionReuse.MatchLoops(new[] { outer, right, left }, new[] { outer, left, right }));
            Assert.Equal(new[] { 0, 1, -1 }, WallRegionReuse.MatchLoops(new[] { outer, right, left }, new[] { outer, right }));
            Assert.Equal(new[] { 0 }, WallRegionReuse.MatchLoops(new[] { outer }, new[] { outer, left }));
        }

        private static string Text(IEnumerable<(List<Vector2> Points, bool Closed)> lines) =>
            string.Join(" / ", lines.Select(l => string.Join(" ", l.Points.Select(p => $"{p.X:0},{p.Y:0}")) + (l.Closed ? " kin" : string.Empty)));

        [Fact]
        public void Missing_Gives_Back_What_The_Tool_No_Longer_Draws()
        {
            // Nét trát chạy quanh hai tường nối thẳng; tường b thôi là tường → nét trát của b nằm lại, của a tool vẽ tiếp.
            WallRegionLoop around = Loop(false, (0, 0, "a|right"), (3000, 0, "b|right"), (6000, 0, "b|end"), (6000, 100, "b|left"), (3000, 100, "a|left"), (0, 100, "a|end"));
            WallRegionLoop left = Bar("a", 0, 0, 3000);

            Assert.Equal("3000,0 6000,0 6000,100 3000,100", Text(WallRegionReuse.Missing(around, new[] { left })));
            Assert.Equal("0,0 3000,0 6000,0 6000,100 3000,100 0,100 kin", Text(WallRegionReuse.Missing(around, new WallRegionLoop[0])));
            Assert.Equal(string.Empty, Text(WallRegionReuse.Missing(left, new[] { around, Bar("x", 0, 0, 3000) })));
        }

        [Fact]
        public void Missing_Cuts_Inside_An_Edge_And_Joins_Over_The_First_Corner()
        {
            WallRegionLoop bar = Bar("a", 0, 0, 3000);

            Assert.Equal("0,100 0,0 1000,0 / 2000,0 3000,0 3000,100", Text(WallRegionReuse.Missing(bar, new[]
            {
                new WallRegionLoop(new List<Vector2> { P(1000, 0), P(2000, 0) }, new List<string> { "a|right", string.Empty }, false, true),
                new WallRegionLoop(new List<Vector2> { P(3000, 100), P(0, 100) }, new List<string> { "a|left", string.Empty }, false, true),
            })));
        }

        [Fact]
        public void Faces_Under_A_Removed_Line_Are_Found_Even_When_It_Covers_Only_A_Part()
        {
            WallRegionLoop around = Loop(false, (0, 0, "a|right"), (3000, 0, "b|right"), (6000, 0, "b|end"), (6000, 100, "b|left"), (3000, 100, "a|left"), (0, 100, "a|end"));
            var part = new WallRegionLoop(new List<Vector2> { P(1000, 0), P(2000, 0) }, new List<string> { "x|right", string.Empty }, false, true);

            Assert.Equal(new[] { "a|right" }, WallRegionReuse.FacesOn(new[] { around }, new[] { part })); // tên trong nét cũ có thể đã khác: chỉ xét chỗ nằm
            Assert.Equal(6, WallRegionReuse.FacesOn(new[] { around }, new[] { around }).Count);
            Assert.Empty(WallRegionReuse.FacesOn(new[] { around }, new[] { Bar("a", 0, 5000, 3000) }));
            Assert.Empty(WallRegionReuse.FacesOn(new[] { around }, new WallRegionLoop[0]));
        }

        [Fact]
        public void A_Line_Dragged_Close_To_The_Wanted_Shape_Is_Near_It()
        {
            WallRegionLoop bar = Bar("a", 0, 0, 3000);

            Assert.True(WallRegionReuse.Near(bar, Line(bar, p => p.X > 0 && p.Y > 0 ? new Vector2(p.X + 40, p.Y) : p), true, 60));
            Assert.False(WallRegionReuse.Near(bar, Line(bar, p => p.X > 0 && p.Y > 0 ? new Vector2(p.X + 300, p.Y) : p), true, 60)); // góc kéo đi xa
            Assert.False(WallRegionReuse.Near(bar, Line(Bar("a", 0, 0, 2900)), true, 60)); // tường dài thêm mà nét chưa theo
            Assert.False(WallRegionReuse.Near(bar, Line(bar), false, 60)); // nét đã cắt hở
        }

        [Fact]
        public void Aligned_Region_Compares_Equal_With_Its_Own_Data()
        {
            Wall wall = new WallTemplate { Thickness = 200 }.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000) }, false, NewSettings());
            wall.Id = "a";
            wall.LevelId = "L1";
            WallRegion region = WallRegions.Build(new[] { WallRegions.PieceOf(wall, WallGeometry.Compute(wall)) }).Single();
            var turned = new WallRegion(region.Key, region.Loops.Select(l => Turn(l, 2)).ToList());
            WallRegionData written = WallRegionData.From(turned, "L1");

            WallRegionData again = WallRegionData.From(WallRegionReuse.Align(region, written.Loops.Select(l => l.ToLoop()).ToList()), "L1");

            Assert.Equal(TPArch.Core.Persistence.JsonCodec.Serialize(written), TPArch.Core.Persistence.JsonCodec.Serialize(again));
        }
    }
}
