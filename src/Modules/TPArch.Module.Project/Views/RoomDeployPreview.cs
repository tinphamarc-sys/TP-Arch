using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Views
{
    /// <summary>
    /// Ô xem trước bảng Triển khai phòng (TK3): vẽ CHÍNH <see cref="RoomDeployDrawing"/> mà bản vẽ thật dùng (Core <see cref="RoomDeployRules"/>) → xem trước =
    /// bản vẽ. Bấm một hình = phóng to hình đó, bấm lần nữa = cả bộ. Nền bản vẽ #1E1E1E (ngoại lệ màu cứng của ô xem trước — AGENTS.md nguyên tắc 8).
    /// </summary>
    public sealed class RoomDeployPreview : FrameworkElement
    {
        public static readonly DependencyProperty DrawingProperty = DependencyProperty.Register(
            nameof(Drawing), typeof(RoomDeployDrawing), typeof(RoomDeployPreview),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((RoomDeployPreview)d).OnDrawingChanged()));

        private static readonly Brush Paper = Freeze(new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E)));
        private static readonly Pen CutPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE))), 1.8));
        private static readonly Pen VisiblePen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0xB8, 0xBE, 0xC6))), 1));
        private static readonly Pen ThinPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x92, 0x9C))), 0.7));
        private static readonly Pen HiddenPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x7A, 0x82, 0x8C))), 0.7) { DashStyle = DashStyles.Dash });
        private static readonly Brush FillBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x7B)));
        private static readonly Brush FootprintBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x4A, 0x50, 0x58)));
        private static readonly Brush TextBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0)));
        private static readonly Pen DimPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xF7))), 0.7));
        private static readonly Brush DimText = Freeze(new SolidColorBrush(Color.FromRgb(0x81, 0xD4, 0xFA)));
        private static readonly Pen FramePen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromArgb(0x60, 0xF2, 0x60, 0x3D))), 1) { DashStyle = DashStyles.Dot });

        private string _zoomKey = string.Empty;

        public RoomDeployPreview()
        {
            Cursor = Cursors.Hand;
            ToolTip = "Bấm một hình để phóng to";
        }

        public RoomDeployDrawing? Drawing
        {
            get => (RoomDeployDrawing?)GetValue(DrawingProperty);
            set => SetValue(DrawingProperty, value);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            RoomDeployDrawing? drawing = Drawing;
            if (drawing is null)
            {
                return;
            }

            if (_zoomKey.Length > 0)
            {
                _zoomKey = string.Empty;
            }
            else if (Fit(drawing.Min, drawing.Max) is Transform2 fit)
            {
                Vector2 at = fit.Back(e.GetPosition(this));
                RoomViewDrawing? hit = drawing.Views.FirstOrDefault(v =>
                    at.X >= v.PlacedMin.X && at.X <= v.PlacedMax.X && at.Y >= v.PlacedMin.Y && at.Y <= v.PlacedMax.Y);
                _zoomKey = hit is null ? string.Empty : Key(hit);
            }

            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Paper, null, new Rect(0, 0, ActualWidth, ActualHeight));
            RoomDeployDrawing? drawing = Drawing;
            if (drawing is null || drawing.Views.Count == 0)
            {
                return;
            }

            RoomViewDrawing? zoomed = _zoomKey.Length > 0 ? drawing.Views.FirstOrDefault(v => Key(v) == _zoomKey) : null;
            Transform2? fit = zoomed is null ? Fit(drawing.Min, drawing.Max) : Fit(zoomed.PlacedMin, zoomed.PlacedMax);
            if (fit is null)
            {
                return;
            }

            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            foreach (RoomViewDrawing view in zoomed is null ? (IEnumerable<RoomViewDrawing>)drawing.Views : new[] { zoomed })
            {
                DrawView(dc, view, fit);
            }

            dc.Pop();
        }

        private void DrawView(DrawingContext dc, RoomViewDrawing view, Transform2 fit)
        {
            Vector2 o = view.Offset;
            Point P(Vector2 p) => fit.To(p + o);
            foreach (List<Vector2> footprint in view.Footprints)
            {
                dc.DrawGeometry(FootprintBrush, ThinPen, Polygon(footprint.Select(P)));
            }

            foreach (List<Vector2> fill in view.Fills)
            {
                dc.DrawGeometry(FillBrush, null, Polygon(fill.Select(P)));
            }

            foreach (DeployLine line in view.Lines)
            {
                Pen pen = line.Kind == DeployStroke.Cut ? CutPen : line.Kind == DeployStroke.Visible ? VisiblePen : line.Kind == DeployStroke.Hidden ? HiddenPen : ThinPen;
                dc.DrawLine(pen, P(line.Line.Start), P(line.Line.End));
            }

            foreach ((Vector2 center, double radius) in view.Circles)
            {
                dc.DrawEllipse(null, ThinPen, P(center), radius * fit.Scale, radius * fit.Scale);
            }

            foreach (DeployText text in view.Texts)
            {
                DrawText(dc, text.Text, P(text.At), text.Height * fit.Scale, TextBrush, text.Rotation);
            }

            foreach (DimLine dim in view.Dims)
            {
                Point a = P(dim.A);
                Point b = P(dim.B);
                dc.DrawLine(DimPen, a, b);
                var u = new Vector(b.X - a.X, b.Y - a.Y);
                if (u.Length > 0)
                {
                    u.Normalize();
                    var tick = new Vector((u.X - u.Y) * 3, (u.Y + u.X) * 3);
                    dc.DrawLine(DimPen, a - tick, a + tick);
                    dc.DrawLine(DimPen, b - tick, b + tick);
                }

                DrawText(dc, dim.Text, P(dim.TextAt), Math.Max(0, (fit.Scale * Height(view)) * 0.9), DimText, dim.TextRotation ?? 0);
            }

            foreach (DeployMark mark in view.Marks)
            {
                double s = Math.Max(3, Height(view) * fit.Scale);
                Point tip = P(mark.At);
                var triangle = new StreamGeometry();
                using (StreamGeometryContext c = triangle.Open())
                {
                    c.BeginFigure(tip, true, true);
                    c.LineTo(new Point(tip.X - (s * 0.6), tip.Y - s), true, false);
                    c.LineTo(new Point(tip.X + (s * 0.6), tip.Y - s), true, false);
                }

                dc.DrawGeometry(TextBrush, null, triangle);
                DrawText(dc, mark.Cos, new Point(tip.X + (s * 0.8) + (mark.Cos.Length * s * 0.3), tip.Y - (s * 1.5)), s, TextBrush, 0);
            }

            if (view.TitleLayout is PlanTitleLayout title)
            {
                DrawText(dc, title.Title, P(title.TitleCenter), title.TitleHeight * fit.Scale, TextBrush, 0);
                dc.DrawLine(ThinPen, P(title.Underline.Start), P(title.Underline.End));
                DrawText(dc, title.ScaleText, P(title.ScaleCenter), title.ScaleHeight * fit.Scale, TextBrush, 0);
            }

            Point min = P(view.Min);
            Point max = P(view.Max);
            dc.DrawRectangle(null, FramePen, new Rect(min, max));
        }

        /// <summary>Cao chữ của hình (lấy theo chữ / tên đầu tiên), dùng cho số dim / cos.</summary>
        private static double Height(RoomViewDrawing view) =>
            view.TitleLayout?.ScaleHeight ?? view.Texts.Select(t => t.Height).DefaultIfEmpty(100).First();

        private static void DrawText(DrawingContext dc, string text, Point center, double size, Brush brush, double rotation)
        {
            if (string.IsNullOrEmpty(text) || size < 4)
            {
                return; // chữ quá nhỏ → bỏ (đỡ rối, đỡ chậm)
            }

            var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, 1.0);
            dc.PushTransform(new RotateTransform(-rotation * 180 / Math.PI, center.X, center.Y));
            dc.DrawText(formatted, new Point(center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
            dc.Pop();
        }

        private static Geometry Polygon(IEnumerable<Point> points)
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext c = geometry.Open())
            {
                bool first = true;
                foreach (Point p in points)
                {
                    if (first)
                    {
                        c.BeginFigure(p, true, true);
                        first = false;
                    }
                    else
                    {
                        c.LineTo(p, true, false);
                    }
                }
            }

            geometry.Freeze();
            return geometry;
        }

        private Transform2? Fit(Vector2 min, Vector2 max)
        {
            double w = max.X - min.X;
            double h = max.Y - min.Y;
            if (ActualWidth < 10 || ActualHeight < 10 || w <= 0 || h <= 0)
            {
                return null;
            }

            const double margin = 12;
            double scale = Math.Min((ActualWidth - (2 * margin)) / w, (ActualHeight - (2 * margin)) / h);
            double ox = (ActualWidth - (w * scale)) / 2;
            double oy = (ActualHeight - (h * scale)) / 2;
            return new Transform2(min, max, scale, ox, oy, ActualHeight);
        }

        private static string Key(RoomViewDrawing view) => view.Kind + ":" + view.Key;

        private void OnDrawingChanged()
        {
            RoomDeployDrawing? drawing = Drawing;
            if (_zoomKey.Length > 0 && (drawing is null || drawing.Views.All(v => Key(v) != _zoomKey)))
            {
                _zoomKey = string.Empty; // hình đang phóng không còn (tắt mặt đứng)
            }
        }

        private static T Freeze<T>(T freezable)
            where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }

        /// <summary>mm → điểm ảnh (Y lật lên trên).</summary>
        private sealed class Transform2
        {
            private readonly Vector2 _min;
            private readonly Vector2 _max;
            private readonly double _ox;
            private readonly double _oy;

            public Transform2(Vector2 min, Vector2 max, double scale, double ox, double oy, double height)
            {
                _min = min;
                _max = max;
                Scale = scale;
                _ox = ox;
                _oy = oy;
            }

            public double Scale { get; }

            public Point To(Vector2 p) => new Point(_ox + ((p.X - _min.X) * Scale), _oy + ((_max.Y - p.Y) * Scale));

            public Vector2 Back(Point p) => new Vector2(_min.X + ((p.X - _ox) / Scale), _max.Y - ((p.Y - _oy) / Scale));
        }
    }
}
