using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Một khúc của nét trục: hình lúc tool ghi → hình đang có trên bản vẽ.</summary>
    public sealed class GridAxisPiece
    {
        /// <param name="drawn">Hình tool đã ghi; null = khúc vừa cắt ra / vừa có lại (OOPS).</param>
        /// <param name="now">Hình đang có; null = khúc vừa bị xóa.</param>
        public GridAxisPiece(IReadOnlyList<BulgePoint>? drawn, bool drawnClosed, IReadOnlyList<BulgePoint>? now, bool nowClosed)
        {
            Drawn = drawn is { Count: > 1 } ? drawn : null;
            DrawnClosed = drawnClosed;
            Now = now is { Count: > 1 } ? now : null;
            NowClosed = nowClosed;
        }

        public IReadOnlyList<BulgePoint>? Drawn { get; }

        public bool DrawnClosed { get; }

        public IReadOnlyList<BulgePoint>? Now { get; }

        public bool NowClosed { get; }

        /// <summary>Khúc vừa bị người dùng sửa: cắt ra, xóa, dời, kéo dài / ngắn…</summary>
        public bool Changed => Drawn is null || Now is null || GridAxisLine.Read(Drawn, DrawnClosed, Now, NowClosed)?.Changed != false;
    }

    /// <summary>
    /// Nét trục bị cắt thành nhiều khúc (BREAK, TRIM khoét giữa — chừa chỗ cho chữ): vẫn là MỘT trục, chạy từ đầu ngoài cùng bên này tới đầu ngoài cùng bên kia. Cắt ở giữa không đổi số liệu
    /// lưới, không dời bóng; trục đi đâu thì mọi khúc cùng đi (AGENTS mục 29, 37). Thuần — test <c>GridAxisPiecesTests</c>.
    /// </summary>
    public static class GridAxisPieces
    {
        private const double Slack = GridAxisLine.Tolerance;

        /// <summary>
        /// Cả nét so với lúc tool ghi, đọc từ các khúc theo thứ tự dọc nét. <see cref="GridAxisLine.Changed"/> = hai đầu ngoài cùng / phương của nét đổi; chỉ chỗ cắt đổi → không đổi.
        /// Không còn khúc nào / thiếu dữ liệu → null.
        /// </summary>
        /// <param name="ring">Trục là cả vòng tròn (lưới tròn) mà nét đang bị khoét → vòng tool đã vẽ.</param>
        public static GridAxisLine? Read(IReadOnlyList<GridAxisPiece> pieces, Curve2? ring = null)
        {
            if (pieces is null)
            {
                throw new ArgumentNullException(nameof(pieces));
            }

            List<GridAxisPiece> drawn = pieces.Where(p => p.Drawn != null).ToList(), now = pieces.Where(p => p.Now != null).ToList();
            if (drawn.Count == 0 || now.Count == 0)
            {
                return null;
            }

            Run before = Run.Of(drawn.Select(p => (p.Drawn!, p.DrawnClosed)).ToList()), after = Run.Of(now.Select(p => (p.Now!, p.NowClosed)).ToList());
            ring ??= before.Curve != null && CurveBulges.IsFullCircle(before.Curve) ? before.Curve : null;
            if (ring != null && after.Curve is { IsArc: true } arc && !CurveBulges.IsFullCircle(arc))
            {
                Curve2 round = Curve2.Arc(arc.Center, arc.Radius, ring.StartAngle, ring.Sweep); // khoét một đoạn: trục vẫn là cả vòng, chỉ dời / phóng theo tâm và bán kính
                return Compare(new Run(ring, ring.Start, ring.End), new Run(round, round.Start, round.End));
            }

            if (pieces.Count == 1)
            {
                return GridAxisLine.Read(drawn[0].Drawn!, drawn[0].DrawnClosed, now[0].Now!, now[0].NowClosed);
            }

            if (before.Curve != null && after.Curve != null)
            {
                return Compare(before, after);
            }

            // Nét giữ hình gãy khúc người dùng sửa: không có đường chung → so từng khúc.
            bool same = before.Start.DistanceTo(after.Start) <= Slack && before.End.DistanceTo(after.End) <= Slack
                && now.All(p => drawn.Any(d => On(d.Drawn!, d.DrawnClosed, p.Now!, p.NowClosed)));
            var pairs = new List<(Vector2, Vector2)>();
            foreach (GridAxisPiece piece in pieces)
            {
                if (piece.Drawn is null || piece.Now is null || !(GridAxisLine.Read(piece.Drawn, piece.DrawnClosed, piece.Now, piece.NowClosed)?.Pairs is IReadOnlyList<(Vector2, Vector2)> own))
                {
                    return new GridAxisLine(null, after.Curve, after.Start, after.End, !same);
                }

                pairs.AddRange(own);
            }

            return new GridAxisLine(pairs, after.Curve, after.Start, after.End, !same);
        }

        private static GridAxisLine Compare(Run before, Run after)
        {
            Curve2 was = before.Curve!, now = after.Curve!;
            if (was.IsArc != now.IsArc)
            {
                return new GridAxisLine(null, now, after.Start, after.End, true);
            }

            var pairs = new List<(Vector2 From, Vector2 To)> { (before.Start, after.Start), (before.End, after.End) };
            if (was.IsArc)
            {
                pairs.Add((was.PointAt(0.5), now.PointAt(0.5))); // điểm giữa cung: phân biệt lật với xoay
            }

            return new GridAxisLine(pairs, now, after.Start, after.End, pairs.Any(p => p.From.DistanceTo(p.To) > Slack));
        }

        /// <summary>
        /// Các khúc đang vẽ đúng đường trục <paramref name="axis"/>: cùng nằm trên trục, hai đầu ngoài cùng ở đúng hai đầu trục (vòng tròn bị khoét: nằm trên vòng là đủ). Không → nét giữ hình
        /// người dùng sửa (ADR-0025).
        /// </summary>
        public static bool Draws(Curve2 axis, IReadOnlyList<(IReadOnlyList<BulgePoint> Points, bool Closed)> pieces)
        {
            if (pieces.Count == 0 || !(Run.Of(pieces).Curve is Curve2 joined))
            {
                return false;
            }

            return CurveBulges.IsFullCircle(axis)
                ? joined.IsArc && joined.Center.DistanceTo(axis.Center) <= Slack && Math.Abs(joined.Radius - axis.Radius) <= Slack
                : GridAxisLine.Same(axis, joined);
        }

        /// <summary>Khúc <paramref name="piece"/> nằm ngay trên nét <paramref name="line"/>, không thò ra ngoài.</summary>
        public static bool On(IReadOnlyList<BulgePoint> line, bool lineClosed, IReadOnlyList<BulgePoint> piece, bool pieceClosed = false)
        {
            List<Curve2> body = Segments(line, lineClosed);
            return body.Count > 0 && Segments(piece, pieceClosed).SelectMany(s => new[] { s.Start, s.PointAt(0.5), s.End }).All(p => body.Any(b => b.DistanceTo(p) <= Slack));
        }

        /// <summary>
        /// Chỗ của khúc <paramref name="piece"/> dọc theo nét <paramref name="line"/>, để xếp thứ tự các khúc: càng lớn càng về cuối nét; nằm ngoài đầu nét → số âm, ngoài cuối nét → quá số đoạn.
        /// </summary>
        public static double Along(IReadOnlyList<BulgePoint> line, bool lineClosed, IReadOnlyList<BulgePoint> piece)
        {
            Vector2 at = piece.Count == 2 ? Body(piece[0], piece[1]).PointAt(0.5) : piece[piece.Count / 2].Point;
            double off = double.PositiveInfinity, result = 0;
            int count = lineClosed ? line.Count : line.Count - 1;
            for (int i = 0; i < count; i++)
            {
                BulgePoint a = line[i], b = line[(i + 1) % line.Count];
                if (a.Point.DistanceTo(b.Point) <= Tolerance.Length)
                {
                    continue;
                }

                Curve2 body = Body(a, b);
                double t = body.ClosestParameter(at), away = body.PointAt(t).DistanceTo(at);
                if (away < off - Tolerance.Length)
                {
                    off = away;
                    result = i + (body.IsArc && a.Bulge < 0 ? 1 - t : t); // Curve2 luôn quét ngược chiều kim đồng hồ
                }
            }

            return result <= 0 ? -off : result >= count ? count + off : result;
        }

        /// <summary>
        /// Trục đổi từ <paramref name="before"/> sang <paramref name="after"/> do tool (bảng lưới, chỗ đặt khác, dời trục kế bên) → hình mới của từng khúc: trục dời / xoay nguyên dài thì mọi
        /// khúc cùng đi; trục dài ra, ngắn lại thì chỗ cắt đứng yên, chỉ hai đầu ngoài cùng về đầu trục mới. Khúc nằm hẳn ngoài trục mới → null trong danh sách. Các khúc không nằm trên
        /// <paramref name="before"/>, hoặc không khúc nào theo được → null (người gọi vẽ lại nét liền).
        /// </summary>
        public static List<List<BulgePoint>?>? Follow(IReadOnlyList<(IReadOnlyList<BulgePoint> Points, bool Closed)> pieces, Curve2 before, Curve2 after)
        {
            if (before is null || after is null || before.IsArc != after.IsArc || !Draws(before, pieces))
            {
                return null;
            }

            Rail from = new Rail(before), to = new Rail(after);
            double shift = from.ShiftTo(to);
            List<List<double>> runs = pieces.Select(p => from.Run(p.Points, p.Closed).Select(s => s + shift).ToList()).ToList(); // chỗ từng đỉnh dọc trục mới
            if (!CurveBulges.IsFullCircle(after))
            {
                double low = runs.Min(r => r.Min()), high = runs.Max(r => r.Max());
                runs = runs.Select(r => r.Select(s => s <= low + from.Slack ? 0 : s >= high - from.Slack ? to.Span : Math.Max(0, Math.Min(to.Span, s))).ToList()).ToList();
                Reach(runs, to);
            }

            List<List<BulgePoint>?> result = runs.Select(to.Lay).ToList();
            return result.All(r => r is null) ? null : result;
        }

        /// <summary>
        /// Đỉnh của khúc <paramref name="piece"/> cần grip riêng: chỗ cắt, chỗ gãy khúc — đỉnh nằm ngay đầu trục thì đã có grip đầu trục. Nét vẽ trọn trục (chưa cắt, chưa sửa tay) → rỗng.
        /// </summary>
        public static List<int> Grips(Curve2 axis, IReadOnlyList<BulgePoint> piece, bool closed)
        {
            bool ring = CurveBulges.IsFullCircle(axis);
            if ((closed || !ring) && Draws(axis, new[] { (piece, closed) }))
            {
                return new List<int>();
            }

            return Enumerable.Range(0, piece.Count).Where(i => ring || (piece[i].Point.DistanceTo(axis.Start) > Slack && piece[i].Point.DistanceTo(axis.End) > Slack)).ToList();
        }

        /// <summary>
        /// Kéo đỉnh <paramref name="index"/> của một khúc tới <paramref name="to"/>. Đầu khúc thẳng / cung chỉ trượt dọc theo khúc (khe rộng ra, hẹp lại mà trục không lệch — như grip đầu trục);
        /// đỉnh ở chỗ gãy khúc đi đúng tới điểm kéo. Kéo tới mức khúc không còn chiều dài → giữ nguyên.
        /// </summary>
        public static List<BulgePoint> Pull(IReadOnlyList<BulgePoint> piece, bool closed, int index, Vector2 to)
        {
            int last = piece.Count - 1;
            if (closed || (index != 0 && index != last) || !(GridAxisLine.Single(piece, false) is Curve2 own))
            {
                return piece.Select((p, i) => i == index ? new BulgePoint(to, p.Bulge) : p).ToList();
            }

            var rail = new Rail(own);
            List<double> run = rail.Run(piece, false);
            double held = run[last - index], at = rail.SpotOf(to, run[index]), low = Math.Min(held, at), high = Math.Max(held, at);
            if (high - low <= rail.Slack || (own.IsArc && high - low >= (2 * Math.PI) - rail.Slack))
            {
                return piece.ToList();
            }

            run[index] = at;
            return rail.Lay(run.Where((s, i) => i == 0 || i == last || (s > low && s < high)).ToList())!;
        }

        /// <summary>Khúc ngoài cùng cũ rơi ra ngoài trục mới → khúc kế nó dài tới đầu trục, để bóng vẫn có nét chạm vào.</summary>
        private static void Reach(List<List<double>> runs, Rail rail)
        {
            List<List<double>> left = runs.Where(r => r.Max() - r.Min() > rail.Slack).ToList();
            if (left.Count == 0)
            {
                return;
            }

            double low = left.Min(r => r.Min()), high = left.Max(r => r.Max());
            foreach (List<double> run in left)
            {
                for (int i = 0; i < run.Count; i++)
                {
                    run[i] = run[i] <= low ? 0 : run[i] >= high ? rail.Span : run[i];
                }
            }
        }

        private static List<Curve2> Segments(IReadOnlyList<BulgePoint> points, bool closed) =>
            GridCurves.FromPolyline(points.Select(p => p.Point).ToList(), points.Select(p => p.Bulge).ToList(), closed);

        private static Curve2 Body(BulgePoint a, BulgePoint b) =>
            Math.Abs(a.Bulge) <= GridAxisPolyline.AngleTolerance ? Curve2.Line(a.Point, b.Point) : GridCurves.FromBulge(a.Point, b.Point, a.Bulge);

        /// <summary>Đường trục trải thẳng: chỗ của một điểm dọc trục — mm từ đầu trục; cung: radian từ góc đầu.</summary>
        private sealed class Rail
        {
            private readonly Curve2 _curve;

            public Rail(Curve2 curve)
            {
                _curve = curve;
                Span = curve.IsArc ? curve.Sweep : curve.Length;
                Slack = curve.IsArc ? GridAxisPieces.Slack / curve.Radius : GridAxisPieces.Slack;
            }

            public double Span { get; }

            public double Slack { get; }

            /// <summary>Chỗ từng đỉnh của một khúc; cung: cộng dồn theo góc quét nên không nhảy 2π.</summary>
            public List<double> Run(IReadOnlyList<BulgePoint> points, bool closed)
            {
                if (!_curve.IsArc)
                {
                    return points.Select(p => (p.Point - _curve.Start).Dot(_curve.TangentAt(0))).ToList();
                }

                double middle = _curve.StartAngle + (_curve.Sweep / 2);
                var result = new List<double> { Angles.Near((points[0].Point - _curve.Center).Angle, middle) - _curve.StartAngle };
                for (int i = 0; i < (closed ? points.Count : points.Count - 1); i++)
                {
                    result.Add(result[i] + (4 * Math.Atan(points[i].Bulge)));
                }

                return result;
            }

            /// <summary>Chỗ dọc trục gần <paramref name="point"/> nhất, có thể ở ngoài hai đầu; cung: lấy góc gần chỗ <paramref name="near"/>.</summary>
            public double SpotOf(Vector2 point, double near) => _curve.IsArc
                ? Angles.Near((point - _curve.Center).Angle, _curve.StartAngle + near) - _curve.StartAngle
                : (point - _curve.Start).Dot(_curve.TangentAt(0));

            /// <summary>Phần cộng thêm để chỗ dọc trục cũ thành chỗ dọc trục mới: trục giữ nguyên độ dài → 0 (cả nét dời / xoay); đổi độ dài → chỗ cắt đứng yên trên bản vẽ.</summary>
            public double ShiftTo(Rail next)
            {
                if (_curve.IsArc)
                {
                    return CurveBulges.IsFullCircle(_curve) || Math.Abs(Span - next.Span) > Slack ? Angles.Near(_curve.StartAngle - next._curve.StartAngle, 0) : 0;
                }

                Vector2 along = next._curve.TangentAt(0);
                bool parallel = _curve.TangentAt(0).DistanceTo(along) <= GridAxisPolyline.AngleTolerance;
                return parallel && Math.Abs(Span - next.Span) > Slack ? (_curve.Start - next._curve.Start).Dot(along) : 0;
            }

            /// <summary>Các đỉnh đặt lên trục; mọi đỉnh trùng một chỗ → null.</summary>
            public List<BulgePoint>? Lay(List<double> run)
            {
                List<double> spots = run.Where((s, i) => i == 0 || Math.Abs(s - run[i - 1]) > Slack).ToList();
                return spots.Count < 2 ? null : spots.Select((s, i) => new BulgePoint(At(s), _curve.IsArc && i < spots.Count - 1 ? Math.Tan((spots[i + 1] - s) / 4) : 0)).ToList();
            }

            private Vector2 At(double spot) => _curve.IsArc ? _curve.PointAt(spot / _curve.Sweep) : _curve.Start + (_curve.TangentAt(0) * spot);
        }

        /// <summary>Các khúc nối lại: đường chung (nếu có) và hai đầu ngoài cùng, theo chiều đi của nét.</summary>
        private readonly struct Run
        {
            public Run(Curve2? curve, Vector2 start, Vector2 end)
            {
                Curve = curve;
                Start = start;
                End = end;
            }

            /// <summary>Đường thẳng / cung từ đầu ngoài cùng tới đầu ngoài cùng; các khúc không cùng nằm trên một đường → null.</summary>
            public Curve2? Curve { get; }

            public Vector2 Start { get; }

            public Vector2 End { get; }

            public static Run Of(IReadOnlyList<(IReadOnlyList<BulgePoint> Points, bool Closed)> pieces)
            {
                IReadOnlyList<BulgePoint> first = pieces[0].Points, last = pieces[pieces.Count - 1].Points;
                var loose = new Run(null, first[0].Point, last[last.Count - 1].Point);
                var curves = new List<Curve2>();
                foreach ((IReadOnlyList<BulgePoint> points, bool closed) in pieces)
                {
                    if (!(GridAxisLine.Single(points, closed) is Curve2 curve))
                    {
                        return loose;
                    }

                    if (CurveBulges.IsFullCircle(curve))
                    {
                        return new Run(curve, curve.Start, curve.End);
                    }

                    curves.Add(curve);
                }

                Curve2 longest = curves.OrderByDescending(c => c.Length).First(); // khúc dài nhất cho phương chính xác nhất
                return curves.Any(c => !Shares(longest, c)) ? loose : longest.IsArc ? Bend(curves, longest, first[0].Bulge > 0) : Straight(curves, longest);
            }

            private static bool Shares(Curve2 carrier, Curve2 piece) => carrier.IsArc == piece.IsArc && (carrier.IsArc
                ? new[] { piece.Start, piece.PointAt(0.5), piece.End }.All(p => Math.Abs(p.DistanceTo(carrier.Center) - carrier.Radius) <= Slack)
                : new[] { piece.Start, piece.End }.All(p => Math.Abs((p - carrier.Start).Cross(carrier.TangentAt(0))) <= Slack));

            private static Run Straight(List<Curve2> curves, Curve2 longest)
            {
                Vector2 along = curves[curves.Count - 1].PointAt(0.5) - curves[0].PointAt(0.5);
                Vector2 direction = along.Length > Slack ? along : curves[0].TangentAt(0); // chiều từ khúc đầu tới khúc cuối, kể cả khi một khúc bị đảo chiều
                List<Vector2> ends = curves.SelectMany(c => new[] { c.Start, c.End }).OrderBy(p => (p - longest.Start).Dot(direction)).ToList();
                return new Run(Curve2.Line(ends[0], ends[ends.Count - 1]), ends[0], ends[ends.Count - 1]);
            }

            /// <param name="left">Nét đi ngược chiều kim đồng hồ.</param>
            private static Run Bend(List<Curve2> arcs, Curve2 longest, bool left)
            {
                double at = arcs[0].StartAngle + (arcs[0].Sweep / 2), low = arcs[0].StartAngle, high = arcs[0].EndAngle;
                foreach (Curve2 arc in arcs.Skip(1))
                {
                    double middle = arc.StartAngle + (arc.Sweep / 2);
                    at += left ? Angles.Normalize(middle - at) : -Angles.Normalize(at - middle);
                    low = Math.Min(low, at - (arc.Sweep / 2));
                    high = Math.Max(high, at + (arc.Sweep / 2));
                }

                Curve2 joined = Curve2.Arc(longest.Center, longest.Radius, low, Math.Min(high - low, 2 * Math.PI));
                return left ? new Run(joined, joined.Start, joined.End) : new Run(joined, joined.End, joined.Start);
            }
        }
    }
}
