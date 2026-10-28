using System;
using System.Windows;
using System.Windows.Media;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Hình cấu tạo tường THU NHỎ cho danh sách kiểu (góp ý 27/10: nhìn hình phân biệt nhanh hơn đọc chữ): mặt cắt một đoạn tường — lớp trát hai mặt
    /// (nền nhạt) + lõi (gạch chéo nếu kiểu có hatch), khung bao đủ 4 cạnh; đặt SAU mã kiểu trong danh sách. Bề dày vẽ theo CÙNG một tỷ lệ cho mọi kiểu (<see cref="FullScale"/> mm = cao ô) nên tường 220
    /// trông dày gấp đôi tường 110.
    /// </summary>
    public sealed class WallTypeSwatch : FrameworkElement
    {
        /// <summary>Bề dày (mm) ứng với cả chiều cao ô.</summary>
        public const double FullScale = 300;

        public static readonly DependencyProperty CoreThicknessProperty = Register(nameof(CoreThickness), 110.0);
        public static readonly DependencyProperty LeftCoatProperty = Register(nameof(LeftCoat), 0.0);
        public static readonly DependencyProperty RightCoatProperty = Register(nameof(RightCoat), 0.0);
        public static readonly DependencyProperty HatchProperty = DependencyProperty.Register(
            nameof(Hatch), typeof(bool), typeof(WallTypeSwatch), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public double CoreThickness
        {
            get => (double)GetValue(CoreThicknessProperty);
            set => SetValue(CoreThicknessProperty, value);
        }

        public double LeftCoat
        {
            get => (double)GetValue(LeftCoatProperty);
            set => SetValue(LeftCoatProperty, value);
        }

        public double RightCoat
        {
            get => (double)GetValue(RightCoatProperty);
            set => SetValue(RightCoatProperty, value);
        }

        public bool Hatch
        {
            get => (bool)GetValue(HatchProperty);
            set => SetValue(HatchProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(40, 20);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 8 || h < 6)
            {
                return;
            }

            // KHÔNG Freeze bút: brush Tpa.* dùng chung, freeze làm hỏng đổi sáng / tối (AGENTS.md mục 8).
            Brush line = TryFindResource("Tpa.Text") as Brush ?? Brushes.White;
            Brush muted = TryFindResource("Tpa.TextMuted") as Brush ?? Brushes.Gray;
            Brush coat = TryFindResource("Tpa.Border") as Brush ?? Brushes.DimGray;
            double scale = (h - 1) / FullScale;
            double core = Math.Max(CoreThickness, 1) * scale;
            double left = Math.Max(LeftCoat, 0) * scale;
            double right = Math.Max(RightCoat, 0) * scale;
            double total = Math.Min(core + left + right, h - 1);

            // Toạ độ bám nửa điểm ảnh để nét 1 px sắc; khung bao đủ 4 cạnh (góp ý 27/10: "icon demo nên đủ viền").
            double x0 = 0.5;
            double x1 = Math.Floor(w) - 0.5;
            double top = Math.Round((h - total) / 2) + 0.5;
            double bottom = top + Math.Max(Math.Round(total), 2);
            double yCore = top + Math.Round(left);
            double yCoreEnd = bottom - Math.Round(right);

            if (yCore > top)
            {
                dc.DrawRectangle(coat, null, new Rect(x0, top, x1 - x0, yCore - top));
            }

            if (bottom > yCoreEnd)
            {
                dc.DrawRectangle(coat, null, new Rect(x0, yCoreEnd, x1 - x0, bottom - yCoreEnd));
            }

            var coreRect = new Rect(x0, yCore, x1 - x0, Math.Max(yCoreEnd - yCore, 1));
            if (Hatch && coreRect.Height >= 3)
            {
                dc.PushClip(new RectangleGeometry(coreRect));
                var hatch = new Pen(muted, 0.8);
                for (double x = x0 - coreRect.Height; x < x1; x += 4)
                {
                    dc.DrawLine(hatch, new Point(x, coreRect.Bottom), new Point(x + coreRect.Height, coreRect.Top));
                }

                dc.Pop();
            }

            var edge = new Pen(line, 1);
            dc.DrawRectangle(null, edge, new Rect(x0, top, x1 - x0, bottom - top)); // khung bao mặt cắt tường (cả trát)
            if (yCore > top + 0.5)
            {
                dc.DrawLine(edge, new Point(x0, yCore), new Point(x1, yCore)); // mặt lõi
            }

            if (yCoreEnd < bottom - 0.5)
            {
                dc.DrawLine(edge, new Point(x0, yCoreEnd), new Point(x1, yCoreEnd));
            }
        }

        private static DependencyProperty Register(string name, double value) => DependencyProperty.Register(
            name, typeof(double), typeof(WallTypeSwatch), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
    }
}
