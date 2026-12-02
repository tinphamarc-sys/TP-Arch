using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Tường thường DỪNG Ở MẶT tường tự do (<see cref="Wall.Outline"/> — không nối góc): bỏ phần thân nằm trong đường bao tường tự do cùng tầng, như dừng ở mặt cột. Chỉ sửa
    /// <see cref="WallShape.HatchRegions"/> để VẼ. Chạm cạnh (không chồng) → giữ nguyên. Thuần — test <c>WallRegionFreeTests</c>.
    /// </summary>
    public static class WallFreeCut
    {
        /// <summary>Chồng ít hơn mức này (mm²) coi là chỉ chạm.</summary>
        private const double MinOverlap = 200;

        /// <summary>Cắt thân <paramref name="shape"/> bởi các đường bao; true = có đổi.</summary>
        public static bool Apply(WallShape shape, IEnumerable<IReadOnlyList<Vector2>> outlines)
        {
            if (shape is null)
            {
                throw new ArgumentNullException(nameof(shape));
            }

            bool changed = false;
            for (int i = shape.HatchRegions.Count - 1; i >= 0; i--)
            {
                IReadOnlyList<IReadOnlyList<Vector2>> region = shape.HatchRegions[i];
                if (region.Count == 0 || region[0].Count < 3)
                {
                    continue;
                }

                double x0 = region[0].Min(p => p.X), x1 = region[0].Max(p => p.X), y0 = region[0].Min(p => p.Y), y1 = region[0].Max(p => p.Y);
                List<SourcedLoop> cutters = (outlines ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
                    .Where(o => o.Count >= 3 && o.Max(p => p.X) > x0 && o.Min(p => p.X) < x1 && o.Max(p => p.Y) > y0 && o.Min(p => p.Y) < y1)
                    .Select(o => PolygonBoolean.Oriented(new SourcedLoop(o), true)).ToList();
                if (cutters.Count == 0)
                {
                    continue;
                }

                List<SourcedLoop> body = region.Select((l, k) => PolygonBoolean.Oriented(new SourcedLoop(Polyline2.RemoveDuplicates(l, true)), k == 0)).ToList();
                if (!PolygonBoolean.TryDifference(body, cutters, out List<SourcedRegion> rest, 0.1)
                    || body.Sum(l => l.SignedArea) - rest.Sum(r => r.Area) < MinOverlap)
                {
                    continue;
                }

                shape.HatchRegions.RemoveAt(i);
                shape.HatchRegions.InsertRange(i, rest.Where(r => r.Area > MinOverlap)
                    .Select(r => (IReadOnlyList<IReadOnlyList<Vector2>>)new[] { (IReadOnlyList<Vector2>)r.Outer.Points }.Concat(r.Holes.Select(h => (IReadOnlyList<Vector2>)h.Points)).ToArray()));
                changed = true;
            }

            return changed;
        }
    }
}
