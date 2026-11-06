using System.Windows.Media;

namespace TPArch.UI.Themes
{
    /// <summary>
    /// Màu ô xem trước bản vẽ (quy tắc 8 + Quy chuẩn UI v2): nền tối như vùng vẽ AutoCAD, KHÔNG đổi theo sáng / tối của palette.
    /// Trùng với các brush Tpa.Preview.* trong Dark.xaml (XAML dùng key, C# dùng lớp này). Brush đã freeze — dùng chung an toàn.
    /// </summary>
    public static class PreviewColors
    {
        public static Brush Background { get; } = Make(0x1E, 0x1E, 0x1E);

        /// <summary>Nét / chữ chính.</summary>
        public static Brush Ink { get; } = Make(0xE0, 0xE0, 0xE0);

        /// <summary>Dim, nét phụ.</summary>
        public static Brush Dim { get; } = Make(0x9E, 0xA7, 0xB3);

        /// <summary>Đối tượng đang chọn / rê chuột.</summary>
        public static Brush Highlight { get; } = Make(0xFF, 0xD5, 0x4F);

        public static Brush Accent { get; } = Make(0xF2, 0x60, 0x3D);

        /// <summary>Trục lưới (đỏ nhạt như layer trục).</summary>
        public static Brush Axis { get; } = Make(0xE5, 0x73, 0x73);

        /// <summary>Tầng đang vẽ.</summary>
        public static Brush Working { get; } = Make(0x81, 0xC7, 0x84);

        /// <summary>Mặt đất.</summary>
        public static Brush Earth { get; } = Make(0xA1, 0x88, 0x7F);

        /// <summary>Tầng hầm.</summary>
        public static Brush Basement { get; } = Make(0x64, 0xB5, 0xF6);

        private static Brush Make(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
