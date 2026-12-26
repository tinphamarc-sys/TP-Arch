using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Hatching;

namespace TPArch.UI.Hatching
{
    /// <summary>
    /// Vẽ hoa văn hatch THU NHỎ trong hình của kiểu tường, bảng nhỏ…: đúng mẫu hatch của vật liệu (file .pat của AutoCAD, chưa đọc được thì mẫu dự phòng cùng tên), khoảng nét ép về vài px
    /// để đọc ra "hoa văn" — không theo tỷ lệ bản vẽ, giống bảng chọn hatch.
    /// </summary>
    public static class HatchPatternGeometry
    {
        /// <summary>Khoảng cách nét điển hình trên hình (px).</summary>
        public const double DefaultSpacing = 4.5;

        private static readonly Dictionary<string, Geometry?> Cache = new Dictionary<string, Geometry?>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Phủ mẫu lên <paramref name="bounds"/>, cắt theo <paramref name="clip"/>. Tên rỗng = không vẽ; SOLID = tô đặc; mẫu lạ = gạch chéo đơn.</summary>
        public static void Draw(DrawingContext context, Geometry clip, Rect bounds, string? pattern, Brush ink, double thickness = 0.75, double spacing = DefaultSpacing)
        {
            string name = (pattern ?? string.Empty).Trim();
            if (name.Length == 0 || bounds.Width < 1 || bounds.Height < 1)
            {
                return;
            }

            if (string.Equals(name, "SOLID", StringComparison.OrdinalIgnoreCase))
            {
                context.DrawGeometry(ink, null, clip);
                return;
            }

            int size = (int)Math.Ceiling(Math.Max(bounds.Width, bounds.Height)) + 1;
            Geometry? geometry = Of(name, size, spacing);
            var pen = new Pen(ink, thickness);
            context.PushClip(clip);
            if (geometry is null)
            {
                for (double x = bounds.Left - bounds.Height; x < bounds.Right; x += 4)
                {
                    context.DrawLine(pen, new Point(x, bounds.Bottom), new Point(x + bounds.Height, bounds.Top));
                }
            }
            else
            {
                context.PushTransform(new TranslateTransform(bounds.Left, bounds.Top));
                context.DrawGeometry(null, pen, geometry);
                context.Pop();
            }

            context.Pop();
        }

        /// <summary>Nét của mẫu trong ô vuông <paramref name="size"/> px (nhớ theo tên + cỡ); null nếu không có định nghĩa mẫu.</summary>
        public static Geometry? Of(string name, int size, double spacing = DefaultSpacing)
        {
            string key = name + "|" + size + "|" + spacing + "|" + HatchPreviewCache.IsLoaded;
            if (Cache.TryGetValue(key, out Geometry? cached))
            {
                return cached;
            }

            Geometry? result = null;
            HatchPattern? pattern = HatchPreviewCache.Find(name);
            if (pattern != null && pattern.Families.Count > 0)
            {
                double unit = HatchPreviewGeometry.SuggestWindow(pattern) / 8;
                double k = spacing / Math.Max(unit, Tolerance.Unit);
                List<Segment2> segments = HatchPreviewGeometry.Generate(pattern, size / k);
                var stream = new StreamGeometry();
                using (StreamGeometryContext context = stream.Open())
                {
                    foreach (Segment2 s in segments)
                    {
                        // Trục Y của WPF hướng xuống → lật Y để giống AutoCAD.
                        context.BeginFigure(new Point(s.Start.X * k, size - (s.Start.Y * k)), false, false);
                        context.LineTo(new Point(s.End.X * k, size - (s.End.Y * k)), true, false);
                    }
                }

                stream.Freeze();
                result = segments.Count > 0 ? stream : null;
            }

            Cache[key] = result;
            return result;
        }
    }
}
