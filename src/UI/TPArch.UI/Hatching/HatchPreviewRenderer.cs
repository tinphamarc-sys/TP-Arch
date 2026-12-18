using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Hatching;

namespace TPArch.UI.Hatching
{
    /// <summary>
    /// Vẽ ảnh xem trước một mẫu hatch (nét sáng trên nền tối, giống bảng chọn hatch của AutoCAD).
    /// Mọi đối tượng được Freeze → gọi được từ luồng nền (<see cref="HatchPreviewCache.WarmUpAsync"/>).
    /// </summary>
    public static class HatchPreviewRenderer
    {
        private static readonly Brush Background = Freeze(new SolidColorBrush(Color.FromRgb(0x23, 0x27, 0x2E)));
        private static readonly Brush Ink = Freeze(new SolidColorBrush(Color.FromRgb(0xE6, 0xE6, 0xE6)));

        public static ImageSource Render(HatchPattern pattern) => Render(pattern, null);

        /// <summary>Vẽ ảnh với màu nét riêng (ô vật liệu: màu layer khi ByLayer, màu riêng khi người dùng chọn); null = nét sáng mặc định.</summary>
        public static ImageSource Render(HatchPattern pattern, Color? ink)
        {
            if (pattern is null)
            {
                throw new ArgumentNullException(nameof(pattern));
            }

            Brush inkBrush = ink.HasValue ? Freeze(new SolidColorBrush(ink.Value)) : Ink;

            double size = HatchPreviewGeometry.SuggestWindow(pattern);
            var bounds = new Rect(0, 0, size, size);
            var drawing = new DrawingGroup { ClipGeometry = new RectangleGeometry(bounds) };

            if (pattern.IsSolid)
            {
                drawing.Children.Add(new GeometryDrawing(inkBrush, null, new RectangleGeometry(bounds)));
            }
            else
            {
                drawing.Children.Add(new GeometryDrawing(Background, null, new RectangleGeometry(bounds)));
                // StreamGeometry nhẹ hơn nhiều so với hàng nghìn LineGeometry → mở bảng chọn nhanh.
                var lines = new StreamGeometry();
                List<Segment2> segments = HatchPreviewGeometry.Generate(pattern, size);
                using (StreamGeometryContext context = lines.Open())
                {
                    foreach (Segment2 s in segments)
                    {
                        // Trục Y của WPF hướng xuống → lật Y để ảnh giống trong AutoCAD.
                        context.BeginFigure(new Point(s.Start.X, size - s.Start.Y), false, false);
                        context.LineTo(new Point(s.End.X, size - s.End.Y), true, false);
                    }
                }

                lines.Freeze();

                var pen = new Pen(inkBrush, size / 48) { StartLineCap = PenLineCap.Square, EndLineCap = PenLineCap.Square };
                pen.Freeze();
                drawing.Children.Add(new GeometryDrawing(null, pen, lines));
            }

            drawing.Freeze();
            var image = new DrawingImage(drawing);
            image.Freeze();
            return image;
        }

        private static Brush Freeze(Brush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
