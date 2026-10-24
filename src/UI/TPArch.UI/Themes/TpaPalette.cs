using System;
using System.Windows.Media;

namespace TPArch.UI.Themes
{
    /// <summary>
    /// Bảng màu TP-Arch (ADR-0007): xám trung tính + màu nhấn cam đỏ, hai chế độ sáng / tối. Mỗi màu là MỘT brush dùng chung
    /// (Dark.xaml trỏ tới bằng x:Static) — đổi chế độ = đổi Color của brush, mọi view / bảng đang mở đổi theo ngay.
    /// Brush KHÔNG được freeze: trong Style / Template phải dùng DynamicResource (StaticResource trong setter làm WPF freeze brush).
    /// </summary>
    public static class TpaPalette
    {
        public static SolidColorBrush Background { get; } = new SolidColorBrush();

        /// <summary>Nền thanh icon (đậm / nhạt hơn nền một bậc).</summary>
        public static SolidColorBrush Rail { get; } = new SolidColorBrush();

        public static SolidColorBrush Surface { get; } = new SolidColorBrush();

        public static SolidColorBrush SurfaceAlt { get; } = new SolidColorBrush();

        public static SolidColorBrush Border { get; } = new SolidColorBrush();

        public static SolidColorBrush Text { get; } = new SolidColorBrush();

        public static SolidColorBrush TextMuted { get; } = new SolidColorBrush();

        public static SolidColorBrush Accent { get; } = new SolidColorBrush();

        /// <summary>Nền dòng / mục đang chọn (màu nhấn rất nhạt).</summary>
        public static SolidColorBrush AccentSoft { get; } = new SolidColorBrush();

        /// <summary>Chữ đặt trên nền màu nhấn.</summary>
        public static SolidColorBrush OnAccent { get; } = new SolidColorBrush();

        public static SolidColorBrush Good { get; } = new SolidColorBrush();

        public static SolidColorBrush Warn { get; } = new SolidColorBrush();

        public static SolidColorBrush Danger { get; } = new SolidColorBrush();

        public static bool IsDark { get; private set; } = true;

        public static event EventHandler? Changed;

        static TpaPalette()
        {
            Apply(dark: true);
        }

        /// <summary>Đổi chế độ sáng / tối (gọi trên luồng giao diện).</summary>
        public static void Apply(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Set(Background, 0x23, 0x23, 0x23);
                Set(Rail, 0x1C, 0x1C, 0x1C);
                Set(Surface, 0x2E, 0x2E, 0x2E);
                Set(SurfaceAlt, 0x38, 0x38, 0x38);
                Set(Border, 0x47, 0x47, 0x47);
                Set(Text, 0xED, 0xED, 0xED);
                Set(TextMuted, 0xA8, 0xA8, 0xA8);
                Set(Accent, 0xF2, 0x60, 0x3D);
                Set(AccentSoft, 0x35, 0x27, 0x23);
                Set(OnAccent, 0x1A, 0x1A, 0x1A);
                Set(Good, 0x5B, 0xD1, 0x6B);
                Set(Warn, 0xF2, 0xB3, 0x3D);
                Set(Danger, 0xF2, 0x68, 0x5D);
            }
            else
            {
                Set(Background, 0xF5, 0xF5, 0xF4);
                Set(Rail, 0xEB, 0xEB, 0xEA);
                Set(Surface, 0xFF, 0xFF, 0xFF);
                Set(SurfaceAlt, 0xE4, 0xE4, 0xE2);
                Set(Border, 0xD6, 0xD6, 0xD4);
                Set(Text, 0x1A, 0x1A, 0x1A);
                Set(TextMuted, 0x5E, 0x5E, 0x5E);
                Set(Accent, 0xBF, 0x44, 0x26);
                Set(AccentSoft, 0xF8, 0xEE, 0xEA);
                Set(OnAccent, 0xFF, 0xFF, 0xFF);
                Set(Good, 0x2E, 0x7D, 0x3A);
                Set(Warn, 0x9A, 0x62, 0x00);
                Set(Danger, 0xC4, 0x2B, 0x2B);
            }

            Changed?.Invoke(null, EventArgs.Empty);
        }

        private static void Set(SolidColorBrush brush, byte r, byte g, byte b)
        {
            if (!brush.IsFrozen)
            {
                brush.Color = Color.FromRgb(r, g, b);
            }
        }
    }
}
