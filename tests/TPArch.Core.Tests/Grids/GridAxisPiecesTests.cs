using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Nét trục bị cắt thành nhiều khúc (BREAK, TRIM khoét giữa) vẫn là một trục — AGENTS mục 29, 37.</summary>
    public class GridAxisPiecesTests
    {
        private static readonly Curve2 Axis = Curve2.Line(new Vector2(3000, -1500), new Vector2(3000, 8500));
        private static readonly Curve2 Bow = Curve2.Arc(new Vector2(0, 0), 10000, 0.2, 1.2);
        private static readonly Curve2 Ring = Curve2.Arc(new Vector2(500, 700), 6000, 0, 2 * Math.PI);

        private static List<BulgePoint> Points(Curve2 curve, double from = 0, double to = 1) => GridAxisPolyline.Of(from == 0 && to == 1 ? curve : curve.Sub(from, to), out _);

        private static List<BulgePoint> Map(IEnumerable<BulgePoint> points, Func<Vector2, Vector2> map, bool mirrored = false) =>
            points.Select(p => new BulgePoint(map(p.Point), mirrored ? -p.Bulge : p.Bulge)).ToList();

        private static List<BulgePoint> Reversed(IReadOnlyList<BulgePoint> points) =>
            points.Select((_, i) => new BulgePoint(points[points.Count - 1 - i].Point, i < points.Count - 1 ? -points[points.Count - 2 - i].Bulge : 0)).ToList();

        private static GridAxisPiece Piece(IReadOnlyList<BulgePoint>? drawn, IReadOnlyList<BulgePoint>? now) => new GridAxisPiece(drawn, false, now, false);

        private static (IReadOnlyList<BulgePoint>, bool)[] Open(params List<BulgePoint>[] pieces) => pieces.Select(p => ((IReadOnlyList<BulgePoint>)p, false)).ToArray();

        private static GridAxisLine Read(params GridAxisPiece[] pieces) => GridAxisPieces.Read(pieces)!;

        [Fact]
        public void Cutting_A_Gap_Leaves_The_Axis_As_It_Was()
        {
            GridAxisLine line = Read(Piece(Points(Axis), Points(Axis, 0, 0.4)), Piece(null, Points(Axis, 0.5, 1)));
            Assert.False(line.Changed);
            Assert.True(GridAxisLine.Same(Axis, line.Now!));
            Assert.Equal(Axis.Start, line.Start);
            Assert.Equal(Axis.End, line.End);

            GridAxisLine bow = Read(Piece(Points(Bow), Points(Bow, 0, 0.4)), Piece(null, Points(Bow, 0.6, 1)));
            Assert.False(bow.Changed);
            Assert.True(GridAxisLine.Same(Bow, bow.Now!));
        }

        [Fact]
        public void Widening_The_Gap_Or_Cutting_Again_Changes_Nothing()
        {
            GridAxisPiece first = Piece(Points(Axis, 0, 0.4), Points(Axis, 0, 0.3)), second = Piece(Points(Axis, 0.5, 1), Points(Axis, 0.5, 0.7)), third = Piece(null, Points(Axis, 0.8, 1));
            Assert.All(new[] { first, second, third }, p => Assert.True(p.Changed));
            Assert.False(Read(first, second, third).Changed);
        }

        [Fact]
        public void Pulling_The_Outer_End_Or_Erasing_The_Outer_Piece_Moves_That_End()
        {
            GridAxisPiece low = Piece(Points(Axis, 0, 0.4), Points(Axis, 0, 0.4));
            Assert.False(low.Changed);
            var longer = Curve2.Line(Axis.PointAt(0.5), Axis.End + new Vector2(0, 700));
            GridAxisLine pulled = Read(low, Piece(Points(Axis, 0.5, 1), Points(longer)));
            Assert.True(pulled.Changed);
            Assert.Equal(new Vector2(3000, 9200), pulled.End);
            Assert.True(GridAxisLine.Same(Curve2.Line(Axis.Start, pulled.End), pulled.Now!));

            GridAxisLine erased = Read(low, Piece(Points(Axis, 0.5, 1), null));
            Assert.True(erased.Changed);
            Assert.True(GridAxisLine.Same(Axis.Sub(0, 0.4), erased.Now!));

            // Khúc vừa OOPS lại (nét đang giữ chưa ghi khúc này): trục dài lại như trước.
            GridAxisLine back = Read(low, Piece(null, Points(Axis, 0.5, 1)));
            Assert.True(back.Changed);
            Assert.True(GridAxisLine.Same(Axis, back.Now!));
        }

        [Fact]
        public void Moving_Every_Piece_Together_Moves_The_Axis()
        {
            foreach (Curve2 whole in new[] { Axis, Bow })
            {
                var map = new PlanarMap(new Vector2(0, 0), new Vector2(1200, -300), 0.4);
                GridAxisLine moved = Read(new[] { (0.0, 0.3), (0.35, 0.6), (0.8, 1.0) }.Select(r => Piece(Points(whole, r.Item1, r.Item2), Map(Points(whole, r.Item1, r.Item2), map.Apply))).ToArray());
                Assert.True(moved.Changed);
                Assert.True(moved.Rigid);
                Assert.True(GridAxisLine.Same(GridAxisLine.Through(whole, map.Apply)!, moved.Now!));
            }
        }

        [Fact]
        public void Mirrored_Pieces_Read_As_One_Mirrored_Axis()
        {
            var mirror = new PlanarMap(new Vector2(0, 0), new Vector2(0, 0), Math.PI, 1, true); // lật qua trục đứng
            GridAxisLine bow = Read(new[] { (0.0, 0.3), (0.5, 1.0) }.Select(r => Piece(Points(Bow, r.Item1, r.Item2), Map(Points(Bow, r.Item1, r.Item2), mirror.Apply, true))).ToArray());
            Assert.True(bow.Map!.Mirrored);
            Assert.True(GridAxisLine.Same(GridAxisLine.Through(Bow, mirror.Apply)!, bow.Now!));
            Assert.True(bow.Start.DistanceTo(mirror.Apply(Bow.Start)) < 0.01);
            Assert.True(bow.End.DistanceTo(mirror.Apply(Bow.End)) < 0.01);
        }

        [Fact]
        public void A_Piece_Moved_Aside_Bends_The_Axis_And_Its_End_Follows()
        {
            GridAxisLine bent = Read(Piece(Points(Axis, 0, 0.4), Points(Axis, 0, 0.4)), Piece(Points(Axis, 0.5, 1), Map(Points(Axis, 0.5, 1), p => p + new Vector2(800, 0))));
            Assert.True(bent.Changed);
            Assert.Null(bent.Now);
            Assert.Null(bent.Map);
            Assert.Equal(Axis.Start, bent.Start);
            Assert.Equal(Axis.End + new Vector2(800, 0), bent.End);
        }

        [Fact]
        public void A_Reversed_Piece_Does_Not_Swap_The_Ends()
        {
            GridAxisLine line = Read(Piece(Points(Axis, 0, 0.4), Points(Axis, 0, 0.4)), Piece(Points(Axis, 0.5, 1), Reversed(Points(Axis, 0.5, 1))));
            Assert.False(line.Changed);
            Assert.Equal(Axis.Start, line.Start);
        }

        [Fact]
        public void A_Cut_In_A_Line_The_User_Bent_Keeps_Both_Ends()
        {
            var bent = new List<BulgePoint> { new BulgePoint(new Vector2(0, 0), 0), new BulgePoint(new Vector2(0, 4000), 0), new BulgePoint(new Vector2(900, 5000), 0), new BulgePoint(new Vector2(900, 9000), 0) };
            var low = new List<BulgePoint> { bent[0], new BulgePoint(new Vector2(0, 2000), 0) };
            var high = new List<BulgePoint> { new BulgePoint(new Vector2(0, 2500), 0), bent[1], bent[2], bent[3] };
            GridAxisLine cut = Read(Piece(bent, low), Piece(null, high));
            Assert.False(cut.Changed);
            Assert.Null(cut.Now);
            Assert.Equal(bent[3].Point, cut.End);

            // Đã ghi hai khúc, rồi dời cả hai.
            Func<Vector2, Vector2> shift = p => p + new Vector2(500, 0);
            GridAxisLine moved = Read(Piece(low, Map(low, shift)), Piece(high, Map(high, shift)));
            Assert.True(moved.Changed);
            Assert.True(moved.Rigid);

            // Khúc trên bị xóa: đầu nét về chỗ cắt.
            Assert.Equal(new Vector2(0, 2000), Read(Piece(low, low), Piece(high, null)).End);
        }

        [Fact]
        public void A_Cut_Ring_Is_Still_The_Whole_Ring()
        {
            List<BulgePoint> whole = GridAxisPolyline.Of(Ring, out bool closed);
            Assert.True(closed);
            List<BulgePoint> open = Points(Curve2.Arc(Ring.Center, Ring.Radius, 0.5, 5));
            GridAxisLine cut = GridAxisPieces.Read(new[] { new GridAxisPiece(whole, true, open, false) })!;
            Assert.False(cut.Changed);
            Assert.True(CurveBulges.IsFullCircle(cut.Now!));

            // Lần sau: hình đã ghi là cung khoét, vòng lấy ở hình tool.
            GridAxisLine later = GridAxisPieces.Read(new[] { Piece(open, Map(open, p => p + new Vector2(1000, 0))) }, Ring)!;
            Assert.True(later.Changed);
            Assert.True(later.Rigid);
            Assert.True(CurveBulges.IsFullCircle(later.Now!));
            Assert.Equal(1500, later.Now!.Center.X, 3);
            Assert.True(GridAxisPieces.Draws(Ring, Open(open)));
            Assert.True(GridAxisPieces.Draws(Ring, Open(Points(Curve2.Arc(Ring.Center, Ring.Radius, 0.5, 1)), Points(Curve2.Arc(Ring.Center, Ring.Radius, 3, 1)))));
        }

        [Fact]
        public void Nothing_Left_Or_Nothing_Recorded_Reads_As_Null()
        {
            Assert.Null(GridAxisPieces.Read(new[] { Piece(Points(Axis), null) }));
            Assert.Null(GridAxisPieces.Read(new[] { Piece(null, Points(Axis)) }));
            Assert.Null(GridAxisPieces.Read(Array.Empty<GridAxisPiece>()));
        }

        [Fact]
        public void Pieces_Draw_The_Axis_Only_When_They_Reach_Both_Ends()
        {
            Assert.True(GridAxisPieces.Draws(Axis, Open(Points(Axis))));
            Assert.True(GridAxisPieces.Draws(Axis, Open(Points(Axis, 0, 0.4), Points(Axis, 0.5, 1))));
            Assert.True(GridAxisPieces.Draws(Bow, Open(Points(Bow, 0, 0.4), Points(Bow, 0.5, 1))));
            Assert.False(GridAxisPieces.Draws(Axis, Open(Points(Axis, 0, 0.4), Points(Axis, 0.5, 0.9))));
            Assert.False(GridAxisPieces.Draws(Axis, Open(Points(Axis, 0, 0.4), Map(Points(Axis, 0.5, 1), p => p + new Vector2(3, 0)))));
            Assert.False(GridAxisPieces.Draws(Axis, Open()));

            bool Line(params Vector2[] points) => GridAxisPieces.Draws(Axis, Open(points.Select(p => new BulgePoint(p, 0)).ToList()));
            Assert.True(Line(Axis.End, Axis.Start));
            Assert.True(Line(Axis.Start, Axis.PointAt(0.3), Axis.End)); // người dùng thêm đỉnh mà vẫn thẳng: vẫn là nét trục, đỉnh giữ nhờ Follow
            Assert.False(Line(Axis.Start, Axis.End + new Vector2(40, 0)));
            Assert.False(Line(Axis.Start, Axis.PointAt(0.3) + new Vector2(40, 0), Axis.End));
            Assert.False(Line(Axis.Start, Axis.End - new Vector2(0, 500)));
        }

        [Fact]
        public void Finds_And_Orders_Pieces_Along_The_Line()
        {
            List<BulgePoint> whole = Points(Bow), high = Points(Bow, 0.7, 1), low = Points(Bow, 0, 0.2), middle = Points(Bow, 0.3, 0.5);
            Assert.All(new[] { high, low, middle, whole }, p => Assert.True(GridAxisPieces.On(whole, false, p)));
            Assert.False(GridAxisPieces.On(whole, false, Points(Curve2.Arc(Bow.Center, Bow.Radius, 0.1, 1))));
            Assert.False(GridAxisPieces.On(whole, false, Points(Curve2.Line(Bow.Start, Bow.End))));
            Assert.Equal(new[] { low, middle, high }, new[] { high, low, middle }.OrderBy(p => GridAxisPieces.Along(whole, false, p)));
            Assert.Equal(new[] { high, middle, low }, new[] { high, low, middle }.OrderBy(p => GridAxisPieces.Along(Reversed(whole), false, p)));

            // Khúc nằm ngoài đầu nét (OOPS khúc đã xóa): trước đầu < trên nét < sau cuối, càng xa càng ngoài.
            List<BulgePoint> kept = Points(Axis, 0.4, 0.5);
            Assert.True(GridAxisPieces.Along(kept, false, Points(Axis, 0, 0.1)) < GridAxisPieces.Along(kept, false, Points(Axis, 0.2, 0.3)));
            Assert.True(GridAxisPieces.Along(kept, false, Points(Axis, 0.2, 0.3)) < 0);
            Assert.InRange(GridAxisPieces.Along(kept, false, kept), 0.4, 0.6);
            Assert.True(GridAxisPieces.Along(kept, false, Points(Axis, 0.6, 0.7)) > 1);
        }

        private static List<List<BulgePoint>?> Follow(Curve2 before, Curve2 after, params List<BulgePoint>[] pieces) => GridAxisPieces.Follow(Open(pieces), before, after)!;

        private static void AssertRuns(Curve2 curve, List<BulgePoint>? piece, Vector2 from, Vector2 to)
        {
            Assert.NotNull(piece);
            Assert.True(piece![0].Point.DistanceTo(from) < 0.01, $"{piece[0].Point} ≠ {from}");
            Assert.True(piece[piece.Count - 1].Point.DistanceTo(to) < 0.01, $"{piece[piece.Count - 1].Point} ≠ {to}");
            Assert.True(GridAxisPieces.On(Points(curve), false, piece));
        }

        [Fact]
        public void Pieces_Follow_When_The_Tool_Moves_The_Axis()
        {
            var shift = new Vector2(600, 0);
            Curve2 moved = Curve2.Line(Axis.Start + shift, Axis.End + shift);
            List<List<BulgePoint>?> pieces = Follow(Axis, moved, Points(Axis, 0, 0.4), Points(Axis, 0.5, 1));
            AssertRuns(moved, pieces[0], moved.Start, Axis.PointAt(0.4) + shift);
            AssertRuns(moved, pieces[1], Axis.PointAt(0.5) + shift, moved.End);

            // Cả lưới xoay: khúc xoay theo.
            var map = new PlanarMap(new Vector2(0, 0), new Vector2(100, 200), 0.7);
            Curve2 turned = GridAxisLine.Through(Axis, map.Apply)!;
            pieces = Follow(Axis, turned, Points(Axis, 0, 0.4), Reversed(Points(Axis, 0.5, 1)));
            AssertRuns(turned, pieces[0], turned.Start, map.Apply(Axis.PointAt(0.4)));
            AssertRuns(turned, pieces[1], turned.End, map.Apply(Axis.PointAt(0.5))); // khúc đảo chiều vẫn giữ chiều của nó

            // Nét liền có đỉnh người dùng thêm: đỉnh đi theo, không bị bỏ.
            List<BulgePoint> extra = Follow(Axis, moved, new List<BulgePoint> { new BulgePoint(Axis.Start, 0), new BulgePoint(Axis.PointAt(0.3), 0), new BulgePoint(Axis.End, 0) })[0]!;
            Assert.Equal(3, extra.Count);
            Assert.True(extra[1].Point.DistanceTo(Axis.PointAt(0.3) + shift) < 0.01);
        }

        [Fact]
        public void The_Gap_Stays_Put_When_The_Axis_Gets_Longer_Or_Shorter()
        {
            Curve2 longer = Curve2.Line(new Vector2(3600, -2000), new Vector2(3600, 12000)); // dời ngang 600 + dài ra hai đầu
            List<List<BulgePoint>?> pieces = Follow(Axis, longer, Points(Axis, 0, 0.4), Points(Axis, 0.5, 1));
            AssertRuns(longer, pieces[0], longer.Start, new Vector2(3600, 2500));
            AssertRuns(longer, pieces[1], new Vector2(3600, 3500), longer.End);

            // Trục ngắn hẳn lại dưới chỗ cắt: khúc trên không còn, khúc dưới dài tới đầu trục.
            Curve2 shorter = Curve2.Line(Axis.Start, new Vector2(3000, 3000));
            pieces = Follow(Axis, shorter, Points(Axis, 0, 0.4), Points(Axis, 0.5, 1));
            AssertRuns(shorter, pieces[0], shorter.Start, shorter.End);
            Assert.Null(pieces[1]);
        }

        [Fact]
        public void Arc_Pieces_Keep_Their_Angles_When_The_Radius_Changes()
        {
            Curve2 wider = Curve2.Arc(Bow.Center, 12000, Bow.StartAngle, Bow.Sweep);
            List<List<BulgePoint>?> pieces = Follow(Bow, wider, Points(Bow, 0, 0.4), Points(Bow, 0.5, 1));
            AssertRuns(wider, pieces[0], wider.Start, wider.PointAt(0.4));
            AssertRuns(wider, pieces[1], wider.PointAt(0.5), wider.End);

            Curve2 further = Curve2.Arc(Bow.Center, 10000, 0, 1.6); // kéo dài hai đầu: chỗ cắt giữ góc
            pieces = Follow(Bow, further, Points(Bow, 0, 0.4), Points(Bow, 0.5, 1));
            AssertRuns(further, pieces[0], further.Start, Bow.PointAt(0.4));
            AssertRuns(further, pieces[1], Bow.PointAt(0.5), further.End);
        }

        [Fact]
        public void A_Cut_Ring_Keeps_Its_Gap_On_The_New_Ring()
        {
            Curve2 open = Curve2.Arc(Ring.Center, Ring.Radius, 0.5, 5), next = Curve2.Arc(new Vector2(2500, 700), 8000, 0, 2 * Math.PI);
            List<BulgePoint> piece = Follow(Ring, next, Points(open))[0]!;
            Curve2 now = GridCurves.FromBulge(piece[0].Point, piece[1].Point, piece[0].Bulge);
            Assert.True(GridAxisLine.Same(Curve2.Arc(next.Center, next.Radius, 0.5, 5), now, 0.01));
        }

        [Fact]
        public void Only_Cut_Ends_And_Bends_Get_Their_Own_Grips()
        {
            Assert.Empty(GridAxisPieces.Grips(Axis, Points(Axis), false));
            Assert.Empty(GridAxisPieces.Grips(Ring, GridAxisPolyline.Of(Ring, out bool closed), closed));
            Assert.Equal(new[] { 1 }, GridAxisPieces.Grips(Axis, Points(Axis, 0, 0.4), false));
            Assert.Equal(new[] { 0 }, GridAxisPieces.Grips(Bow, Points(Bow, 0.5, 1), false));
            Assert.Equal(new[] { 0, 1 }, GridAxisPieces.Grips(Axis, Points(Axis, 0.5, 0.7), false));
            Assert.Equal(new[] { 0, 1 }, GridAxisPieces.Grips(Ring, Points(Curve2.Arc(Ring.Center, Ring.Radius, 0.5, 5)), false));

            var bent = new List<BulgePoint> { new BulgePoint(Axis.Start, 0), new BulgePoint(new Vector2(3000, 2000), 0), new BulgePoint(new Vector2(3600, 8500), 0) };
            Assert.Equal(new[] { 1, 2 }, GridAxisPieces.Grips(Axis, bent, false));
        }

        [Fact]
        public void Pulling_A_Cut_End_Slides_It_Along_The_Line()
        {
            List<BulgePoint> low = Points(Axis, 0, 0.4); // y −1500 → 2500
            List<BulgePoint> pulled = GridAxisPieces.Pull(low, false, 1, new Vector2(3450, 1200));
            Assert.Equal(new[] { Axis.Start, new Vector2(3000, 1200) }, pulled.Select(p => p.Point));
            Assert.Equal(new[] { new Vector2(3000, 3100), Axis.End }, GridAxisPieces.Pull(Points(Axis, 0.5, 1), false, 0, new Vector2(2000, 3100)).Select(p => p.Point));
            Assert.Equal(low.Select(p => p.Point), GridAxisPieces.Pull(low, false, 1, Axis.Start).Select(p => p.Point)); // không còn chiều dài: giữ nguyên

            // Đỉnh người dùng thêm trên khúc thẳng: còn nằm trong khúc thì giữ.
            var extra = new List<BulgePoint> { low[0], new BulgePoint(new Vector2(3000, 0), 0), low[1] };
            Assert.Equal(3, GridAxisPieces.Pull(extra, false, 2, new Vector2(3000, 900)).Count);
            Assert.Equal(new[] { Axis.Start, new Vector2(3000, -700) }, GridAxisPieces.Pull(extra, false, 2, new Vector2(3000, -700)).Select(p => p.Point));
        }

        [Fact]
        public void Pulling_The_End_Of_An_Arc_Piece_Stays_On_The_Circle()
        {
            Curve2 shorter = Bow.Sub(0, 0.25), longer = Bow.Sub(-0.1, 0.4);
            foreach (bool reversed in new[] { false, true })
            {
                List<BulgePoint> piece = reversed ? Reversed(Points(Bow, 0, 0.4)) : Points(Bow, 0, 0.4);
                int first = reversed ? 1 : 0, last = 1 - first;
                List<BulgePoint> cut = GridAxisPieces.Pull(piece, false, last, shorter.End * 1.2), grown = GridAxisPieces.Pull(piece, false, first, longer.Start * 0.9);
                Assert.True(GridAxisLine.Same(shorter, GridAxisLine.Single(cut, false)!, 0.01));
                Assert.True(GridAxisLine.Same(longer, GridAxisLine.Single(grown, false)!, 0.01));
                Assert.True(piece[first].Point.DistanceTo(cut[first].Point) < 0.001);
            }
        }

        [Fact]
        public void Pulling_A_Bend_Moves_That_Vertex_Freely()
        {
            var bent = new List<BulgePoint> { new BulgePoint(new Vector2(0, 0), 0), new BulgePoint(new Vector2(0, 4000), 0.2), new BulgePoint(new Vector2(900, 9000), 0) };
            var to = new Vector2(-300, 4200);
            List<BulgePoint> pulled = GridAxisPieces.Pull(bent, false, 1, to);
            Assert.Equal(new[] { bent[0].Point, to, bent[2].Point }, pulled.Select(p => p.Point));
            Assert.Equal(0.2, pulled[1].Bulge);
            Assert.Equal(to, GridAxisPieces.Pull(bent, false, 2, to)[2].Point);
        }

        [Fact]
        public void Pieces_That_Do_Not_Draw_The_Axis_Cannot_Follow()
        {
            Assert.Null(GridAxisPieces.Follow(Open(Points(Axis, 0, 0.4)), Axis, Bow));
            Assert.Null(GridAxisPieces.Follow(Open(Points(Axis, 0, 0.4)), Axis, Curve2.Line(new Vector2(0, 0), new Vector2(0, 9000))));
        }
    }
}
