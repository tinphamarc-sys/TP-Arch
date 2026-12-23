using System;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Đồ nội thất THU NHỎ cho ô chọn (spec furniture-free-place): vẽ bằng chính <see cref="FurnitureRules.Shape"/> nên giống hình trên bản vẽ, cạnh áp tường nằm trên. Món lấy từ file
    /// / block → vẽ nét thật của nó (<see cref="Model"/>); chưa đọc được hình → khung chung. Thu vừa ô, giữ tỷ lệ.
    /// </summary>
    public sealed class FurnitureSwatch : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty = Register(nameof(Kind), typeof(string), string.Empty);

        public static readonly DependencyProperty ItemWidthProperty = Register(nameof(ItemWidth), typeof(double), 0.0);

        public static readonly DependencyProperty ItemDepthProperty = Register(nameof(ItemDepth), typeof(double), 0.0);

        public static readonly DependencyProperty ModelProperty = Register(nameof(Model), typeof(FurnitureModel), null);

        /// <summary>Hình của món không dựng sẵn (mẫu ba mặt / block).</summary>
        public FurnitureModel? Model
        {
            get => (FurnitureModel?)GetValue(ModelProperty);
            set => SetValue(ModelProperty, value);
        }

        public string Kind
        {
            get => (string)GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        public double ItemWidth
        {
            get => (double)GetValue(ItemWidthProperty);
            set => SetValue(ItemWidthProperty, value);
        }

        public double ItemDepth
        {
            get => (double)GetValue(ItemDepthProperty);
            set => SetValue(ItemDepthProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(36, 26);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 8 || h < 8)
            {
                return;
            }

            // KHÔNG Freeze bút: brush Tpa.* dùng chung (AGENTS.md mục 8).
            double width = ItemWidth > 0 ? ItemWidth : Model?.Width ?? 0, depth = ItemDepth > 0 ? ItemDepth : Model?.Depth ?? 0;
            if ((string.IsNullOrEmpty(Kind) && Model is null) || width <= 0 || depth <= 0)
            {
                var muted = new Pen(TryFindResource("Tpa.TextMuted") as Brush ?? Brushes.Gray, 1);
                var frame = new Rect((w - 20) / 2, (h - 16) / 2, 20, 16);
                dc.DrawRectangle(null, muted, frame);
                dc.DrawLine(muted, frame.TopLeft, frame.BottomRight);
                dc.DrawLine(muted, frame.BottomLeft, frame.TopRight);
                return;
            }

            var pen = new Pen(TryFindResource("Tpa.Text") as Brush ?? Brushes.White, 1);
            FurnitureShape? shape = string.IsNullOrEmpty(Kind) ? null : FurnitureRules.Shape(Kind, width, depth);
            FurnitureBox box = shape is null ? new FurnitureBox(-width / 2, 0, width / 2, depth, 0) : FurnitureBox.Of(shape);
            System.Collections.Generic.IEnumerable<(System.Collections.Generic.IReadOnlyList<Vector2> Points, bool Closed)> strokes = shape?.Strokes()
                ?? FurnitureModelRules.Strokes(Model!, FurnitureView.Plan, width, depth, 1);
            double scale = Math.Min((w - 2) / Math.Max(box.Width, 1), (h - 2) / Math.Max(box.Depth, 1));
            double ox = (w - (box.Width * scale)) / 2, oy = (h - (box.Depth * scale)) / 2;
            Point Map(Vector2 p) => new Point(w - ox - ((p.X - box.X0) * scale), oy + ((p.Y - box.Y0) * scale)); // xoay 180°: tường nằm trên
            var geometry = new StreamGeometry();
            using (StreamGeometryContext g = geometry.Open())
            {
                foreach ((System.Collections.Generic.IReadOnlyList<Vector2> points, bool closed) in strokes)
                {
                    g.BeginFigure(Map(points[0]), false, closed);
                    for (int i = 1; i < points.Count; i++)
                    {
                        g.LineTo(Map(points[i]), true, true);
                    }
                }
            }

            dc.DrawGeometry(null, pen, geometry);
        }

        private static DependencyProperty Register(string name, Type type, object? value) => DependencyProperty.Register(
            name, type, typeof(FurnitureSwatch), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
    }
}
