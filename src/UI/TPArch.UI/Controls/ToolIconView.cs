using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using TPArch.Core.Palette;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Icon 20 × 20 của một nút công cụ, theo mã trong bảng Core <see cref="ToolIcons"/> (giao diện kiểu F, ADR-0037): nét chính theo màu chữ của nút chứa nó (cam khi rê chuột /
    /// lệnh đang chạy), nét phụ cùng màu, mờ hơn. Luôn vẽ đúng cỡ gốc: nét ngang, dọc nằm giữa điểm ảnh nên sắc ở màn hình 100%.
    /// </summary>
    public sealed class ToolIconView : FrameworkElement
    {
        public static readonly DependencyProperty IconKeyProperty = DependencyProperty.Register(
            nameof(IconKey), typeof(string), typeof(ToolIconView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
            typeof(ToolIconView), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.Inherits));

        private static readonly Dictionary<string, LineArt> Cache = new Dictionary<string, LineArt>(StringComparer.Ordinal);
        private static readonly ConditionalWeakTable<SolidColorBrush, SolidColorBrush> Faded = new ConditionalWeakTable<SolidColorBrush, SolidColorBrush>();

        /// <summary>Mã icon (<see cref="ToolIcons.Keys"/>).</summary>
        public string? IconKey
        {
            get => (string?)GetValue(IconKeyProperty);
            set => SetValue(IconKeyProperty, value);
        }

        /// <summary>Màu nét — thừa hưởng màu chữ của nút.</summary>
        public Brush? Foreground
        {
            get => (Brush?)GetValue(ForegroundProperty);
            set => SetValue(ForegroundProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(ToolIcons.Size, ToolIcons.Size);

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (Find(IconKey) is LineArt art && Foreground is Brush ink)
            {
                Brush faded = ink is SolidColorBrush solid ? Faded.GetValue(solid, Fade) : ink;
                Draw(drawingContext, Stroke(faded, 1.1), art.Soft);
                Draw(drawingContext, Stroke(faded, 1.1, dashed: true), art.Dash);
                Draw(drawingContext, Stroke(ink, 1.3), art.Main);
            }
        }

        /// <summary>Đọc nét một lần cho mọi nút cùng icon.</summary>
        private static LineArt? Find(string? key)
        {
            if (key is null)
            {
                return null;
            }

            if (!Cache.TryGetValue(key, out LineArt? art))
            {
                if (!(ToolIcons.Find(key) is ToolIcon icon))
                {
                    return null;
                }

                art = new LineArt(icon);
                Cache[key] = art;
            }

            return art;
        }

        private static void Draw(DrawingContext context, Pen pen, Geometry? geometry)
        {
            if (geometry != null)
            {
                context.DrawGeometry(null, pen, geometry);
            }
        }

        /// <summary>
        /// Cùng màu, nhạt hơn. Màu là BINDING tới màu nét chính: đổi giao diện sáng / tối thì icon KHÔNG vẽ lại (brush thừa hưởng chỉ đổi màu bên trong), nét phụ phải tự đổi theo.
        /// Nhạt bằng Opacity của brush, KHÔNG PushOpacity (mỗi PushOpacity là một lớp ảnh tạm, chậm và lệch màu nền).
        /// </summary>
        private static SolidColorBrush Fade(SolidColorBrush ink)
        {
            var faded = new SolidColorBrush { Opacity = 0.58 * ink.Opacity };
            BindingOperations.SetBinding(faded, SolidColorBrush.ColorProperty, new Binding(nameof(SolidColorBrush.Color)) { Source = ink, Mode = BindingMode.OneWay });
            return faded;
        }

        private static Pen Stroke(Brush brush, double thickness, bool dashed = false)
        {
            // KHÔNG Freeze bút: brush Tpa.* dùng chung (AGENTS.md mục 8).
            var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            if (dashed)
            {
                pen.DashCap = PenLineCap.Round;
                pen.DashStyle = new DashStyle(new[] { 1.55, 1.9 }, 0);
            }

            return pen;
        }

        /// <summary>Nét của một icon, đã đọc và freeze.</summary>
        private sealed class LineArt
        {
            public LineArt(ToolIcon icon)
            {
                Main = Parse(icon.Main);
                Soft = Parse(icon.Soft);
                Dash = Parse(icon.Dash);
            }

            public Geometry? Main { get; }

            public Geometry? Soft { get; }

            public Geometry? Dash { get; }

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
        }
    }
}
