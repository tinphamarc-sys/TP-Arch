using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;

namespace TPArch.UI.Grids
{
    /// <summary>
    /// Ảnh xem trước lưới trục trong form (WPF, vẽ bằng chính Core GridGeometry; toạ độ Y lật lên trên).
    /// Có dim từng nhịp + dim tổng hai phương; trục / nhịp đang chọn trong bảng được tô sáng (vàng, nét đậm).
    /// </summary>
    public static class GridPreview
    {
        private static readonly Brush AxisBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE5, 0x73, 0x73)));
        private static readonly Brush WallBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xF7)));
        private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));
        private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x9E, 0xA7, 0xB3)));
        private static readonly Brush HighlightBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F)));

        /// <param name="highlightVertical">Dòng đang chọn ở bảng trục dọc (−1 = không): 0 = trục đầu; k ≥ 1 = nhịp giữa trục k−1 và k.</param>
        /// <param name="highlightHorizontal">Như trên cho bảng trục ngang.</param>
        public static ImageSource Render(AxisGrid grid, int highlightVertical = -1, int highlightHorizontal = -1)
        {
            AxisGrid local = grid.Clone();
            local.OriginX = 0;
            local.OriginY = 0;
            local.Angle = 0;

            double width = local.Vertical.Skip(1).Sum(a => Math.Max(a.Spacing, 0));
            double height = local.Horizontal.Skip(1).Sum(a => Math.Max(a.Spacing, 0));
            double size = Math.Max(Math.Max(width, height), 1000);
            double radius = size / 28;
            double over = Math.Max(local.Overhang, radius * 4); // đủ chỗ cho 2 hàng dim giữa lưới và bóng tên
            local.Overhang = over;
            local.ClearSideOverhangs(); // ảnh xem trước: thò đều đủ chỗ cho dim minh hoạ
            GridShape shape = GridGeometry.Compute(local, radius);

            IReadOnlyList<double> xs = local.VerticalPositions;
            IReadOnlyList<double> ys = local.HorizontalPositions;
            double xMin = xs.Count > 0 ? xs.Min() : 0;
            double yMin = ys.Count > 0 ? ys.Min() : 0;
            double textSize = radius * 0.85;
            double pen = size / 400;

            var drawing = new DrawingGroup();
            var axes = new GeometryGroup();
            var axesHot = new GeometryGroup();
            var walls = new GeometryGroup();
            var bubbles = new GeometryGroup();
            var bubblesHot = new GeometryGroup();
            var labels = new GeometryGroup();
            var dims = new GeometryGroup();
            var dimsHot = new GeometryGroup();
            var dimText = new GeometryGroup();
            var dimTextHot = new GeometryGroup();

            // Trục: thứ tự Lines = trục dọc trước, rồi trục ngang (GridGeometry).
            int nv = xs.Count;
            for (int i = 0; i < shape.Lines.Count; i++)
            {
                bool hot = i < nv ? IsHotAxis(i, highlightVertical) : IsHotAxis(i - nv, highlightHorizontal);
                Segment2 line = shape.Lines[i];
                (hot ? axesHot : axes).Children.Add(new LineGeometry(P(line.Start), P(line.End)));
            }

            foreach (Segment2 line in shape.WallLines)
            {
                walls.Children.Add(new LineGeometry(P(line.Start), P(line.End)));
            }

            foreach ((Vector2 center, string name) in shape.Bubbles)
            {
                bool hot = IsHotBubble(local, center, name, highlightVertical, highlightHorizontal);
                (hot ? bubblesHot : bubbles).Children.Add(new EllipseGeometry(P(center), radius, radius));
                labels.Children.Add(Text(name, P(center), radius * 1.1, bold: hot, angle: 0));
            }

            // Dim trục dọc (phương X): hàng nhịp sát lưới, hàng tổng ngoài — phía dưới, giữa lưới và bóng tên.
            if (nv >= 2)
            {
                double yRow = yMin - (over * 0.35);
                double yTotal = yMin - (over * 0.7);
                for (int k = 1; k < nv; k++)
                {
                    bool hot = k == highlightVertical;
                    AddDim(hot ? dimsHot : dims, hot ? dimTextHot : dimText, new Vector2(xs[k - 1], yRow), new Vector2(xs[k], yRow), textSize, hot, pen);
                }

                if (nv > 2)
                {
                    AddDim(dims, dimText, new Vector2(xs.First(), yTotal), new Vector2(xs.Last(), yTotal), textSize, false, pen);
                }
            }

            // Dim trục ngang (phương Y): bên trái, chữ xoay dọc.
            int nh = ys.Count;
            if (nh >= 2)
            {
                double xRow = xMin - (over * 0.35);
                double xTotal = xMin - (over * 0.7);
                for (int k = 1; k < nh; k++)
                {
                    bool hot = k == highlightHorizontal;
                    AddDim(hot ? dimsHot : dims, hot ? dimTextHot : dimText, new Vector2(xRow, ys[k - 1]), new Vector2(xRow, ys[k]), textSize, hot, pen);
                }

                if (nh > 2)
                {
                    AddDim(dims, dimText, new Vector2(xTotal, ys.First()), new Vector2(xTotal, ys.Last()), textSize, false, pen);
                }
            }

            drawing.Children.Add(new GeometryDrawing(null, new Pen(AxisBrush, pen) { DashStyle = DashStyles.DashDot }, axes));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(WallBrush, pen * 2.5), walls));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(HighlightBrush, pen * 3), axesHot));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(DimBrush, pen), dims));
            drawing.Children.Add(new GeometryDrawing(DimBrush, null, dimText));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(HighlightBrush, pen * 2.5), dimsHot));
            drawing.Children.Add(new GeometryDrawing(HighlightBrush, null, dimTextHot));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(AxisBrush, pen), bubbles));
            drawing.Children.Add(new GeometryDrawing(Freeze(new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xD5, 0x4F))), new Pen(HighlightBrush, pen * 2.5), bubblesHot));
            drawing.Children.Add(new GeometryDrawing(TextBrush, null, labels));
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        /// <summary>Dòng k được chọn tô sáng trục k (dòng 0 = trục đầu; dòng k ≥ 1 = nhịp k−1..k → trục k).</summary>
        private static bool IsHotAxis(int axis, int highlight) => highlight >= 0 && axis == highlight;

        private static bool IsHotBubble(AxisGrid grid, Vector2 center, string name, int hv, int hh)
        {
            if (hv >= 0 && hv < grid.Vertical.Count && grid.Vertical[hv].Name.Trim() == name
                && Math.Abs(center.X - grid.VerticalPositions[hv]) < 1e-6)
            {
                return true;
            }

            return hh >= 0 && hh < grid.Horizontal.Count && grid.Horizontal[hh].Name.Trim() == name
                && Math.Abs(center.Y - grid.HorizontalPositions[hh]) < 1e-6;
        }

        /// <summary>Đường dim a → b (toạ độ bản vẽ) có gạch chéo 45° hai đầu + số đo đặt phía trên / bên trái đường dim.</summary>
        private static void AddDim(GeometryGroup lines, GeometryGroup texts, Vector2 a, Vector2 b, double textSize, bool bold, double pen)
        {
            double length = a.DistanceTo(b);
            if (length < 1e-6)
            {
                return;
            }

            Vector2 u = (b - a) / length;
            Vector2 n = new Vector2(-u.Y, u.X);
            double tick = textSize * 0.35;
            lines.Children.Add(new LineGeometry(P(a - (u * tick)), P(b + (u * tick))));
            foreach (Vector2 p in new[] { a, b })
            {
                lines.Children.Add(new LineGeometry(P(p - ((u + n) * tick)), P(p + ((u + n) * tick))));
                lines.Children.Add(new LineGeometry(P(p - (n * tick * 1.6)), P(p + (n * tick * 1.6))));
            }

            string value = length.ToString("0.##", CultureInfo.InvariantCulture);
            bool vertical = Math.Abs(u.Y) > Math.Abs(u.X);
            Vector2 mid = (a + b) * 0.5;
            // Chữ phía trên đường dim ngang / bên trái đường dim dọc (đọc từ dưới lên).
            Vector2 at = vertical ? mid + new Vector2(-textSize * 0.75, 0) : mid + new Vector2(0, textSize * 0.75);
            texts.Children.Add(Text(value, P(at), textSize, bold, vertical ? -90 : 0));
        }

        /// <summary>Chữ căn giữa tại <paramref name="center"/> (toạ độ màn hình), xoay <paramref name="angle"/> độ.</summary>
        private static Geometry Text(string text, Point center, double size, bool bold, double angle)
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
                size,
                TextBrush,
                1.0);
            Geometry geometry = formatted.BuildGeometry(new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
            if (Math.Abs(angle) > 1e-9)
            {
                geometry.Transform = new RotateTransform(angle, center.X, center.Y);
            }

            return geometry;
        }

        private static Point P(Vector2 v) => new Point(v.X, -v.Y);

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
