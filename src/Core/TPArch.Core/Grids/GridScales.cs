using System;
using System.Collections.Generic;
using TPArch.Core.Project;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Tỷ lệ của MỘT lưới (người dùng 13/12: "khi bấm vào hệ trục trong minitab thêm chỗ thay đổi tự do tỉ lệ trục, hiện sẵn các tỷ lệ phổ thông, mặc định tỷ lệ 1/100" — spec
    /// free-drawing "Tỷ lệ lưới"): bóng tên, nét đứt trục theo tỷ lệ này (<see cref="PlacedGrid.Scale"/>). Lưới MỚI lấy tỷ lệ chọn lần trước trên máy, chưa chọn = 1/100;
    /// lưới cũ (Scale = 0) giữ tỷ lệ bản vẽ như trước.
    /// </summary>
    public static class GridScales
    {
        /// <summary>Tỷ lệ lưới mới khi người dùng chưa chọn lần nào.</summary>
        public const double Default = 100;

        /// <summary>Tỷ lệ hiện sẵn trong ô (gõ tay được tỷ lệ khác).</summary>
        public static readonly IReadOnlyList<double> Common = new double[] { 20, 25, 50, 75, 100, 150, 200, 250, 500 };

        /// <summary>"1/100".</summary>
        public static string Text(double scale) => DoorTagRules.ScaleText(scale);

        /// <summary>Gõ "100", "1/100", "1:100" → 100; sai → null (như ô tỷ lệ ký hiệu cửa).</summary>
        public static double? Parse(string? text) => DoorTagRules.ParseScale(text);

        /// <summary>Tỷ lệ cho lưới mới: tỷ lệ đã có của lưới (&gt; 0) giữ nguyên; không có → <paramref name="remembered"/> (hợp lệ) → <see cref="Default"/>.</summary>
        public static double ForNew(double current, double remembered) =>
            current > 0 ? current : remembered >= 1 && remembered <= 10000 ? remembered : Default;

        /// <summary>
        /// Tỷ lệ kiểu nét (LinetypeScale) của nét trục theo tỷ lệ <paramref name="scale"/> và LTSCALE của bản vẽ — nét gạch chấm hiện đúng cỡ ở mọi tỷ lệ. Dùng chung cho nét lưới trục
        /// và nét trục cos (người dùng 14/12: "đồng bộ quy chuẩn nét của cote giống hệ trục").
        /// </summary>
        public static double LinetypeScale(double scale, double ltscale) => Math.Max(1, scale) / Math.Max(1e-6, ltscale);
    }
}
