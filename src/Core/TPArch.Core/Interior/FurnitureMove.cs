using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Kết quả hút khi dời: độ dời thật + đường gióng (chỉ khi thẳng mép / thẳng tim với đồ khác).</summary>
    public sealed class FurnitureMoveSnap
    {
        public FurnitureMoveSnap(Vector2 delta, IReadOnlyList<Segment2> guides)
        {
            Delta = delta;
            Guides = guides;
        }

        public Vector2 Delta { get; }

        public IReadOnlyList<Segment2> Guides { get; }
    }

    /// <summary>
    /// Dời tự do món đang chọn bằng tay nắm giữa (spec furniture-free-place "Dời tự do"): giữ hướng xoay, không tự quay lưng vào tường, không chặn chồng đồ; chỉ hút NHẸ khi mép sát tường / đồ bên
    /// cạnh hoặc thẳng mép / thẳng tim với đồ khác. Thuần — test <c>FurnitureMoveTests</c>.
    /// </summary>
    public static class FurnitureMove
    {
        /// <summary>Đồ xa hơn số này (mm) không dùng để gióng thẳng.</summary>
        public const double AlignRange = 4000;

        /// <param name="scene">KHÔNG chứa chính món đang dời.</param>
        /// <param name="corners">Bốn góc lúc chưa dời (thứ tự của <see cref="FurnitureDims"/>).</param>
        /// <param name="reach">Tầm hút (mm) — khoảng 6 điểm ảnh; ≤ 0 = không hút (giữ Ctrl).</param>
        /// <param name="along">Chỉ đi theo hướng này (giữ Shift); null = tự do.</param>
        public static FurnitureMoveSnap Snap(FurnitureScene scene, IReadOnlyList<Vector2> corners, Vector2 delta, double reach, double bottom = 0, double top = 0, Vector2? along = null)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            if (corners is null || corners.Count != 4)
            {
                throw new ArgumentException("Cần đủ bốn góc.", nameof(corners));
            }

            if (along is Vector2 rail && rail.Length > 1e-9)
            {
                delta = rail.Normalized() * delta.Dot(rail.Normalized());
            }

            var guides = new List<Segment2>();
            if (reach <= 0)
            {
                return new FurnitureMoveSnap(delta, guides);
            }

            Vector2 moved = delta;
            foreach (int side in new[] { 1, 2 }) // hai trục của món: ngang (cạnh 3 ↔ 1), sâu (cạnh 0 ↔ 2)
            {
                Vector2 edge = corners[side == 1 ? 1 : 3] - corners[0];
                if (edge.Length < 1)
                {
                    continue;
                }

                Vector2 axis = edge.Normalized();
                if (along is Vector2 only && Math.Abs(only.Normalized().Cross(axis)) > 0.01)
                {
                    continue; // giữ Shift: không hút lệch khỏi đường đang đi
                }

                List<Vector2> now = corners.Select(c => c + delta).ToList();
                (double Shift, Segment2? Guide)? best = null;
                void Offer(double shift, Segment2? guide)
                {
                    if (Math.Abs(shift) <= reach && (best is null || Math.Abs(shift) < Math.Abs(best.Value.Shift) - 0.01))
                    {
                        best = (shift, guide);
                    }
                }

                // Chạm tường / đồ: đo từ chỗ lùi lại một tầm hút, nên lấn qua mặt tường một chút vẫn kéo về được.
                foreach ((int at, double sign) in new[] { (side, 1.0), (side == 1 ? 3 : 0, -1.0) })
                {
                    Vector2 outward = axis * sign;
                    if (FurnitureDims.Clearance(scene, now.Select(c => c - (outward * reach)).ToList(), at, bottom, top, false) is double gap && gap <= 2 * reach)
                    {
                        Offer((gap - reach) * sign, null);
                    }
                }

                (double lo, double hi) = Range(now, axis);
                foreach (PlacedFurniture item in scene.Items)
                {
                    if (Math.Abs(item.Axis.Cross(axis)) > 0.01 && Math.Abs(item.Axis.Dot(axis)) > 0.01)
                    {
                        continue; // đồ xoay chéo so với món này
                    }

                    Vector2 across = axis.PerpendicularLeft(), center = Center(now);
                    if (Math.Abs((item.Center - center).Dot(across)) > AlignRange || Math.Abs((item.Center - center).Dot(axis)) > AlignRange)
                    {
                        continue;
                    }

                    (double a, double b) = Range(item.Corners, axis);
                    foreach ((double mine, double other) in new[] { ((lo + hi) / 2, (a + b) / 2), (lo, a), (hi, b), (lo, b), (hi, a) })
                    {
                        Vector2 from = item.Center + (axis * (other - item.Center.Dot(axis))), to = center + (axis * (other - center.Dot(axis)));
                        Offer(other - mine, new Segment2(from, to));
                    }
                }

                if (best.HasValue)
                {
                    moved += axis * best.Value.Shift;
                    if (best.Value.Guide is Segment2 line)
                    {
                        guides.Add(line);
                    }
                }
            }

            return new FurnitureMoveSnap(moved, guides);
        }

        private static Vector2 Center(IReadOnlyList<Vector2> c) => (c[0] + c[1] + c[2] + c[3]) / 4;

        private static (double Lo, double Hi) Range(IReadOnlyList<Vector2> points, Vector2 axis) => (points.Min(p => p.Dot(axis)), points.Max(p => p.Dot(axis)));
    }
}
