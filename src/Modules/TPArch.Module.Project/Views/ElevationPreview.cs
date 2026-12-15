using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.UI.Themes;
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
        private static readonly Brush LineBrush = PreviewColors.Dim;
        private static readonly Brush TextBrush = PreviewColors.Ink;
        private static readonly Brush HighlightBrush = PreviewColors.Highlight;
        private static readonly Brush WorkingBrush = PreviewColors.Working;
        private static readonly Brush GroundBrush = PreviewColors.Earth;
        private static readonly Brush EarthBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x38, 0x8D, 0x6E, 0x63)));
        private static readonly Brush BasementBrush = PreviewColors.Basement;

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

        /// <summary>
        /// Ảnh nhỏ trên tab Trục &amp; Cos: vẽ theo ĐIỂM ẢNH (rộng <see cref="ThumbWidth"/>, chữ 11 px, nét 1 px) để không bị thu nhỏ thành nét mảnh / chữ li ti như ảnh
        /// trong bảng tầng. Cao ảnh theo số tầng (mỗi khoảng tầng ≥ 16 px nếu được, 96…240 px); chữ tầng sát nhau tự đẩy lên cho khỏi chồng. Mỗi tầng: nét ngang,
        /// tên bên trái, ▽ + cos bên phải; tầng đang vẽ màu xanh + ●; mặt đất vạch nâu, vùng ngầm tô nâu nhạt, tầng hầm chữ xanh dương.
        /// </summary>
        public static ImageSource RenderThumbnail(IReadOnlyList<BuildingLevel> levels, string? workingId)
        {
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels);
            var drawing = new DrawingGroup();
            if (sorted.Count == 0)
            {
                drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, ThumbWidth, 40))));
                return Done(drawing);
            }

            const double font = 11;
            const double gap = 16; // khoảng tối thiểu giữa hai tầng liền nhau (px) để chữ không chồng
            const double pad = 16;
            double ground = ProjectRules.GroundElevation(sorted);
            double low = Math.Min(sorted.First().Elevation, ground);
            double high = Math.Max(sorted.Last().Elevation, ground);
            double span = Math.Max(high - low, 1);
            double minStep = double.MaxValue;
            for (int i = 1; i < sorted.Count; i++)
            {
                minStep = Math.Min(minStep, Math.Max(sorted[i].Elevation - sorted[i - 1].Elevation, 1));
            }

            double plot = sorted.Count < 2 ? 40 : Math.Max(64, Math.Min(208, span / minStep * gap));
            double height = plot + (2 * pad);
            double Y(double elevation) => pad + plot - ((elevation - low) / span * plot);

            double lineLeft = 4;
            double lineRight = ThumbWidth - 64;
            double markX = lineRight + 10;
            double tri = 4;

            var lines = new GeometryGroup();
            var workLines = new GeometryGroup();
            var labels = new GeometryGroup();
            var workLabels = new GeometryGroup();
            var basementLabels = new GeometryGroup();
            var mutedLabels = new GeometryGroup();

            // Ground: vùng đất dưới mặt đất (tầng hầm nằm trong) + vạch nâu + gạch đất.
            double groundY = Y(ground);
            if (low < ground - 1)
            {
                drawing.Children.Add(new GeometryDrawing(EarthBrush, null, new RectangleGeometry(new Rect(new Point(0, groundY), new Point(ThumbWidth, height - 2)))));
            }

            var earth = new GeometryGroup();
            earth.Children.Add(new LineGeometry(new Point(0, groundY), new Point(ThumbWidth, groundY)));
            for (double x = 2; x < ThumbWidth - 4; x += 8)
            {
                earth.Children.Add(new LineGeometry(new Point(x, groundY), new Point(x + 4, groundY + 4)));
            }

            drawing.Children.Add(new GeometryDrawing(null, new Pen(GroundBrush, 1.2), earth));

            double lastLabel = double.MaxValue; // y chữ tầng dưới (px) — chữ tầng trên luôn cao hơn ít nhất một dòng
            foreach (BuildingLevel level in sorted)
            {
                double y = Y(level.Elevation);
                bool working = level.Id == workingId;
                bool basement = ProjectRules.IsBasement(sorted, level);
                (working ? workLines : lines).Children.Add(new LineGeometry(new Point(lineLeft, y), new Point(lineRight, y)));

                var triangle = new StreamGeometry();
                using (StreamGeometryContext c = triangle.Open())
                {
                    c.BeginFigure(new Point(markX, y), false, true);
                    c.LineTo(new Point(markX - tri, y - (tri * 1.4)), true, false);
                    c.LineTo(new Point(markX + tri, y - (tri * 1.4)), true, false);
                }

                (working ? workLines : lines).Children.Add(triangle);

                double labelY = Math.Min(y - (font * 0.75), lastLabel - (font + 2)); // tâm chữ trên nét; sát tầng dưới → đẩy lên
                lastLabel = labelY;
                GeometryGroup target = working ? workLabels : basement ? basementLabels : labels;
                target.Children.Add(Text(working ? "● " + level.Name : level.Name, new Point(lineLeft + 2, labelY), font, working, left: true));
                (working ? workLabels : mutedLabels).Children.Add(Text(ProjectRules.FormatCos(level.Elevation), new Point(markX + tri + 3, labelY), font, working, left: true));
            }

            drawing.Children.Add(new GeometryDrawing(null, new Pen(LineBrush, 1), lines));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(WorkingBrush, 1.6), workLines));
            drawing.Children.Add(new GeometryDrawing(TextBrush, null, labels));
            drawing.Children.Add(new GeometryDrawing(LineBrush, null, mutedLabels));
            drawing.Children.Add(new GeometryDrawing(BasementBrush, null, basementLabels));
            drawing.Children.Add(new GeometryDrawing(WorkingBrush, null, workLabels));
            // Khung trong suốt đủ cỡ ảnh: chữ đẩy lên quá mép trên vẫn nằm trong ảnh (DrawingImage lấy theo khung bao).
            drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, Math.Min(0, lastLabel - font), ThumbWidth, height - Math.Min(0, lastLabel - font)))));
            return Done(drawing);
        }

        /// <summary>Rộng ảnh nhỏ (px) — gần bề rộng palette để ảnh hiện gần đúng 1 : 1.</summary>
        public const double ThumbWidth = 250;

        /// <summary>
        /// Ảnh trên THẺ cao độ đã lưu (kiểu C, 15/12 — y như thiết kế): vẽ theo điểm ảnh 66 × 46, mỗi cao độ một nét gạch chấm màu chữ bản vẽ + tam giác rỗng chỉ
        /// xuống ở đầu phải, không chữ (số tầng / chiều cao tầng ở dòng tóm tắt). Khoảng cách theo cao độ thật, hai nét gần nhau giãn tối thiểu 5 px.
        /// </summary>
        public static ImageSource RenderCard(IReadOnlyList<BuildingLevel> levels)
        {
            const double width = 66, height = 46, top = 7, bottom = 41, left = 6, right = 52, tri = 3.2, minGap = 5;
            List<BuildingLevel> sorted = ProjectRules.Sorted(levels ?? Array.Empty<BuildingLevel>());
            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, width, height))));
            if (sorted.Count > 0)
            {
                var ys = new List<double>();
                double low = sorted[0].Elevation, span = Math.Max(sorted[sorted.Count - 1].Elevation - low, 1);
                double usable = sorted.Count < 2 ? 0 : bottom - top - 2; // như thiết kế: cụm nét luôn cao ~30 px, chia theo cao độ thật
                double start = (top + bottom + usable) / 2; // cụm nét nằm giữa ảnh theo chiều đứng
                foreach (BuildingLevel level in sorted)
                {
                    double y = sorted.Count < 2 ? (top + bottom) / 2 : start - ((level.Elevation - low) / span * usable);
                    ys.Add(ys.Count > 0 ? Math.Min(y, ys[ys.Count - 1] - minGap) : y);
                }

                // Giãn tối thiểu đẩy nét trên vượt khung → ép cả cụm vừa khung.
                if (ys.Count > 1 && ys[ys.Count - 1] < top)
                {
                    double y0 = ys[0], k = (y0 - top) / (y0 - ys[ys.Count - 1]);
                    ys = ys.Select(y => y0 - ((y0 - y) * k)).ToList();
                }

                var lines = new GeometryGroup();
                var marks = new GeometryGroup();
                foreach (double y in ys)
                {
                    lines.Children.Add(new LineGeometry(new Point(left, y), new Point(right, y)));
                    var triangle = new StreamGeometry();
                    using (StreamGeometryContext c = triangle.Open())
                    {
                        double x = right + tri + 1.5;
                        c.BeginFigure(new Point(x, y), false, true);
                        c.LineTo(new Point(x - tri, y - (tri * 1.2)), true, false);
                        c.LineTo(new Point(x + tri, y - (tri * 1.2)), true, false);
                    }

                    triangle.Freeze();
                    marks.Children.Add(triangle);
                }

                drawing.Children.Add(new GeometryDrawing(null, new Pen(TextBrush, 0.9) { DashStyle = new DashStyle(new[] { 4.5, 1.8, 1, 1.8 }, 0) }, lines));
                drawing.Children.Add(new GeometryDrawing(null, new Pen(TextBrush, 0.9) { LineJoin = PenLineJoin.Miter }, marks));
            }

            return Done(drawing);
        }

        private static ImageSource Done(DrawingGroup drawing)
        {
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        private static Geometry Text(string value, Point center, double size, bool bold, bool left = false)
        {
            var formatted = new FormattedText(
                value,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                size,
                TextBrush,
                1.0);
            return formatted.BuildGeometry(new Point(left ? center.X : center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
        }

        private static Point P(double x, double y) => new Point(x, -y);

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
