using System;
using System.Windows.Media;
using TPArch.Core.Feedback;

namespace TPArch.UI.Themes
{
    /// <summary>
    /// Bảng màu TP-Arch (ADR-0007, Quy chuẩn UI v2 — ADR-0017): xám trung tính + màu nhấn cam đỏ, hai chế độ sáng / tối. Mỗi màu là MỘT brush dùng chung
    /// (Dark.xaml trỏ tới bằng x:Static) — đổi chế độ = đổi Color của brush, mọi view / bảng đang mở đổi theo ngay. Giá trị màu: Core <see cref="ThemeColors"/>
    /// (một nguồn, có test độ tương phản). Nền 4 cấp: Background (0) → Surface (1) → SurfaceAlt (2) → Overlay (3).
    /// Brush KHÔNG được freeze: trong Style / Template phải dùng DynamicResource (StaticResource trong setter làm WPF freeze brush).
    /// </summary>
    public static class TpaPalette
    {
        /// <summary>Nền cấp 0: nền palette / bảng.</summary>
        public static SolidColorBrush Background { get; } = new SolidColorBrush();

        /// <summary>Nền thanh icon (đậm / nhạt hơn nền một bậc).</summary>
        public static SolidColorBrush Rail { get; } = new SolidColorBrush();

        /// <summary>Nền cấp 1: nhóm, thẻ.</summary>
        public static SolidColorBrush Surface { get; } = new SolidColorBrush();

        /// <summary>Nền cấp 2: ô nhập, dòng đang rê / chọn.</summary>
        public static SolidColorBrush SurfaceAlt { get; } = new SolidColorBrush();

        /// <summary>Nền cấp 3: chú thích rê chuột, thông báo nhỏ, menu nổi.</summary>
        public static SolidColorBrush Overlay { get; } = new SolidColorBrush();

        public static SolidColorBrush Border { get; } = new SolidColorBrush();

        public static SolidColorBrush Text { get; } = new SolidColorBrush();

        public static SolidColorBrush TextMuted { get; } = new SolidColorBrush();

        public static SolidColorBrush Accent { get; } = new SolidColorBrush();

        /// <summary>Nền dòng / mục đang chọn (màu nhấn rất nhạt).</summary>
        public static SolidColorBrush AccentSoft { get; } = new SolidColorBrush();

        /// <summary>Chữ đặt trên nền màu nhấn.</summary>
        public static SolidColorBrush OnAccent { get; } = new SolidColorBrush();

        public static SolidColorBrush Good { get; } = new SolidColorBrush();

        public static SolidColorBrush GoodSoft { get; } = new SolidColorBrush();

        public static SolidColorBrush Warn { get; } = new SolidColorBrush();

        public static SolidColorBrush WarnSoft { get; } = new SolidColorBrush();

        public static SolidColorBrush Danger { get; } = new SolidColorBrush();

        public static SolidColorBrush DangerSoft { get; } = new SolidColorBrush();

        /// <summary>Gợi ý, hướng dẫn (xanh dương — không trùng màu nhấn).</summary>
        public static SolidColorBrush Info { get; } = new SolidColorBrush();

        public static SolidColorBrush InfoSoft { get; } = new SolidColorBrush();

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
            ThemeColors c = ThemeColors.For(dark);
            Set(Background, c.Background);
            Set(Rail, c.Rail);
            Set(Surface, c.Surface);
            Set(SurfaceAlt, c.SurfaceAlt);
            Set(Overlay, c.Overlay);
            Set(Border, c.Border);
            Set(Text, c.Text);
            Set(TextMuted, c.TextMuted);
            Set(Accent, c.Accent);
            Set(AccentSoft, c.AccentSoft);
            Set(OnAccent, c.OnAccent);
            Set(Good, c.Good);
            Set(GoodSoft, c.GoodSoft);
            Set(Warn, c.Warn);
            Set(WarnSoft, c.WarnSoft);
            Set(Danger, c.Danger);
            Set(DangerSoft, c.DangerSoft);
            Set(Info, c.Info);
            Set(InfoSoft, c.InfoSoft);

            Changed?.Invoke(null, EventArgs.Empty);
        }

        private static void Set(SolidColorBrush brush, ThemeColor color)
        {
            if (!brush.IsFrozen)
            {
                brush.Color = Color.FromRgb(color.R, color.G, color.B);
            }
        }
    }
}
