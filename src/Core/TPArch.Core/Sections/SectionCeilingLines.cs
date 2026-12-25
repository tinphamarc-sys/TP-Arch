using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Sections
{
    /// <summary>Nét người dùng (đối tác) đã vẽ sẵn thành trần của tool — từ khóa N "Từ nét". Test <c>SectionCeilingLinesTests</c>.</summary>
    public static partial class SectionCeilings
    {
        /// <summary>
        /// Vòng kín đúng hình một tấm trần, bắt đầu ở đỉnh nào, đi chiều nào cũng được → xếp lại đỉnh theo quy ước của tool để đọc được số đo. Hình không đổi. Không phải hình tấm trần → null.
        /// </summary>
        public static List<Vector2>? Arrange(IReadOnlyList<Vector2> ring)
        {
            if (ring is null)
            {
                throw new ArgumentNullException(nameof(ring));
            }

            List<Vector2>? best = null;
            double upright = 0;
            foreach (List<Vector2> way in new[] { ring.ToList(), ring.Reverse().ToList() })
            {
                for (int i = 0; i < way.Count; i++)
                {
                    List<Vector2> turned = way.Skip(i).Concat(way.Take(i)).ToList();
                    if (SectionFrame.Of(turned) is SectionFrame frame && frame.Y.Y > 0 && frame.X.X + frame.Y.Y > upright + 1e-6 && Read(turned) != null)
                    {
                        (best, upright) = (turned, frame.X.X + frame.Y.Y); // hình chữ nhật đọc được bốn kiểu: lấy kiểu mặt dưới đi từ trái sang phải
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Nét hở (LINE, PLINE) vẽ MẶT DƯỚI trần: đoạn ngang là mặt trần, đoạn đứng là chỗ đổi cao → tấm trần dày <paramref name="thickness"/> nằm trên nét đó. Có đoạn xiên hoặc chạy lùi → null.
        /// </summary>
        public static List<Vector2>? FromPath(IReadOnlyList<Vector2> path, double thickness)
        {
            List<Vector2> points = SectionShapes.Clean(path ?? throw new ArgumentNullException(nameof(path)));
            if (points.Count < 2 || !(thickness > 0))
            {
                return null;
            }

            if (points[0].X > points[points.Count - 1].X)
            {
                points.Reverse();
            }

            var spans = new List<SectionCeilingSpan>();
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 way = points[i] - points[i - 1];
                if (way.X > Tol && Math.Abs(way.Y) <= Math.Max(Tol, way.X * 1e-3)) // vẽ tay lệch chút xíu vẫn là ngang
                {
                    spans.Add(new SectionCeilingSpan(way.X, points[i - 1].Y));
                }
                else if (Math.Abs(way.X) > Tol)
                {
                    return null;
                }
            }

            if (spans.Count == 0)
            {
                return null;
            }

            var origin = new Vector2(points[0].X, Settle(spans));
            return Outline(new SectionCeiling { Spans = spans }, thickness).Select(p => p + origin).ToList();
        }
    }
}
