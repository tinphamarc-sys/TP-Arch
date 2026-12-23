using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Số đo ảo quanh món đang chọn (spec interior/furniture-free-place.md "Số đo ảo của món đang chọn"): từ 4 cạnh khung bao tới tường / đồ gần nhất mỗi phía. Gõ số → chỉ dời món đó.
    /// Thuần — test <c>FurnitureDimsTests</c>.
    /// </summary>
    public static class FurnitureDims
    {
        /// <summary>Xa hơn số này (mm) không hiện.</summary>
        public const double MaxDistance = 8000;

        /// <summary>Cách ≤ số này (mm) = đang chạm → không hiện số.</summary>
        public const double Touching = 1;

        /// <summary>
        /// Số đo theo thứ tự Tab: trái → phải → trên → dưới, kèm hướng của từng số (để dời: khoảng mới v → dời <c>hướng × (cũ − v)</c>). <paramref name="scene"/> KHÔNG chứa chính món này.
        /// </summary>
        public static List<(TempDim Dim, Vector2 Direction)> Around(FurnitureScene scene, IReadOnlyList<Vector2> corners, double bottom = 0, double top = 0, bool remember = true)
        {
            var result = new List<(TempDim Dim, Vector2 Direction)>();
            if (scene is null || corners is null || corners.Count != 4)
            {
                return result;
            }

            foreach (int side in Enumerable.Range(0, 4).OrderBy(i => Rank(Outward(corners, i))))
            {
                double? distance = Clearance(scene, corners, side, bottom, top, remember);
                if (distance is double d && d > Touching && d <= MaxDistance)
                {
                    Vector2 from = (corners[side] + corners[(side + 1) % 4]) / 2, direction = Outward(corners, side);
                    result.Add((new TempDim(TempDimKind.WallSide, from, from + (direction * d), Math.Round(d, 1), string.Empty, side), direction));
                }
            }

            return result;
        }

        /// <summary>Khoảng từ cạnh thứ <paramref name="side"/> (0 lưng · 1 · 2 trước · 3) ra tới vật gần nhất; không có / món đang đè lên vật đó → null.</summary>
        /// <param name="bottom">Đáy món; <paramref name="top"/> ≤ đáy = chưa biết cao → tính mọi đồ. Đồ khác độ cao bỏ qua (gương trên lavabo).</param>
        /// <param name="remember">Nhớ các vạch tường nét CAD đã tìm (false khi hỏi theo con trỏ — khỏi phình bộ nhớ).</param>
        public static double? Clearance(FurnitureScene scene, IReadOnlyList<Vector2> corners, int side, double bottom = 0, double top = 0, bool remember = true)
        {
            if (scene is null)
            {
                throw new ArgumentNullException(nameof(scene));
            }

            Vector2 a = corners[side], b = corners[(side + 1) % 4], direction = Outward(corners, side);
            double length = a.DistanceTo(b);
            if (length < 3 || direction == Vector2.Zero)
            {
                return null;
            }

            Vector2 across = (b - a) / length;
            double best = double.MaxValue;
            void Take((double Lo, double Hi)? range)
            {
                if (range is (double lo, double _) && lo >= -Touching)
                {
                    best = Math.Min(best, Math.Max(0, lo));
                }
            }

            foreach (FurnitureFace face in scene.Faces)
            {
                Take(FurniturePlacement.StripRange(new[] { face.Line.Start, face.Line.End }, false, a, direction, across, 1, length - 1));
            }

            foreach (PlacedFurniture item in scene.Items.Where(i => i.Blocks(bottom, top)))
            {
                Take(FurniturePlacement.StripRange(item.Corners, true, a, direction, across, 1, length - 1));
            }

            string? key = remember ? "dim" + Math.Round(a.X) + ":" + Math.Round(a.Y) : null;
            foreach ((double Lo, double Hi) wall in scene.RawObstacles(key, a, direction, across, length - 1))
            {
                Take(wall);
            }

            return best == double.MaxValue ? (double?)null : best;
        }

        /// <summary>
        /// Đổi cỡ món đã đặt: cạnh đang CHẠM tường / đồ thì giữ chạm, món nở ra phía kia; không chạm bên nào → nở đều hai bên, lưng đứng yên. Trả về độ dời điểm chèn theo toạ độ khối.
        /// </summary>
        public static Vector2 ResizeShift(FurnitureBox before, FurnitureBox after, bool touchX0, bool touchX1, bool touchBack, bool touchFront)
        {
            double dx = touchX0 && !touchX1 ? before.X0 - after.X0 : touchX1 && !touchX0 ? before.X1 - after.X1 : before.Center.X - after.Center.X;
            double dy = touchFront && !touchBack ? before.Y1 - after.Y1 : before.Base - after.Base;
            return new Vector2(dx, dy);
        }

        private static Vector2 Outward(IReadOnlyList<Vector2> corners, int side)
        {
            Vector2 a = corners[side], b = corners[(side + 1) % 4], edge = b - a;
            if (edge.Length < 1)
            {
                return Vector2.Zero;
            }

            Vector2 center = (corners[0] + corners[1] + corners[2] + corners[3]) / 4, normal = edge.Normalized().PerpendicularLeft();
            return normal.Dot(((a + b) / 2) - center) >= 0 ? normal : -normal;
        }

        /// <summary>Thứ tự nhìn thấy: trái, phải, trên, dưới (món xoay chéo: theo trục gần hơn).</summary>
        private static int Rank(Vector2 d) => Math.Abs(d.X) >= Math.Abs(d.Y) ? (d.X < 0 ? 0 : 1) : (d.Y > 0 ? 2 : 3);
    }
}
