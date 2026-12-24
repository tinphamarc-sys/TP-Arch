using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TPArch.Core.Palette;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Vẽ một hình minh hoạ công cụ (Core <see cref="ToolPictures"/> — giao diện kiểu E, ADR-0035): phần ĐÃ CÓ mờ theo <see cref="Muted"/>, phần công cụ VẼ RA theo
    /// <see cref="Ink"/> (nút đổi sang màu nhấn khi rê chuột / lệnh đang chạy). Giữ cỡ gốc 64 × 40 cho nét sắc, chỉ thu nhỏ khi ô hẹp; <see cref="Zoom"/> &gt; 1 = cho phóng to.
    /// </summary>
    public sealed class ToolPictureView : FrameworkElement
    {
        public static readonly DependencyProperty PictureKeyProperty = DependencyProperty.Register(
            nameof(PictureKey), typeof(string), typeof(ToolPictureView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(
            nameof(Ink), typeof(Brush), typeof(ToolPictureView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty MutedProperty = DependencyProperty.Register(
            nameof(Muted), typeof(Brush), typeof(ToolPictureView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
            nameof(Zoom), typeof(double), typeof(ToolPictureView), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

        private static readonly Dictionary<string, Shapes> Cache = new Dictionary<string, Shapes>(StringComparer.Ordinal);
        private static readonly Typeface TextFace = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        /// <summary>Mã hình (<see cref="ToolPictures.Keys"/>).</summary>
        public string? PictureKey
        {
            get => (string?)GetValue(PictureKeyProperty);
            set => SetValue(PictureKeyProperty, value);
        }

        /// <summary>Màu phần công cụ vẽ ra.</summary>
        public Brush? Ink
        {
            get => (Brush?)GetValue(InkProperty);
            set => SetValue(InkProperty, value);
        }

        /// <summary>Màu phần đã có sẵn.</summary>
        public Brush? Muted
        {
            get => (Brush?)GetValue(MutedProperty);
            set => SetValue(MutedProperty, value);
        }

        /// <summary>Phóng tối đa (1 = cỡ gốc).</summary>
        public double Zoom
        {
            get => (double)GetValue(ZoomProperty);
            set => SetValue(ZoomProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double scale = Fit(availableSize);
            return new Size(ToolPictures.Width * scale, ToolPictures.Height * scale);
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            Shapes? shapes = Find(PictureKey);
            Brush? ink = Ink;
            if (shapes is null || ink is null || RenderSize.Width <= 0 || RenderSize.Height <= 0)
            {
                return;
            }

            Brush muted = Muted ?? ink;
            double scale = Fit(RenderSize);
            double x = Math.Round((RenderSize.Width - (ToolPictures.Width * scale)) / 2);
            double y = Math.Round((RenderSize.Height - (ToolPictures.Height * scale)) / 2);
            drawingContext.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));

            Draw(drawingContext, null, Stroke(Fade(muted, 0.68), 1.2), shapes.Back);
            Draw(drawingContext, null, Stroke(Fade(muted, 0.55), 1, dashed: true), shapes.Dash);
            Draw(drawingContext, Fade(ink, 0.13), null, shapes.Fill);
            Draw(drawingContext, null, Stroke(Fade(muted, 0.9), 0.8), shapes.Hatch);
            Draw(drawingContext, null, Stroke(ink, 1.5), shapes.Main);
            Draw(drawingContext, Fade(muted, 0.85), null, shapes.MutedText);
            Draw(drawingContext, ink, null, shapes.InkText);

            drawingContext.Pop();
        }

        private static void Draw(DrawingContext context, Brush? fill, Pen? pen, Geometry? geometry)
        {
            if (geometry != null)
            {
                context.DrawGeometry(fill, pen, geometry);
            }
        }

        /// <summary>
        /// Cùng màu, nhạt hơn — bằng độ trong của chính màu, KHÔNG PushOpacity: mỗi PushOpacity là một lớp ảnh tạm phủ cả vùng vẽ lại, vừa chậm vừa làm nền sáng lệch màu quanh nút.
        /// Đổi giao diện sáng / tối: màu brush của DP đổi → OnRender chạy lại → màu nhạt tính lại.
        /// </summary>
        private static Brush Fade(Brush brush, double opacity)
        {
            if (!(brush is SolidColorBrush solid))
            {
                return brush;
            }

            Color color = solid.Color;
            color.A = (byte)Math.Round(color.A * opacity * solid.Opacity);
            var faded = new SolidColorBrush(color);
            faded.Freeze();
            return faded;
        }

        private static Pen Stroke(Brush brush, double thickness, bool dashed = false)
        {
            var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            if (dashed)
            {
                pen.DashCap = PenLineCap.Round;
                pen.DashStyle = new DashStyle(new[] { 2.4, 3d }, 0);
            }

            return pen;
        }

        private double Fit(Size size)
        {
            double max = Zoom > 0 ? Zoom : 1;
            double width = double.IsInfinity(size.Width) ? max : size.Width / ToolPictures.Width;
            double height = double.IsInfinity(size.Height) ? max : size.Height / ToolPictures.Height;
            return Math.Max(0, Math.Min(max, Math.Min(width, height)));
        }

        private static Shapes? Find(string? key)
        {
            if (key is null)
            {
                return null;
            }

            if (!Cache.TryGetValue(key, out Shapes? shapes))
            {
                ToolPicture? picture = ToolPictures.Find(key);
                if (picture is null)
                {
                    return null;
                }

                shapes = new Shapes(picture);
                Cache[key] = shapes;
            }

            return shapes;
        }

        /// <summary>Nét của một hình, đã đọc và freeze một lần cho mọi nút.</summary>
        private sealed class Shapes
        {
            public Shapes(ToolPicture picture)
            {
                Main = Parse(picture.Main);
                Fill = Parse(picture.Fill);
                Back = Parse(picture.Back);
                Dash = Parse(picture.Dash);
                Hatch = Parse(picture.Hatch);
                InkText = Text(picture, main: true);
                MutedText = Text(picture, main: false);
            }

            public Geometry? Main { get; }

            public Geometry? Fill { get; }

            public Geometry? Back { get; }

            public Geometry? Dash { get; }

            public Geometry? Hatch { get; }

            public Geometry? InkText { get; }

            public Geometry? MutedText { get; }

            private static Geometry? Parse(string? data)
            {
                if (string.IsNullOrEmpty(data))
                {
                    return null;
                }

                Geometry geometry = Geometry.Parse(data);
                geometry.Freeze();
                return geometry;
            }

            private static Geometry? Text(ToolPicture picture, bool main)
            {
                GeometryGroup? group = null;
                foreach (ToolPictureText item in picture.Texts)
                {
                    if (item.IsMain != main)
                    {
                        continue;
                    }

                    var text = new FormattedText(item.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, TextFace, item.Size, Brushes.Black, 1);
                    group ??= new GeometryGroup { FillRule = FillRule.Nonzero };
                    group.Children.Add(text.BuildGeometry(new Point(item.X - (text.Width / 2), item.Y - text.Baseline)));
                }

                group?.Freeze();
                return group;
            }
        }
    }
}
