using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Views
{
    /// <summary>
    /// Ảnh xem trước "mặt đứng cao độ" trên tab Công trình: mỗi tầng một nét ngang, ▽ + chữ cos bên phải, tên tầng bên trái,
    /// dim cao tầng ở mép trái. Tầng đang chọn trong bảng tô vàng; tầng đang vẽ tô xanh. Mặt đất (Nền hoặc ±0.000,
    /// <see cref="ProjectRules.GroundElevation"/>) = vạch nâu + gạch đất; tầng hầm nằm trong vùng tô nâu nhạt, chữ màu xanh dương. Toạ độ = mm (Y lật lên trên).
    /// </summary>
    internal static class ElevationPreview
    {
        private static readonly Brush LineBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x9E, 0xA7, 0xB3)));
        private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));
        private static readonly Brush HighlightBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F)));
        private static readonly Brush WorkingBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x81, 0xC7, 0x84)));
        private static readonly Brush GroundBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xA1, 0x88, 0x7F)));
        private static readonly Brush EarthBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x38, 0x8D, 0x6E, 0x63)));
        private static readonly Brush BasementBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x64, 0xB5, 0xF6)));

        public static ImageSource Render(IReadOnlyList<BuildingLevel> levels, string? selectedId, string? workingId)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels);
            var drawing = new DrawingGroup();
            if (sorted.Count == 0)
            {
                drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 100, 40))));
                return Done(drawing);
            }

            double ground = ProjectRules.GroundElevation(sorted);
            double low = Math.Min(sorted.First().Elevation, ground);
            double high = Math.Max(sorted.Last().Elevation, ground);
            double span = Math.Max(high - low, 3000);
            double width = span * 0.9;
            double text = span / 22;
            double pen = span / 450;
            double dimX = -text * 2.2;
            double markX = width * 0.78;
            double tri = text * 0.55;

            var lines = new GeometryGroup();
            var dims = new GeometryGroup();
            var labels = new GeometryGroup();
            var hotLines = new GeometryGroup();
            var hotLabels = new GeometryGroup();
            var workLabels = new GeometryGroup();
            var basementLabels = new GeometryGroup();

            for (int i = 0; i < sorted.Count; i++)
            {
                BuildingLevel level = sorted[i];
                double y = level.Elevation;
                bool hot = level.Id == selectedId;
                bool working = level.Id == workingId;

                (hot ? hotLines : lines).Children.Add(new LineGeometry(P(0, y), P(width, y)));

                // ▽ đỉnh chạm nét tầng + chữ cos trên ▽.
                var triangle = new StreamGeometry();
                using (StreamGeometryContext c = triangle.Open())
                {
                    c.BeginFigure(P(markX, y), false, true);
                    c.LineTo(P(markX - tri, y + (tri * 1.4)), true, false);
                    c.LineTo(P(markX + tri, y + (tri * 1.4)), true, false);
                }

                (hot ? hotLines : lines).Children.Add(triangle);
                GeometryGroup target = hot ? hotLabels : working ? workLabels : ProjectRules.IsBasement(sorted, level) ? basementLabels : labels;
                target.Children.Add(Text(ProjectRules.FormatCos(y), P(markX, y + (tri * 1.4) + (text * 0.75)), text, hot || working));
                string name = working ? "● " + level.Name : level.Name;
                target.Children.Add(Text(name, P(width * 0.3, y + (text * 0.75)), text, hot || working));

                if (i > 0)
                {
                    double y0 = sorted[i - 1].Elevation;
                    dims.Children.Add(new LineGeometry(P(dimX, y0), P(dimX, y)));
                    foreach (double t in new[] { y0, y })
                    {
                        dims.Children.Add(new LineGeometry(P(dimX - (tri * 0.6), t - (tri * 0.6)), P(dimX + (tri * 0.6), t + (tri * 0.6))));
                        dims.Children.Add(new LineGeometry(P(dimX - (tri * 0.8), t), P(0, t)));
                    }

                    Geometry value = Text((y - y0).ToString("0", CultureInfo.InvariantCulture), P(dimX - (text * 0.7), (y0 + y) / 2), text * 0.85, false);
                    value.Transform = new RotateTransform(-90, dimX - (text * 0.7), -(y0 + y) / 2);
                    labels.Children.Add(value);
                }
            }

            // Mặt đất (Nền / ±0.000): vùng đất tô nâu nhạt tới đáy tầng thấp nhất (tầng hầm nằm trong), vạch nâu + gạch đất dưới vạch, chữ "mặt đất".
            double groundLeft = dimX - (text * 1.6);
            double groundRight = width * 1.04;
            if (low < ground - 1)
            {
                drawing.Children.Add(new GeometryDrawing(EarthBrush, null, new RectangleGeometry(new Rect(P(groundLeft, ground), P(groundRight, low - (text * 0.6))))));
            }

            var earth = new GeometryGroup();
            earth.Children.Add(new LineGeometry(P(groundLeft, ground), P(groundRight, ground)));
            for (double x = groundLeft; x < groundRight - (text * 0.3); x += text * 0.8)
            {
                earth.Children.Add(new LineGeometry(P(x, ground), P(x + (text * 0.45), ground - (text * 0.45))));
            }

            drawing.Children.Add(new GeometryDrawing(null, new Pen(GroundBrush, pen * 1.6), earth));
            drawing.Children.Add(new GeometryDrawing(GroundBrush, null, Text("mặt đất", P(groundRight - (text * 1.4), ground - (text * 1.1)), text * 0.7, false)));

            drawing.Children.Add(new GeometryDrawing(null, new Pen(LineBrush, pen * 1.5), lines));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(LineBrush, pen), dims));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(HighlightBrush, pen * 3), hotLines));
            drawing.Children.Add(new GeometryDrawing(TextBrush, null, labels));
            drawing.Children.Add(new GeometryDrawing(BasementBrush, null, basementLabels));
            drawing.Children.Add(new GeometryDrawing(WorkingBrush, null, workLabels));
            drawing.Children.Add(new GeometryDrawing(HighlightBrush, null, hotLabels));
            return Done(drawing);
        }

        private static ImageSource Done(DrawingGroup drawing)
        {
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        private static Geometry Text(string value, Point center, double size, bool bold)
        {
            var formatted = new FormattedText(
                value,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                size,
                TextBrush,
                1.0);
            return formatted.BuildGeometry(new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
        }

        private static Point P(double x, double y) => new Point(x, -y);

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
