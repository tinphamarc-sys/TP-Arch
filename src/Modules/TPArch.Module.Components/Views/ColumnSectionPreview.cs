using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Components;

namespace TPArch.Module.Components.Views
{
    /// <summary>Hình xem trước tiết diện cột (mặt bằng): chữ nhật / tròn theo tỷ lệ, tô đặc nếu bật hatch, ghi kích thước.</summary>
    public sealed class ColumnSectionPreview : FrameworkElement
    {
        public static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(
            nameof(Shape), typeof(string), typeof(ColumnSectionPreview),
            new FrameworkPropertyMetadata(ColumnShape.Rectangle, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty SectionWidthProperty = Register(nameof(SectionWidth), 220.0);
        public static readonly DependencyProperty SectionDepthProperty = Register(nameof(SectionDepth), 220.0);
        public static readonly DependencyProperty HatchProperty = DependencyProperty.Register(
            nameof(Hatch), typeof(bool), typeof(ColumnSectionPreview), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public string Shape
        {
            get => (string)GetValue(ShapeProperty);
            set => SetValue(ShapeProperty, value);
        }

        public double SectionWidth
        {
            get => (double)GetValue(SectionWidthProperty);
            set => SetValue(SectionWidthProperty, value);
        }

        public double SectionDepth
        {
            get => (double)GetValue(SectionDepthProperty);
            set => SetValue(SectionDepthProperty, value);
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
            if (w < 40 || h < 40)
            {
                return;
            }

            Brush text = Find("Tpa.Text", Brushes.White);
            Brush muted = Find("Tpa.TextMuted", Brushes.Gray);
            Brush fill = Hatch ? Find("Tpa.TextMuted", Brushes.Gray) : Brushes.Transparent;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));

            bool round = Shape == ColumnShape.Round;
            double bw = Math.Max(SectionWidth, 1);
            double bh = round ? bw : Math.Max(SectionDepth, 1);
            double scale = Math.Min((w - 80) / bw, (h - 50) / bh);
            scale = Math.Min(scale, 0.5);
            double cx = w / 2;
            double cy = h / 2;
            var edge = new Pen(text, 1.4);
            var axis = new Pen(muted, 0.7) { DashStyle = DashStyles.Dash };

            // Tim hai phương (như trục lưới đi qua tâm cột).
            dc.DrawLine(axis, new Point(cx, 6), new Point(cx, h - 6));
            dc.DrawLine(axis, new Point(14, cy), new Point(w - 14, cy));

            double rx = bw * scale / 2;
            double ry = bh * scale / 2;
            if (round)
            {
                dc.DrawEllipse(fill, edge, new Point(cx, cy), rx, ry);
                Label(dc, "D" + N(bw), new Point(cx + rx + 6, cy - ry - 16), text, 11);
            }
            else
            {
                dc.DrawRectangle(fill, edge, new Rect(cx - rx, cy - ry, 2 * rx, 2 * ry));
                Label(dc, "B " + N(bw), new Point(cx - 18, cy + ry + 4), text, 11);
                Label(dc, "H " + N(bh), new Point(cx + rx + 6, cy - 8), text, 11);
            }
        }

        private static DependencyProperty Register(string name, double value) => DependencyProperty.Register(
            name, typeof(double), typeof(ColumnSectionPreview), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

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
