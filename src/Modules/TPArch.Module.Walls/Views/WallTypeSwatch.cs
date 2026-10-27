using System;
using System.Windows;
using System.Windows.Media;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Hình cấu tạo tường THU NHỎ cho danh sách kiểu (góp ý 27/10: nhìn hình phân biệt nhanh hơn đọc chữ): mặt cắt một đoạn tường — lớp trát hai mặt
    /// (nền nhạt) + lõi (gạch chéo nếu kiểu có hatch). Bề dày vẽ theo CÙNG một tỷ lệ cho mọi kiểu (<see cref="FullScale"/> mm = cao ô) nên tường 220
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

        protected override Size MeasureOverride(Size availableSize) => new Size(44, 22);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 8 || h < 6)
            {
                return;
            }

            Brush line = TryFindResource("Tpa.Text") as Brush ?? Brushes.White;
            Brush coat = TryFindResource("Tpa.Border") as Brush ?? Brushes.DimGray;
            double scale = h / FullScale;
            double core = Math.Max(CoreThickness, 1) * scale;
            double left = Math.Max(LeftCoat, 0) * scale;
            double right = Math.Max(RightCoat, 0) * scale;
            double total = Math.Min(core + left + right, h);
            double top = Math.Round((h - total) / 2) + 0.5;
            double yCore = top + left;
            double yCoreEnd = yCore + core;

            if (left > 0.5)
            {
                dc.DrawRectangle(coat, null, new Rect(0, top, w, left));
            }

            if (right > 0.5)
            {
                dc.DrawRectangle(coat, null, new Rect(0, yCoreEnd, w, right));
            }

            var coreRect = new Rect(0, yCore, w, Math.Max(core, 1));
            if (Hatch && core >= 3)
            {
                dc.PushClip(new RectangleGeometry(coreRect));
                var hatch = new Pen(line, 0.6); // KHÔNG Freeze: brush Tpa.* dùng chung, freeze làm hỏng đổi sáng / tối
                for (double x = -coreRect.Height; x < w; x += 4)
                {
                    dc.DrawLine(hatch, new Point(x, coreRect.Bottom), new Point(x + coreRect.Height, coreRect.Top));
                }

                dc.Pop();
            }

            var edge = new Pen(line, 1);
            dc.DrawLine(edge, new Point(0, coreRect.Top), new Point(w, coreRect.Top));
            dc.DrawLine(edge, new Point(0, coreRect.Bottom), new Point(w, coreRect.Bottom));
        }

        private static DependencyProperty Register(string name, double value) => DependencyProperty.Register(
            name, typeof(double), typeof(WallTypeSwatch), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
    }
}
