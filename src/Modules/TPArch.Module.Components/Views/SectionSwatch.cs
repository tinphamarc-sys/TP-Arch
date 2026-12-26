using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Components;
using TPArch.Core.Sections;

namespace TPArch.Module.Components.Views
{
    /// <summary>
    /// Hình tiết diện thu nhỏ trong danh sách kiểu (nguyên tắc 19 AGENTS.md: danh sách kiểu ưu tiên HÌNH — mã → hình → số, như <c>WallTypeSwatch</c> tường):
    /// cột chữ nhật / tròn, dầm b × h đúng tỷ lệ; sàn = dải bản sàn dày theo tỷ lệ; trần = nét trần nhìn cắt dưới sàn. Tô mờ + viền theo màu chữ của theme; khung đủ 4 cạnh.
    /// </summary>
    public sealed class SectionSwatch : FrameworkElement
    {
        /// <summary>Hình sàn (dải nằm ngang dày <see cref="SectionB"/>).</summary>
        public const string SlabKind = "slab";

        public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
            nameof(Kind), typeof(string), typeof(SectionSwatch), new FrameworkPropertyMetadata(ColumnShape.Rectangle, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty SectionAProperty = Register(nameof(SectionA), 220.0);

        public static readonly DependencyProperty SectionBProperty = Register(nameof(SectionB), 220.0);

        /// <summary>"rect" / "round" (<see cref="ColumnShape"/>), <see cref="SlabKind"/> hoặc hình trần (<see cref="SectionCeilingKinds.Shapes"/>).</summary>
        public string Kind
        {
            get => (string)GetValue(KindProperty);
            set => SetValue(KindProperty, value);
        }

        /// <summary>Cạnh ngang (rộng cột / b dầm; tròn: đường kính), mm.</summary>
        public double SectionA
        {
            get => (double)GetValue(SectionAProperty);
            set => SetValue(SectionAProperty, value);
        }

        /// <summary>Cạnh đứng (sâu cột / h dầm; sàn: bề dày), mm.</summary>
        public double SectionB
        {
            get => (double)GetValue(SectionBProperty);
            set => SetValue(SectionBProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 6 || h < 6)
            {
                return;
            }

            Brush line = Find("Tpa.Text", Brushes.White);
            if (SectionCeilingKinds.Shapes.Contains(Kind))
            {
                DrawCeiling(dc, w, h, line);
                return;
            }

            Brush border = Find("Tpa.Border", Brushes.Gray);
            Brush fill = Find("Tpa.TextMuted", Brushes.Gray).CloneCurrentValue();
            fill.Opacity = 0.55;
            var edge = new Pen(line, 1);
            dc.DrawRectangle(Brushes.Transparent, new Pen(border, 1), new Rect(0.5, 0.5, w - 1, h - 1));

            double a = Math.Max(SectionA, 1);
            double b = Math.Max(SectionB, 1);
            double pad = 3;
            if (Kind == SlabKind)
            {
                // Dải bản sàn: dày 300 mm ≈ 60% chiều cao ô, mỏng nhất 2 px.
                double band = Math.Max(2, Math.Min(h - (2 * pad), (h - (2 * pad)) * 0.6 * b / 300));
                dc.DrawRectangle(fill, edge, new Rect(pad, (h - band) / 2, w - (2 * pad), band));
                return;
            }

            if (Kind == ColumnShape.Round)
            {
                b = a;
            }

            double scale = Math.Min((w - (2 * pad)) / a, (h - (2 * pad)) / b);
            double rw = a * scale;
            double rh = b * scale;
            var rect = new Rect((w - rw) / 2, (h - rh) / 2, rw, rh);
            if (Kind == ColumnShape.Round)
            {
                dc.DrawEllipse(fill, edge, new Point(w / 2, h / 2), rw / 2, rh / 2);
            }
            else
            {
                dc.DrawRectangle(fill, edge, rect);
            }
        }

        /// <summary>Sàn trên và tường mờ, nét trần đậm; khe rèm có lá rèm, khe LED có vệt sáng.</summary>
        private void DrawCeiling(DrawingContext dc, double w, double h, Brush line)
        {
            Point At(double x, double y) => new Point(x * w / 40, y * h / 22);
            void Path(Pen pen, params double[] xy)
            {
                var geometry = new StreamGeometry();
                using (StreamGeometryContext context = geometry.Open())
                {
                    context.BeginFigure(At(xy[0], xy[1]), false, false);
                    for (int i = 2; i + 1 < xy.Length; i += 2)
                    {
                        context.LineTo(At(xy[i], xy[i + 1]), true, true);
                    }
                }

                geometry.Freeze();
                dc.DrawGeometry(null, pen, geometry);
            }

            var around = new Pen(Find("Tpa.TextMuted", Brushes.Gray), 1);
            var board = new Pen(line, 1.6) { LineJoin = PenLineJoin.Miter };
            var light = new Pen(Find("Tpa.Accent", Brushes.OrangeRed), 1.8);
            Path(around, 2.5, 20.5, 2.5, 2.5, 37.5, 2.5, 37.5, 20.5);
            switch (Kind)
            {
                case SectionCeilingKinds.Step:
                    Path(board, 2.5, 15.5, 12, 15.5, 12, 9.5, 28, 9.5, 28, 15.5, 37.5, 15.5);
                    break;
                case SectionCeilingKinds.Curtain:
                    Path(around, 6, 7.5, 5, 10, 7, 13, 5, 16, 7, 19, 6, 20.5);
                    Path(board, 2.5, 7.5, 10.5, 7.5, 10.5, 14.5, 37.5, 14.5);
                    break;
                case SectionCeilingKinds.Led:
                    Path(board, 2.5, 15.5, 16, 15.5, 16, 8, 24, 8, 24, 15.5, 37.5, 15.5);
                    Path(light, 18, 12, 22, 12);
                    break;
                default:
                    Path(board, 2.5, 12.5, 37.5, 12.5);
                    break;
            }
        }

        private static DependencyProperty Register(string name, double value) => DependencyProperty.Register(
            name, typeof(double), typeof(SectionSwatch), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

        private Brush Find(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
    }
}
