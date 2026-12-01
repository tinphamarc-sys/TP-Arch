using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Phạm vi chuẩn hóa xref (người dùng 02/12: "chỉ chuẩn hóa trong phạm vi người dùng quét qua, ngoài phạm vi sẽ bị xóa" — file đối tác hay có layer tường / cửa rác nằm đâu
    /// đó, lấy hết thì mặt bằng chuẩn hóa dễ lỗi; chọn nút riêng "Phạm vi"): khung chữ nhật hoặc đa giác; đối tượng có khung bao nằm TRỌN ngoài vùng → xóa, chạm / vắt qua ranh
    /// → giữ. Thuần — test <c>XrefScopeTests</c>.
    /// </summary>
    public static class XrefScope
    {
        /// <summary>Khung chữ nhật từ hai góc bất kỳ (ngược chiều kim đồng hồ). Hai góc trùng cột / hàng → rỗng.</summary>
        public static List<Vector2> Rectangle(Vector2 a, Vector2 b)
        {
            double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
            return x1 - x0 < Tolerance.Length || y1 - y0 < Tolerance.Length
                ? new List<Vector2>()
                : new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
        }

        /// <summary>Vùng dùng được: ≥ 3 đỉnh khác nhau và có diện tích.</summary>
        public static bool IsValid(IReadOnlyList<Vector2>? scope) =>
            scope != null && Polyline2.RemoveDuplicates(scope, true).Count >= 3 && Math.Abs(Polyline2.SignedArea(scope.ToList())) > Tolerance.Length;

        /// <summary>
        /// Khung bao (<paramref name="min"/>, <paramref name="max"/>) của một đối tượng nằm TRỌN ngoài <paramref name="scope"/>: không góc khung nào trong vùng, không đỉnh vùng nào
        /// trong khung, không cạnh vùng nào cắt khung. Vùng không dùng được → false (không xóa gì).
        /// </summary>
        public static bool Outside(Vector2 min, Vector2 max, IReadOnlyList<Vector2> scope)
        {
            if (!IsValid(scope))
            {
                return false;
            }

            double x0 = Math.Min(min.X, max.X), x1 = Math.Max(min.X, max.X), y0 = Math.Min(min.Y, max.Y), y1 = Math.Max(min.Y, max.Y);
            var corners = new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), new Vector2((x0 + x1) / 2, (y0 + y1) / 2) };
            if (corners.Any(c => PolygonClip.Contains(scope, c)))
            {
                return false;
            }

            if (scope.Any(p => p.X >= x0 - Tolerance.Length && p.X <= x1 + Tolerance.Length && p.Y >= y0 - Tolerance.Length && p.Y <= y1 + Tolerance.Length))
            {
                return false;
            }

            List<Vector2> points = scope.ToList();
            double pad = Math.Max(Tolerance.Length, 1e-6);
            for (int i = 0; i < points.Count; i++)
            {
                var edge = new Segment2(points[i], points[(i + 1) % points.Count]);
                if (!edge.IsDegenerate && PolygonClip.Segment(edge, x0 - pad, y0 - pad, x1 + pad, y1 + pad) != null)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
