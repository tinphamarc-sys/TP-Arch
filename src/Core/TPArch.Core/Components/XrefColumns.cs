using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Components
{
    /// <summary>Một cột dò được từ hình kín của đối tác: tâm, tiết diện (rộng theo trục cục bộ X, sâu theo Y), góc xoay (radian), dạng (chữ nhật / tròn).</summary>
    public sealed class TracedColumn
    {
        public TracedColumn(string shape, Vector2 center, double width, double depth, double rotation, IReadOnlyList<Vector2> outline)
        {
            Shape = shape;
            Center = center;
            Width = width;
            Depth = depth;
            Rotation = rotation;
            Outline = outline;
        }

        public string Shape { get; }

        public Vector2 Center { get; }

        public double Width { get; }

        public double Depth { get; }

        public double Rotation { get; }

        /// <summary>Đường bao (toạ độ thật, sau làm tròn) — để biết hatch cột đối tác nào nằm trong cột này.</summary>
        public IReadOnlyList<Vector2> Outline { get; }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "{0} {1:0.###}×{2:0.###} tại {3} góc {4:0.###}", Shape, Width, Depth, Center, Rotation);
    }

    /// <summary>
    /// Cột từ hình kín của mặt bằng đối tác (chuẩn hóa xref chặng X4, spec <c>docs/specs/project/xref-normalize.md</c>): hình chữ nhật (polyline kín 4 góc vuông) → cột chữ nhật
    /// b × h đúng góc xoay; hình tròn → cột tròn; hình khác → không nhận (tool giữ nét gốc, báo). Cạnh song song trục X / Y → mặt cột đúng lưới 1 mm của tường đã chuẩn hóa
    /// (<see cref="UnitGrid"/>, người dùng 02/12: không còn phần thập phân); tiết diện làm tròn như bề dày tường (<see cref="LineSnap.Round"/>). Thuần hình học.
    /// </summary>
    public static class XrefColumns
    {
        /// <summary>Cạnh cột nhỏ hơn bỏ (mm) — nét lạ / ký hiệu nhỏ.</summary>
        public const double MinSize = 100;

        /// <summary>Cạnh cột lớn hơn bỏ (mm) — khung bao, phòng.</summary>
        public const double MaxSize = 2000;

        /// <summary>Lệch góc vuông cho phép (cos góc).</summary>
        private const double Square = 0.01;

        /// <param name="grid">Gốc lưới 1 mm (X, Y) của tường đã chuẩn hóa; null = chỉ làm tròn tiết diện.</param>
        public static TracedColumn? FromOutline(IReadOnlyList<Vector2> points, (double X, double Y)? grid = null)
        {
            List<Vector2> loop = Corners(points);
            if (loop.Count != 4)
            {
                return null;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector2 a = (loop[(i + 1) % 4] - loop[i]).Normalized(), b = (loop[(i + 2) % 4] - loop[(i + 1) % 4]).Normalized();
                if (Math.Abs(a.Dot(b)) > Square)
                {
                    return null;
                }
            }

            // Cạnh gần hướng X nhất làm "rộng" (góc xoay trong [−45°, 45°)); lệch ≤ 0,06° coi như thẳng trục.
            int first = Enumerable.Range(0, 2).OrderBy(i => Math.Abs(Angle(loop[(i + 1) % 4] - loop[i]))).First();
            Vector2 u = (loop[first + 1] - loop[first]).Normalized();
            double rotation = Angle(u);
            if (Math.Abs(rotation) <= LineSnap.MaxSine)
            {
                rotation = 0;
            }

            Vector2 ux = new Vector2(Math.Cos(rotation), Math.Sin(rotation)), uy = ux.PerpendicularLeft();
            double x0 = loop.Min(p => p.Dot(ux)), x1 = loop.Max(p => p.Dot(ux)), y0 = loop.Min(p => p.Dot(uy)), y1 = loop.Max(p => p.Dot(uy));
            double width = Size(x1 - x0), depth = Size(y1 - y0);
            if (Math.Min(width, depth) < MinSize || Math.Max(width, depth) > MaxSize)
            {
                return null;
            }

            double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            if (rotation == 0 && grid is (double gx, double gy))
            {
                // Mặt trái / dưới đúng lưới; tâm = mặt + nửa tiết diện (tiết diện số nguyên → mặt kia cũng đúng lưới).
                cx = UnitGrid.Round(cx - (width / 2), gx) + (width / 2);
                cy = UnitGrid.Round(cy - (depth / 2), gy) + (depth / 2);
            }

            Vector2 center = (ux * cx) + (uy * cy);
            return new TracedColumn(ColumnShape.Rectangle, center, width, depth, rotation, Rect(center, ux, uy, width, depth));
        }

        /// <summary>Hình tròn đối tác → cột tròn đường kính làm tròn; tâm đúng lưới 1 mm khi có.</summary>
        public static TracedColumn? FromCircle(Vector2 center, double radius, (double X, double Y)? grid = null)
        {
            double diameter = Size(2 * radius);
            if (diameter < MinSize || diameter > MaxSize)
            {
                return null;
            }

            if (grid is (double gx, double gy))
            {
                center = new Vector2(UnitGrid.Round(center.X - (diameter / 2), gx) + (diameter / 2), UnitGrid.Round(center.Y - (diameter / 2), gy) + (diameter / 2));
            }

            List<Vector2> outline = Enumerable.Range(0, 24).Select(i => center + new Vector2(Math.Cos(i * Math.PI / 12), Math.Sin(i * Math.PI / 12)) * (diameter / 2)).ToList();
            return new TracedColumn(ColumnShape.Round, center, diameter, diameter, 0, outline);
        }

        /// <summary>
        /// Kiểu cột cho tiết diện dò được: kiểu có sẵn cùng dạng + cùng tiết diện (chữ nhật xoay 90° cũng nhận — <paramref name="quarterTurn"/> = true thì cột xoay thêm 90°);
        /// chưa có → kiểu mới mã theo tiết diện (C200x300, D300…) chép thông số hatch / bê tông từ kiểu đầu tiên cùng dạng (hoặc mặc định), <paramref name="created"/> = true.
        /// </summary>
        public static ColumnType TypeFor(List<ColumnType> types, TracedColumn column, out bool created, out bool quarterTurn)
        {
            if (types is null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            created = false;
            quarterTurn = false;
            foreach (ColumnType type in types.Where(t => t.Shape == column.Shape))
            {
                if (Math.Abs(type.Width - column.Width) <= Tolerance.Length && Math.Abs(type.Depth - column.Depth) <= Tolerance.Length)
                {
                    return type;
                }

                if (column.Shape == ColumnShape.Rectangle && Math.Abs(type.Width - column.Depth) <= Tolerance.Length && Math.Abs(type.Depth - column.Width) <= Tolerance.Length)
                {
                    quarterTurn = true;
                    return type;
                }
            }

            ColumnType template = types.FirstOrDefault(t => t.Shape == column.Shape) ?? ColumnRules.Defaults().First(t => t.Shape == column.Shape);
            var fresh = new ColumnType
            {
                Id = Guid.NewGuid().ToString("D"),
                Code = ColumnRules.NextCode(types, column.Shape, column.Width, column.Depth),
                Description = "Cột " + ColumnRules.SizeText(column.Shape, column.Width, column.Depth),
                Shape = column.Shape,
                Width = column.Width,
                Depth = column.Depth,
                Hatch = template.Hatch,
                HatchPattern = template.HatchPattern,
                Concrete = template.Concrete,
                MaterialId = template.MaterialId,
            };
            types.Add(fresh);
            created = true;
            return fresh;
        }

        /// <summary>Vòng hatch / hình của đối tác nằm trọn trong (hoặc trên biên, nới <paramref name="tolerance"/>) đường bao cột — hatch cột cũ, xóa cùng.</summary>
        public static bool Inside(IReadOnlyList<Vector2> loop, IReadOnlyList<Vector2> outline, double tolerance = 5)
        {
            if (loop is null || outline is null || loop.Count == 0 || outline.Count < 3)
            {
                return false;
            }

            List<Segment2> edges = Polyline2.Segments(outline, true);
            return loop.All(p => PolygonClip.Contains(outline, p) || edges.Any(e => e.DistanceTo(p) <= tolerance));
        }

        /// <summary>Bỏ đỉnh trùng + đỉnh thẳng hàng → các góc.</summary>
        private static List<Vector2> Corners(IReadOnlyList<Vector2> points)
        {
            List<Vector2> list = Polyline2.RemoveDuplicates(points ?? Array.Empty<Vector2>(), true);
            bool changed = true;
            while (changed && list.Count > 3)
            {
                changed = false;
                for (int i = 0; i < list.Count; i++)
                {
                    Vector2 a = list[(i - 1 + list.Count) % list.Count], b = list[i], c = list[(i + 1) % list.Count];
                    if (new Segment2(a, c).DistanceTo(b) <= 0.5)
                    {
                        list.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }

            return list;
        }

        /// <summary>Góc của hướng, quy về [−45°, 45°) — cột chữ nhật đối xứng 90°.</summary>
        private static double Angle(Vector2 v)
        {
            double angle = Math.Atan2(v.Y, v.X);
            while (angle >= Math.PI / 4)
            {
                angle -= Math.PI / 2;
            }

            while (angle < -Math.PI / 4)
            {
                angle += Math.PI / 2;
            }

            return angle;
        }

        /// <summary>Tiết diện: số tròn theo <see cref="LineSnap.Round"/> (bội 10 / bội 5, lệch ≤ 4 mm — 16/12); còn lại tròn 1 mm (không còn phần thập phân).</summary>
        private static double Size(double value)
        {
            double rounded = LineSnap.Round(value);
            return rounded != value ? rounded : Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static List<Vector2> Rect(Vector2 center, Vector2 ux, Vector2 uy, double width, double depth)
        {
            Vector2 hx = ux * (width / 2), hy = uy * (depth / 2);
            return new List<Vector2> { center - hx - hy, center + hx - hy, center + hx + hy, center - hx + hy };
        }
    }
}
