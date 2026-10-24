using System;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Ảnh xem trước model cửa (WPF, không cần AutoCAD): một đoạn tường thẳng dày 200 có ô cửa, ký hiệu vẽ bằng chính
    /// <see cref="OpeningSymbolGeometry"/> nên giống hệt trên bản vẽ. Block tự vẽ chỉ hiện khung + chữ (ảnh block cần AutoCAD).
    /// </summary>
    internal static class DoorPreview
    {
        private static readonly Brush WallBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xB8, 0xC0, 0xCC)));
        private static readonly Brush DoorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xF7)));
        private static readonly Brush BlockBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xB7, 0x4D)));

        public static ImageSource Render(DoorModel model, string symbol)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            double width = model.Width > 0 ? model.Width : 900;
            double margin = Math.Max(300, width * 0.3);
            double length = width + (2 * margin);
            const double half = 100;
            var frame = new WallPathFrame(new[] { new Vector2(0, 0), new Vector2(length, 0) }, false);

            WallOpening opening = model.ToTemplate().CreateOpening(margin + (width / 2), OpeningHinge.Start, OpeningSwing.Left);
            OpeningSymbol shape = OpeningSymbolGeometry.Build(frame, 0, margin, margin + width, half, -half, opening, symbol);

            var wall = new GeometryGroup();
            AddLine(wall, 0, half, margin, half);
            AddLine(wall, 0, -half, margin, -half);
            AddLine(wall, margin + width, half, length, half);
            AddLine(wall, margin + width, -half, length, -half);
            AddLine(wall, margin, half, margin, -half);
            AddLine(wall, margin + width, half, margin + width, -half);

            var door = new GeometryGroup();
            foreach (Segment2 line in shape.Lines)
            {
                AddLine(door, line.Start.X, line.Start.Y, line.End.X, line.End.Y);
            }

            foreach (ArcData arc in shape.Arcs)
            {
                door.Children.Add(Arc(arc));
            }

            // Khung giới hạn cố định để ảnh không "nhảy" khi đổi góc mở: cao = bề rộng (cánh mở 90°) + bề dày tường.
            double top = half + width + 50;
            var bounds = new RectangleGeometry(new Rect(0, -half - 50, length, top + half + 50));

            double thickness = length / 160;
            var drawing = new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Brushes.Transparent, null, bounds));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(WallBrush, thickness), wall));
            drawing.Children.Add(new GeometryDrawing(null, new Pen(model.Style.HasBlock ? BlockBrush : DoorBrush, thickness), door));
            drawing.Transform = new ScaleTransform(1, -1);
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        private static void AddLine(GeometryGroup group, double x1, double y1, double x2, double y2) =>
            group.Children.Add(new LineGeometry(new Point(x1, y1), new Point(x2, y2)));

        /// <summary>Cung ngược chiều kim đồng hồ (toạ độ Y hướng lên) → ArcSegment trước khi lật trục Y.</summary>
        private static Geometry Arc(ArcData arc)
        {
            double sweep = arc.EndAngle - arc.StartAngle;
            while (sweep <= 0)
            {
                sweep += 2 * Math.PI;
            }

            var start = new Point(arc.Center.X + (arc.Radius * Math.Cos(arc.StartAngle)), arc.Center.Y + (arc.Radius * Math.Sin(arc.StartAngle)));
            var end = new Point(arc.Center.X + (arc.Radius * Math.Cos(arc.EndAngle)), arc.Center.Y + (arc.Radius * Math.Sin(arc.EndAngle)));
            var figure = new PathFigure { StartPoint = start, IsClosed = false, IsFilled = false };
            figure.Segments.Add(new ArcSegment(end, new Size(arc.Radius, arc.Radius), 0, sweep > Math.PI, SweepDirection.Clockwise, true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
