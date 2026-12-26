using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Nét tường sửa tay (AGENTS 29 / 37): tool vẽ lại chỗ khác của nhà thì khúc người dùng đã sửa vẫn còn; chính tường đó đổi thì vẽ theo tường.</summary>
    public class WallHandEditsTests
    {
        private static WallRegionLoop Loop(params (double X, double Y)[] corners) =>
            new WallRegionLoop(corners.Select(c => P(c.X, c.Y)).ToList(), corners.Select((_, i) => "w" + i + "|left").ToList(), false);

        private static WallRegionLoop Open(params (double X, double Y)[] corners) =>
            new WallRegionLoop(corners.Select(c => P(c.X, c.Y)).ToList(), corners.Select((_, i) => "w" + i + "|left").ToList(), false, open: true);

        private static List<BulgePoint> Line(params (double X, double Y)[] corners) => corners.Select(c => new BulgePoint(P(c.X, c.Y), 0)).ToList();

        private static string Text(IEnumerable<BulgePoint> points) => string.Join(" ", points.Select(p => $"{p.Point.X:0.##},{p.Point.Y:0.##}"));

        /// <summary>Hình <paramref name="now"/> trên bản vẽ, tool vẽ lần trước <paramref name="was"/>, nay định vẽ <paramref name="wanted"/> → phải ra <paramref name="expected"/>.</summary>
        private static void Check(WallRegionLoop was, List<BulgePoint> now, bool closed, WallRegionLoop wanted, List<BulgePoint> expected, bool closedAfter)
        {
            HandDrawn? drawn = WallHandEdits.Merge(new[] { wanted }, WallHandEdits.Find(was, now, closed)!)[0];
            Assert.NotNull(drawn);
            Assert.True(WallHandEdits.SameFigure(drawn!.Points, drawn.Closed, expected, closedAfter), Text(drawn.Points) + (drawn.Closed ? " kín" : " hở"));
        }

        private static readonly WallRegionLoop House = Loop((0, 0), (10000, 0), (10000, 6000), (0, 6000));

        /// <summary>Nhà vừa thêm một cửa ở cạnh trên: nét ngoài lõm vào hai má cửa.</summary>
        private static readonly WallRegionLoop Notched = Loop((0, 0), (10000, 0), (10000, 6000), (7000, 6000), (7000, 5900), (6000, 5900), (6000, 6000), (0, 6000));

        [Fact]
        public void Nothing_Edited_Means_No_Edits()
        {
            Assert.Empty(WallHandEdits.Find(House, Line((0, 0), (10000, 0), (10000, 6000), (0, 6000)), true)!);
            Assert.Empty(WallHandEdits.Find(House, Line((10000, 6000), (10000, 0), (0, 0), (0, 6000)), true)!); // đi ngược chiều, đỉnh đầu khác
            Assert.Null(WallHandEdits.Find(House, Line((0, 0), (900, 100), (400, 700)), true)); // khác hẳn
            Assert.Null(WallHandEdits.Merge(new[] { House }, new List<HandEdit>())[0]);
        }

        [Fact]
        public void A_Gap_Cut_By_Hand_Is_Only_The_Gap()
        {
            // TRIM một khúc 1 m giữa cạnh dưới dài 10 m.
            HandEdit edit = Assert.Single(WallHandEdits.Find(House, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false)!);

            Assert.True(edit.HasGap);
            Assert.Equal(P(3000, 0), edit.Start);
            Assert.Equal(P(4000, 0), edit.End);
            Assert.Single(edit.Was);
            Assert.Single(edit.Now);
        }

        [Fact]
        public void A_Gap_Stays_When_Another_Side_Gets_A_Door() =>
            Check(House, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false, Notched,
                Line((4000, 0), (10000, 0), (10000, 6000), (7000, 6000), (7000, 5900), (6000, 5900), (6000, 6000), (0, 6000), (0, 0), (3000, 0)), false);

        [Fact]
        public void A_Gap_Stays_When_The_Same_Side_Gets_Longer_Elsewhere() =>
            Check(House, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false, Loop((0, 0), (12000, 0), (12000, 6000), (0, 6000)),
                Line((4000, 0), (12000, 0), (12000, 6000), (0, 6000), (0, 0), (3000, 0)), false);

        [Fact]
        public void A_Gap_Goes_When_That_Very_Wall_Moves()
        {
            List<HandEdit> edits = WallHandEdits.Find(House, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false)!;

            Assert.Null(WallHandEdits.Merge(new[] { Loop((0, -200), (10000, -200), (10000, 6000), (0, 6000)) }, edits)[0]);
        }

        [Fact]
        public void An_Open_Polyline_Missing_One_Side_Stays_Open() // PEDIT › Open, BREAK đúng hai góc
        {
            Check(House, Line((0, 0), (10000, 0), (10000, 6000), (0, 6000)), false, Notched,
                Line((0, 0), (10000, 0), (10000, 6000), (7000, 6000), (7000, 5900), (6000, 5900), (6000, 6000), (0, 6000)), false);
        }

        [Fact]
        public void A_Dragged_Corner_And_A_Bump_Stay()
        {
            Check(House, Line((0, 0), (10000, 0), (10300, 6200), (0, 6000)), true, Loop((0, 0), (4000, 0), (4000, 100), (5000, 100), (5000, 0), (10000, 0), (10000, 6000), (0, 6000)),
                Line((0, 0), (4000, 0), (4000, 100), (5000, 100), (5000, 0), (10000, 0), (10300, 6200), (0, 6000)), true);
            Check(House, Line((0, 0), (2000, 0), (2000, -500), (2600, -500), (2600, 0), (10000, 0), (10000, 6000), (0, 6000)), true, Notched,
                Line((0, 0), (2000, 0), (2000, -500), (2600, -500), (2600, 0), (10000, 0), (10000, 6000), (7000, 6000), (7000, 5900), (6000, 5900), (6000, 6000), (0, 6000)), true);
        }

        [Fact]
        public void Two_Edits_On_One_Line_Both_Stay() =>
            Check(House, Line((4000, 0), (10000, 0), (10000, 2000), (10400, 2000), (10400, 3000), (10000, 3000), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false, Notched,
                Line((4000, 0), (10000, 0), (10000, 2000), (10400, 2000), (10400, 3000), (10000, 3000), (10000, 6000), (7000, 6000), (7000, 5900), (6000, 5900), (6000, 6000), (0, 6000), (0, 0),
                    (3000, 0)), false);

        [Fact]
        public void An_Edit_Follows_Its_Wall_Into_Another_Loop()
        {
            // Thêm cửa: nét ngoài và nét trong nhập thành một nét; chỗ cắt hở ở nét ngoài sang theo.
            List<HandEdit> edits = WallHandEdits.Find(House, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false)!;
            WallRegionLoop joined = Loop((0, 0), (10000, 0), (10000, 6000), (7000, 6000), (7000, 5900), (9900, 5900), (9900, 100), (100, 100), (100, 5900), (6000, 5900), (6000, 6000), (0, 6000));
            HandDrawn?[] drawn = WallHandEdits.Merge(new[] { Loop((20000, 0), (21000, 0), (21000, 900)), joined }, edits);

            Assert.Null(drawn[0]);
            Assert.False(drawn[1]!.Closed);
            Assert.Equal(P(4000, 0), drawn[1]!.Points[0].Point);
            Assert.Equal(P(3000, 0), drawn[1]!.Points[drawn[1]!.Points.Count - 1].Point);
            Assert.Equal(14, drawn[1]!.Points.Count);
        }

        [Fact]
        public void Straight_Vertices_Coming_And_Going_Do_Not_Matter()
        {
            // Nối góc lại: tool định vẽ đúng hình cũ, chỉ thêm đỉnh thẳng hàng ở chỗ hai tường nối nhau.
            WallRegionLoop joined = Loop((0, 0), (100, 0), (9900, 0), (10000, 0), (10000, 6000), (5000, 6000), (0, 6000), (0, 100));
            Assert.True(WallHandEdits.SameFigure(House, joined));
            Check(House, Line((0, 0), (10000, 0), (10300, 6200), (0, 6000)), true, joined, Line((0, 0), (10000, 0), (10300, 6200), (0, 6000)), true);
            Check(joined, Line((0, 0), (10000, 0), (10300, 6200), (0, 6000)), true, House, Line((0, 0), (10000, 0), (10300, 6200), (0, 6000)), true);
        }

        [Fact]
        public void An_Open_Finish_Line_Keeps_Its_Pulled_End()
        {
            // Nét trát hở một mặt: kéo dài một đầu, tool vẽ lại đầu kia.
            WallRegionLoop was = Open((0, 0), (3000, 0), (3000, 2000)), wanted = Open((0, 0), (3000, 0), (3000, 2500));
            Check(was, Line((-400, 0), (3000, 0), (3000, 2000)), false, Open((0, 0), (1500, 0), (3000, 0), (3000, 2000)), Line((-400, 0), (3000, 0), (3000, 2000)), false);
            Assert.Null(WallHandEdits.Merge(new[] { wanted }, WallHandEdits.Find(was, Line((-400, 0), (3000, 0), (3000, 2000)), false)!)[0]); // đầu kia đổi: chỗ hở không còn như cũ
        }

        [Fact]
        public void Arcs_Stay_Arcs()
        {
            // Nửa vòng tròn: tool vẽ bằng nhiều dây cung, polyline trên bản vẽ là cung thật.
            List<Vector2> arc = Enumerable.Range(0, 61).Select(i => P(1000 * Math.Cos(Math.PI * i / 60), 1000 * Math.Sin(Math.PI * i / 60))).ToList();
            WallRegionLoop was = new WallRegionLoop(arc.Concat(new[] { P(-1000, -3000), P(1000, -3000) }).ToList(), Enumerable.Repeat("a|left", 63).ToList(), false);
            List<BulgePoint> now = WallHandEdits.Shown(was);
            Assert.Contains(now, p => Math.Abs(p.Bulge) > 0.1);
            int corner = now.FindIndex(p => p.Point.DistanceTo(P(1000, -3000)) < 1);
            now[corner] = new BulgePoint(P(1400, -3000), 0);

            HandDrawn drawn = WallHandEdits.Merge(new[] { was }, WallHandEdits.Find(was, now, true)!)[0]!;

            Assert.True(WallHandEdits.SameFigure(drawn.Points, drawn.Closed, now, true), Text(drawn.Points));
        }

        [Fact]
        public void A_Closed_Line_Starts_Where_The_Drawn_One_Starts()
        {
            Assert.Equal("10,10 0,10 0,0 10,0", Text(new HandDrawn(Line((0, 0), (10, 0), (10, 10), (0, 10)), true).StartAt(P(9, 9)).Points));
            Assert.Equal("0,0 10,0 10,10", Text(new HandDrawn(Line((0, 0), (10, 0), (10, 10)), false).StartAt(P(9, 9)).Points)); // nét hở bắt đầu ở chỗ hở
        }

        [Fact]
        public void Corners_That_Stay_Keep_Their_Number() // dim bám đỉnh nhớ số thứ tự
        {
            List<BulgePoint> before = Line((0, 0), (10, 0), (10, 10), (0, 10));

            Assert.Equal(new[] { true, true, false, true }, WallHandEdits.SamePlaces(before, Line((0, 0), (10, 0), (12, 12), (0, 10))));
            Assert.Equal(new[] { false, true, false, false }, WallHandEdits.SamePlaces(before, Line((0, 0), (10, 0), (10, 5), (10, 10), (0, 10)))); // thêm một đỉnh giữa chừng
            Assert.Equal(new[] { false, true, true, false }, WallHandEdits.SamePlaces(before, Line((0, 0), (10, 0), (10, 10))));
        }

        [Fact]
        public void Second_Gap_On_One_Line_Cannot_Be_Kept()
        {
            List<HandEdit> first = WallHandEdits.Find(House, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false)!;
            List<HandEdit> second = WallHandEdits.Find(House, Line((2000, 6000), (0, 6000), (0, 0), (10000, 0), (10000, 6000), (3000, 6000)), false)!;

            HandDrawn drawn = WallHandEdits.Merge(new[] { House }, first.Concat(second).ToList())[0]!;

            Assert.False(drawn.Closed);
            Assert.True(WallHandEdits.SameFigure(drawn.Points, false, Line((4000, 0), (10000, 0), (10000, 6000), (0, 6000), (0, 0), (3000, 0)), false), Text(drawn.Points));
        }
    }
}
