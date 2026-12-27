using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Đặt cửa trên tường chỉ là nét CAD (22/12 — spec walls/door-free-place.md phần 2): cặp nét song song → tường tạm; cắt / nối nét.</summary>
    public class RawWallsTests
    {
        private static RawSegment S(double x1, double y1, double x2, double y2, int source, bool cuttable = true) =>
            new RawSegment(new Segment2(new Vector2(x1, y1), new Vector2(x2, y2)), source, cuttable);

        private static List<BulgePoint> P(params double[] xy) =>
            Enumerable.Range(0, xy.Length / 2).Select(i => new BulgePoint(new Vector2(xy[2 * i], xy[(2 * i) + 1]), 0)).ToList();

        [Fact]
        public void Pair_Of_Parallel_Lines_Becomes_Wall_On_Common_Span()
        {
            var index = new RawWallIndex(new[] { S(0, 0, 5000, 0, 0), S(1000, 220, 4000, 220, 1) });
            RawWall? wall = index.Find(new Vector2(2000, 100), 50);

            Assert.NotNull(wall);
            Assert.Equal(220, wall!.Thickness, 6);
            Assert.True(wall.Start.IsEqualTo(new Vector2(1000, 110), 1e-6)); // nách = đoạn hai mặt cùng có
            Assert.True(wall.End.IsEqualTo(new Vector2(4000, 110), 1e-6));
            Assert.Equal(1, wall.FaceLeft);
            Assert.Equal(0, wall.FaceRight);
            Assert.True(wall.Cuttable);
        }

        [Fact]
        public void Direction_Is_Canonical_Whatever_Line_Was_Drawn_First()
        {
            RawWall a = new RawWallIndex(new[] { S(5000, 0, 0, 0, 0), S(0, 200, 5000, 200, 1) }).Find(new Vector2(100, 100), 10)!;
            RawWall b = new RawWallIndex(new[] { S(0, 200, 5000, 200, 1), S(5000, 0, 0, 0, 0) }).Find(new Vector2(100, 100), 10)!;
            RawWall v = new RawWallIndex(new[] { S(0, 3000, 0, 0, 0), S(-100, 0, -100, 3000, 1) }).Find(new Vector2(-50, 1000), 10)!;

            Assert.True(a.Direction.IsEqualTo(Vector2.UnitX, 1e-9));
            Assert.True(b.Direction.IsEqualTo(Vector2.UnitX, 1e-9));
            Assert.Equal(a.FaceLeft, b.FaceLeft);
            Assert.True(v.Direction.IsEqualTo(new Vector2(0, 1), 1e-9));
            Assert.Equal(1, v.FaceLeft); // x = −100 nằm bên trái hướng +Y
        }

        [Theory]
        [InlineData(30)]  // quá mỏng (nét đôi, ký hiệu)
        [InlineData(700)] // quá dày (hai tường của hành lang)
        public void Pairs_Outside_40_To_600_Are_Not_Walls(double gap)
        {
            var index = new RawWallIndex(new[] { S(0, 0, 3000, 0, 0), S(0, gap, 3000, gap, 1) });

            Assert.Null(index.Find(new Vector2(1000, gap / 2), 20));
        }

        [Fact]
        public void Cursor_Picks_The_Wall_It_Is_Inside_Then_The_Thinnest()
        {
            // Hai tường song song: 0–200 và 300–400 (cách 100) — con trỏ trong tường dưới.
            var index = new RawWallIndex(new[] { S(0, 0, 3000, 0, 0), S(0, 200, 3000, 200, 1), S(0, 300, 3000, 300, 2), S(0, 400, 3000, 400, 3) });

            RawWall lower = index.Find(new Vector2(1000, 50), 20)!;
            RawWall upper = index.Find(new Vector2(1000, 350), 20)!;

            Assert.Equal(200, lower.Thickness, 6);
            Assert.Equal(100, upper.Thickness, 6);
            Assert.Equal(3, upper.FaceLeft);
        }

        [Fact]
        public void Finish_Lines_Close_Outside_Faces_Join_The_Wall()
        {
            // Lõi 0..200 + lớp trát 15 mỗi bên (−15, 215).
            var index = new RawWallIndex(new[] { S(0, 0, 3000, 0, 0), S(0, 200, 3000, 200, 1), S(0, -15, 3000, -15, 2), S(0, 215, 3000, 215, 3) });
            RawWall wall = index.Find(new Vector2(1000, 100), 20)!;

            Assert.Equal(230, wall.Thickness, 6);
            Assert.Equal(3, wall.FaceLeft);
            Assert.Equal(2, wall.FaceRight);
            Assert.Equal(4, wall.Lines.Count);
            Assert.Equal(-115, wall.OffsetOf(2), 6); // tim giữa −15 và 215
            Assert.Equal(-100, wall.OffsetOf(0), 6);
        }

        [Fact]
        public void Broken_Face_Gives_Nach_At_The_Gap()
        {
            // Mặt trên hở 2000..2900 (ô cửa cũ) → hai tường tạm, nách tại chỗ hở.
            var index = new RawWallIndex(new[] { S(0, 0, 2000, 0, 0), S(2900, 0, 5000, 0, 1), S(0, 200, 2000, 200, 2), S(2900, 200, 5000, 200, 3) });
            RawWall left = index.Find(new Vector2(1500, 100), 20)!;

            Assert.Equal(2000, left.End.X, 6);
            Assert.Null(index.Find(new Vector2(2450, 100), 20));
        }

        [Fact]
        public void Xref_Face_Is_Not_Cuttable()
        {
            var index = new RawWallIndex(new[] { S(0, 0, 3000, 0, 0, cuttable: false), S(0, 200, 3000, 200, 1, cuttable: false) });

            Assert.False(index.Find(new Vector2(1000, 100), 20)!.Cuttable);
        }

        [Fact]
        public void ToWall_Is_A_Centered_Carrier_With_Existing_Doors_As_Openings()
        {
            RawWall raw = new RawWallIndex(new[] { S(0, 0, 5000, 0, 0), S(0, 200, 5000, 200, 1) }).Find(new Vector2(100, 100), 10)!;
            Wall wall = RawWalls.ToWall(raw, new[]
            {
                (new Vector2(2000, 100), new Vector2(-1, 0), 800.0), // cửa trên tường này (hướng ngược vẫn nhận)
                (new Vector2(2000, 900), new Vector2(1, 0), 800.0),  // ngoài bề dày
                (new Vector2(3000, 100), new Vector2(0, 1), 800.0),  // vuông góc
            });

            Assert.Equal(200, wall.Thickness);
            Assert.Equal(WallJustification.Center, wall.Justification);
            Assert.Single(wall.Openings);
            Assert.Equal(2000, wall.Openings[0].Station, 6);
        }

        [Fact]
        public void Split_Line_Keeps_Both_Sides()
        {
            var split = RawDoorCuts.SplitLine(new Vector2(0, 0), new Vector2(3000, 0), new Vector2(1800, 0), new Vector2(1000, 0));

            Assert.NotNull(split);
            Assert.True(split!.Value.First.Item2.IsEqualTo(new Vector2(1000, 0)));
            Assert.True(split.Value.Second.Item1.IsEqualTo(new Vector2(1800, 0)));
            Assert.Null(RawDoorCuts.SplitLine(new Vector2(0, 0), new Vector2(3000, 0), new Vector2(2500, 0), new Vector2(3200, 0)));
        }

        [Fact]
        public void Two_Doors_On_One_Line_Heal_In_Any_Order()
        {
            // Nét 0..6000; cửa 1 hở 1000..1800, cửa 2 hở 4000..4800 (cắt trên phần sau của cửa 1).
            (Vector2, Vector2) l = (new Vector2(0, 0), new Vector2(1000, 0));
            (Vector2, Vector2) n1 = (new Vector2(1800, 0), new Vector2(4000, 0));
            (Vector2, Vector2) n2 = (new Vector2(4800, 0), new Vector2(6000, 0));

            // Gỡ cửa 1 trước: L nối tới hết N1.
            (Vector2 S, Vector2 E) joined = RawDoorCuts.JoinLines(l, n1, new Vector2(1000, 0), new Vector2(1800, 0))!.Value;
            Assert.True(joined.E.IsEqualTo(new Vector2(4000, 0)));

            // Rồi cửa 2: nét có đầu tại 4000 (giờ là L) nối với N2.
            (Vector2 S, Vector2 E) all = RawDoorCuts.JoinLines(joined, n2, new Vector2(4000, 0), new Vector2(4800, 0))!.Value;
            Assert.True(all.S.IsEqualTo(new Vector2(0, 0)) && all.E.IsEqualTo(new Vector2(6000, 0)));
        }

        [Fact]
        public void Join_Refuses_Lines_The_User_Moved()
        {
            Assert.Null(RawDoorCuts.JoinLines((new Vector2(0, 0), new Vector2(990, 0)), (new Vector2(1800, 0), new Vector2(3000, 0)), new Vector2(1000, 0), new Vector2(1800, 0)));
        }

        [Fact]
        public void Open_Polyline_Splits_And_Joins_Back()
        {
            List<BulgePoint> pts = P(0, 0, 3000, 0, 3000, 2000);
            var split = RawDoorCuts.SplitOpen(pts, 0, new Vector2(1000, 0), new Vector2(1800, 0))!.Value;

            Assert.Equal(2, split.First.Count);
            Assert.Equal(new[] { 1800.0, 3000, 3000 }, split.Second.Select(p => p.Point.X));

            List<BulgePoint> back = RawDoorCuts.JoinOpen(split.First, split.Second, new Vector2(1000, 0), new Vector2(1800, 0))!;
            Assert.Equal(new[] { 0.0, 3000, 3000 }, back.Select(p => p.Point.X));
            Assert.Equal(new[] { 0.0, 0, 2000 }, back.Select(p => p.Point.Y));

            // Phần sau bị đảo chiều (PEDIT Reverse) vẫn nối được.
            List<BulgePoint> reversed = RawDoorCuts.JoinOpen(split.First, RawDoorCuts.Reverse(split.Second), new Vector2(1000, 0), new Vector2(1800, 0))!;
            Assert.Equal(3, reversed.Count);
        }

        [Fact]
        public void Closed_Polyline_Opens_Then_Closes_Back()
        {
            // Tường vẽ bằng một hình chữ nhật kín 0..4000 × 0..200; hở mặt dưới 1000..1800.
            List<BulgePoint> rect = P(0, 0, 4000, 0, 4000, 200, 0, 200);
            List<BulgePoint> open = RawDoorCuts.OpenClosed(rect, 0, new Vector2(1800, 0), new Vector2(1000, 0))!;

            Assert.Equal(6, open.Count);
            Assert.True(open[0].Point.IsEqualTo(new Vector2(1800, 0)));
            Assert.True(open[5].Point.IsEqualTo(new Vector2(1000, 0)));

            List<BulgePoint> closed = RawDoorCuts.Close(open, new Vector2(1000, 0), new Vector2(1800, 0))!;
            Assert.Equal(4, closed.Count);
            Assert.All(rect, p => Assert.Contains(closed, q => q.Point.IsEqualTo(p.Point)));
        }

        [Fact]
        public void Reverse_Keeps_Arcs()
        {
            var pts = new List<BulgePoint> { new BulgePoint(new Vector2(0, 0), 0.5), new BulgePoint(new Vector2(1000, 0), 0), new BulgePoint(new Vector2(1000, 500), 0) };
            List<BulgePoint> r = RawDoorCuts.Reverse(pts);

            Assert.Equal(0, r[0].Bulge);
            Assert.Equal(-0.5, r[1].Bulge, 9); // đoạn p1 → p0 giữ cung, đổi chiều
            Assert.Equal(0, r[2].Bulge);
            Assert.True(r[2].Point.IsEqualTo(new Vector2(0, 0)));
        }

        [Fact]
        public void Mark_Round_Trips_And_Detects_Move()
        {
            var mark = new RawDoorMark { Self = 0x2AF, At = new Vector2(1400, 100), Angle = 0, Width = 800 };
            mark.Cuts.Add(new RawDoorCut { A = 0x10, B = 0x2B0, GapA = new Vector2(1000, 0), GapB = new Vector2(1800, 0) });
            mark.Jambs.Add(new RawDoorJamb { Handle = 0x2B2, P = new Vector2(1000, 0), Q = new Vector2(1000, 200) });

            RawDoorMark back = RawDoorMark.Decode(mark.Encode())!;

            Assert.Equal(0x2AF, back.Self);
            Assert.Single(back.Cuts);
            Assert.Equal(0x2B0, back.Cuts[0].B);
            Assert.True(back.Jambs[0].Q.IsEqualTo(new Vector2(1000, 200)));
            Assert.False(back.Moved(new Vector2(1400, 100), 2 * System.Math.PI, 800));
            Assert.False(back.Moved(new Vector2(1400, 100), System.Math.PI, 800)); // xoay 180° / lật: chỗ hở như cũ
            Assert.True(back.Moved(new Vector2(1500, 100), 0, 800));
            Assert.True(back.Moved(new Vector2(1400, 100), System.Math.PI / 2, 800));
            Assert.True(back.Moved(new Vector2(1400, 100), 0, 900));
            Assert.Null(RawDoorMark.Decode(new[] { "rác" }));
            Assert.False(back.Pulled);
            mark.Pulled = true;
            Assert.True(RawDoorMark.Decode(mark.Encode())!.Pulled);
            Assert.True(mark.SameAngle(System.Math.PI)); // quay nửa vòng vẫn là hướng đó
            Assert.False(mark.SameAngle(System.Math.PI / 2));
        }

        [Fact]
        public void Jambs_Cross_The_Wall_At_Both_Door_Edges()
        {
            RawWall raw = new RawWallIndex(new[] { S(0, 0, 5000, 0, 0), S(0, 200, 5000, 200, 1) }).Find(new Vector2(100, 100), 10)!;
            (Segment2 a, Segment2 b) = RawDoorCuts.Jambs(raw, 1000, 1800);

            Assert.True(a.Start.IsEqualTo(new Vector2(1000, 0)) && a.End.IsEqualTo(new Vector2(1000, 200)));
            Assert.True(b.Start.IsEqualTo(new Vector2(1800, 0)));
        }
    }
}
