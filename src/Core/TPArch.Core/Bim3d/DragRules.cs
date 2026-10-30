using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Bim3d
{
    /// <summary>
    /// MỘT thay đổi từ cửa sổ 3D (chặng M4 / M5): sửa một thông số (<see cref="Key"/> = <see cref="BimEditKeys"/>, <see cref="Value"/> dạng chữ)
    /// hoặc dời (<see cref="MoveX"/>, <see cref="MoveY"/>, <see cref="MoveZ"/> — toạ độ THẬT của bản vẽ, mm). Lệnh <c>TPA_3D_EDIT</c> áp qua bộ sửa
    /// của module sở hữu đối tượng → một bước UNDO.
    /// </summary>
    public sealed class BimEdit
    {
        public long Handle { get; set; }

        public string Kind { get; set; } = string.Empty;

        public string Key { get; set; } = string.Empty;

        public string Value { get; set; } = string.Empty;

        public double MoveX { get; set; }

        public double MoveY { get; set; }

        public double MoveZ { get; set; }

        public bool IsMove => Math.Abs(MoveX) > 1e-6 || Math.Abs(MoveY) > 1e-6 || Math.Abs(MoveZ) > 1e-6;

        public bool TryNumber(out double value) =>
            double.TryParse((Value ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        public override string ToString() => IsMove
            ? string.Format(CultureInfo.InvariantCulture, "dời {0:0},{1:0},{2:0}", MoveX, MoveY, MoveZ)
            : Key + " = " + Value;
    }

    /// <summary>Kết quả hút khi kéo: điểm sau hút + chữ báo (vd. "nút 2-B", "trục A").</summary>
    public sealed class SnapResult
    {
        public SnapResult(Vector2 point, string label)
        {
            Point = point;
            Label = label ?? string.Empty;
        }

        public Vector2 Point { get; }

        public string Label { get; }

        public bool Snapped => Label.Length > 0;
    }

    /// <summary>Quy tắc kéo dời trong 3D (chặng M5): hút vào nút lưới → trục → làm tròn bước; cửa trượt dọc tường; kéo đứng hút cao trình tầng.</summary>
    public static class DragRules
    {
        /// <summary>Bước làm tròn khi không hút vào đâu (mm).</summary>
        public const double Step = 10;

        /// <summary>
        /// Điểm kéo <paramref name="point"/> (toạ độ lưới) → hút vào nút gần nhất trong <paramref name="tolerance"/>, không thì trục gần nhất, không thì
        /// làm tròn <see cref="Step"/>.
        /// </summary>
        public static SnapResult Snap(Vector2 point, IEnumerable<Vector2>? nodes, IEnumerable<Segment2>? axes, double tolerance)
        {
            Vector2? bestNode = null;
            double bestDistance = tolerance;
            foreach (Vector2 node in nodes ?? Enumerable.Empty<Vector2>())
            {
                double d = node.DistanceTo(point);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    bestNode = node;
                }
            }

            if (bestNode.HasValue)
            {
                return new SnapResult(bestNode.Value, "nút lưới");
            }

            Vector2? onAxis = null;
            bestDistance = tolerance;
            foreach (Segment2 axis in axes ?? Enumerable.Empty<Segment2>())
            {
                double d = axis.DistanceTo(point);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    onAxis = Closest(axis, point);
                }
            }

            if (onAxis.HasValue)
            {
                return new SnapResult(onAxis.Value, "trục");
            }

            return new SnapResult(new Vector2(Round(point.X), Round(point.Y)), string.Empty);
        }

        /// <summary>Dời dọc phương <paramref name="direction"/> (cửa trên tường): chiếu khoảng dời lên phương đó, làm tròn bước.</summary>
        public static Vector2 Slide(Vector2 delta, Vector2 direction)
        {
            Vector2 u = direction.Normalized();
            if (u.Length < 0.5)
            {
                return delta;
            }

            return u * Round(delta.Dot(u));
        }

        /// <summary>Cao độ kéo đứng → hút cao trình tầng gần trong <paramref name="tolerance"/>, không thì làm tròn bước.</summary>
        public static (double Value, string Label) SnapElevation(double z, IEnumerable<BimLevel>? levels, double tolerance)
        {
            BimLevel? best = null;
            double bestDistance = tolerance;
            foreach (BimLevel level in levels ?? Enumerable.Empty<BimLevel>())
            {
                double d = Math.Abs(level.Elevation - z);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = level;
                }
            }

            return best != null ? (best.Elevation, "cao trình " + best.Name) : (Round(z), string.Empty);
        }

        /// <summary>
        /// Lệnh sửa từ một lần kéo xong: kéo ngang → dời (đổi sang toạ độ thật bằng khung đặt); kéo đứng → thông số <see cref="BimElement.HeightKey"/>
        /// (giá trị = cao độ tay nắm − đáy, hoặc chính cao độ khi khóa là cao độ đỉnh). null = không đổi.
        /// </summary>
        public static BimEdit? FromDrag(BimElement element, Vector2 planDelta, double newHandleZ)
        {
            if (element is null)
            {
                return null;
            }

            if (planDelta.Length > 0.5)
            {
                if (!element.CanMove)
                {
                    return null;
                }

                Vector2 local = element.SlideDirection.HasValue ? Slide(planDelta, element.SlideDirection.Value) : planDelta;
                Vector2 world = element.Frame.ToWorldVector(local);
                return world.Length < 0.5 ? null : new BimEdit { Handle = element.Handle, Kind = element.Kind, MoveX = world.X, MoveY = world.Y };
            }

            if (element.HeightKey.Length == 0)
            {
                return null;
            }

            double value = element.HeightKey == BimEditKeys.TopElevation ? newHandleZ : newHandleZ - element.HeightBase;
            if (Math.Abs(value - element.HeightValue) < 0.5 || (element.HeightKey != BimEditKeys.TopElevation && element.HeightKey != BimEditKeys.FloorOffset && value < 50))
            {
                return null;
            }

            return new BimEdit
            {
                Handle = element.Handle,
                Kind = element.Kind,
                Key = element.HeightKey,
                Value = Math.Round(value).ToString("0", CultureInfo.InvariantCulture),
            };
        }

        /// <summary>Cao độ tay nắm đứng hiện tại của đối tượng.</summary>
        public static double HandleZ(BimElement element) =>
            element.HeightKey == BimEditKeys.TopElevation ? element.HeightValue : element.HeightBase + element.HeightValue;

        private static Vector2 Closest(Segment2 segment, Vector2 point)
        {
            Vector2 d = segment.End - segment.Start;
            double length2 = d.LengthSquared;
            if (length2 < 1e-12)
            {
                return segment.Start;
            }

            double t = Math.Max(0, Math.Min(1, (point - segment.Start).Dot(d) / length2));
            return segment.Start + (d * t);
        }

        private static double Round(double value) => Math.Round(value / Step) * Step;
    }
}
