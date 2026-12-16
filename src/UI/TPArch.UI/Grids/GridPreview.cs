using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.UI.Themes;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;

namespace TPArch.UI.Grids
{
    /// <summary>
    /// Ảnh xem trước lưới trục v2 (WPF, vẽ bằng chính Core <see cref="GridLayout"/>; toạ độ Y lật lên trên): trục thẳng / cung, bóng tên, dim từng nhịp
    /// + dim tổng theo TỪNG nhóm song song (dim xiên, <see cref="GridDims"/>). Trục đang chọn tô vàng; chỗ lỗi Kiểm tra lưới khoanh tròn.
    /// </summary>
    public static class GridPreview
    {
        private static readonly Brush AxisBrush = PreviewColors.Axis;
        private static readonly Brush TextBrush = PreviewColors.Ink;
        private static readonly Brush DimBrush = PreviewColors.Dim;
        private static readonly Brush HighlightBrush = PreviewColors.Highlight;
        private static readonly Brush MarkerBrush = PreviewColors.Accent;

        /// <param name="highlight">Mã trục tô sáng (dòng đang chọn trong bảng).</param>
        /// <param name="marker">Chỗ khoanh tròn (lỗi đang chọn ở Kiểm tra lưới), toạ độ lưới.</param>
        public static ImageSource Render(GridSystem system, IReadOnlyCollection<string>? highlight = null, Vector2? marker = null, GridTolerances? tolerances = null) =>
            Build(system, highlight, marker, tolerances, thumbnail: false);

        /// <summary>
        /// Ảnh nhỏ trên tab Trục &amp; Cos (~250 px): chỉ trục + bóng tên, bóng to, nét dày, KHÔNG dim (số nhỏ không đọc được — tổng kích thước ở dòng tóm tắt).
        /// Tỷ lệ chọn để ảnh rộng ~250 px thì bóng ≈ 12 px, chữ ≈ 12 px, nét ≈ 1 px.
        /// </summary>
        public static ImageSource RenderThumbnail(GridSystem system) => Build(system, null, null, null, thumbnail: true);

        /// <summary>
        /// Ảnh trên THẺ lưới đã lưu (kiểu C, 15/12 — y như thiết kế docs/reference/kieu-c/toan-bo-tool.pdf trang Trục &amp; Cos): vẽ theo điểm ảnh 66 × 46, nét trục
        /// gạch chấm màu chữ bản vẽ, bóng tròn nhỏ KHÔNG chữ chỉ ở một đầu, đầu kia thò 2 px. Đầu có bóng = đầu có bóng của lưới thật (phía bóng, quạt đầu ngoài);
        /// bóng cả hai đầu / không bóng → trục đứng đầu trên, trục ngang đầu trái. Trục cung kín (vòng tròn) không bóng. Tên trục đã có ở dòng tóm tắt.
        /// </summary>
        public static ImageSource RenderCard(GridSystem system)
        {
            const double width = 66, height = 46, bubble = 2.6, lead = 2.5, tail = 2;
            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, width, height))));

            GridSystem local = (system ?? new GridSystem()).Clone();
            local.Overhang = 0;
            foreach (GridAxisDef axis in local.Axes)
            {
                axis.StartOverhang = axis.EndOverhang = null;
            }

            GridLayoutResult layout = GridLayout.Compute(local, new GridLayoutOptions { BubbleRadius = 1 }); // bán kính > 0 thì GridLayout mới ghi đầu có bóng
            List<LaidOutAxis> axes = layout.Axes.ToList();
            List<List<Vector2>> curves = axes
                .Select(a => (a.Curve.IsArc ? a.Curve.Tessellate(Math.Max(a.Curve.Length / 400, 1)) : new[] { a.Curve.Start, a.Curve.End }).ToList())
                .ToList();
            List<Vector2> all = curves.SelectMany(c => c).ToList();
            if (all.Count > 0)
            {
                double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
                double near = Math.Max(Math.Max(maxX - minX, maxY - minY), 1) / 200;

                // Chọn đầu có bóng (đưa lên đầu danh sách) + hướng bóng theo điểm ảnh (Y lật).
                var heads = new List<Vector?>();
                for (int i = 0; i < curves.Count; i++)
                {
                    List<Vector2> c = curves[i];
                    Vector2 a = c[0], b = c[c.Count - 1];
                    if (a.DistanceTo(b) < near)
                    {
                        heads.Add(null); // cung kín
                        continue;
                    }

                    // Bóng của lưới thật (GridLayout, theo phía bóng / quạt chỉ đầu ngoài) nằm ở đầu nào thì vẽ ở đầu đó; hai đầu / không bóng → luật trên–trái.
                    int sa = axes[i].Bubbles.Count(p => p.DistanceTo(a) < p.DistanceTo(b));
                    int sb = axes[i].Bubbles.Count - sa;
                    bool vertical = Math.Abs(b.Y - a.Y) > Math.Abs(b.X - a.X);
                    bool headAtStart = (sa == 0) != (sb == 0) ? sa > 0 : vertical ? a.Y >= b.Y : a.X <= b.X;
                    if (!headAtStart)
                    {
                        c.Reverse();
                    }

                    Vector2 d = (c[0] - c[1]).Normalized();
                    heads.Add(new Vector(d.X, -d.Y));
                }

                // Lề từng phía đủ cho bóng thò ra theo hướng của nó; tối thiểu đủ cho đầu thò.
                double reach = lead + (bubble * 2) + 0.6;
                double Margin(Func<Vector, double> along) => Math.Max(tail + 1, heads.Where(h => h.HasValue).Select(h => Math.Max(0, along(h!.Value)) * reach).DefaultIfEmpty(0).Max());
                double mL = Margin(v => -v.X), mR = Margin(v => v.X), mT = Margin(v => -v.Y), mB = Margin(v => v.Y);
                double scale = Math.Min((width - mL - mR) / Math.Max(maxX - minX, 1), (height - mT - mB) / Math.Max(maxY - minY, 1));
                double offX = mL + ((width - mL - mR - ((maxX - minX) * scale)) / 2);
                double offY = mT + ((height - mT - mB - ((maxY - minY) * scale)) / 2);
                Point Px(Vector2 v) => new Point(offX + ((v.X - minX) * scale), offY + ((maxY - v.Y) * scale));

                var lines = new GeometryGroup();
                var bubbles = new GeometryGroup();
                for (int i = 0; i < curves.Count; i++)
                {
                    List<Point> pts = curves[i].Select(Px).ToList();
                    if (heads[i] is Vector headDir)
                    {
                        Vector tailDir = pts[pts.Count - 1] - pts[pts.Count - 2];
                        tailDir.Normalize();
                        pts[pts.Count - 1] += tailDir * tail;
                        Point head = pts[0] + (headDir * lead);
                        pts.Insert(0, head);
                        bubbles.Children.Add(new EllipseGeometry(head + (headDir * bubble), bubble, bubble));
                    }

                    var figure = new PathFigure { StartPoint = pts[0], IsClosed = false, IsFilled = false };
                    figure.Segments.Add(new PolyLineSegment(pts.Skip(1), true));
                    var path = new PathGeometry();
                    path.Figures.Add(figure);
                    lines.Children.Add(path);
                }

                drawing.Children.Add(new GeometryDrawing(null, new Pen(TextBrush, 0.9) { DashStyle = new DashStyle(new[] { 4.5, 1.8, 1, 1.8 }, 0) }, lines));
                drawing.Children.Add(new GeometryDrawing(null, new Pen(TextBrush, 0.9), bubbles));
            }

            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        private static ImageSource Build(GridSystem system, IReadOnlyCollection<string>? highlight, Vector2? marker, GridTolerances? tolerances, bool thumbnail)
        {
            var hot = new HashSet<string>(highlight ?? Array.Empty<string>());
            GridTolerances tol = tolerances ?? new GridTolerances();
            GridSystem local = (system ?? new GridSystem()).Clone();

            GridLayoutResult first = GridLayout.Compute(local, new GridLayoutOptions { Tolerances = tol });
            double size = first.Bounds is null ? 1000 : Math.Max(Math.Max(first.Bounds.Width, first.Bounds.Height), 1000);
            double radius = thumbnail ? ThumbRadius(first, size) : size / 28;
            double over = thumbnail ? radius * 1.2 : Math.Max(local.Overhang, radius * 4); // ảnh lớn: đủ chỗ cho 2 hàng dim giữa lưới và bóng tên
            local.Overhang = over;
            foreach (GridAxisDef axis in local.Axes)
            {
                axis.StartOverhang = axis.EndOverhang = null; // ảnh xem trước: thò đều đủ chỗ cho dim minh hoạ
            }

            GridLayoutResult layout = GridLayout.Compute(local, new GridLayoutOptions { BubbleRadius = radius, Tolerances = tol });
            double textSize = radius * 0.85;
            double pen = thumbnail ? size / 170 : size / 400;

            var axes = new GeometryGroup();
            var axesHot = new GeometryGroup();
            var bubbles = new GeometryGroup();
            var bubblesHot = new GeometryGroup();
            var labels = new GeometryGroup();
            var dims = new GeometryGroup();
            var dimsHot = new GeometryGroup();
            var dimText = new GeometryGroup();
            var dimTextHot = new GeometryGroup();
            var marks = new GeometryGroup();

            foreach (LaidOutAxis axis in layout.Axes)
            {
                bool isHot = hot.Contains(axis.Id);
                (isHot ? axesHot : axes).Children.Add(Curve(axis.Curve, size));
                foreach (Segment2 leader in axis.Leaders)
                {
                    (isHot ? axesHot : axes).Children.Add(new LineGeometry(P(leader.Start), P(leader.End)));
                }

                foreach (Vector2 center in axis.Bubbles)
                {
                    (isHot ? bubblesHot : bubbles).Children.Add(new EllipseGeometry(P(center), radius, radius));
                    labels.Children.Add(Text(axis.Name.Trim(), P(center), radius * (thumbnail ? 1.05 : 1.1), isHot || thumbnail, 0));
                }
            }

            if (thumbnail)
            {
                return Finish(layout, axes, axesHot, bubbles, bubblesHot, labels, dims, dimsHot, dimText, dimTextHot, marks, pen, thumbnail);
            }

            // Dim theo nhóm song song: hàng nhịp sát lưới, hàng tổng ngoài — phía đầu trục, giữa lưới và bóng tên.
            foreach (GridDimChain chain in GridDims.Chains(local, layout, over * 0.65))
            {
                for (int k = 1; k < chain.Points.Count; k++)
                {
                    bool isHot = hot.Contains(chain.AxisIds[k]);
                    AddDim(isHot ? dimsHot : dims, isHot ? dimTextHot : dimText, chain.Points[k - 1], chain.Points[k], textSize, isHot, pen);
                }
            }

            foreach (GridDimChain chain in GridDims.Chains(local, layout, over * 0.3).Where(c => c.Points.Count > 2))
            {
                AddDim(dims, dimText, chain.Points[0], chain.Points[chain.Points.Count - 1], textSize, false, pen);
            }

            // Quạt / cung (G4): dim góc trên cung ngoài, dim bán kính dọc tia đầu.
            foreach (FanDim fan in AnnotationRules.FanDims(local, over * 0.35))
            {
                if (fan.Angular)
                {
                    double r = fan.A.DistanceTo(fan.Center);
                    double sweep = Angles.Normalize((fan.B - fan.Center).Angle - (fan.A - fan.Center).Angle);
                    dims.Children.Add(Curve(Curve2.Arc(fan.Center, r, (fan.A - fan.Center).Angle, sweep), size));
                    Vector2 outward = (fan.At - fan.Center).Normalized();
                    double turn = Angles.ToDegrees(outward.Angle) - 90;
                    turn = turn <= -90 ? turn + 180 : turn > 90 ? turn - 180 : turn;
                    string value = fan.Value.ToString("0.#", CultureInfo.InvariantCulture) + "°";
                    dimText.Children.Add(Text(value, P(fan.At + (outward * (textSize * 0.75))), textSize, false, -turn));
                }
                else
                {
                    Vector2 shift = fan.At - ((fan.A + fan.B) * 0.5);
                    AddDim(dims, dimText, fan.A + shift, fan.B + shift, textSize, false, pen);
                }
            }

            if (marker.HasValue)
            {
                marks.Children.Add(new EllipseGeometry(P(marker.Value), radius * 1.6, radius * 1.6));
            }

            return Finish(layout, axes, axesHot, bubbles, bubblesHot, labels, dims, dimsHot, dimText, dimTextHot, marks, pen, thumbnail);
        }

        private static ImageSource Finish(GridLayoutResult layout, GeometryGroup axes, GeometryGroup axesHot, GeometryGroup bubbles, GeometryGroup bubblesHot, GeometryGroup labels,
            GeometryGroup dims, GeometryGroup dimsHot, GeometryGroup dimText, GeometryGroup dimTextHot, GeometryGroup marks, double pen, bool thumbnail)
        {
            var drawing = new DrawingGroup();
            // Ảnh nhỏ: gạch dài hơn để nét trục không vụn thành chấm.
            DashStyle dash = thumbnail ? new DashStyle(new[] { 8.0, 2.5, 1.5, 2.5 }, 0) : DashStyles.DashDot;
            drawing.Children.Add(new GeometryDrawing(null, new Pen(AxisBrush, pen) { DashStyle = dash }, axes));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(HighlightBrush, pen * 3), axesHot));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(DimBrush, pen), dims));
            drawing.Children.Add(new GeometryDrawing(DimBrush, null, dimText));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(HighlightBrush, pen * 2.5), dimsHot));
            drawing.Children.Add(new GeometryDrawing(HighlightBrush, null, dimTextHot));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(AxisBrush, thumbnail ? pen * 1.3 : pen), bubbles));
            drawing.Children.Add(new GeometryDrawing(Freeze(new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xD5, 0x4F))), new Pen(HighlightBrush, pen * 2.5), bubblesHot));
            drawing.Children.Add(new GeometryDrawing(TextBrush, null, labels));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(MarkerBrush, pen * 3), marks));
            if (layout.Axes.Count == 0)
            {
                // Lưới trống: khung rỗng để ảnh vẫn có kích thước.
                drawing.Children.Add(new GeometryDrawing(null, new Pen(Brushes.Transparent, pen), new RectangleGeometry(thumbnail ? new Rect(0, -300, 1000, 300) : new Rect(0, -1000, 1000, 1000))));
            }

            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        /// <summary>Bóng ảnh nhỏ: to (size / 14) nhưng không quá nửa khoảng hai đầu trục gần nhất — lưới dày không thành chùm bóng chồng nhau (nhỏ nhất size / 40).</summary>
        private static double ThumbRadius(GridLayoutResult layout, double size)
        {
            double nearest = double.MaxValue;
            List<LaidOutAxis> axes = layout.Axes.ToList();
            for (int i = 0; i < axes.Count; i++)
            {
                for (int j = i + 1; j < axes.Count; j++)
                {
                    foreach (double d in new[] { axes[i].Curve.Start.DistanceTo(axes[j].Curve.Start), axes[i].Curve.End.DistanceTo(axes[j].Curve.End) })
                    {
                        if (d > size / 1000)
                        {
                            nearest = Math.Min(nearest, d); // đầu trùng nhau (tâm quạt) không có bóng — bỏ qua
                        }
                    }
                }
            }

            return Math.Max(size / 40, Math.Min(size / 14, nearest * 0.45));
        }

        private static Geometry Curve(Curve2 curve, double size)
        {
            if (!curve.IsArc)
            {
                return new LineGeometry(P(curve.Start), P(curve.End));
            }

            IReadOnlyList<Vector2> points = curve.Tessellate(Math.Max(size / 2000, 1));
            var figure = new PathFigure { StartPoint = P(points[0]), IsClosed = false, IsFilled = false };
            figure.Segments.Add(new PolyLineSegment(points.Skip(1).Select(P), true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }

        /// <summary>Đường dim a → b (toạ độ bản vẽ, phương bất kỳ) có gạch chéo 45° hai đầu + số đo phía "trên" đường dim (chữ luôn đọc xuôi).</summary>
        private static void AddDim(GeometryGroup lines, GeometryGroup texts, Vector2 a, Vector2 b, double textSize, bool bold, double pen)
        {
            double length = a.DistanceTo(b);
            if (length < 1e-6)
            {
                return;
            }

            Vector2 u = (b - a) / length;
            Vector2 n = u.PerpendicularLeft();
            double tick = textSize * 0.35;
            lines.Children.Add(new LineGeometry(P(a - (u * tick)), P(b + (u * tick))));
            foreach (Vector2 p in new[] { a, b })
            {
                lines.Children.Add(new LineGeometry(P(p - ((u + n) * tick)), P(p + ((u + n) * tick))));
                lines.Children.Add(new LineGeometry(P(p - (n * tick * 1.6)), P(p + (n * tick * 1.6))));
            }

            // Chữ đọc xuôi: phương chữ trong (−90°, 90°]; chữ đặt về bên trái phương chữ (trên đường dim ngang, trái đường dim đứng).
            double degrees = Angles.ToDegrees(Math.Atan2(u.Y, u.X));
            Vector2 textU = u;
            if (degrees <= -90 + 1e-9 || degrees > 90 + 1e-9)
            {
                degrees = degrees > 0 ? degrees - 180 : degrees + 180;
                textU = u * -1;
            }

            Vector2 at = ((a + b) * 0.5) + (textU.PerpendicularLeft() * (textSize * 0.75));
            string value = length.ToString("0.##", CultureInfo.InvariantCulture);
            texts.Children.Add(Text(value, P(at), textSize, bold, -degrees));
        }

        /// <summary>Chữ căn giữa tại <paramref name="center"/> (toạ độ màn hình), xoay <paramref name="angle"/> độ (chiều kim đồng hồ trên màn hình).</summary>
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
