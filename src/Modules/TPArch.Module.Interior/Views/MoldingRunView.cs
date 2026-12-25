using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Interior;
using TPArch.UI.Themes;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Interior.Views
{
    /// <summary>
    /// Dải chỉ / len thu nhỏ trên bảng nhỏ (spec docs/specs/ui/draw-any-view.md mục 10): đúng biên dạng đang dùng và đúng nét tool sẽ vẽ (<see cref="MoldingRunRules.Build"/>), nên nhìn hình là biết
    /// hai đầu đang cắt, thấy hay cụt. Đầu có tường thì vẽ mặt tường mờ. Chỉ hiển thị; hai nửa bấm được nằm chồng lên trong XAML.
    /// </summary>
    public sealed class MoldingRunView : FrameworkElement
    {
        public static readonly DependencyProperty MoldingProperty = DependencyProperty.Register(
            nameof(Molding), typeof(CeilingMolding), typeof(MoldingRunView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        private const double Side = 10;
        private const double Edge = 7;
        private const double MinProfile = 9; // len dày 12 mà cao 100: phóng ngang cho thấy được biên dạng
        private const double MaxProfile = 34;

        private static readonly Pen Around = Line(PreviewColors.Dim, 1, 0.45);
        private static readonly Pen Seen = Line(PreviewColors.Dim, 1, 1);
        private static readonly Pen Cut = Line(PreviewColors.Ink, 1.4, 1);
        private static readonly Brush CutFill = Faded(PreviewColors.Accent, 0.45);

        public MoldingRunView()
        {
            SnapsToDevicePixels = true;
            IsHitTestVisible = false;
        }

        /// <summary>Chỉ đang vẽ / đang sửa; <c>Run.EndA</c> = đầu trái, <c>Run.EndB</c> = đầu phải.</summary>
        public CeilingMolding? Molding
        {
            get => (CeilingMolding?)GetValue(MoldingProperty);
            set => SetValue(MoldingProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double width = RenderSize.Width, height = RenderSize.Height;
            var frame = new RectangleGeometry(new Rect(RenderSize), 6, 6);
            dc.DrawGeometry(PreviewColors.Background, null, frame);
            if (!(Molding is CeilingMolding molding) || molding.Width <= 0 || molding.Height <= 0 || width < 60 || height < 20)
            {
                return;
            }

            double down = (height - (2 * Edge)) / molding.Height;
            double across = Math.Min(Math.Max(down, MinProfile / molding.Width), MaxProfile / molding.Width);
            int left = molding.Run?.EndA ?? MoldingEnds.Cut, right = molding.Run?.EndB ?? MoldingEnds.Cut;
            CeilingMolding sample = molding.Clone();
            sample.Kind = MoldingKinds.Run;
            sample.Run = MoldingRunRules.FromClicks(new[] { Vector2.Zero, new Vector2((width - (2 * Side)) / across, 0) }, null, left, right);
            if (sample.Run is null)
            {
                return;
            }

            double slab = molding.IsFloor ? height - Edge : Edge;
            Point At(Vector2 p) => new Point(Math.Round(Side + (p.X * across)) + 0.5, Math.Round(slab - (p.Y * down)) + 0.5);
            dc.PushClip(frame);
            double from = left == MoldingEnds.Open ? 0 : Side, to = right == MoldingEnds.Open ? width : width - Side;
            dc.DrawLine(Around, new Point(from, slab + 0.5), new Point(to, slab + 0.5));
            foreach (double x in new[] { from, to }.Where(x => x > 0 && x < width))
            {
                dc.DrawLine(Around, new Point(Math.Round(x) + 0.5, 0), new Point(Math.Round(x) + 0.5, height));
            }

            MoldingRunShape shape = MoldingRunRules.Build(sample);
            foreach (List<Vector2> line in shape.Seen.Append(new List<Vector2> { shape.BottomA, shape.BottomB }))
            {
                dc.DrawGeometry(null, Seen, Outline(line, false, At));
            }

            foreach (List<Vector2> cut in shape.Cut)
            {
                dc.DrawGeometry(CutFill, Cut, Outline(cut, true, At));
            }

            dc.Pop();
        }

        private static Geometry Outline(IReadOnlyList<Vector2> points, bool closed, Func<Vector2, Point> at)
        {
            var geometry = new StreamGeometry();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(at(points[0]), closed, closed);
                context.PolyLineTo(points.Skip(1).Select(at).ToList(), true, true);
            }

            geometry.Freeze();
            return geometry;
        }

        private static Pen Line(Brush brush, double thickness, double opacity)
        {
            var pen = new Pen(Faded(brush, opacity), thickness) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }

        private static Brush Faded(Brush brush, double opacity)
        {
            Brush copy = brush.Clone();
            copy.Opacity = opacity;
            copy.Freeze();
            return copy;
        }
    }
}
