using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Ảnh xem trước một mặt của mẫu cửa (spec walls/door-views.md — "hình chụp cad review 3 mặt"): vẽ thẳng từ dữ liệu mẫu (nét, cung chia dây, vùng hatch mờ), vừa ô.
    /// Màu theo <c>Tpa.Preview.*</c> (quy chuẩn UI v2 — ô xem trước). Không có mẫu → không vẽ gì (ô hiện chữ "Chọn mẫu").
    /// </summary>
    public sealed class DoorSamplePreview : FrameworkElement
    {
        public static readonly DependencyProperty SampleProperty = DependencyProperty.Register(
            nameof(Sample), typeof(DoorSample), typeof(DoorSamplePreview), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public DoorSample? Sample
        {
            get => (DoorSample?)GetValue(SampleProperty);
            set => SetValue(SampleProperty, value);
        }

        /// <summary>
        /// Lấp đầy chỗ được cho (ảnh 30/11: nằm trong nút <c>Tpa.Button</c> căn nội dung GIỮA → không báo cỡ thì bị co 0 × 0, ô trống dù đã có mẫu). Chỗ vô hạn → 56 × 48.
        /// </summary>
        protected override Size MeasureOverride(Size availableSize) =>
            new Size(double.IsInfinity(availableSize.Width) ? 56 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 48 : availableSize.Height);

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (!(Sample is DoorSample sample) || sample.Shapes.Count == 0 || ActualWidth < 4 || ActualHeight < 4)
            {
                return;
            }

            (Vector2 min, Vector2 max) = DoorSamples.Bounds(sample.Shapes);
            double w = Math.Max(1, max.X - min.X);
            double h = Math.Max(1, max.Y - min.Y);
            const double Pad = 4;
            double k = Math.Min((ActualWidth - (2 * Pad)) / w, (ActualHeight - (2 * Pad)) / h);
            double ox = (ActualWidth - (w * k)) / 2;
            double oy = (ActualHeight - (h * k)) / 2;
            Point P(Vector2 v) => new Point(ox + ((v.X - min.X) * k), ActualHeight - (oy + ((v.Y - min.Y) * k)));

            Brush ink = Brush("Tpa.Preview.Ink", Brushes.Gray);
            Brush fill = Brush("Tpa.Preview.Dim", Brushes.DimGray).CloneCurrentValue();
            fill.Opacity = 0.35;
            var pen = new Pen(ink, 1);
            var dashed = new Pen(ink, 1) { DashStyle = DashStyles.Dash };
            foreach (DoorSampleShape shape in sample.Shapes)
            {
                List<List<BulgePoint>> loops = shape.Points();
                if (shape.IsText)
                {
                    // Chữ người dùng trong mẫu (10/12): vẽ khi đủ lớn để đọc.
                    List<BulgePoint>? spot = loops.FirstOrDefault();
                    double size = shape.TextHeight * k;
                    if (spot != null && spot.Count > 0 && size >= 4)
                    {
                        var label = new FormattedText(shape.Text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, ink,
                            VisualTreeHelper.GetDpi(this).PixelsPerDip);
                        Point c = P(spot[0].Point);
                        dc.PushTransform(new RotateTransform(-shape.Angle * 180 / Math.PI, c.X, c.Y));
                        dc.DrawText(label, new Point(c.X - (label.Width / 2), c.Y - (label.Height / 2)));
                        dc.Pop();
                    }

                    continue;
                }

                if (shape.IsHatch)
                {
                    var geometry = new StreamGeometry { FillRule = FillRule.EvenOdd };
                    using (StreamGeometryContext context = geometry.Open())
                    {
                        foreach (List<Vector2> loop in loops.Select(l => DoorSamples.Flatten(l, true, 5)).Where(l => l.Count >= 3))
                        {
                            context.BeginFigure(P(loop[0]), true, true);
                            context.PolyLineTo(loop.Skip(1).Select(P).ToList(), false, false);
                        }
                    }

                    geometry.Freeze();
                    dc.DrawGeometry(fill, null, geometry);
                    continue;
                }

                foreach (List<BulgePoint> loop in loops)
                {
                    List<Vector2> points = DoorSamples.Flatten(loop, shape.Closed, 5);
                    if (points.Count < 2)
                    {
                        continue;
                    }

                    var geometry = new StreamGeometry();
                    using (StreamGeometryContext context = geometry.Open())
                    {
                        context.BeginFigure(P(points[0]), false, shape.Closed);
                        context.PolyLineTo(points.Skip(1).Select(P).ToList(), true, false);
                    }

                    geometry.Freeze();
                    dc.DrawGeometry(null, shape.Hidden ? dashed : pen, geometry);
                }
            }
        }

        private Brush Brush(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
    }
}
