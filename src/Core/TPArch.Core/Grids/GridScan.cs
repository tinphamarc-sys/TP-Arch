using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Quét lưới theo layer, xuyên block / xref (người dùng 13/12: "quét lưới có thể quét nhận nét xuyên block, xref, trước khi quét sẽ pick để chọn layer trước, sau đó quét chọn
    /// thì chỉ lấy layer đã chọn làm trục" — spec free-drawing "Quét lưới theo layer"). Phần thuần: khớp layer, nét trong block có nằm trong vùng quét, bỏ vòng tròn bóng trục.
    /// </summary>
    public static class GridScan
    {
        /// <summary>Vòng tròn kín nhỏ hơn bán kính này (mm) là bóng tên trục của bản vẽ đối tác, không phải trục cung (bóng 1/100 ≈ 400–600; trục cung thật bán kính vài mét).</summary>
        public const double BubbleMaxRadius = 1500;

        /// <summary>Layer <paramref name="layer"/> nằm trong danh sách đã chọn (không phân biệt hoa thường). Danh sách trống = mọi layer.</summary>
        public static bool Accepts(IReadOnlyCollection<string>? layers, string? layer) =>
            layers is null || layers.Count == 0 || layers.Any(l => string.Equals(l, layer ?? string.Empty, StringComparison.OrdinalIgnoreCase));

        /// <summary>Vòng tròn kín (quét đủ một vòng) bán kính &lt; <see cref="BubbleMaxRadius"/> — bóng tên trục.</summary>
        public static bool IsBubble(Curve2 curve) =>
            curve != null && curve.IsArc && curve.Sweep >= (2 * Math.PI) - 1e-6 && curve.Radius < BubbleMaxRadius;

        /// <summary>
        /// Nét trong block / xref có thuộc vùng quét: một phần nét nằm trong một vùng (đa giác — khung chọn cửa sổ / cắt, toạ độ thật). Không có vùng (bấm chọn từng bản chèn) =
        /// cả bản chèn → luôn đúng.
        /// </summary>
        public static bool InRegions(Curve2 curve, IReadOnlyList<IReadOnlyList<Vector2>>? regions)
        {
            if (curve is null)
            {
                return false;
            }

            if (regions is null || regions.Count == 0)
            {
                return true;
            }

            IReadOnlyList<Vector2> points = curve.IsArc ? curve.Tessellate(Math.Max(1, curve.Radius * 0.01)) : new[] { curve.Start, curve.End };
            foreach (IReadOnlyList<Vector2> region in regions.Where(r => r != null && r.Count >= 3))
            {
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    if (PolygonClip.Contains(region, points[i]) || PolygonClip.SegmentInPolygon(new Segment2(points[i], points[i + 1]), region).Count > 0)
                    {
                        return true;
                    }
                }

                if (points.Count == 1 && PolygonClip.Contains(region, points[0]))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Khung chọn hai góc (toạ độ thật) → đa giác 4 đỉnh; nhiều hơn hai điểm (vùng đa giác) giữ nguyên.</summary>
        public static List<Vector2> Region(IReadOnlyList<Vector2> corners)
        {
            if (corners is null || corners.Count == 0)
            {
                return new List<Vector2>();
            }

            if (corners.Count != 2)
            {
                return corners.ToList();
            }

            Vector2 a = corners[0], b = corners[1];
            return new List<Vector2>
            {
                new Vector2(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)), new Vector2(Math.Max(a.X, b.X), Math.Min(a.Y, b.Y)),
                new Vector2(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)), new Vector2(Math.Min(a.X, b.X), Math.Max(a.Y, b.Y)),
            };
        }

        /// <summary>Tả danh sách layer cho dòng lệnh: "A-GRID, XREF|TRUC" / "mọi layer".</summary>
        public static string Describe(IReadOnlyCollection<string>? layers) =>
            layers is null || layers.Count == 0 ? "mọi layer" : string.Join(", ", layers);
    }
}
