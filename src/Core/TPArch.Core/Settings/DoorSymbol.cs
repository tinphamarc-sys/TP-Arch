using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>Kiểu ký hiệu vẽ của một loại cửa (cột "Kiểu" trong bảng loại cửa). Spec: docs/specs/walls/opening.md</summary>
    public static class DoorSymbol
    {
        public const string Door1 = "door1";
        public const string Door2 = "door2";
        public const string Door4 = "door4";
        public const string Sliding = "sliding";
        public const string Window = "window";
        public const string Glass = "glass";
        public const string Hole = "hole";

        public static readonly IReadOnlyList<string> All = new[] { Door1, Door2, Door4, Sliding, Window, Glass, Hole };

        /// <summary>Có cánh mở → khi đặt phải hỏi hướng mở.</summary>
        public static bool HasLeaves(string? symbol) => symbol == Door1 || symbol == Door2 || symbol == Door4 || symbol == Sliding;

        public static bool IsValid(string? symbol) => symbol != null && All.Contains(symbol);

        /// <summary>Đoán kiểu từ id loại cửa (dữ liệu cũ chưa có cột Kiểu).</summary>
        public static string Guess(string? doorTypeId)
        {
            switch (doorTypeId)
            {
                case "window":
                    return Window;
                case "glass-wall":
                    return Glass;
                case "opening":
                    return Hole;
                default:
                    return Door1;
            }
        }

        public static string Label(string symbol)
        {
            switch (symbol)
            {
                case Door2:
                    return "Cửa 2 cánh";
                case Door4:
                    return "Cửa 4 cánh";
                case Sliding:
                    return "Cửa trượt";
                case Window:
                    return "Cửa sổ";
                case Glass:
                    return "Vách kính";
                case Hole:
                    return "Lỗ thủng";
                default:
                    return "Cửa 1 cánh";
            }
        }

        public static string Normalize(string? symbol, string? doorTypeId) =>
            IsValid(symbol) ? symbol! : Guess(doorTypeId);
    }
}
