using System;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interop
{
    /// <summary>Tư thế của block reference trong vân tay (vị trí, góc, dấu tỷ lệ) → phép biến đổi phẳng giữa hai tư thế. Thuần.</summary>
    public static class BimPose
    {
        /// <summary>Phép biến đổi đưa tư thế <paramref name="before"/> sang <paramref name="after"/> (A_sau ∘ A_trước⁻¹, chỉ dấu tỷ lệ).</summary>
        public static Func<Vector2, Vector2> Map(BimFingerprint before, BimFingerprint after)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            double sxb = Sign(before.ScaleX);
            double syb = Sign(before.ScaleY);
            double sxa = Sign(after.ScaleX);
            double sya = Sign(after.ScaleY);
            return p =>
            {
                Vector2 local = Rotate(new Vector2(p.X - before.X, p.Y - before.Y), -before.Rotation);
                local = new Vector2(local.X * sxb, local.Y * syb); // 1 / ±1 = ±1
                Vector2 turned = Rotate(new Vector2(local.X * sxa, local.Y * sya), after.Rotation);
                return new Vector2(turned.X + after.X, turned.Y + after.Y);
            };
        }

        /// <summary>Hai tư thế cùng lật / không lật khác nhau (đổi chiều).</summary>
        public static bool MirrorChanged(BimFingerprint before, BimFingerprint after) =>
            Sign(before.ScaleX) * Sign(before.ScaleY) != Sign(after.ScaleX) * Sign(after.ScaleY);

        /// <summary>
        /// <paramref name="childBefore"/> → <paramref name="childAfter"/> có đúng là phép biến đổi <paramref name="map"/> (cùng dời / xoay / lật
        /// với đối tượng cha) không — vị trí trong <paramref name="tolerance"/> mm, hướng trục X của block trùng.
        /// </summary>
        public static bool FollowsMap(Func<Vector2, Vector2> map, bool mirrored, BimFingerprint childBefore, BimFingerprint childAfter, double tolerance)
        {
            if (map is null || childBefore is null || childAfter is null)
            {
                return false;
            }

            var origin = new Vector2(childBefore.X, childBefore.Y);
            if (map(origin).DistanceTo(new Vector2(childAfter.X, childAfter.Y)) > tolerance || MirrorChanged(childBefore, childAfter) != mirrored)
            {
                return false;
            }

            Vector2 axisBefore = Rotate(new Vector2(Sign(childBefore.ScaleX) * 1000, 0), childBefore.Rotation);
            Vector2 axisAfter = Rotate(new Vector2(Sign(childAfter.ScaleX) * 1000, 0), childAfter.Rotation);
            Vector2 mapped = map(origin + axisBefore) - map(origin);
            return mapped.DistanceTo(axisAfter) <= Math.Max(tolerance, 1);
        }

        /// <summary>
        /// Tư thế mới của một block reference (vị trí, góc, dấu tỷ lệ) sau phép biến đổi <paramref name="map"/>: trục X cục bộ theo ảnh của nó,
        /// lật (ảnh trục Y ngược chiều) → tỷ lệ Y âm. Trả về tỷ lệ X luôn +1.
        /// </summary>
        public static (Vector2 Position, double Rotation, double ScaleY) Apply(Func<Vector2, Vector2> map, Vector2 position, double rotation,
            double scaleX, double scaleY)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            Vector2 origin = map(position);
            Vector2 xAxis = map(position + Rotate(new Vector2(Sign(scaleX) * 1000, 0), rotation)) - origin;
            Vector2 yAxis = map(position + Rotate(new Vector2(0, Sign(scaleY) * 1000), rotation)) - origin;
            double angle = Math.Atan2(xAxis.Y, xAxis.X);
            if (angle < 0)
            {
                angle += 2 * Math.PI;
            }

            double cross = (xAxis.X * yAxis.Y) - (xAxis.Y * yAxis.X);
            return (origin, angle, cross < 0 ? -1 : 1);
        }

        public static Vector2 Rotate(Vector2 v, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return new Vector2((v.X * c) - (v.Y * s), (v.X * s) + (v.Y * c));
        }

        private static double Sign(double scale) => scale < 0 ? -1 : 1;
    }
}
