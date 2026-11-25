using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.UI.Themes;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sheets;

namespace TPArch.Module.Project.Views
{
    /// <summary>
    /// Ô xem trước bảng Triển khai phòng (TK3, làm lại TK12 — người dùng 02/11: "xem trước xô lệch, không tương tác được"): vẽ CHÍNH <see cref="RoomDeployDrawing"/> mà bản
    /// vẽ thật dùng (Core <see cref="RoomDeployRules"/>) + khổ giấy / khung tên. Như ô CAD nhỏ: lăn chuột = phóng quanh con trỏ, kéo (chuột trái / giữa) = dời, bấm đúp = vừa
    /// khung. Bấm một cấu kiện (tường, cửa, dầm, đồ…) → tô sáng nó ở MỌI hình + dòng thông tin (<see cref="SelectedSource"/>); bấm một mặt cắt ↔ cạnh của nó trên mặt bằng sáng.
    /// Nền bản vẽ #1E1E1E và màu nét là ngoại lệ màu cứng của ô xem trước (AGENTS.md nguyên tắc 8).
    /// </summary>
    public sealed class RoomDeployPreview : FrameworkElement
    {
        public static readonly DependencyProperty DrawingProperty = DependencyProperty.Register(
            nameof(Drawing), typeof(RoomDeployDrawing), typeof(RoomDeployPreview),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((RoomDeployPreview)d).OnDrawingChanged()));

        public static readonly DependencyProperty SelectedSourceProperty = DependencyProperty.Register(
            nameof(SelectedSource), typeof(string), typeof(RoomDeployPreview),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public static readonly DependencyProperty ShowSheetProperty = DependencyProperty.Register(
            nameof(ShowSheet), typeof(bool), typeof(RoomDeployPreview), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        private const string EdgePrefix = "edge:";
        private const double ClickSlop = 4;
        private const double HitPixels = 6;

        private static readonly Brush Background = PreviewColors.Background;
        private static readonly Brush SheetBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x24)));
        private static readonly Pen SheetPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A))), 1));
        private static readonly Pen SheetInnerPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x46, 0x46, 0x46))), 0.8));
        private static readonly Brush Light = Freeze(new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE)));
        private static readonly Brush Mid = Freeze(new SolidColorBrush(Color.FromRgb(0xB8, 0xBE, 0xC6)));
        private static readonly Brush Dark = Freeze(new SolidColorBrush(Color.FromRgb(0x8A, 0x92, 0x9C)));
        private static readonly Brush FurnitureBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xC7, 0x8B, 0xD8)));
        private static readonly Brush AxisBrush = PreviewColors.Axis;
        private static readonly Brush HatchBrush = PatternBrush(concrete: false);
        private static readonly Brush ConcreteBrush = PatternBrush(concrete: true);
        private static readonly Brush FootprintBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x40, 0xC7, 0x8B, 0xD8)));
        private static readonly Brush TextBrush = PreviewColors.Ink;
        private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x7A, 0x82, 0x8C))); // dim xám như layer TPA_TK_DIM (TK13)
        private static readonly Brush DimText = Freeze(new SolidColorBrush(Color.FromRgb(0xA8, 0xAE, 0xB6)));
        private static readonly Brush Accent = PreviewColors.Accent;
        private static readonly Brush AccentFill = Freeze(new SolidColorBrush(Color.FromArgb(0x70, 0xF2, 0x60, 0x3D)));
        private static readonly Pen DimPen = Freeze(new Pen(DimBrush, 0.7));
        private static readonly Pen AccentPen = Freeze(new Pen(Accent, 2.4));
        private static readonly Pen ViewHighlightPen = Freeze(new Pen(Accent, 1.2) { DashStyle = DashStyles.Dash });

        private double _zoom = 1;
        private Vector _pan;
        private Point _down;
        private Point _last;
        private bool _dragging;
        private bool _pressed;

        public RoomDeployPreview()
        {
            Focusable = true;
            Cursor = Cursors.Cross;
            ClipToBounds = true;
        }

        public RoomDeployDrawing? Drawing
        {
            get => (RoomDeployDrawing?)GetValue(DrawingProperty);
            set => SetValue(DrawingProperty, value);
        }

        /// <summary>Mã cấu kiện đang chọn ("edge:&lt;n&gt;" = cạnh phòng / mặt cắt nhìn vào cạnh đó).</summary>
        public string? SelectedSource
        {
            get => (string?)GetValue(SelectedSourceProperty);
            set => SetValue(SelectedSourceProperty, value);
        }

        /// <summary>Vẽ khổ giấy + khung tên quanh bộ (khi đã có khổ).</summary>
        public bool ShowSheet
        {
            get => (bool)GetValue(ShowSheetProperty);
            set => SetValue(ShowSheetProperty, value);
        }

        /// <summary>Về vừa khung (bấm đúp).</summary>
        public void FitAll()
        {
            _zoom = 1;
            _pan = default;
            InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            Point at = e.GetPosition(this);
            double factor = e.Delta > 0 ? 1.2 : 1 / 1.2;
            double zoom = Math.Max(0.2, Math.Min(60, _zoom * factor));
            factor = zoom / _zoom;

            // Giữ điểm dưới con trỏ đứng yên: p' = c + (p − c)·f, với c = điểm trỏ (đã tính pan).
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            Vector fromCenter = at - center - _pan;
            _pan -= fromCenter * (factor - 1);
            _zoom = zoom;
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
            {
                FitAll();
                e.Handled = true;
                return;
            }

            if (e.ChangedButton == MouseButton.Left || e.ChangedButton == MouseButton.Middle)
            {
                _down = _last = e.GetPosition(this);
                _pressed = true;
                _dragging = e.ChangedButton == MouseButton.Middle;
                CaptureMouse();
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_pressed)
            {
                return;
            }

            Point p = e.GetPosition(this);
            if (!_dragging && (p - _down).Length > ClickSlop)
            {
                _dragging = true;
                Cursor = Cursors.SizeAll;
            }

            if (_dragging)
            {
                _pan += p - _last;
                _last = p;
                InvalidateVisual();
            }
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_pressed)
            {
                return;
            }

            _pressed = false;
            ReleaseMouseCapture();
            Cursor = Cursors.Cross;
            if (!_dragging && e.ChangedButton == MouseButton.Left)
            {
                SelectedSource = HitTest(e.GetPosition(this));
            }

            _dragging = false;
            e.Handled = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Background, null, new Rect(0, 0, ActualWidth, ActualHeight));
            RoomDeployDrawing? drawing = Drawing;
            if (drawing is null || drawing.Views.Count == 0)
            {
                return;
            }

            List<Sheet> sheets = SheetsOf(drawing);
            Transform2? fit = Fit(drawing, sheets);
            if (fit is null)
            {
                return;
            }

            foreach (Sheet sheet in sheets)
            {
                DrawSheet(dc, sheet, fit);
            }

            string? selected = SelectedSource;
            foreach (RoomViewDrawing view in drawing.Views)
            {
                DrawView(dc, view, fit, drawing, selected);
            }
        }

        // ---------- Vẽ ----------

        private static void DrawSheet(DrawingContext dc, Sheet sheet, Transform2 fit)
        {
            dc.DrawRectangle(SheetBrush, sheet.Overflow ? ViewHighlightPen : SheetPen, Box(fit, sheet.Min, sheet.Max));
            dc.DrawRectangle(null, SheetInnerPen, Box(fit, sheet.AreaMin, sheet.AreaMax));
            if (sheet.TitleTop > sheet.Min.Y)
            {
                dc.DrawLine(SheetInnerPen, fit.To(new Vector2(sheet.AreaMin.X, sheet.TitleTop)), fit.To(new Vector2(sheet.AreaMax.X, sheet.TitleTop)));
            }
        }

        private static void DrawView(DrawingContext dc, RoomViewDrawing view, Transform2 fit, RoomDeployDrawing drawing, string? selected)
        {
            Vector2 o = view.Offset;
            Point P(Vector2 p) => fit.To(p + o);
            double s = fit.Scale;
            double textHeight = TextHeightOf(view);
            bool isSelected(DeploySource source) => !string.IsNullOrEmpty(selected) && !source.IsEmpty && source.Id == selected;

            foreach (DeployHatch hatch in view.Hatches)
            {
                if (hatch.Loops.Count == 0 || hatch.Outer.Count < 3)
                {
                    continue;
                }

                Brush brush = isSelected(hatch.Source) ? AccentFill
                    : hatch.Solid ? TextBrush
                    : hatch.MaterialId == Core.Settings.ConstructionMaterials.Concrete ? ConcreteBrush : HatchBrush;
                dc.DrawGeometry(brush, null, Polygons(hatch.Loops.Select(l => l.Select(P))));
            }

            for (int i = 0; i < view.Footprints.Count; i++)
            {
                DeploySource source = i < view.Blocks.Count ? view.Blocks[i].Source : DeploySource.None;
                dc.DrawGeometry(isSelected(source) ? AccentFill : FootprintBrush, Pen(isSelected(source) ? Accent : FurnitureBrush, 0.8),
                    Polygons(new[] { view.Footprints[i].Select(P) }));
            }

            foreach (DeployLine line in view.Lines)
            {
                dc.DrawLine(isSelected(line.Source) ? AccentPen : PenFor(line.Kind), P(line.Line.Start), P(line.Line.End));
            }

            foreach (DeployPolyline polyline in view.Polylines)
            {
                dc.DrawGeometry(null, isSelected(polyline.Source) ? AccentPen : PenFor(polyline.Kind), PolylineGeometry(polyline, P));
            }

            if (view.Frame != null)
            {
                double width = view.Frame.Width * s;
                dc.DrawGeometry(null, width > 1 ? Pen(Dark, width, DashStyles.Dash) : PenFor(DeployStroke.Frame), PolylineGeometry(view.Frame, P));
            }

            foreach ((Vector2 center, double radius) in view.Circles)
            {
                dc.DrawEllipse(null, PenFor(DeployStroke.Thin), P(center), radius * s, radius * s);
            }

            foreach (DeployText text in view.Texts)
            {
                DrawText(dc, text.Text, P(text.At), text.Height * s, isSelected(text.Source) ? Accent : TextBrush, text.Rotation, text.LeftAligned);
            }

            // Ghi chú vật liệu (Multileader trên bản vẽ, 25/11): chấm → (gãy vuông góc) → vai ngang dưới chữ ở cột ngoài viền; chữ NẰM TRÊN vai như ký hiệu trích đoạn.
            foreach (DeployNote note in view.Notes)
            {
                double k = note.Height / 2.5;
                double dir = note.Left ? 1 : -1;
                double width = Core.Project.ViewRules.EstimateWidth(note.Text, note.Height);
                Vector2 under = note.TextAt + new Vector2(note.Left ? -width : width, 0);
                Pen pen = isSelected(note.Source) ? AccentPen : PenFor(DeployStroke.Thin);
                Vector2 bend = note.Elbow ?? note.Anchor;
                dc.DrawLine(pen, P(note.Anchor), P(bend));
                dc.DrawLine(pen, P(bend), P(under));
                dc.DrawEllipse(TextBrush, null, P(note.Anchor), Math.Max(1, 0.5 * k * s), Math.Max(1, 0.5 * k * s));
                DrawText(dc, note.Text, P(note.TextAt + new Vector2(0, (0.8 * k) + (note.Height / 2))), note.Height * s, isSelected(note.Source) ? Accent : TextBrush, 0,
                    left: !note.Left, right: note.Left);
            }

            foreach (DimLine dim in view.Dims)
            {
                DrawDim(dc, dim, P, textHeight * s);
            }

            foreach (DeploySymbol symbol in view.Symbols)
            {
                double symScale = symbol.Scale > 0 ? symbol.Scale : 1;
                DrawSymbol(dc, symbol, p => P(symbol.At + (p * symScale)), s * symScale, isSelected(symbol.Source));
            }

            if (view.TitleBlock is DeployTitle title)
            {
                DrawText(dc, title.Text, P(title.Center), title.Height * s, TextBrush, 0);
                DrawText(dc, title.ScaleText, P(title.ScaleCenter), title.ScaleHeight * s, Mid, 0);
            }

            // Mặt cắt ↔ cạnh mặt bằng.
            if (selected != null && selected.StartsWith(EdgePrefix, StringComparison.Ordinal)
                && int.TryParse(selected.Substring(EdgePrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int edge))
            {
                if (view.Kind != RoomViewDrawing.ElevationKind && view.EdgeSegments.TryGetValue(edge, out Segment2 segment))
                {
                    dc.DrawLine(AccentPen, P(segment.Start), P(segment.End));
                }

                if (view.Kind == RoomViewDrawing.ElevationKind && view.EdgeIndex == edge)
                {
                    dc.DrawRectangle(null, ViewHighlightPen, Box(fit, view.PlacedMin, view.PlacedMax));
                }
            }
        }

        private static void DrawDim(DrawingContext dc, DimLine dim, Func<Vector2, Point> P, double size)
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

            DrawText(dc, dim.Text, P(dim.TextAt), size * 0.9, DimText, dim.TextRotation ?? (dim.B - dim.A).Angle);
        }

        /// <summary>Ký hiệu block thuộc tính: nét, vòng, tô đặc, chữ thuộc tính (giá trị).</summary>
        private static void DrawSymbol(DrawingContext dc, DeploySymbol symbol, Func<Vector2, Point> P, double scale, bool selected)
        {
            Brush brush = selected ? Accent : TextBrush;
            Pen pen = Pen(brush, 0.8);
            foreach (Segment2 line in symbol.Lines)
            {
                dc.DrawLine(pen, P(line.Start), P(line.End));
            }

            foreach ((Vector2 center, double radius) in symbol.Circles)
            {
                dc.DrawEllipse(null, pen, P(center), radius * scale, radius * scale);
            }

            foreach (List<Vector2> fill in symbol.Fills.Where(f => f.Count >= 3))
            {
                dc.DrawGeometry(brush, null, Polygons(new[] { fill.Select(P) }));
            }

            foreach (DeployAttribute attribute in symbol.Attributes)
            {
                double size = attribute.Height * scale;
                Point at = P(attribute.Position);
                if (attribute.UseCenterJustification)
                {
                    at = new Point(at.X, at.Y - (attribute.Height * 0.5 * scale));
                }
                else if (!attribute.Centered)
                {
                    double w = ViewRules.EstimateWidth(attribute.Value, attribute.Height) * scale;
                    at = new Point(at.X + (w / 2), at.Y - (size / 2));
                }

                DrawText(dc, attribute.Value, at, size, brush, 0);
            }
        }

        private static Pen PenFor(DeployStroke kind) => kind switch
        {
            DeployStroke.Cut => Pen(Light, 1.8),
            DeployStroke.Outline => Pen(Light, 1.3),
            DeployStroke.Visible => Pen(Mid, 1),
            DeployStroke.Hidden => Pen(Dark, 0.7, DashStyles.Dash),
            DeployStroke.Furniture => Pen(FurnitureBrush, 0.8),
            DeployStroke.Axis => Pen(AxisBrush, 0.6, DashStyles.DashDot),
            DeployStroke.Frame => Pen(Dark, 0.9, DashStyles.Dash),
            _ => Pen(Dark, 0.6),
        };

        private static readonly Dictionary<string, Pen> Pens = new Dictionary<string, Pen>();

        private static Pen Pen(Brush brush, double width, DashStyle? dash = null)
        {
            string key = brush.GetHashCode().ToString(CultureInfo.InvariantCulture) + "|" + width.ToString(CultureInfo.InvariantCulture) + "|" + (dash?.GetHashCode() ?? 0);
            if (!Pens.TryGetValue(key, out Pen? pen))
            {
                pen = new Pen(brush, width);
                if (dash != null)
                {
                    pen.DashStyle = dash;
                }

                pen.Freeze();
                Pens[key] = pen;
            }

            return pen;
        }

        /// <summary>Cao chữ của hình (cao chữ tỷ lệ / chữ đầu tiên) — số dim, cos.</summary>
        private static double TextHeightOf(RoomViewDrawing view) =>
            view.TitleBlock?.ScaleHeight ?? view.Texts.Select(t => t.Height).DefaultIfEmpty(view.Scale > 0 ? 2.5 * view.Scale : 100).First();

        private static void DrawText(DrawingContext dc, string text, Point center, double size, Brush brush, double rotation, bool left = false, bool right = false)
        {
            if (string.IsNullOrEmpty(text) || size < 3)
            {
                return; // chữ quá nhỏ → bỏ (đỡ rối, đỡ chậm)
            }

            // Chữ không lộn ngược (như AutoCAD đọc từ dưới / phải).
            double r = rotation % (2 * Math.PI);
            if (r > Math.PI / 2 + 1e-6 && r <= 3 * Math.PI / 2 + 1e-6)
            {
                r -= Math.PI;
            }
            else if (r < -Math.PI / 2 - 1e-6)
            {
                r += Math.PI;
            }

            var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush, 1.0);
            dc.PushTransform(new RotateTransform(-r * 180 / Math.PI, center.X, center.Y));
            dc.DrawText(formatted, new Point(left ? center.X : right ? center.X - formatted.Width : center.X - (formatted.Width / 2), center.Y - (formatted.Height / 2)));
            dc.Pop();
        }

        private static Geometry Polygons(IEnumerable<IEnumerable<Point>> loops)
        {
            var geometry = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (StreamGeometryContext c = geometry.Open())
            {
                foreach (IEnumerable<Point> loop in loops)
                {
                    bool first = true;
                    foreach (Point p in loop)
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
            }

            geometry.Freeze();
            return geometry;
        }

        /// <summary>Polyline có cung (bulge) → hình WPF; Y màn hình lật nên chiều quay ngược.</summary>
        private static Geometry PolylineGeometry(DeployPolyline polyline, Func<Vector2, Point> P)
        {
            var geometry = new StreamGeometry();
            int n = polyline.Points.Count;
            if (n < 2)
            {
                return geometry;
            }

            using (StreamGeometryContext c = geometry.Open())
            {
                c.BeginFigure(P(polyline.Points[0]), false, polyline.Closed);
                int segments = polyline.Closed ? n : n - 1;
                for (int i = 0; i < segments; i++)
                {
                    Vector2 a = polyline.Points[i];
                    Vector2 b = polyline.Points[(i + 1) % n];
                    double bulge = i < polyline.Bulges.Count ? polyline.Bulges[i] : 0;
                    if (Math.Abs(bulge) < 1e-9)
                    {
                        c.LineTo(P(b), true, false);
                        continue;
                    }

                    double sweep = 4 * Math.Atan(Math.Abs(bulge));
                    Point pa = P(a);
                    Point pb = P(b);
                    double chord = (pb - pa).Length;
                    double radius = chord / (2 * Math.Sin(sweep / 2));
                    c.ArcTo(pb, new Size(radius, radius), 0, sweep > Math.PI, bulge > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true, false);
                }
            }

            geometry.Freeze();
            return geometry;
        }

        private static Rect Box(Transform2 fit, Vector2 min, Vector2 max) => new Rect(fit.To(min), fit.To(max));

        // ---------- Chọn ----------

        /// <summary>Cấu kiện gần chỗ bấm nhất (trong <see cref="HitPixels"/>); không có → mặt cắt chứa điểm ("edge:n"); không → null.</summary>
        private string? HitTest(Point screen)
        {
            RoomDeployDrawing? drawing = Drawing;
            Transform2? fit = drawing is null ? null : Fit(drawing, SheetsOf(drawing));
            if (drawing is null || fit is null)
            {
                return null;
            }

            Vector2 world = fit.Back(screen);
            double tolerance = HitPixels / fit.Scale;
            string? best = null;
            double bestDistance = tolerance;
            void Consider(DeploySource source, double distance)
            {
                if (!source.IsEmpty && distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = source.Id;
                }
            }

            foreach (RoomViewDrawing view in drawing.Views)
            {
                Vector2 p = world - view.Offset;
                if (p.X < view.Min.X - tolerance || p.X > view.Max.X + tolerance || p.Y < view.Min.Y - tolerance || p.Y > view.Max.Y + tolerance)
                {
                    continue;
                }

                foreach (DeployLine line in view.Lines)
                {
                    Consider(line.Source, line.Line.DistanceTo(p));
                }

                foreach (DeploySymbol symbol in view.Symbols)
                {
                    (Vector2 lo, Vector2 hi) = symbol.ScaledBounds();
                    Vector2 q = p - symbol.At;
                    if (q.X >= lo.X && q.X <= hi.X && q.Y >= lo.Y && q.Y <= hi.Y && symbol.Source.Kind != DeployMarkupRules.SourceKind) // ký hiệu hướng nhìn: không phải cấu kiện
                    {
                        Consider(symbol.Source, tolerance * 0.5);
                    }
                }

                foreach (DeployPolyline polyline in view.Polylines)
                {
                    List<Segment2> segments = Polyline2.Segments(polyline.Points, polyline.Closed);
                    if (segments.Count > 0)
                    {
                        Consider(polyline.Source, segments.Min(s => s.DistanceTo(p)));
                    }
                }

                if (best is null)
                {
                    foreach (DeployHatch hatch in view.Hatches.Where(h => h.Outer.Count >= 3))
                    {
                        if (RegionFinder.Contains(hatch.Outer, p))
                        {
                            Consider(hatch.Source, tolerance * 0.9);
                        }
                    }

                    for (int i = 0; i < view.Footprints.Count && i < view.Blocks.Count; i++)
                    {
                        if (view.Footprints[i].Count >= 3 && RegionFinder.Contains(view.Footprints[i], p))
                        {
                            Consider(view.Blocks[i].Source, tolerance * 0.8);
                        }
                    }
                }

                if (view.Kind != RoomViewDrawing.ElevationKind)
                {
                    foreach (KeyValuePair<int, Segment2> edge in view.EdgeSegments)
                    {
                        if (best is null && edge.Value.DistanceTo(p) <= tolerance)
                        {
                            return EdgePrefix + edge.Key.ToString(CultureInfo.InvariantCulture);
                        }
                    }
                }
            }

            if (best != null)
            {
                return best;
            }

            RoomViewDrawing? section = drawing.Views.FirstOrDefault(v => v.Kind == RoomViewDrawing.ElevationKind
                && world.X >= v.PlacedMin.X && world.X <= v.PlacedMax.X && world.Y >= v.PlacedMin.Y && world.Y <= v.PlacedMax.Y);
            return section is null ? null : EdgePrefix + section.EdgeIndex.ToString(CultureInfo.InvariantCulture);
        }

        // ---------- Khổ giấy + biến đổi ----------

        /// <summary>
        /// Khổ giấy: mỗi hình một khung (TK13) → các khung đã xếp sẵn của bộ; gộp → một tờ giấy đặt sao cho bộ nằm giữa vùng vẽ (như lệnh đặt thật). Khổ chọn không đủ →
        /// vẽ khổ sẽ đặt thật (gợi ý), viền cam.
        /// </summary>
        private List<Sheet> SheetsOf(RoomDeployDrawing drawing)
        {
            var result = new List<Sheet>();
            if (!ShowSheet)
            {
                return result;
            }

            if (drawing.Sheets.Count > 0)
            {
                for (int i = 0; i < drawing.Sheets.Count && i < drawing.Views.Count; i++)
                {
                    DeploySheet x = drawing.Sheets[i];
                    double scale = drawing.Views[i].Scale > 0 ? drawing.Views[i].Scale : drawing.Scale;
                    (Vector2 areaMin, Vector2 areaMax) = SheetFit.DrawingArea(x.PlacePaper, x.PlaceLandscape, scale);
                    result.Add(new Sheet
                    {
                        Min = x.Origin,
                        Max = x.Origin + new Vector2(x.Width, x.Height),
                        AreaMin = x.Origin + areaMin,
                        AreaMax = x.Origin + areaMax,
                        TitleTop = x.Origin.Y + areaMin.Y - (SheetFit.Padding * scale),
                        Overflow = !x.Fits,
                    });
                }

                return result;
            }

            DeploySheet sheet = drawing.Sheet;
            if (sheet is null || sheet.Paper.Length == 0 || !(drawing.Scale > 0))
            {
                return result;
            }

            string paper = sheet.PlacePaper;
            bool landscape = sheet.PlaceLandscape;
            (double w, double h) = SheetRules.Size(new SheetFrame { Paper = paper, Landscape = landscape, Scale = drawing.Scale });
            (Vector2 aMin, Vector2 aMax) = SheetFit.DrawingArea(paper, landscape, drawing.Scale);
            Vector2 shift = ((drawing.Min + drawing.Max) / 2) - ((aMin + aMax) / 2);
            result.Add(new Sheet
            {
                Min = shift,
                Max = shift + new Vector2(w, h),
                AreaMin = aMin + shift,
                AreaMax = aMax + shift,
                TitleTop = shift.Y + (aMin.Y - (SheetFit.Padding * drawing.Scale)),
                Overflow = !sheet.Fits,
            });
            return result;
        }

        private Transform2? Fit(RoomDeployDrawing drawing, List<Sheet> sheets)
        {
            Vector2 min = drawing.Min;
            Vector2 max = drawing.Max;
            foreach (Sheet sheet in sheets)
            {
                min = new Vector2(Math.Min(min.X, sheet.Min.X), Math.Min(min.Y, sheet.Min.Y));
                max = new Vector2(Math.Max(max.X, sheet.Max.X), Math.Max(max.Y, sheet.Max.Y));
            }

            double w = max.X - min.X;
            double h = max.Y - min.Y;
            if (ActualWidth < 10 || ActualHeight < 10 || w <= 0 || h <= 0)
            {
                return null;
            }

            const double margin = 12;
            double scale = Math.Min((ActualWidth - (2 * margin)) / w, (ActualHeight - (2 * margin)) / h) * _zoom;
            Vector2 center = (min + max) / 2;
            return new Transform2(center, scale, (ActualWidth / 2) + _pan.X, (ActualHeight / 2) + _pan.Y);
        }

        private void OnDrawingChanged()
        {
            RoomDeployDrawing? drawing = Drawing;
            string? selected = SelectedSource;
            if (selected != null && drawing != null && !selected.StartsWith(EdgePrefix, StringComparison.Ordinal) && !drawing.Sources.ContainsKey(selected))
            {
                SelectedSource = null; // cấu kiện không còn trong bộ
            }
        }

        /// <summary>Mẫu hatch xem trước (gạch chéo / chấm bê tông) theo điểm ảnh — thấy rõ vùng tô của từng lớp cấu tạo.</summary>
        private static Brush PatternBrush(bool concrete)
        {
            var group = new DrawingGroup();
            using (DrawingContext c = group.Open())
            {
                var line = new Pen(new SolidColorBrush(Color.FromArgb(0xB0, 0x9A, 0xA0, 0xA8)), 0.7);
                c.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x30, 0x9A, 0xA0, 0xA8)), null, new Rect(0, 0, 6, 6));
                if (concrete)
                {
                    c.DrawEllipse(line.Brush, null, new Point(1.5, 1.5), 0.7, 0.7);
                    c.DrawEllipse(line.Brush, null, new Point(4.5, 4), 0.5, 0.5);
                }
                else
                {
                    c.DrawLine(line, new Point(0, 6), new Point(6, 0));
                }
            }

            var brush = new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 6, 6), ViewportUnits = BrushMappingMode.Absolute };
            brush.Freeze();
            return brush;
        }

        private static T Freeze<T>(T freezable)
            where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }

        private sealed class Sheet
        {
            public Vector2 Min { get; set; }

            public Vector2 Max { get; set; }

            public Vector2 AreaMin { get; set; }

            public Vector2 AreaMax { get; set; }

            /// <summary>Mép trên dải khung tên.</summary>
            public double TitleTop { get; set; }

            /// <summary>Khổ đã chọn không đủ (đang vẽ khổ gợi ý / khổ vượt).</summary>
            public bool Overflow { get; set; }
        }

        /// <summary>mm → điểm ảnh (Y lật lên trên), tâm hình ở (cx, cy) màn hình.</summary>
        private sealed class Transform2
        {
            private readonly Vector2 _center;
            private readonly double _cx;
            private readonly double _cy;

            public Transform2(Vector2 center, double scale, double cx, double cy)
            {
                _center = center;
                Scale = scale;
                _cx = cx;
                _cy = cy;
            }

            public double Scale { get; }

            public Point To(Vector2 p) => new Point(_cx + ((p.X - _center.X) * Scale), _cy - ((p.Y - _center.Y) * Scale));

            public Vector2 Back(Point p) => new Vector2(_center.X + ((p.X - _cx) / Scale), _center.Y - ((p.Y - _cy) / Scale));
        }
    }
}
