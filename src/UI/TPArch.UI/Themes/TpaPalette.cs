using System;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Media;
using TPArch.Core.Feedback;

namespace TPArch.UI.Themes
{
    /// <summary>
    /// Bảng màu TP-Arch (ADR-0007, Quy chuẩn UI v2 — ADR-0017): xám trung tính + màu nhấn cam đỏ, ba theme: tối, AutoCAD (xanh xám như giao diện tối của AutoCAD), sáng. Mỗi màu là MỘT brush dùng chung
    /// (Dark.xaml trỏ tới bằng x:Static) — đổi chế độ = đổi nguồn màu, mọi view / bảng đang mở đổi theo ngay. Giá trị màu: Core <see cref="ThemeColors"/>
    /// (một nguồn, có test độ tương phản). Nền 4 cấp: Background (0) → Surface (1) → SurfaceAlt (2) → Overlay (3).
    /// Color của mỗi brush là BINDING tới <see cref="PaletteColorSource"/>: brush có binding thì WPF không freeze được (CanFreeze = false), nên không
    /// brush nào kẹt màu chế độ cũ (lỗi 07/11: thanh icon + nền gợi ý giữ màu sáng trong palette tối). Trong Style / Template vẫn dùng DynamicResource.
    /// </summary>
    public static class TpaPalette
    {
        // Khai báo TRƯỚC các brush: khởi tạo static chạy theo thứ tự trong file.
        private static readonly PaletteColorSource Source = new PaletteColorSource();

        /// <summary>Nền cấp 0: nền palette / bảng.</summary>
        public static SolidColorBrush Background { get; } = Bound(nameof(PaletteColorSource.Background));

        /// <summary>Nền thanh icon (đậm / nhạt hơn nền một bậc).</summary>
        public static SolidColorBrush Rail { get; } = Bound(nameof(PaletteColorSource.Rail));

        /// <summary>Nền cấp 1: nhóm, thẻ.</summary>
        public static SolidColorBrush Surface { get; } = Bound(nameof(PaletteColorSource.Surface));

        /// <summary>Nền cấp 2: ô nhập, dòng đang rê / chọn.</summary>
        public static SolidColorBrush SurfaceAlt { get; } = Bound(nameof(PaletteColorSource.SurfaceAlt));

        /// <summary>Nền cấp 3: chú thích rê chuột, thông báo nhỏ, menu nổi.</summary>
        public static SolidColorBrush Overlay { get; } = Bound(nameof(PaletteColorSource.Overlay));

        public static SolidColorBrush Border { get; } = Bound(nameof(PaletteColorSource.Border));

        public static SolidColorBrush Text { get; } = Bound(nameof(PaletteColorSource.Text));

        public static SolidColorBrush TextMuted { get; } = Bound(nameof(PaletteColorSource.TextMuted));

        public static SolidColorBrush Accent { get; } = Bound(nameof(PaletteColorSource.Accent));

        /// <summary>Nền dòng / mục đang chọn (màu nhấn rất nhạt).</summary>
        public static SolidColorBrush AccentSoft { get; } = Bound(nameof(PaletteColorSource.AccentSoft));

        /// <summary>Chữ đặt trên nền màu nhấn.</summary>
        public static SolidColorBrush OnAccent { get; } = Bound(nameof(PaletteColorSource.OnAccent));

        public static SolidColorBrush Good { get; } = Bound(nameof(PaletteColorSource.Good));

        public static SolidColorBrush GoodSoft { get; } = Bound(nameof(PaletteColorSource.GoodSoft));

        public static SolidColorBrush Warn { get; } = Bound(nameof(PaletteColorSource.Warn));

        public static SolidColorBrush WarnSoft { get; } = Bound(nameof(PaletteColorSource.WarnSoft));

        public static SolidColorBrush Danger { get; } = Bound(nameof(PaletteColorSource.Danger));

        public static SolidColorBrush DangerSoft { get; } = Bound(nameof(PaletteColorSource.DangerSoft));

        /// <summary>Gợi ý, hướng dẫn (xanh dương — không trùng màu nhấn).</summary>
        public static SolidColorBrush Info { get; } = Bound(nameof(PaletteColorSource.Info));

        public static SolidColorBrush InfoSoft { get; } = Bound(nameof(PaletteColorSource.InfoSoft));

        public static bool IsDark { get; private set; } = true;

        /// <summary>Mã theme đang dùng (<see cref="ThemeIds"/>): tối / AutoCAD / sáng.</summary>
        public static string ThemeId { get; private set; } = ThemeIds.Dark;

        public static event EventHandler? Changed;

        /// <summary>Đổi chế độ sáng / tối (gọi trên luồng giao diện).</summary>
        public static void Apply(bool dark) => Apply(dark ? ThemeIds.Dark : ThemeIds.Light);

        /// <summary>Đổi theme theo mã (<see cref="ThemeIds"/>: tối / AutoCAD / sáng — gọi trên luồng giao diện).</summary>
        public static void Apply(string? themeId)
        {
            ThemeColors colors = ThemeColors.For(themeId);
            ThemeId = colors.Id;
            IsDark = colors.IsDark;
            Source.Colors = colors;
            Changed?.Invoke(null, EventArgs.Empty);
        }

        private static SolidColorBrush Bound(string path)
        {
            var brush = new SolidColorBrush();
            BindingOperations.SetBinding(brush, SolidColorBrush.ColorProperty, new Binding(path) { Source = Source, Mode = BindingMode.OneWay });
            return brush;
        }
    }

    /// <summary>Nguồn màu cho binding của <see cref="TpaPalette"/> (public: binding WPF tới kiểu không public lỗi im lặng). Không dùng trực tiếp.</summary>
    public sealed class PaletteColorSource : INotifyPropertyChanged
    {
        private ThemeColors _colors = ThemeColors.Dark;

        internal PaletteColorSource()
        {
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        internal ThemeColors Colors
        {
            get => _colors;
            set
            {
                _colors = value ?? throw new ArgumentNullException(nameof(value));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            }
        }

        public Color Background => ToColor(_colors.Background);

        public Color Rail => ToColor(_colors.Rail);

        public Color Surface => ToColor(_colors.Surface);

        public Color SurfaceAlt => ToColor(_colors.SurfaceAlt);

        public Color Overlay => ToColor(_colors.Overlay);

        public Color Border => ToColor(_colors.Border);

        public Color Text => ToColor(_colors.Text);

        public Color TextMuted => ToColor(_colors.TextMuted);

        public Color Accent => ToColor(_colors.Accent);

        public Color AccentSoft => ToColor(_colors.AccentSoft);

        public Color OnAccent => ToColor(_colors.OnAccent);

        public Color Good => ToColor(_colors.Good);

        public Color GoodSoft => ToColor(_colors.GoodSoft);

        public Color Warn => ToColor(_colors.Warn);

        public Color WarnSoft => ToColor(_colors.WarnSoft);

        public Color Danger => ToColor(_colors.Danger);

        public Color DangerSoft => ToColor(_colors.DangerSoft);

        public Color Info => ToColor(_colors.Info);

        public Color InfoSoft => ToColor(_colors.InfoSoft);

        private static Color ToColor(ThemeColor color) => Color.FromRgb(color.R, color.G, color.B);
    }
}
