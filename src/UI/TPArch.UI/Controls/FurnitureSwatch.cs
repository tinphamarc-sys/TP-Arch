using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Đồ nội thất THU NHỎ cho ô chọn (spec furniture-free-place): vẽ bằng chính hình sẽ đặt (<see cref="FurnitureFaceRules"/>) nên giống hình trên bản vẽ; mặt bằng: cạnh áp tường nằm trên, mặt đứng /
    /// mặt bên: đáy nằm dưới. Món lấy từ file / block → vẽ nét thật của nó (<see cref="Model"/>); chưa đọc được hình → khung chung. Thu vừa ô, giữ tỷ lệ.
    /// </summary>
    public sealed class FurnitureSwatch : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty = Register(nameof(Kind), typeof(string), string.Empty);

        public static readonly DependencyProperty ItemWidthProperty = Register(nameof(ItemWidth), typeof(double), 0.0);

        public static readonly DependencyProperty ItemDepthProperty = Register(nameof(ItemDepth), typeof(double), 0.0);

        public static readonly DependencyProperty ItemHeightProperty = Register(nameof(ItemHeight), typeof(double), 0.0);

        public static readonly DependencyProperty ViewProperty = Register(nameof(View), typeof(FurnitureView), FurnitureView.Plan);

        public static readonly DependencyProperty StrokeProperty = Register(nameof(Stroke), typeof(Brush), null);

        public static readonly DependencyProperty ModelProperty = Register(nameof(Model), typeof(FurnitureModel), null);

        /// <summary>Mặt sẽ vẽ.</summary>
        public FurnitureView View
        {
            get => (FurnitureView)GetValue(ViewProperty);
            set => SetValue(ViewProperty, value);
        }

        /// <summary>Màu nét; để trống = màu chữ.</summary>
        public Brush? Stroke
        {
            get => (Brush?)GetValue(StrokeProperty);
            set => SetValue(StrokeProperty, value);
        }

        public double ItemHeight
        {
            get => (double)GetValue(ItemHeightProperty);
            set => SetValue(ItemHeightProperty, value);
        }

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

        // Không đòi rộng hơn chỗ được cho: đòi hơn thì WPF vẽ theo cỡ đòi rồi cắt mất mép phải / đáy.
        protected override Size MeasureOverride(Size availableSize) => new Size(Math.Min(36, availableSize.Width), Math.Min(26, availableSize.Height));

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

            var pen = new Pen(Stroke ?? TryFindResource("Tpa.Text") as Brush ?? Brushes.White, 1);
            bool builtin = !string.IsNullOrEmpty(Kind), upright = View != FurnitureView.Plan;
            FurnitureView view = !builtin && Model!.Loose ? FurnitureView.Plan : View; // block thường chỉ có một hình: mặt nào cũng là hình đó
            List<(IReadOnlyList<Vector2> Points, bool Closed)> strokes =
                FurnitureFaceRules.Strokes(Kind, Model, view, width, depth, FurnitureFaceRules.HeightOf(ItemHeight, builtin ? null : Model));
            if (strokes.Count == 0)
            {
                return;
            }

            double x0 = strokes.Min(s => s.Points.Min(p => p.X)), x1 = strokes.Max(s => s.Points.Max(p => p.X));
            double y0 = strokes.Min(s => s.Points.Min(p => p.Y)), y1 = strokes.Max(s => s.Points.Max(p => p.Y));
            double scale = Math.Min((w - 2) / Math.Max(x1 - x0, 1), (h - 2) / Math.Max(y1 - y0, 1));
            double ox = (w - ((x1 - x0) * scale)) / 2, oy = (h - ((y1 - y0) * scale)) / 2;
            Point Map(Vector2 p) => upright
                ? new Point(ox + ((p.X - x0) * scale), h - oy - ((p.Y - y0) * scale))
                : new Point(w - ox - ((p.X - x0) * scale), oy + ((p.Y - y0) * scale)); // mặt bằng: xoay 180°, tường nằm trên
            var geometry = new StreamGeometry();
            using (StreamGeometryContext g = geometry.Open())
            {
                foreach ((IReadOnlyList<Vector2> points, bool closed) in strokes)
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
