using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Hình xem trước kiểu tường (mặt bằng một đoạn): lõi tường (hatch chéo nếu bật) + lớp trát trái / phải, ghi bề dày.
    /// Chiều vẽ trái → phải: mặt "Trái" ở trên, "Phải" ở dưới.
    /// </summary>
    public sealed class WallTypePreview : FrameworkElement
    {
        public static readonly DependencyProperty CoreThicknessProperty = Register(nameof(CoreThickness), 110.0);
        public static readonly DependencyProperty LeftCoatProperty = Register(nameof(LeftCoat), 0.0);
        public static readonly DependencyProperty RightCoatProperty = Register(nameof(RightCoat), 0.0);
        public static readonly DependencyProperty HatchProperty = DependencyProperty.Register(
            nameof(Hatch), typeof(bool), typeof(WallTypePreview), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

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

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 40 || h < 30)
            {
                return;
            }

            Brush text = Find("Tpa.Text", Brushes.White);
            Brush muted = Find("Tpa.TextMuted", Brushes.Gray);
            Brush accent = Find("Tpa.Accent", Brushes.OrangeRed);
            Brush surface = Find("Tpa.SurfaceAlt", Brushes.DimGray);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));

            double core = Math.Max(CoreThickness, 1);
            double left = Math.Max(LeftCoat, 0);
            double right = Math.Max(RightCoat, 0);
            double total = core + left + right;
            double scale = Math.Min((h - 34) / total, 0.6);
            double x0 = 46;
            double x1 = w - 46;
            double top = (h - (total * scale)) / 2;

            var edge = new Pen(text, 1.2);
            var thin = new Pen(muted, 0.8);
            double yLeft = top + (left * scale);
            double yRight = yLeft + (core * scale);
            double bottom = yRight + (right * scale);

            if (left > 0)
            {
                dc.DrawRectangle(surface, thin, new Rect(x0, top, x1 - x0, yLeft - top));
            }

            if (right > 0)
            {
                dc.DrawRectangle(surface, thin, new Rect(x0, yRight, x1 - x0, bottom - yRight));
            }

            var coreRect = new Rect(x0, yLeft, x1 - x0, yRight - yLeft);
            if (Hatch)
            {
                dc.PushClip(new RectangleGeometry(coreRect));
                var hatch = new Pen(accent, 0.8);
                for (double x = x0 - coreRect.Height; x < x1; x += 7)
                {
                    dc.DrawLine(hatch, new Point(x, yRight), new Point(x + coreRect.Height, yLeft));
                }

                dc.Pop();
            }

            dc.DrawRectangle(null, edge, coreRect);

            // Mũi tên chiều vẽ + nhãn mặt.
            var arrow = new Pen(muted, 1);
            double ya = top - 8;
            dc.DrawLine(arrow, new Point(x0, ya), new Point(x0 + 40, ya));
            dc.DrawLine(arrow, new Point(x0 + 40, ya), new Point(x0 + 35, ya - 3));
            dc.DrawLine(arrow, new Point(x0 + 40, ya), new Point(x0 + 35, ya + 3));
            Label(dc, "Trái", new Point(x0 + 46, ya - 7), muted, 10);
            Label(dc, "Phải", new Point(x0 + 46, bottom + 2), muted, 10);

            // Ghi bề dày bên phải hình.
            double xd = x1 + 6;
            if (left > 0)
            {
                Label(dc, N(left), new Point(xd, ((top + yLeft) / 2) - 7), muted, 10);
            }

            Label(dc, N(core), new Point(xd, ((yLeft + yRight) / 2) - 8), text, 11.5);
            if (right > 0)
            {
                Label(dc, N(right), new Point(xd, ((yRight + bottom) / 2) - 7), muted, 10);
            }
        }

        private static DependencyProperty Register(string name, double value) => DependencyProperty.Register(
            name, typeof(double), typeof(WallTypePreview), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

        private static string N(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private void Label(DrawingContext dc, string value, Point at, Brush brush, double size)
        {
            var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, at);
        }

        private Brush Find(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
    }
}
