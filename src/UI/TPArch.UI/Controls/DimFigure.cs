using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Figures;
using TPArch.Core.Interop;
using TPArch.UI.Hatching;
using TPArch.UI.Themes;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Hình của đối tượng với SỐ GÕ THẲNG TRÊN DIM (spec docs/specs/ui/draw-any-view.md mục 4; người dùng 24/12: "nhìn vào là thao tác nhanh"): bảng nhỏ không còn cột nhãn – ô số.
    /// Bấm vào số → gõ → Enter (hoặc bấm chỗ khác) là áp; Tab = số kế; Esc = trả số cũ. Rê chuột / đang gõ số nào thì dim của số đó sáng cam. Nền tối như vùng vẽ AutoCAD ở cả hai
    /// giao diện. Chỉ hiển thị + báo <see cref="NumberChanged"/>; hình dựng ở Core (<see cref="Core.Figures.Figure"/>).
    /// </summary>
    public sealed class DimFigure : Panel
    {
        public static readonly DependencyProperty FigureProperty = DependencyProperty.Register(
            nameof(Figure), typeof(Figure), typeof(DimFigure),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((DimFigure)d).Load()));

        private const double BoxHeight = 20;
        private const double Pad = 7;
        private const double MaxScale = 1.2;
        private const double MinScale = 0.4;

        private static readonly Brush Faint = Fade(PreviewColors.Dim, 0.1);
        private static readonly Brush FaintLine = Fade(PreviewColors.Dim, 0.5);
        private static readonly Brush MainFill = Fade(PreviewColors.Ink, 0.12);
        private static readonly Brush HatchInk = Fade(PreviewColors.Ink, 0.42);
        private static readonly Brush LayerFill = Fade(PreviewColors.Dim, 0.24);
        private static readonly Brush DimInk = Fade(PreviewColors.Dim, 0.8);

        private readonly Dictionary<string, TextBox> _boxes = new Dictionary<string, TextBox>(StringComparer.Ordinal);
        private string _hot = string.Empty;

        public DimFigure()
        {
            Focusable = false;
            SnapsToDevicePixels = true;
            Background = Brushes.Transparent;
            ClipToBounds = true;
            KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        }

        /// <summary>Người dùng vừa gõ số mới: mã số, giá trị (null = xóa trống → tự tính).</summary>
        public event Action<string, double?>? NumberChanged;

        /// <summary>Vừa bấm Enter trong một ô số (số đã báo) — bảng nhỏ trả phím về bản vẽ.</summary>
        public event EventHandler? Entered;

        public Figure? Figure
        {
            get => (Figure?)GetValue(FigureProperty);
            set => SetValue(FigureProperty, value);
        }

        /// <summary>Đang gõ dở một số → trả số cũ, true (bảng nhỏ hỏi trước khi Esc đóng bảng).</summary>
        public bool CancelTyping()
        {
            foreach (KeyValuePair<string, TextBox> box in _boxes)
            {
                if (box.Value.IsKeyboardFocusWithin && Number(box.Key) is FigureNumber number && box.Value.Text != Text(number))
                {
                    box.Value.Text = Text(number);
                    return true;
                }
            }

            return false;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (UIElement child in InternalChildren)
            {
                child.Measure(new Size(double.PositiveInfinity, BoxHeight));
            }

            return new Size(double.IsInfinity(availableSize.Width) ? 280 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 130 : availableSize.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (Figure is Figure figure)
            {
                View view = Fit(figure, finalSize);
                foreach (FigureNumber number in figure.Numbers)
                {
                    if (_boxes.TryGetValue(number.Key, out TextBox? box))
                    {
                        Point at = view.At(number.Center);
                        double width = BoxWidth(number);
                        box.Arrange(new Rect(Math.Round(at.X - (width / 2)), Math.Round(at.Y - (BoxHeight / 2)), width, BoxHeight));
                    }
                }
            }

            return finalSize;
        }

        protected override void OnRender(DrawingContext dc)
        {
            var frame = new RectangleGeometry(new Rect(RenderSize), 8, 8);
            dc.DrawGeometry(PreviewColors.Background, null, frame);
            if (!(Figure is Figure figure) || RenderSize.Width < 20 || RenderSize.Height < 20)
            {
                return;
            }

            View view = Fit(figure, RenderSize);
            dc.PushClip(frame);
            foreach (FigureShape shape in figure.Shapes.OrderBy(s => Order(s.Tone)))
            {
                Draw(dc, view, shape);
            }

            foreach (FigureNumber number in figure.Numbers)
            {
                Draw(dc, view, number, number.Key == _hot);
            }

            dc.Pop();
        }

        private static int Order(FigureTone tone) => tone == FigureTone.Around ? 0 : tone == FigureTone.Ghost ? 1 : tone == FigureTone.Layer ? 2 : tone == FigureTone.Main ? 3 : 4;

        private static void Draw(DrawingContext dc, View view, FigureShape shape)
        {
            if (shape.Points.Count < 2)
            {
                return;
            }

            Geometry geometry = Outline(view, shape);
            switch (shape.Tone)
            {
                case FigureTone.Around:
                    dc.DrawGeometry(shape.Closed ? Faint : null, Stroke(FaintLine, 1), geometry);
                    break;
                case FigureTone.Ghost:
                    dc.DrawGeometry(null, Stroke(FaintLine, 1, 3, 3), geometry);
                    break;
                case FigureTone.Layer:
                    dc.DrawGeometry(LayerFill, Stroke(PreviewColors.Dim, 1), geometry);
                    break;
                case FigureTone.Axis:
                    dc.DrawGeometry(null, Stroke(PreviewColors.Axis, 1, 8, 3, 1.5, 3), geometry);
                    break;
                default:
                    dc.DrawGeometry(shape.Closed ? MainFill : null, null, geometry);
                    HatchPatternGeometry.Draw(dc, geometry, geometry.Bounds, shape.Hatch, HatchInk, 0.75, 6);
                    dc.DrawGeometry(null, Stroke(PreviewColors.Ink, 1.5), geometry);
                    break;
            }
        }

        private static void Draw(DrawingContext dc, View view, FigureNumber number, bool hot)
        {
            Pen pen = Stroke(hot ? PreviewColors.Accent : DimInk, 1);
            Point a = view.At(number.A), b = view.At(number.B), at = view.At(number.Center);
            if (number.IsBeside)
            {
                var middle = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                dc.DrawLine(pen, middle, at);
                dc.DrawEllipse(pen.Brush, null, middle, 2, 2);
                return;
            }

            var way = new Vector(number.Outward.X, -number.Outward.Y);
            double offset = number.Offset * view.Scale;
            Point p = a + (way * offset), q = b + (way * offset);
            dc.DrawLine(pen, a + (way * 3), p + (way * 3));
            dc.DrawLine(pen, b + (way * 3), q + (way * 3));
            dc.DrawLine(pen, p, q);
            var tick = new Vector(3, -3);
            Pen mark = Stroke(pen.Brush, 1.5);
            dc.DrawLine(mark, p - tick, p + tick);
            dc.DrawLine(mark, q - tick, q + tick);
        }

        private static Geometry Outline(View view, FigureShape shape)
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(view.At(shape.Points[0]), shape.Closed, shape.Closed);
                context.PolyLineTo(shape.Points.Skip(1).Select(view.At).ToList(), true, true);
            }

            geometry.Freeze();
            return geometry;
        }

        /// <summary>Tỷ lệ + chỗ đặt để cả hình lẫn mọi ô số nằm gọn trong khung.</summary>
        private static View Fit(Figure figure, Size size)
        {
            (Vector2 min, Vector2 max) = figure.Bounds;
            for (double scale = MaxScale; ; scale -= 0.05)
            {
                double left = min.X * scale, right = max.X * scale, top = -max.Y * scale, bottom = -min.Y * scale;
                foreach (FigureNumber number in figure.Numbers)
                {
                    double half = BoxWidth(number) / 2, x = number.Center.X * scale, y = -number.Center.Y * scale;
                    left = Math.Min(left, x - half);
                    right = Math.Max(right, x + half);
                    top = Math.Min(top, y - (BoxHeight / 2));
                    bottom = Math.Max(bottom, y + (BoxHeight / 2));
                }

                if (scale <= MinScale || (right - left <= size.Width - (2 * Pad) && bottom - top <= size.Height - (2 * Pad)))
                {
                    return new View(scale, Math.Round((size.Width - left - right) / 2) + 0.5, Math.Round((size.Height - top - bottom) / 2) + 0.5);
                }
            }
        }

        /// <summary>Hình đổi: giữ nguyên ô số đang có (khỏi mất con trỏ đang gõ), thêm / bớt ô, cập nhật số.</summary>
        private void Load()
        {
            IReadOnlyList<FigureNumber> numbers = Figure?.Numbers ?? (IReadOnlyList<FigureNumber>)Array.Empty<FigureNumber>();
            foreach (string key in _boxes.Keys.Where(k => numbers.All(n => n.Key != k)).ToList())
            {
                Children.Remove(_boxes[key]);
                _boxes.Remove(key);
            }

            for (int i = 0; i < numbers.Count; i++)
            {
                FigureNumber number = numbers[i];
                if (!_boxes.TryGetValue(number.Key, out TextBox? box))
                {
                    box = Box(number.Key);
                    _boxes[number.Key] = box;
                    Children.Add(box);
                }

                box.TabIndex = i;
                box.Tag = number.Placeholder;
                box.IsReadOnly = !number.Editable;
                box.ToolTip = number.Tip.Length > 0 ? number.Tip : null;
                AutomationProperties.SetName(box, number.Tip.Length > 0 ? number.Tip : number.Key);
                if (!box.IsKeyboardFocusWithin || box.IsReadOnly)
                {
                    box.Text = Text(number);
                }
            }

            InvalidateMeasure();
        }

        private TextBox Box(string key)
        {
            var box = new TextBox { Height = BoxHeight };
            box.SetResourceReference(StyleProperty, "Tpa.FigureNumber");
            box.MouseEnter += (sender, args) => Light(key);
            box.MouseLeave += (sender, args) => Light(_boxes.FirstOrDefault(b => b.Value.IsKeyboardFocusWithin).Key ?? string.Empty);
            box.GotKeyboardFocus += (sender, args) => Light(key);
            box.LostKeyboardFocus += (sender, args) =>
            {
                Light(string.Empty);
                Commit(key, box);
            };
            box.PreviewKeyDown += (sender, args) =>
            {
                if (args.Key == Key.Enter)
                {
                    args.Handled = true;
                    Commit(key, box);
                    box.SelectAll();
                    Entered?.Invoke(this, EventArgs.Empty);
                }
            };
            return box;
        }

        private void Light(string key)
        {
            if (_hot != key)
            {
                _hot = key;
                InvalidateVisual();
            }
        }

        private void Commit(string key, TextBox box)
        {
            if (!(Number(key) is FigureNumber number) || !number.Editable || box.Text.Trim() == Text(number))
            {
                return;
            }

            string typed = box.Text.Trim();
            double value = 0;
            bool blank = typed.Length == 0 && number.Placeholder.Length > 0;
            if (blank || (AttributeValues.TryParseNumber(typed, out value) && value >= 0))
            {
                NumberChanged?.Invoke(key, blank ? (double?)null : value);
            }

            if (Number(key) is FigureNumber after)
            {
                box.Text = Text(after); // chữ không phải số / bên nhận không nhận → về số đang có
            }
        }

        private FigureNumber? Number(string key) => Figure?.Numbers.FirstOrDefault(n => n.Key == key);

        private static string Text(FigureNumber number) => number.Value?.ToString("0.#", CultureInfo.InvariantCulture) ?? string.Empty;

        private static double BoxWidth(FigureNumber number)
        {
            int length = Math.Max(Text(number).Length, number.Value is null ? number.Placeholder.Length : 0);
            return Math.Max(38, (length * 6.8) + 14);
        }

        private static Pen Stroke(Brush brush, double thickness, params double[] dashes)
        {
            var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Miter };
            if (dashes.Length > 0)
            {
                pen.DashStyle = new DashStyle(dashes, 0);
            }

            pen.Freeze();
            return pen;
        }

        private static Brush Fade(Brush brush, double opacity)
        {
            Color color = ((SolidColorBrush)brush).Color;
            color.A = (byte)Math.Round(255 * opacity);
            var faded = new SolidColorBrush(color);
            faded.Freeze();
            return faded;
        }

        /// <summary>Đơn vị hình (Y lên) → px khung (Y xuống).</summary>
        private readonly struct View
        {
            private readonly double _x;
            private readonly double _y;

            public View(double scale, double x, double y)
            {
                Scale = scale;
                _x = x;
                _y = y;
            }

            public double Scale { get; }

            public Point At(Vector2 p) => new Point(_x + (p.X * Scale), _y - (p.Y * Scale));
        }
    }
}
