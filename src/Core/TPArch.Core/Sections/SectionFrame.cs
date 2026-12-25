using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>
    /// Hệ trục riêng của một hình: gốc ở góc khung bao, X theo cạnh đầu (đỉnh 0 → 1), Y về phía thân hình. Dời, xoay, lật hình thì toạ độ trong hệ này KHÔNG đổi → thứ gắn theo hình (khung cửa, lanh tô,
    /// chỗ khoét tường) tính một lần là đúng ở mọi thế đứng, khỏi lưu góc xoay hay cờ lật.
    /// </summary>
    public sealed class SectionFrame
    {
        private SectionFrame(Vector2 origin, Vector2 x, Vector2 y, double width, double height)
        {
            Origin = origin;
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public Vector2 Origin { get; }

        public Vector2 X { get; }

        public Vector2 Y { get; }

        /// <summary>Bề ngang khung bao (theo <see cref="X"/>).</summary>
        public double Width { get; }

        /// <summary>Bề cao khung bao (theo <see cref="Y"/>).</summary>
        public double Height { get; }

        /// <summary>Hình suy biến (không diện tích, cạnh đầu dài 0) → null.</summary>
        public static SectionFrame? Of(IReadOnlyList<Vector2>? outline)
        {
            if (outline is null || outline.Count < 3 || outline[0].DistanceTo(outline[1]) <= SectionShapes.Tol)
            {
                return null;
            }

            return Along(outline, outline[1] - outline[0]);
        }

        /// <summary>Hệ trục có X theo <paramref name="way"/> thay vì theo cạnh đầu. Hình suy biến → null.</summary>
        public static SectionFrame? Along(IReadOnlyList<Vector2>? outline, Vector2 way)
        {
            if (outline is null || outline.Count < 3 || way.Length <= SectionShapes.Tol)
            {
                return null;
            }

            double area = Polyline2.SignedArea(outline);
            if (Math.Abs(area) < 1)
            {
                return null;
            }

            Vector2 x = way.Normalized(), left = x.PerpendicularLeft(), y = area > 0 ? left : -left;
            Vector2 at = outline[0];
            double x0 = outline.Min(p => (p - at).Dot(x)), x1 = outline.Max(p => (p - at).Dot(x)), y0 = outline.Min(p => (p - at).Dot(y)), y1 = outline.Max(p => (p - at).Dot(y));
            return new SectionFrame(at + (x * x0) + (y * y0), x, y, x1 - x0, y1 - y0);
        }

        /// <summary>Cạnh đầu đi từ trái sang phải trên bản vẽ: miệng hốc / phía cửa mở ở mặt trái tường (mặt cắt), cửa không bị lật (mặt đứng).</summary>
        public bool FacesRight => X.X >= 0;

        public Vector2 ToLocal(Vector2 point)
        {
            Vector2 d = point - Origin;
            return new Vector2(d.Dot(X), d.Dot(Y));
        }

        public Vector2 ToWorld(Vector2 point) => Origin + (X * point.X) + (Y * point.Y);

        public List<Vector2> ToLocal(IEnumerable<Vector2> points) => points.Select(ToLocal).ToList();

        public List<Vector2> ToWorld(IEnumerable<Vector2> points) => points.Select(ToWorld).ToList();

        /// <summary>Chữ nhật [x0, x1] × [y0, y1] trong hệ này, đỉnh theo thứ tự trái dưới, phải dưới, phải trên, trái trên.</summary>
        public List<Vector2> Rect(double x0, double x1, double y0, double y1) =>
            ToWorld(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) });

        /// <summary>Hai hệ cùng phương (xoay 180°, lật vẫn tính).</summary>
        public bool IsParallel(SectionFrame other) => other != null && Math.Abs(X.Dot(other.X)) > 0.9999;
    }
}
