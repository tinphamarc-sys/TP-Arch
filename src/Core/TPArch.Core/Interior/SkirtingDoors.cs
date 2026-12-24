using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>Cửa đi + các đoạn của MỘT tường (hoặc một cửa tự do đặt trên tường chỉ là nét CAD) ở một thời điểm — so trước / sau một lệnh để len đi theo cửa (<see cref="SkirtingDoors"/>).</summary>
    public sealed class SkirtingSpot
    {
        private SkirtingSpot(List<SkirtingGap> gaps, List<SkirtingGap> spans, bool onLines)
        {
            Gaps = gaps;
            Spans = spans;
            OnLines = onLines;
        }

        /// <summary>Tường / cửa đã xóa.</summary>
        public static SkirtingSpot Empty { get; } = new SkirtingSpot(new List<SkirtingGap>(), new List<SkirtingGap>(), false);

        public IReadOnlyList<SkirtingGap> Gaps { get; }

        public IReadOnlyList<SkirtingGap> Spans { get; }

        /// <summary>Cửa tự do trên nét CAD: xóa / dời thì tool trả lại nét tường — chỗ cửa cũ coi như còn tường.</summary>
        public bool OnLines { get; }

        /// <param name="wall">Tường tool, hoặc tường mang ảo của cửa tự do (<paramref name="onLines"/>).</param>
        public static SkirtingSpot Of(Wall wall, bool onLines = false) =>
            new SkirtingSpot(SkirtingRules.DoorGaps(new[] { wall }), onLines ? new List<SkirtingGap>() : SkirtingRules.WallSpans(wall), onLines);
    }

    /// <summary>Một khúc len mặt bằng đang có trên bản vẽ: thông số + đường mặt tường.</summary>
    public sealed class SkirtingRun
    {
        public SkirtingRun(CeilingMolding molding, List<Vector2> points, bool closed)
        {
            Molding = molding;
            Points = points;
            Closed = closed;
        }

        public CeilingMolding Molding { get; }

        public List<Vector2> Points { get; }

        public bool Closed { get; }

        /// <summary>Nối được thành một polyline: cùng phía tường (theo chiều vẽ), cùng loại, cỡ, cos, phòng.</summary>
        internal bool Matches(SkirtingRun other) => Molding.WallLeft == other.Molding.WallLeft && string.Equals(Molding.Profile.Code, other.Molding.Profile.Code, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Molding.RoomId, other.Molding.RoomId, StringComparison.Ordinal) && Math.Abs(Molding.Width - other.Molding.Width) < 0.01
            && Math.Abs(Molding.Height - other.Molding.Height) < 0.01 && Math.Abs(Molding.Elevation - other.Molding.Elevation) < 0.01;
    }

    /// <summary>Việc phải làm trên khúc len số <see cref="Run"/>: đổi hình thành <see cref="Piece"/>; <see cref="Added"/> = thêm khúc mới cùng thông số; không có hình = xóa (đã nối vào khúc khác / nằm trọn trong cửa).</summary>
    public sealed class SkirtingChange
    {
        internal SkirtingChange(int run, SkirtingPiece? piece, bool added)
        {
            Run = run;
            Piece = piece;
            Added = added;
        }

        public int Run { get; }

        public SkirtingPiece? Piece { get; }

        public bool Added { get; }
    }

    /// <summary>
    /// Len ĐI THEO CỬA (spec <c>docs/specs/interior/skirting.md</c> "Len theo cửa"): cửa đi vừa dời / xóa / đổi rộng / thêm → chỗ cửa cũ nối len liền lại, chỗ cửa mới cắt ra. Chỉ đụng đúng
    /// chỗ cửa đổi: đầu len người dùng đã kéo đi chỗ khác, chỗ không còn tường, khúc hở người dùng tự tạo → giữ nguyên (AGENTS mục 29). Core, có test.
    /// </summary>
    public static class SkirtingDoors
    {
        /// <summary>Hai mép cửa lệch không quá chừng này (mm) = cửa không đổi.</summary>
        private const double SameEdge = 0.05;

        /// <summary>Hai đầu len lệch ngang không quá chừng này (mm) = trên cùng một mặt tường.</summary>
        private const double SameFace = 2;

        /// <summary>Đầu len cách má cửa cũ không quá chừng này (mm) = chỗ tool đã cắt (khúc sót ngắn hơn <see cref="SkirtingRules.MinPiece"/> đã bỏ lúc cắt).</summary>
        private const double AtJamb = SkirtingRules.MinPiece + 2;

        /// <summary>Hướng đầu len gần vuông góc với tường có cửa (|cos| nhỏ hơn) = len tường bên dừng ở góc phòng.</summary>
        private const double Corner = 0.1;

        /// <summary>Phần chỗ cửa cũ ít nhất phải còn là mặt tường thì mới nối len lại.</summary>
        private const double OnWallMin = 0.8;

        /// <summary>Có cửa đi nào thêm / bớt / đổi chỗ / đổi rộng giữa hai lần đọc không (chiều mở, kiểu, cao cửa… không tính).</summary>
        public static bool Moved(IReadOnlyCollection<SkirtingSpot> before, IReadOnlyCollection<SkirtingSpot> after)
        {
            List<SkirtingGap> old = Gaps(before), now = Gaps(after);
            return Except(old, now).Count > 0 || Except(now, old).Count > 0;
        }

        /// <summary>Khúc len phải đổi khi cửa của bản vẽ đổi từ <paramref name="before"/> sang <paramref name="after"/>. <paramref name="runs"/> = len mặt bằng đang gạt Cắt cửa.</summary>
        public static List<SkirtingChange> Follow(IReadOnlyList<SkirtingRun> runs, IReadOnlyCollection<SkirtingSpot> before, IReadOnlyCollection<SkirtingSpot> after)
        {
            var changes = new List<SkirtingChange>();
            List<SkirtingGap> old = Gaps(before), now = Gaps(after);
            List<SkirtingGap> removed = Except(old, now), added = Except(now, old);
            if (runs.Count == 0 || removed.Count + added.Count == 0)
            {
                return changes;
            }

            List<SkirtingGap> walls = after.SelectMany(s => s.Spans).Concat(before.Where(s => s.OnLines).SelectMany(s => s.Gaps)).ToList();
            List<Chain> chains = runs.Select((run, i) => new Chain(i, run)).Where(c => c.Points.Count >= 2).ToList();
            foreach (SkirtingGap gap in removed)
            {
                while (Heal(chains, gap, old, walls))
                {
                    // mỗi lượt nối một mặt tường (hai phía tường = hai phòng)
                }
            }

            foreach (Chain chain in chains)
            {
                Cut(chain, runs, added, now, changes);
            }

            return changes;
        }

        private static List<SkirtingGap> Gaps(IEnumerable<SkirtingSpot> spots) => spots.SelectMany(s => s.Gaps).ToList();

        private static List<SkirtingGap> Except(List<SkirtingGap> gaps, List<SkirtingGap> others) => gaps.Where(g => !others.Any(o => Same(g, o))).ToList();

        private static bool Same(SkirtingGap a, SkirtingGap b) =>
            (a.A.IsEqualTo(b.A, SameEdge) && a.B.IsEqualTo(b.B, SameEdge)) || (a.A.IsEqualTo(b.B, SameEdge) && a.B.IsEqualTo(b.A, SameEdge));

        /// <summary>Tìm hai đầu len hai bên chỗ cửa cũ trên cùng một mặt tường → nối lại. false = không còn gì để nối.</summary>
        private static bool Heal(List<Chain> chains, SkirtingGap gap, List<SkirtingGap> old, List<SkirtingGap> walls)
        {
            Vector2 along = gap.B - gap.A;
            if (along.Length < Tolerance.Length)
            {
                return false;
            }

            along = along.Normalized();
            List<End> ends = chains.Where(c => !c.Closed).SelectMany(c => new[] { new End(c, false, gap.A, along), new End(c, true, gap.A, along) })
                .Where(e => Math.Abs(e.Across) <= gap.Reach && (Math.Abs(e.Facing) > Corner || Math.Abs(e.Across) >= gap.Reach - SkirtingRules.ReachSlack - SameFace)) // góc phòng nằm trên mặt tường; len bẻ vào má cửa (người dùng tự vẽ) thì không
                .OrderBy(e => e.Across).ToList();
            for (int i = 0; i < ends.Count;)
            {
                List<End> face = ends.Skip(i).TakeWhile(e => e.Across - ends[i].Across <= SameFace).ToList();
                i += face.Count;
                (double from, double to) = OldHole(gap, along, face[0].Across, old);
                face = face.Where(e => e.Along >= from - AtJamb && e.Along <= to + AtJamb).ToList();
                End? left = face.Where(e => e.Facing >= -Corner).OrderBy(e => e.Along).FirstOrDefault();
                End? right = face.Where(e => e.Facing <= Corner && !ReferenceEquals(e, left)).OrderByDescending(e => e.Along).FirstOrDefault();
                if (left is null || right is null || right.Along - left.Along <= SameFace)
                {
                    continue;
                }

                var fill = new Segment2(left.Point, right.Point);
                if (SkirtingRules.Holes(fill, walls).Sum(h => h.T1 - h.T0) >= OnWallMin && !chains.Any(c => Overlap(fill, c.Points, c.Closed) > SkirtingRules.MinPiece) && Join(chains, left, right, fill))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Lỗ cũ trên mặt tường (theo phương cửa, gốc = mép A): cửa vừa đổi + các cửa cũ sát nó (len không có khúc xen giữa).</summary>
        private static (double From, double To) OldHole(SkirtingGap gap, Vector2 along, double across, List<SkirtingGap> old)
        {
            double from = 0, to = (gap.B - gap.A).Dot(along);
            bool grown = true;
            while (grown)
            {
                grown = false;
                foreach (SkirtingGap other in old)
                {
                    Vector2 dir = other.B - other.A;
                    if (dir.Length < Tolerance.Length || Math.Abs(dir.Normalized().Dot(along)) < SkirtingRules.ParallelMin
                        || Math.Abs(along.Cross(((other.A + other.B) * 0.5) - gap.A) - across) > other.Reach)
                    {
                        continue;
                    }

                    double a = (other.A - gap.A).Dot(along), b = (other.B - gap.A).Dot(along);
                    double lo = Math.Min(a, b), hi = Math.Max(a, b);
                    if (lo <= to + SkirtingRules.MinPiece && hi >= from - SkirtingRules.MinPiece && (lo < from - Tolerance.Length || hi > to + Tolerance.Length))
                    {
                        from = Math.Min(from, lo);
                        to = Math.Max(to, hi);
                        grown = true;
                    }
                }
            }

            return (from, to);
        }

        private static bool Join(List<Chain> chains, End left, End right, Segment2 fill)
        {
            Chain a = left.Chain, b = right.Chain;
            if (ReferenceEquals(a, b))
            {
                if (a.Points.Count < 3)
                {
                    return false;
                }

                a.Closed = true;
                a.Fills.Add(fill);
                return true;
            }

            if (left.Last != right.Last && a.Run.Matches(b.Run))
            {
                a.Points = left.Last ? a.Points.Concat(b.Points).ToList() : b.Points.Concat(a.Points).ToList();
                a.Sources.AddRange(b.Sources);
                a.Fills.AddRange(b.Fills);
                a.Fills.Add(fill);
                chains.Remove(b);
                return true;
            }

            // Khác loại / vẽ ngược chiều: không nhập chung — khúc đi dọc tường kéo tới khúc kia.
            End moved = Math.Abs(left.Facing) > Corner ? left : right;
            moved.Chain.Points.Insert(moved.Last ? moved.Chain.Points.Count : 0, ReferenceEquals(moved, left) ? right.Point : left.Point);
            moved.Chain.Fills.Add(fill);
            return true;
        }

        /// <summary>Cắt một đường len: phần có sẵn chỉ ở cửa vừa thêm / dời tới, phần vừa nối lại ở mọi cửa đang có. Khúc giữ polyline cũ = khúc trùng với nó nhiều nhất.</summary>
        private static void Cut(Chain chain, IReadOnlyList<SkirtingRun> runs, List<SkirtingGap> added, List<SkirtingGap> now, List<SkirtingChange> changes)
        {
            bool touched = chain.Fills.Count > 0;
            List<(double T0, double T1)> HolesOf(Segment2 segment)
            {
                List<(double T0, double T1)> spans = SkirtingRules.Holes(segment, added);
                foreach (Segment2 fill in chain.Fills.Where(f => !segment.IsDegenerate && segment.DistanceTo(f.PointAt(0.5)) <= SameFace))
                {
                    double a = segment.ProjectParameter(fill.Start), b = segment.ProjectParameter(fill.End);
                    spans.AddRange(SkirtingRules.Holes(segment, now).Select(h => (T0: Math.Max(h.T0, Math.Min(a, b)), T1: Math.Min(h.T1, Math.Max(a, b))))
                        .Where(h => (h.T1 - h.T0) * segment.Length > Tolerance.Length));
                }

                touched |= spans.Count > 0;
                return SkirtingRules.Merge(spans);
            }

            // Đỉnh ở hai mép chỗ vừa nối nằm giữa đoạn thẳng → bỏ (len liền như chưa từng có cửa); đỉnh khác giữ nguyên.
            List<Vector2> path = chain.Fills.Count == 0 ? chain.Points
                : SkirtingRules.Straighten(Polyline2.RemoveDuplicates(chain.Points, chain.Closed), chain.Closed, p => chain.Fills.Any(f => f.Start.IsEqualTo(p) || f.End.IsEqualTo(p)));
            List<SkirtingPiece> pieces = SkirtingRules.Cut(path, chain.Closed, HolesOf);
            if (!touched)
            {
                return;
            }

            var owner = new int?[pieces.Count];
            foreach ((int piece, int run, double _) in pieces.SelectMany((p, i) => chain.Sources.Select(run => (Piece: i, Run: run, Length: Overlap(p, runs[run]))))
                .Where(x => x.Length > 0).OrderByDescending(x => x.Length))
            {
                if (owner[piece] is null && !owner.Contains(run))
                {
                    owner[piece] = run;
                }
            }

            for (int i = 0; i < pieces.Count; i++)
            {
                if (!(owner[i] is int run))
                {
                    changes.Add(new SkirtingChange(chain.Sources.OrderByDescending(s => Overlap(pieces[i], runs[s])).First(), pieces[i], true));
                }
                else if (!SamePath(pieces[i], runs[run]))
                {
                    changes.Add(new SkirtingChange(run, pieces[i], false));
                }
            }

            changes.AddRange(chain.Sources.Where(s => !owner.Contains(s)).Select(s => new SkirtingChange(s, null, false)));
        }

        private static bool SamePath(SkirtingPiece piece, SkirtingRun run) =>
            piece.Closed == run.Closed && piece.Points.Count == run.Points.Count && piece.Points.Zip(run.Points, (a, b) => a.IsEqualTo(b, SameEdge)).All(same => same);

        private static double Overlap(SkirtingPiece piece, SkirtingRun run) => Polyline2.Segments(piece.Points, piece.Closed).Sum(s => Overlap(s, run.Points, run.Closed));

        /// <summary>Chiều dài phần đoạn thẳng trùng với đường (cùng mặt tường).</summary>
        private static double Overlap(Segment2 segment, IReadOnlyList<Vector2> points, bool closed)
        {
            double total = 0;
            foreach (Segment2 other in segment.IsDegenerate ? new List<Segment2>() : Polyline2.Segments(points, closed))
            {
                if (other.IsDegenerate || Math.Abs(segment.Direction.Cross(other.Direction)) > 0.01 || Math.Abs(segment.Direction.Cross(other.PointAt(0.5) - segment.Start)) > SameFace)
                {
                    continue;
                }

                double a = segment.ProjectParameter(other.Start), b = segment.ProjectParameter(other.End);
                total += Math.Max(0, Math.Min(1, Math.Max(a, b)) - Math.Max(0, Math.Min(a, b))) * segment.Length;
            }

            return total;
        }

        /// <summary>Đường len đang dựng: một khúc có sẵn, hoặc nhiều khúc vừa nối.</summary>
        private sealed class Chain
        {
            public Chain(int index, SkirtingRun run)
            {
                Run = run;
                Points = run.Points.ToList();
                Closed = run.Closed;
                Sources.Add(index);
            }

            public SkirtingRun Run { get; }

            public List<Vector2> Points { get; set; }

            public bool Closed { get; set; }

            /// <summary>Các khúc có sẵn đã nhập vào đường này.</summary>
            public List<int> Sources { get; } = new List<int>();

            /// <summary>Chỗ cửa cũ vừa nối lại.</summary>
            public List<Segment2> Fills { get; } = new List<Segment2>();
        }

        /// <summary>Một đầu hở của đường len, nhìn theo hệ của cửa (dọc cửa từ mép A, ngang = khoảng cách tới đường tim).</summary>
        private sealed class End
        {
            public End(Chain chain, bool last, Vector2 origin, Vector2 along)
            {
                Chain = chain;
                Last = last;
                int n = chain.Points.Count;
                Point = chain.Points[last ? n - 1 : 0];
                Vector2 way = Point - chain.Points[last ? n - 2 : 1];
                Along = (Point - origin).Dot(along);
                Across = along.Cross(Point - origin);
                Facing = way.Length < Tolerance.Length ? 0 : way.Normalized().Dot(along);
            }

            public Chain Chain { get; }

            /// <summary>true = điểm cuối của đường, false = điểm đầu.</summary>
            public bool Last { get; }

            public Vector2 Point { get; }

            public double Along { get; }

            public double Across { get; }

            /// <summary>Hướng đi ra khỏi đường ở đầu này so với phương cửa: 1 = hướng về mép B, −1 = về mép A, 0 = len tường bên dừng ở góc.</summary>
            public double Facing { get; }
        }
    }
}
