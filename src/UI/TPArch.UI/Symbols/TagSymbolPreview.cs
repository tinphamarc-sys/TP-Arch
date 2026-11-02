using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;

namespace TPArch.UI.Symbols
{
    /// <summary>
    /// Ảnh xem trước ký hiệu tag (bảng Ký hiệu tag, T4): vẽ bằng chính Core <see cref="TagSymbolRules.Layout"/> như khi chèn vào bản vẽ,
    /// toạ độ Y lật lên trên. Nền ô xem trước #1E1E1E đặt ở XAML (ngoại lệ màu cứng của nguyên tắc giao diện 8).
    /// </summary>
    public static class TagSymbolPreview
    {
        private static readonly Brush LineBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));
        private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F)));

        /// <summary>Mô tả một dòng: "Viên thuốc: MA / DAY (kẻ ngang)" — chú thích rê chuột.</summary>
        public static string Describe(TagSymbol symbol)
        {
            if (symbol is null)
            {
                return string.Empty;
            }

            string lines = string.Join(" / ", (symbol.Lines ?? new List<string>()).Where(l => !string.IsNullOrWhiteSpace(l)));
            return TagShapes.DisplayName(symbol.Shape) + ": " + lines + (symbol.Dividers ? " (kẻ ngang)" : string.Empty);
        }

        public static ImageSource Render(TagSymbol symbol, IReadOnlyDictionary<string, string> values)
        {
            const double textHeight = 10;
            List<TagRowContent> rows = TagSymbolRules.Rows(symbol, values);
            if (rows.Count == 0)
            {
                rows.Add(new TagRowContent("?", 1, "MA", "Mã"));
            }

            TagSymbolLayout layout = TagSymbolRules.Layout(symbol, rows, textHeight);
            double pen = textHeight / 12;
            double pad = textHeight * 0.8;
            var lines = new GeometryGroup();
            var texts = new GeometryGroup();

            // Khung vô hình rộng hơn hình một chút → ảnh không bị cắt sát mép, tỷ lệ ổn định.
            double margin = pad;
            var frame = new RectangleGeometry(new Rect(
                -layout.HalfWidth - margin, -layout.HalfHeight - margin, (layout.HalfWidth + margin) * 2, (layout.HalfHeight + margin) * 2));

            if (layout.Outline.Count > 1)
            {
                lines.Children.Add(Outline(layout));
            }

            if (layout.CircleRadius > 0)
            {
                lines.Children.Add(new EllipseGeometry(new Point(0, 0), layout.CircleRadius, layout.CircleRadius));
            }

            if (layout.EllipseA > 0 && layout.EllipseB > 0)
            {
                lines.Children.Add(new EllipseGeometry(new Point(0, 0), layout.EllipseA, layout.EllipseB));
            }

            foreach (Segment2 divider in layout.Dividers)
            {
                lines.Children.Add(new LineGeometry(P(divider.Start), P(divider.End)));
            }

            foreach (TagRowLayout row in layout.Rows)
            {
                if (!string.IsNullOrWhiteSpace(row.Text))
                {
                    texts.Children.Add(Text(row.Text, P(row.Center), row.Height));
                }
            }

            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, frame));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(LineBrush, pen), lines));
            drawing.Children.Add(new GeometryDrawing(TextBrush, null, texts));
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        /// <summary>
        /// Đa tuyến kín có bulge (viên thuốc) → PathGeometry. Bulge dương = cung ngược chiều kim đồng hồ trong toạ độ CAD (Y lên); sau khi lật Y
        /// sang toạ độ màn hình (Y xuống) vẫn là ngược chiều kim → <see cref="SweepDirection.Counterclockwise"/> (ảnh thử 25/10: để Clockwise
        /// làm hai đầu viên thuốc lõm vào trong).
        /// </summary>
        private static Geometry Outline(TagSymbolLayout layout)
        {
            var figure = new PathFigure { StartPoint = P(layout.Outline[0]), IsClosed = true, IsFilled = false };
            int n = layout.Outline.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = layout.Outline[i];
                Vector2 b = layout.Outline[(i + 1) % n];
                double bulge = i < layout.Bulges.Count ? layout.Bulges[i] : 0;
                if (Math.Abs(bulge) < 1e-9)
                {
                    figure.Segments.Add(new LineSegment(P(b), true));
                    continue;
                }

                double angle = 4 * Math.Atan(Math.Abs(bulge));
                double chord = (b - a).Length;
                double radius = chord / (2 * Math.Sin(angle / 2));
                figure.Segments.Add(new ArcSegment(
                    P(b), new Size(radius, radius), 0, angle > Math.PI, bulge > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true));
            }

            var path = new PathGeometry();
            path.Figures.Add(figure);
            return path;
        }

        private static Geometry Text(string text, Point center, double size)
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                size / 0.72, // cỡ chữ WPF = em; chữ hoa Arial cao ~0,72 em → khớp chiều cao chữ AutoCAD
                TextBrush,
                1.0);
            return formatted.BuildGeometry(new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
        }

        private static Point P(Vector2 v) => new Point(v.X, -v.Y);

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
