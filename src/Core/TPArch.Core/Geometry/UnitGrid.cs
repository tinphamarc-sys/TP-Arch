using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Lưới 1 mm cho nét chuẩn hóa từ đối tác (người dùng 02/12: "tool tự động điều chỉnh nét làm tròn về hàng đơn vị, không còn phần thập phân" — dim 2599,9 → 2600, cửa
    /// 382,2 → 382). Bản vẽ đối tác thường bị dời cả khối nên toạ độ có phần lẻ chung (vd. …,240 / …,749): GỐC lưới = phần lẻ (0..1) xuất hiện nhiều nhất (theo trọng số, vd. độ
    /// dài nét), toạ độ làm tròn = gốc + số nguyên mm → mọi khoảng cách giữa hai nét đã làm tròn là số nguyên mm.
    /// </summary>
    public static class UnitGrid
    {
        /// <summary>Phần lẻ (0..1, bước 0,001) có tổng trọng số lớn nhất; không có giá trị → 0.</summary>
        public static double Origin(IEnumerable<(double Value, double Weight)> values)
        {
            var buckets = new Dictionary<long, double>();
            foreach ((double value, double weight) in values ?? Enumerable.Empty<(double, double)>())
            {
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    continue;
                }

                long key = (long)Math.Round((value - Math.Floor(value)) * 1000, MidpointRounding.AwayFromZero) % 1000;
                buckets[key] = (buckets.TryGetValue(key, out double sum) ? sum : 0) + Math.Max(weight, 1e-9);
            }

            return buckets.Count == 0 ? 0 : buckets.OrderByDescending(b => b.Value).ThenBy(b => b.Key).First().Key / 1000.0;
        }

        /// <summary>Toạ độ gần nhất trên lưới 1 mm có gốc <paramref name="origin"/>.</summary>
        public static double Round(double value, double origin) => origin + Math.Round(value - origin, MidpointRounding.AwayFromZero);
    }
}
