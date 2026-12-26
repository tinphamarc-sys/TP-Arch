using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Ký hiệu cửa THU NHỎ cho danh sách kiểu cửa (góp ý 28/10: tab Cửa theo cách tab Tường — nhìn hình phân biệt nhanh hơn đọc chữ): một đoạn tường có
    /// ô cửa, ký hiệu vẽ bằng chính <see cref="OpeningSymbolGeometry"/> nên giống trên bản vẽ (1 cánh, 2 cánh, trượt, cửa sổ, lỗ thủng). Thu vừa ô, giữ tỷ lệ.
    /// </summary>
    public sealed class DoorTypeSwatch : FrameworkElement
    {
        private const double WallHalf = 100;

        public static readonly DependencyProperty TemplateProperty = DependencyProperty.Register(
            nameof(Template), typeof(OpeningTemplate), typeof(DoorTypeSwatch),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty SymbolProperty = DependencyProperty.Register(
            nameof(Symbol), typeof(string), typeof(DoorTypeSwatch),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Thông số cửa (bề rộng, chi tiết vẽ).</summary>
        public OpeningTemplate? Template
        {
            get => (OpeningTemplate?)GetValue(TemplateProperty);
            set => SetValue(TemplateProperty, value);
        }

        /// <summary>Kiểu ký hiệu (door1, door2, sliding, window…).</summary>
        public string Symbol
        {
            get => (string)GetValue(SymbolProperty);
            set => SetValue(SymbolProperty, value);
        }

        // Không đòi rộng hơn chỗ được cho: đòi hơn thì WPF vẽ theo cỡ đòi rồi cắt mất mép phải / đáy.
        protected override Size MeasureOverride(Size availableSize) => new Size(Math.Min(48, availableSize.Width), Math.Min(22, availableSize.Height));

        protected override void OnRender(DrawingContext dc)
        {
            OpeningTemplate? template = Template;
            double w = ActualWidth;
            double h = ActualHeight;
            if (template is null || w < 8 || h < 6)
            {
                return;
            }

            List<(Point A, Point B)> wall;
            List<(Point A, Point B)> door;
            Rect bounds;
            try
            {
                (wall, door, bounds) = Build(template, Symbol ?? string.Empty);
            }
            catch (ArgumentException)
            {
                return;
            }

            // Thu vừa ô (chừa 1 px), giữ tỷ lệ, căn giữa; trục Y bản vẽ hướng lên → lật.
            double scale = Math.Min((w - 2) / Math.Max(bounds.Width, 1), (h - 2) / Math.Max(bounds.Height, 1));
            double ox = (w - (bounds.Width * scale)) / 2;
            double oy = (h - (bounds.Height * scale)) / 2;
            Point Map(Point p) => new Point(ox + ((p.X - bounds.Left) * scale), oy + ((bounds.Bottom - p.Y) * scale));

            // KHÔNG Freeze bút: brush Tpa.* dùng chung (AGENTS.md mục 8).
            var wallPen = new Pen(TryFindResource("Tpa.TextMuted") as Brush ?? Brushes.Gray, 1);
            var doorPen = new Pen(TryFindResource("Tpa.Text") as Brush ?? Brushes.White, 1);
            foreach ((Point a, Point b) in wall)
            {
                dc.DrawLine(wallPen, Map(a), Map(b));
            }

            foreach ((Point a, Point b) in door)
            {
                dc.DrawLine(doorPen, Map(a), Map(b));
            }
        }

        /// <summary>Nét tường (hai mép + hai má) và nét cửa (cánh, cung chia đoạn, khuôn) theo mm; khung bao gồm mọi nét.</summary>
        private static (List<(Point, Point)> Wall, List<(Point, Point)> Door, Rect Bounds) Build(OpeningTemplate template, string symbol)
        {
            double width = template.Width > 0 ? template.Width : 900;
            double margin = Math.Max(250, width * 0.3);
            double length = width + (2 * margin);
            var frame = new WallPathFrame(new[] { new Vector2(0, 0), new Vector2(length, 0) }, false);
            WallOpening opening = template.CreateOpening(margin + (width / 2), OpeningHinge.Start, OpeningSwing.Left);
            OpeningSymbol shape = OpeningSymbolGeometry.Build(frame, 0, margin, margin + width, WallHalf, -WallHalf, opening, symbol);

            var wall = new List<(Point, Point)>
            {
                (new Point(0, WallHalf), new Point(margin, WallHalf)),
                (new Point(0, -WallHalf), new Point(margin, -WallHalf)),
                (new Point(margin + width, WallHalf), new Point(length, WallHalf)),
                (new Point(margin + width, -WallHalf), new Point(length, -WallHalf)),
                (new Point(margin, WallHalf), new Point(margin, -WallHalf)),
                (new Point(margin + width, WallHalf), new Point(margin + width, -WallHalf)),
            };
            var door = new List<(Point, Point)>();
            foreach (Segment2 line in shape.Lines)
            {
                door.Add((new Point(line.Start.X, line.Start.Y), new Point(line.End.X, line.End.Y)));
            }

            foreach (ArcData arc in shape.Arcs)
            {
                // Cung → 16 đoạn thẳng (ngược chiều kim, toạ độ Y hướng lên) — khỏi lo chiều quét khi lật trục.
                double sweep = arc.EndAngle - arc.StartAngle;
                while (sweep <= 0)
                {
                    sweep += 2 * Math.PI;
                }

                Point previous = At(arc, arc.StartAngle);
                for (int i = 1; i <= 16; i++)
                {
                    Point next = At(arc, arc.StartAngle + (sweep * i / 16));
                    door.Add((previous, next));
                    previous = next;
                }
            }

            if (shape.Block != null && shape.Lines.Count == 0 && shape.Arcs.Count == 0)
            {
                // Block tự vẽ: chỉ khung ô cửa (ảnh block cần AutoCAD).
                door.Add((new Point(margin, WallHalf), new Point(margin + width, -WallHalf)));
                door.Add((new Point(margin, -WallHalf), new Point(margin + width, WallHalf)));
            }

            double minY = -WallHalf, maxY = WallHalf;
            foreach ((Point a, Point b) in door)
            {
                minY = Math.Min(minY, Math.Min(a.Y, b.Y));
                maxY = Math.Max(maxY, Math.Max(a.Y, b.Y));
            }

            return (wall, door, new Rect(0, minY, length, maxY - minY));
        }

        private static Point At(ArcData arc, double angle) =>
            new Point(arc.Center.X + (arc.Radius * Math.Cos(angle)), arc.Center.Y + (arc.Radius * Math.Sin(angle)));
    }
}
