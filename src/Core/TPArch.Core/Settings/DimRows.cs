using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Một dim thẳng đã chọn, đo trên trục vuông góc với đường dim: <see cref="Offset"/> = toạ độ đường dim, <see cref="Origin"/> = toạ độ gốc gióng (điểm đo gần đường dim nhất).
    /// <see cref="Angle"/> = hướng đường dim (radian). Người gọi đo toạ độ trên CÙNG một pháp tuyến cho mọi dim cùng hướng (hướng lấy theo modulo 180°).
    /// </summary>
    public sealed class DimRowItem
    {
        public DimRowItem(int index, double angle, double offset, double origin)
        {
            Index = index;
            Angle = angle;
            Offset = offset;
            Origin = origin;
        }

        public int Index { get; }

        public double Angle { get; }

        public double Offset { get; }

        public double Origin { get; }
    }

    /// <summary>
    /// "Khoảng lớp" khi Áp dim chọn (người dùng chốt 19/12, spec settings/dim-style.md): các dim đã chọn cùng hướng + cùng phía hình gom thành hàng (cùng toạ độ đường dim);
    /// hàng gần hình nhất đứng yên, các hàng sau dời ra để cách nhau đúng <c>spacing</c> (mm bản vẽ). Trả độ dời theo trục vuông góc cho từng dim.
    /// </summary>
    public static class DimRows
    {
        public static Dictionary<int, double> Respace(IReadOnlyList<DimRowItem> items, double spacing)
        {
            var moves = new Dictionary<int, double>();
            if (items is null || items.Count == 0 || !(spacing > 0))
            {
                return moves;
            }

            double tolerance = Math.Max(spacing * 0.25, 1e-6);
            foreach (IGrouping<string, DimRowItem> group in items.GroupBy(i => Key(i)))
            {
                double side = group.First().Offset >= group.First().Origin ? 1 : -1;

                // Gom hàng: đường dim cách nhau dưới 1/4 khoảng lớp = cùng hàng; xếp từ gần hình ra xa.
                var rows = new List<List<DimRowItem>>();
                foreach (DimRowItem item in group.OrderBy(i => side * i.Offset))
                {
                    List<DimRowItem>? last = rows.Count > 0 ? rows[rows.Count - 1] : null;
                    if (last != null && Math.Abs(item.Offset - last[0].Offset) <= tolerance)
                    {
                        last.Add(item);
                    }
                    else
                    {
                        rows.Add(new List<DimRowItem> { item });
                    }
                }

                double first = rows[0][0].Offset;
                for (int r = 0; r < rows.Count; r++)
                {
                    double target = first + (side * r * spacing);
                    foreach (DimRowItem item in rows[r])
                    {
                        double delta = target - item.Offset;
                        if (Math.Abs(delta) > 1e-9)
                        {
                            moves[item.Index] = delta;
                        }
                    }
                }
            }

            return moves;
        }

        /// <summary>Nhóm theo hướng (0..180°, làm tròn 0,1°) và phía đường dim so với gốc gióng.</summary>
        private static string Key(DimRowItem item)
        {
            double degrees = item.Angle * 180 / Math.PI % 180;
            if (degrees < 0)
            {
                degrees += 180;
            }

            if (degrees > 179.95)
            {
                degrees = 0;
            }

            string side = item.Offset >= item.Origin ? "+" : "-";
            return Math.Round(degrees, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + side;
        }
    }
}
