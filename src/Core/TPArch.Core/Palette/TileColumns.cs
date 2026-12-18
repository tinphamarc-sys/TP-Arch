using System;
using System.Collections.Generic;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Số ô một hàng của lưới ô trên palette (⚙ Tiêu chuẩn › Layer / Vật liệu — người dùng chốt 18/12: bấm số lượng → bảng nhỏ chọn 2 · 3 · 4 · 5 ô một hàng).
    /// Số đọc từ thiết lập máy (<c>state.json</c>) có thể hỏng / cũ → <see cref="Normalize"/> đưa về số hợp lệ.
    /// </summary>
    public static class TileColumns
    {
        public const int Min = 2;

        public const int Max = 5;

        /// <summary>Mặc định ô layer (như trước khi có lựa chọn).</summary>
        public const int LayerDefault = 3;

        /// <summary>Mặc định ô vật liệu (như trước khi có lựa chọn).</summary>
        public const int MaterialDefault = 2;

        /// <summary>Các lựa chọn hiện trong bảng nhỏ, theo thứ tự.</summary>
        public static IReadOnlyList<int> Options { get; } = new[] { 2, 3, 4, 5 };

        /// <summary>Số đã lưu → số ô hợp lệ: làm tròn, ngoài 2–5 / không phải số → <paramref name="fallback"/>.</summary>
        public static int Normalize(double stored, int fallback)
        {
            if (double.IsNaN(stored) || double.IsInfinity(stored))
            {
                return fallback;
            }

            int value = (int)Math.Round(stored, MidpointRounding.AwayFromZero);
            return value < Min || value > Max ? fallback : value;
        }
    }
}
