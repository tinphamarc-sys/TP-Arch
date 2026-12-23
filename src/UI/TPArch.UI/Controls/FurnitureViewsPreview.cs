using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Ba mặt của món đồ CÙNG LÚC, cùng tỷ lệ, xếp như hình chiếu (spec furniture-free-place "NÂNG CAO"): mặt đứng trên trái, mặt bên cạnh phải (chung đường sàn), mặt bằng dưới mặt đứng (chung bề rộng,
    /// lưng tường ở trên). Mỗi số đo ghi một lần; ô số đang sửa (<see cref="ActiveField"/>) sáng cam; bấm thẳng vào số → <see cref="FieldPicked"/>. Không viền bao quanh hình.
    /// </summary>
    public sealed class FurnitureViewsPreview : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty = Register(nameof(Kind), typeof(string), string.Empty);

        public static readonly DependencyProperty ItemWidthProperty = Register(nameof(ItemWidth), typeof(double), 0.0);

        public static readonly DependencyProperty ItemDepthProperty = Register(nameof(ItemDepth), typeof(double), 0.0);

        public static readonly DependencyProperty ItemHeightProperty = Register(nameof(ItemHeight), typeof(double), 0.0);

        public static readonly DependencyProperty ElevationProperty = Register(nameof(Elevation), typeof(double), 0.0);

        public static readonly DependencyProperty ClearProperty = Register(nameof(Clear), typeof(double), 0.0);

        public static readonly DependencyProperty MiddleProperty = Register(nameof(Middle), typeof(double), 0.0);

        public static readonly DependencyProperty MirroredProperty = Register(nameof(Mirrored), typeof(bool), false);

        public static readonly DependencyProperty ActiveFieldProperty = Register(nameof(ActiveField), typeof(string), string.Empty);

        private const double FontSize = 10;

        private readonly List<(Rect Area, string Field)> _numbers = new List<(Rect Area, string Field)>();

        /// <summary>Bấm vào một số trên hình (mã ô: W, D, H, E, C, M).</summary>
        public event EventHandler<string>? FieldPicked;

        /// <summary>Mã hình dựng sẵn; rỗng (block) → khối hộp.</summary>
        public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }

        public double ItemWidth { get => (double)GetValue(ItemWidthProperty); set => SetValue(ItemWidthProperty, value); }

        public double ItemDepth { get => (double)GetValue(ItemDepthProperty); set => SetValue(ItemDepthProperty, value); }

        public double ItemHeight { get => (double)GetValue(ItemHeightProperty); set => SetValue(ItemHeightProperty, value); }

        public double Elevation { get => (double)GetValue(ElevationProperty); set => SetValue(ElevationProperty, value); }

        public double Clear { get => (double)GetValue(ClearProperty); set => SetValue(ClearProperty, value); }

        public double Middle { get => (double)GetValue(MiddleProperty); set => SetValue(MiddleProperty, value); }

        public bool Mirrored { get => (bool)GetValue(MirroredProperty); set => SetValue(MirroredProperty, value); }

        public string ActiveField { get => (string)GetValue(ActiveFieldProperty); set => SetValue(ActiveFieldProperty, value); }

        protected override Size MeasureOverride(Size availableSize) =>
            new Size(double.IsInfinity(availableSize.Width) ? 280 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 204 : availableSize.Height);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = Hit(e.GetPosition(this)) != null ? Cursors.Hand : null;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (Hit(e.GetPosition(this)) is string field)
            {
                e.Handled = true;
                FieldPicked?.Invoke(this, field);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            _numbers.Clear();
            Brush ground = Brush("Tpa.Preview.Background");
            dc.DrawRoundedRectangle(ground, null, new Rect(0, 0, ActualWidth, ActualHeight), 5, 5);
            double w = ItemWidth, d = ItemDepth, h = Math.Max(ItemHeight, 0), e = Math.Max(Elevation, 0), clear = Math.Max(Clear, 0), middle = Math.Max(Middle, 0);
            if (ActualWidth < 80 || ActualHeight < 80 || w <= 0 || d <= 0)
            {
                return;
            }

            const double Left = 38, Top = 18, Right = 12, Gap = 24, Under = 22;
            double bottom = middle > 0 ? 18 : 8, reach = Math.Max(w / 2, middle);
            // Ghế kéo ra (bàn ăn, bàn làm việc) nằm ngoài rộng × sâu: mặt bằng chừa đủ chỗ, vùng trống tính từ mép ngoài cùng như lúc rê.
            double deep = string.IsNullOrEmpty(Kind) ? d : Math.Max(d, FurnitureBox.Of(FurnitureRules.Shape(Kind, w, d)).Y1);
            double k = Math.Min((ActualWidth - Left - Right - Gap) / (reach + (w / 2) + d), (ActualHeight - Top - Under - bottom) / (e + h + deep + clear));
            if (!(k > 0))
            {
                return;
            }

            double cx = Left + ((ActualWidth - Left - Right - Gap - ((reach + (w / 2) + d) * k)) / 2) + (reach * k);
            double floor = Top + ((ActualHeight - Top - Under - bottom - ((e + h + deep + clear) * k)) / 2) + ((e + h) * k);
            double wall = floor + Under, x0 = cx - (w * k / 2), x1 = cx + (w * k / 2), side = x1 + Gap, front = wall + (deep * k), foot = floor - (e * k), head = foot - (h * k);
            double sx = Mirrored ? k : -k; // nhìn từ trong phòng ra tường: trái ↔ phải ngược với mặt bằng của khối

            Brush ink = Brush("Tpa.Preview.Ink"), dim = Brush("Tpa.Preview.Dim"), hot = Brush("Tpa.Preview.Accent");
            var thin = new Pen(dim, 0.7);
            Pen Faint(double thickness, DashStyle? dashes = null)
            {
                Brush b = dim.CloneCurrentValue();
                b.Opacity = 0.55;
                return new Pen(b, thickness) { DashStyle = dashes ?? DashStyles.Solid };
            }

            // Nền: sàn chung của mặt đứng + mặt bên, tường sau mặt bên, tường lưng của mặt bằng.
            Pen back = Faint(1);
            dc.DrawLine(back, new Point(Math.Min(x0, cx - (middle * k)) - 6, floor), new Point(side + (d * k) + 8, floor));
            dc.DrawLine(back, new Point(side, floor), new Point(side, head - 6));
            dc.DrawLine(back, new Point(Math.Min(x0, cx - (middle * k)) - (middle > 0 ? 0 : 6), wall), new Point(x1 + 6, wall));

            if (clear > 0)
            {
                Brush zone = Brush("Tpa.Preview.Basement").CloneCurrentValue();
                zone.Opacity = 0.14;
                dc.DrawRectangle(zone, null, new Rect(x0, front, x1 - x0, clear * k));
                dc.DrawLine(new Pen(Brush("Tpa.Preview.Basement"), 1) { DashStyle = DashStyles.Dash }, new Point(x0, front + (clear * k)), new Point(x1, front + (clear * k)));
            }

            var pen = new Pen(ink, 1);
            Draw(dc, pen, FurnitureView.Front, p => new Point(cx + (p.X * sx), foot - (p.Y * k)));
            Draw(dc, pen, FurnitureView.Side, p => new Point(side + (p.X * k), foot - (p.Y * k)));
            Draw(dc, pen, FurnitureView.Plan, p => new Point(cx + (p.X * sx), wall + (p.Y * k)));

            void Number(string field, double value, Point a, Point b, bool beside)
            {
                bool active = ActiveField == field;
                Pen line = active ? new Pen(hot, 1) : thin;
                dc.DrawLine(line, a, b);
                bool vertical = Math.Abs(a.X - b.X) < 0.01;
                foreach (Point end in new[] { a, b })
                {
                    dc.DrawLine(line, vertical ? new Point(end.X - 2.5, end.Y) : new Point(end.X, end.Y - 2.5), vertical ? new Point(end.X + 2.5, end.Y) : new Point(end.X, end.Y + 2.5));
                }

                var text = new FormattedText(value.ToString("0.#", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"),
                    FontSize, active ? hot : dim, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                Point at = !vertical ? new Point(((a.X + b.X) / 2) - (text.Width / 2), a.Y - (text.Height / 2))
                    : new Point(beside ? a.X + 5 : a.X - 5 - text.Width, ((a.Y + b.Y) / 2) - (text.Height / 2));
                if (!vertical)
                {
                    dc.DrawRectangle(ground, null, new Rect(at.X - 2, at.Y, text.Width + 4, text.Height));
                }

                dc.DrawText(text, at);
                _numbers.Add((new Rect(at.X - 5, at.Y - 3, text.Width + 10, text.Height + 6), field));
            }

            Number("W", w, new Point(x0, head - 9), new Point(x1, head - 9), false);
            if (h > 0)
            {
                Number("H", h, new Point(x0 - 7, head), new Point(x0 - 7, foot), false);
            }

            if (e > 0)
            {
                Number("E", e, new Point(x0 - 7, foot), new Point(x0 - 7, floor), false);
            }

            Number("D", d, new Point(side, floor + 10), new Point(side + (d * k), floor + 10), false);
            if (clear > 0)
            {
                Number("C", clear, new Point(x1 + 7, front), new Point(x1 + 7, front + (clear * k)), true);
            }

            if (middle > 0)
            {
                double y = front + (clear * k) + 9, sideWall = cx - (middle * k);
                dc.DrawLine(back, new Point(sideWall, wall), new Point(sideWall, y + 3)); // tường bên
                dc.DrawLine(Faint(0.7, DashStyles.DashDot), new Point(cx, wall), new Point(cx, y + 3));
                Number("M", middle, new Point(sideWall, y), new Point(cx, y), false);
            }
        }

        private void Draw(DrawingContext dc, Pen pen, FurnitureView view, Func<Vector2, Point> map)
        {
            double w = ItemWidth, d = ItemDepth, h = Math.Max(ItemHeight, 1);
            FurnitureShape shape;
            if (string.IsNullOrEmpty(Kind))
            {
                shape = new FurnitureShape();
                shape.Rect(view == FurnitureView.Side ? 0 : -w / 2, 0, view == FurnitureView.Side ? d : w / 2, view == FurnitureView.Plan ? d : h);
            }
            else
            {
                shape = FurnitureFigures.Of(Kind, view, w, d, h);
            }

            foreach ((IReadOnlyList<Vector2> points, bool closed) in shape.Strokes())
            {
                var geometry = new StreamGeometry();
                using (StreamGeometryContext g = geometry.Open())
                {
                    g.BeginFigure(map(points[0]), false, closed);
                    for (int i = 1; i < points.Count; i++)
                    {
                        g.LineTo(map(points[i]), true, true);
                    }
                }

                dc.DrawGeometry(null, pen, geometry);
            }
        }

        private string? Hit(Point p)
        {
            foreach ((Rect area, string field) in _numbers)
            {
                if (area.Contains(p))
                {
                    return field;
                }
            }

            return null;
        }

        private Brush Brush(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

        private static DependencyProperty Register(string name, Type type, object value) => DependencyProperty.Register(
            name, type, typeof(FurnitureViewsPreview), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
    }
}
