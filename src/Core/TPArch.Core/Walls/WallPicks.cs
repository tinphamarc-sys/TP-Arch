using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Nhiều tường chung một nét biên, một hatch (ADR-0021): người dùng bấm hoặc quét lên nét đó là đang chỉ những tường nào. Spec: docs/specs/walls/wall-loose.md mục "Chọn tường".
    /// Thuần — test <c>WallPicksTests</c>. Nhớ cả chuỗi bấm / quét: <see cref="WallPickLog"/>.
    /// </summary>
    public static class WallPicks
    {
        /// <summary>Khoảng từ điểm tới THÂN tường (mm; âm = trong thân, càng gần tim càng âm). Dùng để so tường nào gần chỗ bấm hơn.</summary>
        public static double Distance(Wall wall, Vector2 point)
        {
            IReadOnlyList<Vector2> points = wall.Points;
            double offset = wall.IsFree ? 0 : wall.CenterOffset;
            double best = double.MaxValue;
            int count = wall.Closed && points.Count > 2 ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                var segment = new Segment2(points[i], points[(i + 1) % points.Count]);
                if (!segment.IsDegenerate)
                {
                    best = Math.Min(best, segment.Offset(offset).DistanceTo(point));
                }
            }

            return best - (wall.IsFree ? 0 : wall.Thickness / 2);
        }

        /// <summary>Tường gần điểm nhất; <paramref name="reach"/> = xa hơn chừng đó (mm) thì thôi.</summary>
        public static Wall? Nearest(IEnumerable<Wall> walls, Vector2 point, double reach = double.PositiveInfinity) => Nearest(walls, new[] { point }, reach);

        /// <summary>Tường gần khung quét nhất: khung chạm nét biên đã sửa tay mà dữ liệu tường nằm lệch một chút.</summary>
        public static Wall? NearestToWindow(IEnumerable<Wall> walls, IReadOnlyList<Vector2> window)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < window.Count; i++)
            {
                points.Add(window[i]);
                points.Add((window[i] + window[(i + 1) % window.Count]) * 0.5);
            }

            return Nearest(walls, points, double.PositiveInfinity);
        }

        /// <summary>
        /// Tường trong khung quét. <paramref name="crossing"/> (quét phải → trái): thân tường chạm khung; không: cả thân tường nằm gọn trong khung. Ô cửa không thuộc thân tường nào.
        /// Lớp trát không tính: quét trúng mỗi nét trát là đang chỉ nét trát.
        /// </summary>
        /// <param name="slack">AutoCAD bắt cả nét nằm ngoài khung chừng một điểm ảnh → nới khung bấy nhiêu (mm).</param>
        public static List<Wall> InWindow(IEnumerable<Wall> walls, IReadOnlyList<Vector2> window, bool crossing, double slack = 0)
        {
            IReadOnlyList<Vector2> area = Grow(window, slack);
            return area.Count < 3 ? new List<Wall>() : (walls ?? Enumerable.Empty<Wall>()).Where(w => Hit(w, area, crossing, null)).ToList();
        }

        /// <summary>
        /// Khung quét có trúng phần thân tường NẰM TRONG vùng này không. Một tường bị cửa chia đôi thì mỗi khúc thuộc một vùng: quét trúng khúc trái thì khúc phải không tính.
        /// </summary>
        public static bool InWindow(Wall wall, WallRegion region, IReadOnlyList<Vector2> window, bool crossing, double slack = 0)
        {
            IReadOnlyList<Vector2> area = Grow(window, slack);
            return region != null && area.Count >= 3 && Hit(wall, area, crossing, region);
        }

        /// <summary>Khung quét nhỏ nằm lọt hẳn trong thân tường, không chạm nét nào của nó: chỉ trúng hatch, cũng như bấm vào tường.</summary>
        public static bool Holds(Wall wall, IReadOnlyList<Vector2> window)
        {
            if (window is null || window.Count < 3 || !TryBody(wall, window, out List<IReadOnlyList<IReadOnlyList<Vector2>>> body))
            {
                return false;
            }

            return body.Any(piece => window.All(p => PolygonClip.Contains(piece[0], p) && !piece.Skip(1).Any(hole => PolygonClip.Contains(hole, p)))
                && !piece.Any(loop => Edges(loop).Any(edge => PolygonClip.SegmentInPolygon(edge, window).Count > 0)));
        }

        private static Wall? Nearest(IEnumerable<Wall> walls, IReadOnlyList<Vector2> points, double reach)
        {
            Wall? best = null;
            double near = double.MaxValue;
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                double distance = points.Min(p => Distance(wall, p));
                if (distance < near && distance <= reach)
                {
                    near = distance;
                    best = wall;
                }
            }

            return best;
        }

        /// <summary>Các mảnh thân tường (mỗi mảnh: vòng ngoài + lỗ); false = tường ở xa khung hoặc hỏng dữ liệu.</summary>
        private static bool TryBody(Wall wall, IReadOnlyList<Vector2> window, out List<IReadOnlyList<IReadOnlyList<Vector2>>> body)
        {
            body = new List<IReadOnlyList<IReadOnlyList<Vector2>>>();

            // Nhanh: tường ở xa khung thì khỏi dựng hình (quét một góc của cả khu nhà).
            if (!TryBox(wall, out Vector2 min, out Vector2 max)
                || max.X < window.Min(p => p.X) || min.X > window.Max(p => p.X) || max.Y < window.Min(p => p.Y) || min.Y > window.Max(p => p.Y))
            {
                return false;
            }

            WallShape shape;
            try
            {
                shape = WallGeometry.Compute(wall);
            }
            catch (ArgumentException)
            {
                return false; // tường hỏng dữ liệu
            }

            body = shape.HatchRegions.Count > 0 ? shape.HatchRegions : new List<IReadOnlyList<IReadOnlyList<Vector2>>> { shape.HatchLoops };
            return true;
        }

        private static bool Hit(Wall wall, IReadOnlyList<Vector2> window, bool crossing, WallRegion? region)
        {
            if (!TryBody(wall, window, out List<IReadOnlyList<IReadOnlyList<Vector2>>> body))
            {
                return false;
            }

            if (region != null)
            {
                body = body.Where(piece => Within(piece, region)).ToList();
            }

            return crossing
                ? body.Any(piece => Touches(piece, window))
                : body.Count > 0 && body.All(piece => Edges(piece[0]).All(edge => PolygonClip.SegmentInPolygon(edge, window).Sum(s => s.Length) >= edge.Length - Tolerance.Length));
        }

        private static bool Touches(IReadOnlyList<IReadOnlyList<Vector2>> piece, IReadOnlyList<Vector2> window) =>
            piece.Any(loop => Edges(loop).Any(edge => PolygonClip.SegmentInPolygon(edge, window).Count > 0))
            || (PolygonClip.Contains(piece[0], window[0]) && !piece.Skip(1).Any(hole => PolygonClip.Contains(hole, window[0]))); // khung nhỏ nằm lọt trong thân tường

        /// <summary>Mảnh thân tường nằm trong vùng gộp này (không phải ở nhà bên trong lỗ của vùng).</summary>
        private static bool Within(IReadOnlyList<IReadOnlyList<Vector2>> piece, WallRegion region)
        {
            // Một điểm chắc chắn nằm trong thân: ngay sát trong cạnh dài nhất của biên ngoài.
            Segment2 edge = Edges(piece[0]).OrderByDescending(e => e.Length).FirstOrDefault();
            if (edge.IsDegenerate)
            {
                return false;
            }

            Vector2 inward = edge.Direction.PerpendicularLeft() * (Polyline2.SignedArea(piece[0]) >= 0 ? 1 : -1);
            Vector2 inside = ((edge.Start + edge.End) * 0.5) + inward;
            return PolygonClip.Contains(region.Outer.Points, inside) && !region.Loops.Skip(1).Any(hole => PolygonClip.Contains(hole.Points, inside));
        }

        private static IReadOnlyList<Vector2> Grow(IReadOnlyList<Vector2>? window, double slack)
        {
            if (window is null || window.Count < 3 || !(slack > 0))
            {
                return window ?? Array.Empty<Vector2>();
            }

            var center = new Vector2(window.Average(p => p.X), window.Average(p => p.Y));
            return window.Select(p => p + new Vector2(p.X >= center.X ? slack : -slack, p.Y >= center.Y ? slack : -slack)).ToList();
        }

        /// <summary>Khung bao nới rộng (cả góc nhọn vươn xa) — chỉ để loại nhanh tường ở xa.</summary>
        private static bool TryBox(Wall wall, out Vector2 min, out Vector2 max)
        {
            IReadOnlyList<Vector2> points = wall.IsFree && wall.Outline != null ? wall.Outline.Select(v => new Vector2(v.X, v.Y)).ToList() : wall.Points;
            min = max = default;
            if (points.Count == 0)
            {
                return false;
            }

            double pad = (Math.Abs(wall.AxisOffset) + Math.Max(wall.Thickness, 0)) * WallGeometry.MiterLimitFactor;
            min = new Vector2(points.Min(p => p.X) - pad, points.Min(p => p.Y) - pad);
            max = new Vector2(points.Max(p => p.X) + pad, points.Max(p => p.Y) + pad);
            return true;
        }

        private static IEnumerable<Segment2> Edges(IReadOnlyList<Vector2> loop)
        {
            for (int i = 0; i < loop.Count; i++)
            {
                var edge = new Segment2(loop[i], loop[(i + 1) % loop.Count]);
                if (!edge.IsDegenerate)
                {
                    yield return edge;
                }
            }
        }
    }
}
