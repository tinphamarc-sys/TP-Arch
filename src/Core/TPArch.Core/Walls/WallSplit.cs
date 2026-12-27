using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả tách tường: các đoạn (đoạn <see cref="KeepIndex"/> giữ mã tường cũ), đoạn được chọn sau lệnh (<see cref="SelectedIndex"/>), lưu ý.</summary>
    public sealed class WallSplitResult
    {
        public List<Wall> Pieces { get; } = new List<Wall>();

        /// <summary>Đoạn giữ mã tường cũ (vẽ lại lên block cũ); các đoạn khác là tường mới.</summary>
        public int KeepIndex { get; internal set; }

        /// <summary>Đoạn người dùng muốn đổi (đoạn giữa hai điểm cắt / cạnh được bấm) — lệnh chọn sẵn để đổi kiểu trên mini panel.</summary>
        public int SelectedIndex { get; internal set; }

        public List<string> Notes { get; } = new List<string>();

        /// <summary>Lỗi → không tách.</summary>
        public string Error { get; internal set; } = string.Empty;

        public bool Ok => Error.Length == 0 && Pieces.Count > 0;
    }

    /// <summary>
    /// Tách một tường thành nhiều tường (spec walls/wall-split.md, người dùng yêu cầu 27/10): cắt tại 1 điểm (cắt đôi; tường kín → mở vòng), 2 điểm
    /// (đoạn giữa thành tường riêng — tường kín lấy đoạn NGẮN giữa hai điểm) hoặc theo CẠNH (cả đoạn gốc giữa hai đỉnh); bỏ ô cửa mà để hở
    /// (<see cref="Open"/>). Vị trí trên đường vẽ = chỉ số đoạn gốc + tỷ lệ (thẳng: theo chiều dài; cung: theo góc quét) — cung cắt ra vẫn là cung thật. Cửa về đoạn chứa tâm cửa (giữ vị trí thật); chỗ nối
    /// bỏ để tính lại; tường gắn lưới bỏ gắn. Thuần — test <c>WallSplitTests</c>.
    /// </summary>
    public static class WallSplit
    {
        /// <summary>Đoạn ngắn hơn số này (mm) không tạo — điểm cắt sát đầu / sát điểm cắt khác bị bỏ.</summary>
        public const double MinPieceLength = 10;

        /// <summary>Tách tại <paramref name="first"/> (và <paramref name="second"/> nếu có) — điểm chiếu lên đường vẽ.</summary>
        public static WallSplitResult AtPoints(Wall wall, Vector2 first, Vector2? second)
        {
            if (wall.IsFree)
            {
                return new WallSplitResult { Error = WallFree.NotEditable };
            }

            List<WallVertex> path = Path(wall);
            var cuts = new List<double> { Locate(path, wall.Closed, first, out _) };
            if (second.HasValue)
            {
                cuts.Add(Locate(path, wall.Closed, second.Value, out _));
            }

            return Split(wall, path, cuts, null);
        }

        /// <summary>Tách riêng CẠNH (đoạn gốc giữa hai đỉnh) gần <paramref name="near"/> nhất.</summary>
        public static WallSplitResult Edge(Wall wall, Vector2 near)
        {
            if (wall.IsFree)
            {
                return new WallSplitResult { Error = WallFree.NotEditable };
            }

            List<WallVertex> path = Path(wall);
            int segment = (int)Math.Floor(Locate(path, wall.Closed, near, out _));
            int count = SegmentCount(path, wall.Closed);
            segment = Math.Max(0, Math.Min(count - 1, segment));
            if (count <= 1 && !wall.Closed)
            {
                return new WallSplitResult { Error = "Tường chỉ có một cạnh — dùng 2 điểm cắt để tách một đoạn." };
            }

            return Split(wall, path, new List<double> { segment, segment + 1 }, (segment, segment + 1));
        }

        /// <summary>
        /// Tách rời như EXPLODE của AutoCAD (gõ tắt X1, người dùng yêu cầu 29/10): tường gấp khúc → mỗi đoạn (thẳng / cung) một tường riêng, cắt tại mọi đỉnh.
        /// Tường kín → mọi cạnh thành tường hở. Cửa về đoạn chứa tâm cửa; đầu thật giữ bọc vữa / bo đặc; đoạn dài nhất giữ mã cũ. Tường chỉ một đoạn → lỗi.
        /// </summary>
        public static WallSplitResult Explode(Wall wall)
        {
            if (wall.IsFree)
            {
                return new WallSplitResult { Error = WallFree.NotEditable };
            }

            List<WallVertex> path = Path(wall);
            int count = SegmentCount(path, wall.Closed);
            if (count <= 1)
            {
                return new WallSplitResult { Error = "Tường chỉ có một đoạn — không có gì để tách rời." };
            }

            List<double> cuts = Enumerable.Range(wall.Closed ? 0 : 1, wall.Closed ? count : count - 1).Select(i => (double)i).ToList();
            return Split(wall, path, cuts, null);
        }

        /// <summary>
        /// Bỏ ô cửa <paramref name="openingId"/> mà chỗ TRỐNG trên tường giữ nguyên (EXPLODE / đóng block cửa: nét cửa thành của người dùng, hình trên bản vẽ không được đổi — AGENTS 37):
        /// tường kín mở vòng ở hai má, tường hở thành hai đoạn (cửa sát đầu tường → một đoạn, cửa choán hết tường → không còn đoạn nào, không lỗi). Má cửa thành đầu tường, bọc vữa như
        /// má. Cửa khác giữ chỗ.
        /// </summary>
        public static WallSplitResult Open(Wall wall, string openingId)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.IsFree)
            {
                return new WallSplitResult { Error = WallFree.NotEditable };
            }

            List<WallVertex> path = Path(wall);
            int count = SegmentCount(path, wall.Closed);
            if (count == 0 || !(wall.Openings.FirstOrDefault(o => o.Id == openingId) is WallOpening opening))
            {
                return new WallSplitResult { Error = "Tường không có ô cửa này." };
            }

            var layout = new WallLayout(wall);
            double half = (opening.Width / 2) + layout.JambCoat(opening);
            double At(double station, double end) => WallGripRules.PointAtStation(layout.Frame, station) is Vector2 p ? Locate(path, wall.Closed, p, out _) : end;
            double from = At(opening.Station - half, 0), to = At(opening.Station + half, count);
            bool before = wall.Closed || Length(path, false, 0, from) >= MinPieceLength;
            bool after = wall.Closed || Length(path, false, to, count) >= MinPieceLength;
            var ranges = new List<(double From, double To)>();
            if (wall.Closed)
            {
                ranges.Add((to, from + count));
            }
            else
            {
                ranges.AddRange(new[] { (On: before, From: 0d, To: from), (On: after, From: to, To: count) }.Where(r => r.On).Select(r => (r.From, r.To)));
            }

            var result = new WallSplitResult();
            if (ranges.Count == 0)
            {
                return result;
            }

            int keep = ranges.Count == 2 && Length(path, false, to, count) > Length(path, false, 0, from) ? 1 : 0;
            Fill(result, wall, path, ranges, keep, new[] { openingId });
            if (before)
            {
                result.Pieces[0].NoEndCoat = opening.NoJambCoat;
            }

            if (after)
            {
                result.Pieces[result.Pieces.Count - 1].NoStartCoat = opening.NoJambCoat;
            }

            result.KeepIndex = result.SelectedIndex = keep;
            return result;
        }

        /// <summary>
        /// Chỉ giữ các khoảng <paramref name="ranges"/> của đường vẽ (vị trí = số đoạn + tỷ lệ; tường kín: đầu sau có thể vượt số đoạn), bỏ các ô cửa <paramref name="without"/> — đoạn vẽ trùng
        /// tường khác đã bỏ (<see cref="WallDuplicates"/>). Đoạn dài nhất giữ mã tường.
        /// </summary>
        internal static WallSplitResult Keep(Wall wall, List<(double From, double To)> ranges, ICollection<string> without)
        {
            List<WallVertex> path = Path(wall);
            var result = new WallSplitResult();
            int keep = Enumerable.Range(0, ranges.Count).OrderByDescending(k => Length(path, wall.Closed, ranges[k].From, ranges[k].To)).First();
            Fill(result, wall, path, ranges, keep, without);
            result.KeepIndex = result.SelectedIndex = keep;
            return result;
        }

        /// <summary>Chiều dài đường vẽ từ vị trí <paramref name="from"/> tới <paramref name="to"/> (mm).</summary>
        internal static double LengthOf(Wall wall, double from, double to) => Length(Path(wall), wall.Closed, from, to);

        /// <summary>Điểm cắt trên đường vẽ ứng với chỗ bấm <paramref name="near"/> (điểm chiếu gần nhất) — dùng cho hình xem trước khi rê chuột.</summary>
        public static Vector2 CutPoint(Wall wall, Vector2 near)
        {
            List<WallVertex> path = Path(wall);
            return PointAt(path, wall.Closed, Locate(path, wall.Closed, near, out _));
        }

        /// <summary>Vị trí (đoạn + tỷ lệ) của điểm trên đường vẽ <paramref name="path"/> gần <paramref name="point"/> nhất; <paramref name="distance"/> = khoảng cách tới đường.</summary>
        public static double Locate(IReadOnlyList<WallVertex> path, bool closed, Vector2 point, out double distance)
        {
            distance = double.MaxValue;
            double best = 0;
            int count = SegmentCount(path, closed);
            for (int i = 0; i < count; i++)
            {
                WallVertex a = path[i], b = path[(i + 1) % path.Count];
                double f = Fraction(a, b, point);
                double d = PointOn(a, b, f).DistanceTo(point);
                if (d < distance - Tolerance.Length)
                {
                    distance = d;
                    best = i + f;
                }
            }

            return best;
        }

        /// <summary>Điểm tại vị trí <paramref name="u"/> (đoạn + tỷ lệ) trên đường vẽ.</summary>
        public static Vector2 PointAt(IReadOnlyList<WallVertex> path, bool closed, double u)
        {
            int count = SegmentCount(path, closed);
            if (count == 0)
            {
                return path.Count > 0 ? new Vector2(path[0].X, path[0].Y) : new Vector2(0, 0);
            }

            u = closed ? Mod(u, count) : Math.Max(0, Math.Min(count, u));
            int i = Math.Min(count - 1, (int)Math.Floor(u));
            return PointOn(path[i], path[(i + 1) % path.Count], u - i);
        }

        private static WallSplitResult Split(Wall wall, List<WallVertex> path, List<double> rawCuts, (double From, double To)? edge)
        {
            var result = new WallSplitResult();
            int count = SegmentCount(path, wall.Closed);
            if (count == 0)
            {
                result.Error = "Tường không có đường vẽ.";
                return result;
            }

            // Điểm cắt hợp lệ: tường hở bỏ điểm sát hai đầu; tường kín quy về [0, count); bỏ điểm trùng nhau.
            var cuts = new List<double>();
            foreach (double raw in rawCuts.Select(c => wall.Closed ? Mod(c, count) : c).OrderBy(c => c))
            {
                Vector2 p = PointAt(path, wall.Closed, raw);
                if (!wall.Closed && (p.DistanceTo(PointAt(path, false, 0)) < MinPieceLength || p.DistanceTo(PointAt(path, false, count)) < MinPieceLength))
                {
                    continue;
                }

                if (cuts.Any(c => PointAt(path, wall.Closed, c).DistanceTo(p) < MinPieceLength))
                {
                    continue;
                }

                cuts.Add(raw);
            }

            if (cuts.Count == 0)
            {
                result.Error = wall.Closed ? "Chưa có điểm cắt trên tường." : "Điểm cắt trùng đầu tường — bấm vào giữa thân tường.";
                return result;
            }

            var ranges = new List<(double From, double To)>();
            if (wall.Closed)
            {
                for (int k = 0; k < cuts.Count; k++)
                {
                    double from = cuts[k];
                    double to = k + 1 < cuts.Count ? cuts[k + 1] : cuts[0] + count;
                    ranges.Add((from, to));
                }
            }
            else
            {
                double from = 0;
                foreach (double cut in cuts)
                {
                    ranges.Add((from, cut));
                    from = cut;
                }

                ranges.Add((from, count));
            }

            // Đoạn được chọn: cạnh được bấm / đoạn giữa hai điểm (tường kín: đoạn ngắn hơn) / cắt một điểm: đoạn sau điểm cắt.
            List<double> lengths = ranges.Select(r => Length(path, wall.Closed, r.From, r.To)).ToList();
            int selected;
            if (edge.HasValue)
            {
                double from = wall.Closed ? Mod(edge.Value.From, count) : edge.Value.From;
                selected = Math.Max(0, ranges.FindIndex(r => Math.Abs(Mod(r.From - from, count)) < 1e-9 || Math.Abs(r.From - from) < 1e-9));
            }
            else if (wall.Closed)
            {
                selected = ranges.Count == 1 ? 0 : lengths.IndexOf(lengths.Min());
            }
            else
            {
                selected = ranges.Count == 3 ? 1 : ranges.Count - 1;
            }

            int keep = ranges.Count == 1 ? 0 : Enumerable.Range(0, ranges.Count).Where(k => k != selected).OrderByDescending(k => lengths[k]).First();

            Fill(result, wall, path, ranges, keep);
            result.KeepIndex = keep;
            result.SelectedIndex = selected;
            return result;
        }

        /// <summary>Dựng tường cho từng đoạn <paramref name="ranges"/> (đoạn <paramref name="keep"/> giữ mã tường), chia cửa về đoạn chứa tâm cửa; <paramref name="without"/> = ô cửa bỏ hẳn.</summary>
        private static void Fill(WallSplitResult result, Wall wall, List<WallVertex> path, List<(double From, double To)> ranges, int keep, ICollection<string>? without = null)
        {
            int count = SegmentCount(path, wall.Closed);

            // Cửa: tâm theo đường vẽ cũ → đoạn gần nhất (giữ vị trí thật).
            WallPathFrame oldFrame = WallGripRules.FrameOf(wall);
            var centers = WallStorage.Clone(wall).Openings.Where(o => without?.Contains(o.Id) != true).Select(o => (Opening: o, Point: WallGripRules.PointAtStation(oldFrame, o.Station))).ToList();

            for (int k = 0; k < ranges.Count; k++)
            {
                Wall piece = WallStorage.Clone(wall);
                piece.Path = SubPath(path, wall.Closed, ranges[k].From, ranges[k].To);
                piece.Closed = false;
                piece.Openings.Clear();
                piece.Joins = new WallJoins();
                piece.Host = null;

                // Bọc vữa đầu: chỉ đầu thật của tường cũ giữ cài đặt; đầu mới (chỗ cắt) mặc định bọc.
                bool first = !wall.Closed && ranges[k].From <= 0, last = !wall.Closed && ranges[k].To >= count;
                piece.NoStartCoat = first && wall.NoStartCoat;
                piece.NoEndCoat = last && wall.NoEndCoat;
                piece.CornerFills = wall.Closed ? null : wall.CornerFills?.Where(f => f.AtStart ? first : last).Select(f => f.Clone()).ToList();
                if (piece.CornerFills?.Count == 0)
                {
                    piece.CornerFills = null;
                }

                piece.Shared = null;
                piece.SetShared(true, first ? wall.SharedAt(true)?.Clone() : null);
                piece.SetShared(false, last ? wall.SharedAt(false)?.Clone() : null);
                if (k != keep)
                {
                    piece.Id = Guid.NewGuid().ToString("D");
                    piece.OpeningRefs.Clear();
                }

                result.Pieces.Add(piece);
            }

            List<WallPathFrame> frames = result.Pieces.Select(WallGripRules.FrameOf).ToList();
            foreach ((WallOpening opening, Vector2? center) in centers)
            {
                if (!center.HasValue)
                {
                    continue;
                }

                int target = 0;
                double bestDistance = double.MaxValue, bestStation = 0;
                for (int k = 0; k < frames.Count; k++)
                {
                    double station = frames[k].Project(center.Value, out _);
                    Vector2? on = WallGripRules.PointAtStation(frames[k], station);
                    double d = on.HasValue ? on.Value.DistanceTo(center.Value) : double.MaxValue;
                    if (d < bestDistance - Tolerance.Length)
                    {
                        bestDistance = d;
                        bestStation = station;
                        target = k;
                    }
                }

                WallOpening moved = opening;
                double half = moved.Width / 2;
                double total = frames[target].Total;
                if (bestStation - half < -Tolerance.Length || bestStation + half > total + Tolerance.Length)
                {
                    result.Notes.Add($"Cửa {moved.Name} nằm vắt qua chỗ cắt — đặt gọn trong đoạn có tâm cửa, kiểm tra lại.");
                    bestStation = total <= moved.Width ? total / 2 : Math.Max(half, Math.Min(total - half, bestStation));
                }

                moved.Station = bestStation;
                result.Pieces[target].Openings.Add(moved);
            }

            if (wall.Host != null)
            {
                result.Notes.Add("Tường đang gắn lưới — các đoạn tách ra bỏ gắn (không đi theo khi sửa lưới).");
            }
        }

        /// <summary>Đường vẽ từ vị trí <paramref name="from"/> tới <paramref name="to"/> (tường kín: <paramref name="to"/> có thể vượt số đoạn — vòng qua đỉnh đầu).</summary>
        internal static List<WallVertex> SubPath(IReadOnlyList<WallVertex> path, bool closed, double from, double to)
        {
            int n = path.Count;
            var result = new List<WallVertex>();
            int first = (int)Math.Floor(from + 1e-9);
            int last = (int)Math.Ceiling(to - 1e-9) - 1;
            for (int i = first; i <= last; i++)
            {
                WallVertex a = path[Mod(i, n)], b = path[Mod(i + 1, n)];
                double fs = Math.Max(0, from - i), fe = Math.Min(1, to - i);
                if (fe - fs <= 1e-9)
                {
                    continue;
                }

                Vector2 start = PointOn(a, b, fs);
                double bulge = Math.Abs(a.Bulge) > WallPath.StraightBulge ? Math.Tan(Math.Atan(a.Bulge) * (fe - fs)) : 0;
                result.Add(new WallVertex(start.X, start.Y, bulge));
            }

            int end = Math.Max(first, last);
            Vector2 tail = PointOn(path[Mod(end, n)], path[Mod(end + 1, n)], Math.Min(1, to - end));
            result.Add(new WallVertex(tail.X, tail.Y));
            return WallPath.Clean(result, false);
        }

        private static List<WallVertex> Path(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            return WallPath.Clean(wall.Path, wall.Closed);
        }

        private static int SegmentCount(IReadOnlyList<WallVertex> path, bool closed) =>
            path.Count < 2 ? 0 : closed ? path.Count : path.Count - 1;

        /// <summary>Điểm trên đoạn a → b tại tỷ lệ <paramref name="f"/> (cung: theo góc quét).</summary>
        private static Vector2 PointOn(WallVertex a, WallVertex b, double f)
        {
            var p = new Vector2(a.X, a.Y);
            var q = new Vector2(b.X, b.Y);
            if (!(WallPath.ArcOf(a, b) is WallArc arc))
            {
                return p + ((q - p) * f);
            }

            double start = (p - arc.Center).Angle;
            return arc.Center + (Angles.Direction(start + (arc.Sweep * f)) * arc.Radius);
        }

        /// <summary>Tỷ lệ (0..1) của điểm chiếu <paramref name="point"/> lên đoạn a → b.</summary>
        private static double Fraction(WallVertex a, WallVertex b, Vector2 point)
        {
            var p = new Vector2(a.X, a.Y);
            var q = new Vector2(b.X, b.Y);
            if (!(WallPath.ArcOf(a, b) is WallArc arc))
            {
                double length = p.DistanceTo(q);
                return length <= Tolerance.Length ? 0 : Math.Max(0, Math.Min(1, (point - p).Dot(q - p) / (length * length)));
            }

            double start = (p - arc.Center).Angle;
            double angle = (point - arc.Center).Angle;
            double delta = arc.Sweep > 0 ? Mod(angle - start, 2 * Math.PI) : -Mod(start - angle, 2 * Math.PI);
            double f = delta / arc.Sweep;
            if (f >= 0 && f <= 1)
            {
                return f;
            }

            // Ngoài cung: về đầu gần hơn.
            return point.DistanceTo(p) <= point.DistanceTo(q) ? 0 : 1;
        }

        private static double Length(IReadOnlyList<WallVertex> path, bool closed, double from, double to)
        {
            double total = 0;
            Vector2 last = PointAt(path, closed, from);
            int steps = Math.Max(4, (int)Math.Ceiling((to - from) * 16));
            for (int s = 1; s <= steps; s++)
            {
                Vector2 next = PointAt(path, closed, from + ((to - from) * s / steps));
                total += last.DistanceTo(next);
                last = next;
            }

            return total;
        }

        private static double Mod(double value, double m)
        {
            double r = value % m;
            return r < 0 ? r + m : r;
        }

        private static int Mod(int value, int m)
        {
            int r = value % m;
            return r < 0 ? r + m : r;
        }
    }
}
