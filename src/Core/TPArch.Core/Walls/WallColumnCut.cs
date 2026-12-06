using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Tường DỪNG Ở MẶT CỘT (người dùng chốt 07/11 sau ảnh cột chồng lên tường — như Revit): mép, trát, nắp, má cửa và hatch của tường bỏ phần nằm trong
    /// tiết diện cột (đa giác lồi, toạ độ bản vẽ); nét cột đã vẽ biên nên nét tường trùng mặt cột cũng bỏ (nới <see cref="EdgeTolerance"/>). Nét tim giữ nguyên.
    /// Chỉ sửa <see cref="WallShape"/> để VẼ — dữ liệu tường, khối lượng không đổi. Thuần — test <c>WallColumnCutTests</c>.
    /// </summary>
    public static class WallColumnCut
    {
        /// <summary>Nét tường cách biên cột trong khoảng này (mm) coi là nằm trên mặt cột → bỏ.</summary>
        public const double EdgeTolerance = 0.5;

        /// <summary>Mẩu nét ngắn hơn (mm) sau khi cắt thì bỏ.</summary>
        public const double MinPiece = 1;

        /// <summary>
        /// Cột (tầng <paramref name="columnLevelId"/>) có cắt tường tầng <paramref name="wallLevelId"/> không: cùng tầng, một bên chưa gắn tầng, hoặc đúng MỘT bên còn mã tầng tạm
        /// "legacy-level-…" (<see cref="Project.ProjectRules.LegacyLevelId"/>) — tường vẽ khi bản vẽ chưa có khung tầng, sau đó dự án nhận khung tầng thật (bộ dữ liệu chung) và cột vẽ
        /// sau mang mã mới: cùng một sàn hai mã (xref KIMTON_T3_MB 04/12: 53 tường "legacy-level-1", 20 cột mã thật → tường đè cột, hatch chạy xuyên cột).
        /// </summary>
        public static bool SameLevel(string? wallLevelId, string? columnLevelId) =>
            string.IsNullOrEmpty(wallLevelId) || string.IsNullOrEmpty(columnLevelId) || string.Equals(wallLevelId, columnLevelId, StringComparison.Ordinal)
            || IsLegacy(wallLevelId) != IsLegacy(columnLevelId);

        private static bool IsLegacy(string? levelId) =>
            levelId != null && levelId.StartsWith(Project.ProjectRules.LegacyLevelId, StringComparison.Ordinal);

        /// <summary>
        /// Bỏ phần tường nằm trong các cột <paramref name="columns"/> (đa giác lồi). Cột không chạm khung bao tường bị bỏ qua. Trả về số cột đã cắt (0 = không đổi gì).
        /// </summary>
        public static int Apply(WallShape shape, IEnumerable<IReadOnlyList<Vector2>>? columns)
        {
            if (shape is null)
            {
                throw new ArgumentNullException(nameof(shape));
            }

            Box bounds = Box.Of(shape.LeftEdge.Concat(shape.RightEdge).Concat(shape.LeftFinish ?? Array.Empty<Vector2>())
                .Concat(shape.RightFinish ?? Array.Empty<Vector2>()));
            List<IReadOnlyList<Vector2>> cutters = (columns ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
                .Where(c => c != null && c.Count >= 3 && bounds.Overlaps(Box.Of(c), EdgeTolerance))
                .ToList();
            if (cutters.Count == 0)
            {
                return 0;
            }

            CutPieces(shape.LeftEdgePieces, cutters);
            CutPieces(shape.RightEdgePieces, cutters);
            CutPieces(shape.LeftFinishPieces, cutters);
            CutPieces(shape.RightFinishPieces, cutters);
            CutSegments(shape.EndCaps, cutters);
            CutSegments(shape.Jambs, cutters);

            var caps = shape.FinishCaps.SelectMany(c => ConvexClip.Outside(c.Segment, cutters, EdgeTolerance, MinPiece).Select(s => (s, c.Left))).ToList();
            shape.FinishCaps.Clear();
            shape.FinishCaps.AddRange(caps);

            List<IReadOnlyList<IReadOnlyList<Vector2>>> regions = shape.HatchRegions.Count > 0
                ? shape.HatchRegions.ToList()
                : new List<IReadOnlyList<IReadOnlyList<Vector2>>> { shape.HatchLoops };
            foreach (IReadOnlyList<Vector2> column in cutters)
            {
                regions = regions.SelectMany(r => ConvexClip.Subtract(r, column)).ToList();
            }

            shape.HatchRegions.Clear();
            shape.HatchRegions.AddRange(regions);
            return cutters.Count;
        }

        private static void CutSegments(List<Segment2> segments, List<IReadOnlyList<Vector2>> cutters)
        {
            List<Segment2> kept = segments.SelectMany(s => ConvexClip.Outside(s, cutters, EdgeTolerance, MinPiece)).ToList();
            segments.Clear();
            segments.AddRange(kept);
        }

        private static void CutPieces(List<WallPiece> pieces, List<IReadOnlyList<Vector2>> cutters)
        {
            var result = new List<WallPiece>();
            foreach (WallPiece piece in pieces)
            {
                List<Segment2> segments = Polyline2.Segments(piece.Points, piece.Closed);
                var kept = new List<Segment2>();
                bool changed = false;
                foreach (Segment2 segment in segments)
                {
                    List<Segment2> parts = ConvexClip.Outside(segment, cutters, EdgeTolerance, MinPiece);
                    changed |= parts.Count != 1 || !parts[0].Start.IsEqualTo(segment.Start) || !parts[0].End.IsEqualTo(segment.End);
                    kept.AddRange(parts);
                }

                if (!changed)
                {
                    result.Add(piece);
                    continue;
                }

                List<List<Vector2>> chains = Polyline2.Chains(kept);
                if (piece.Closed && chains.Count > 1 && chains[chains.Count - 1][chains[chains.Count - 1].Count - 1].IsEqualTo(chains[0][0]))
                {
                    // Vòng kín bị cắt: khúc cuối nối vào khúc đầu.
                    List<Vector2> last = chains[chains.Count - 1];
                    chains.RemoveAt(chains.Count - 1);
                    last.AddRange(chains[0].Skip(1));
                    chains[0] = last;
                }

                result.AddRange(chains.Where(c => c.Count >= 2).Select(c => new WallPiece(c, false)));
            }

            pieces.Clear();
            pieces.AddRange(result);
        }

        private readonly struct Box
        {
            private Box(double x0, double y0, double x1, double y1)
            {
                X0 = x0;
                Y0 = y0;
                X1 = x1;
                Y1 = y1;
            }

            private double X0 { get; }

            private double Y0 { get; }

            private double X1 { get; }

            private double Y1 { get; }

            public static Box Of(IEnumerable<Vector2> points)
            {
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                foreach (Vector2 p in points)
                {
                    x0 = Math.Min(x0, p.X);
                    y0 = Math.Min(y0, p.Y);
                    x1 = Math.Max(x1, p.X);
                    y1 = Math.Max(y1, p.Y);
                }

                return new Box(x0, y0, x1, y1);
            }

            public bool Overlaps(Box other, double margin) =>
                X0 <= other.X1 + margin && other.X0 <= X1 + margin && Y0 <= other.Y1 + margin && other.Y0 <= Y1 + margin;
        }
    }
}
