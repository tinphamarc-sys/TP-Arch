using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Hatching
{
    /// <summary>
    /// Tỉ lệ hatch TỰ TÍNH theo mật độ trên giấy (ADR-0018): tỉ lệ = khoảng nét khi in (mm) × tỷ lệ khung nhìn ÷ khoảng nét gốc của mẫu.
    /// Khoảng nét gốc đọc từ ĐÚNG file .pat AutoCAD dùng cho bản vẽ (acadiso.pat bản vẽ mm, acad.pat bản vẽ inch — chênh 25,4 lần) nên cùng một mật độ
    /// in ra như nhau ở mọi tỷ lệ / mọi đơn vị bản vẽ.
    /// </summary>
    public static class HatchDensity
    {
        /// <summary>Khoảng nét khi in mặc định (mm).</summary>
        public const double DefaultPaperSpacing = 2.0;

        public const double MinScale = 0.01;

        public const double MaxScale = 100000;

        /// <summary>
        /// Khoảng nét đặc trưng của mẫu (đơn vị file .pat) — "mắt lưới" trung bình người xem thấy. Mỗi họ nét có một khoảng e: nét liền → khoảng giữa hai
        /// đường |dời Y|; nét đứt / chấm (có khoảng hở) → √(|dời Y| × chu kỳ nét) (cạnh ô lặp chứa một chấm). Gộp mật độ các họ: 1/s² = Σ 1/e².
        /// ANSI31 → 3,175 (acadiso); ANSI37 (2 họ) → 3,175/√2; mẫu ngẫu nhiên AR-CONC / AR-SAND (nhiều họ thưa) ra cỡ hạt nhìn thấy.
        /// SOLID / không có họ nét dùng được → null.
        /// </summary>
        public static double? NativeSpacing(HatchPattern? pattern)
        {
            if (pattern is null || pattern.IsSolid)
            {
                return null;
            }

            double density = 0;
            foreach (HatchLineFamily family in pattern.Families)
            {
                double? e = FamilySpacing(family);
                if (e.HasValue)
                {
                    density += 1 / (e.Value * e.Value);
                }
            }

            return density > 0 ? 1 / Math.Sqrt(density) : (double?)null;
        }

        private static double? FamilySpacing(HatchLineFamily family)
        {
            double dy = Math.Abs(family.DeltaY);
            if (!(dy > 1e-9) || double.IsInfinity(dy))
            {
                return null;
            }

            bool dashed = family.Dashes.Any(d => d < 0);
            double period = family.Dashes.Sum(d => Math.Abs(d));
            return dashed && period > 1e-9 && !double.IsInfinity(period) ? Math.Sqrt(dy * period) : dy;
        }

        /// <summary>Khoảng nét khi in hợp lệ: ≤ 0 / không phải số → <see cref="DefaultPaperSpacing"/>.</summary>
        public static double PaperSpacingOrDefault(double paperSpacingMm) =>
            paperSpacingMm > 0 && !double.IsNaN(paperSpacingMm) && !double.IsInfinity(paperSpacingMm) ? paperSpacingMm : DefaultPaperSpacing;

        /// <summary>
        /// Tỉ lệ hatch cho khung nhìn tỷ lệ 1:<paramref name="viewScale"/>. SOLID → 1. Không có định nghĩa mẫu / không tính được → <paramref name="fallbackScale"/>
        /// (tỉ lệ đã lưu — bản vẽ cũ, mẫu chưa đọc được). Kết quả làm tròn 2 chữ số có nghĩa, kẹp [<see cref="MinScale"/>; <see cref="MaxScale"/>].
        /// </summary>
        public static double Scale(HatchPattern? pattern, double paperSpacingMm, double viewScale, double fallbackScale)
        {
            if (pattern != null && pattern.IsSolid)
            {
                return 1;
            }

            double? native = NativeSpacing(pattern);
            if (native is null || !(viewScale > 0))
            {
                return Clamp(fallbackScale > 0 ? fallbackScale : 1);
            }

            return Clamp(RoundSignificant(PaperSpacingOrDefault(paperSpacingMm) * viewScale / native.Value, 2));
        }

        private static double Clamp(double scale) => Math.Max(MinScale, Math.Min(MaxScale, scale));

        private static double RoundSignificant(double value, int digits)
        {
            if (!(value > 0))
            {
                return value;
            }

            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)) - digits + 1);
            return Math.Round(value / magnitude) * magnitude;
        }
    }
}
