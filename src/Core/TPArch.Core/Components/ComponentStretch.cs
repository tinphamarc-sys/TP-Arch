using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Components
{
    /// <summary>STRETCH và tay nắm của cột, dầm, sàn (AGENTS mục 37): điểm nào bị bắt thì đi theo, điểm còn lại đứng yên — như kéo một polyline.</summary>
    public static class ComponentStretch
    {
        /// <summary>Cạnh cột hẹp nhất còn nhận (mm); kéo hẹp hơn hoặc lộn ngược → không nhận.</summary>
        public const double MinSection = 10;

        /// <summary>
        /// Kéo một hoặc hai đầu dầm → đầu mới, góc phải xoay thêm, hệ số giãn dọc trục (bản chèn chỉ cần đổi ba thứ này). Hai đầu trùng nhau → null (dầm giữ nguyên).
        /// </summary>
        public static (Vector2 Start, double Turn, double Factor)? Beam(Vector2 start, Vector2 end, bool moveStart, bool moveEnd, Vector2 offset)
        {
            Vector2 newStart = moveStart ? start + offset : start, newEnd = moveEnd ? end + offset : end;
            double before = start.DistanceTo(end), after = newStart.DistanceTo(newEnd);
            return before < 1 || after < 1
                ? ((Vector2 Start, double Turn, double Factor)?)null
                : (newStart, Math.IEEERemainder((newEnd - newStart).Angle - (end - start).Angle, 2 * Math.PI), after / before);
        }

        /// <summary>Biên sàn sau khi các đỉnh <paramref name="moved"/> dời <paramref name="offset"/>; cạnh cong giữ độ cong (bulge) như polyline của AutoCAD.</summary>
        public static List<BulgePoint> Slab(IReadOnlyList<BulgePoint> outline, ICollection<int> moved, Vector2 offset) =>
            outline.Select((p, i) => moved.Contains(i) ? new BulgePoint(p.Point + offset, p.Bulge) : p).ToList();

        /// <summary>
        /// Tiết diện chữ nhật có các góc này bị kéo thì cạnh nào đi theo. Góc đánh số ngược chiều kim từ góc dưới trái, cạnh i nối góc i với góc i + 1 (0 dưới, 1 phải, 2 trên, 3 trái): một góc → hai cạnh kề nó,
        /// nhiều góc → cạnh có cả hai đầu bị kéo.
        /// </summary>
        public static List<int> SectionEdges(ICollection<int> corners) =>
            Enumerable.Range(0, 4).Where(i => corners.Count == 1 ? corners.Contains(i) || corners.Contains((i + 1) % 4) : corners.Contains(i) && corners.Contains((i + 1) % 4)).ToList();

        /// <summary>Tiết diện chữ nhật sau khi các cạnh <paramref name="edges"/> dời: mỗi cạnh chỉ đi theo phương vuông góc với nó. Hẹp dưới <see cref="MinSection"/> → null (cột giữ nguyên).</summary>
        /// <param name="step">Lớn hơn 0 → cỡ vừa đổi tròn tới bội số này (kéo tay tự do), cạnh đối diện vẫn đứng yên.</param>
        public static (Vector2 Min, Vector2 Max)? Section(Vector2 min, Vector2 max, ICollection<int> edges, Vector2 offset, double step = 0)
        {
            (double left, double right) = Side(min.X, max.X, edges.Contains(3), edges.Contains(1), offset.X, step);
            (double bottom, double top) = Side(min.Y, max.Y, edges.Contains(0), edges.Contains(2), offset.Y, step);
            return right - left < MinSection || top - bottom < MinSection ? ((Vector2 Min, Vector2 Max)?)null : (new Vector2(left, bottom), new Vector2(right, top));
        }

        private static (double Low, double High) Side(double low, double high, bool moveLow, bool moveHigh, double offset, double step)
        {
            double newLow = low + (moveLow ? offset : 0), newHigh = high + (moveHigh ? offset : 0);
            if (moveLow == moveHigh || step <= 0)
            {
                return (newLow, newHigh);
            }

            double size = Math.Round((newHigh - newLow) / step, MidpointRounding.AwayFromZero) * step;
            return moveLow ? (newHigh - size, newHigh) : (newLow, newLow + size);
        }

        /// <summary>Tiết diện tròn khi kéo một điểm trên vòng tròn: tâm đứng yên, vòng tròn đi qua điểm mới (như tay nắm hình tròn của AutoCAD). Cạnh đánh số như <see cref="SectionEdges"/>.</summary>
        /// <param name="step">Lớn hơn 0 → đường kính tròn tới bội số này (kéo tay tự do).</param>
        public static (Vector2 Min, Vector2 Max)? Round(Vector2 min, Vector2 max, int edge, Vector2 offset, double step = 0)
        {
            Vector2 center = (min + max) * 0.5;
            Vector2 at = (edge == 1 || edge == 3 ? new Vector2(edge == 1 ? max.X : min.X, center.Y) : new Vector2(center.X, edge == 2 ? max.Y : min.Y)) + offset;
            double radius = step > 0 ? Math.Round(2 * at.DistanceTo(center) / step, MidpointRounding.AwayFromZero) * step / 2 : at.DistanceTo(center);
            return radius * 2 < MinSection ? ((Vector2 Min, Vector2 Max)?)null : (center - new Vector2(radius, radius), center + new Vector2(radius, radius));
        }
    }
}
