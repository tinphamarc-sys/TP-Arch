using System.Windows;
using System.Windows.Media;
using TPArch.UI.Hatching;

namespace TPArch.UI.Controls
{
    /// <summary>Ô vật liệu thu nhỏ: đúng mẫu hatch của vật liệu trong khung mảnh; tên rỗng = ô trống (không hatch).</summary>
    public sealed class HatchSwatch : FrameworkElement
    {
        public static readonly DependencyProperty PatternProperty = DependencyProperty.Register(
            nameof(Pattern), typeof(string), typeof(HatchSwatch), new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

        public string Pattern
        {
            get => (string)GetValue(PatternProperty);
            set => SetValue(PatternProperty, value);
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (ActualWidth < 6 || ActualHeight < 6)
            {
                return;
            }

            // KHÔNG Freeze bút: brush Tpa.* dùng chung, freeze làm hỏng đổi sáng / tối (AGENTS.md mục 8).
            var box = new Rect(0.5, 0.5, ActualWidth - 1, ActualHeight - 1);
            var shape = new RectangleGeometry(box, 2, 2);
            dc.DrawGeometry(Brushes.Transparent, null, shape);
            HatchPatternGeometry.Draw(dc, shape, box, Pattern, Find("Tpa.TextMuted", Brushes.Gray));
            dc.DrawGeometry(null, new Pen(Find("Tpa.Text", Brushes.White), 1), shape);
        }

        private Brush Find(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;
    }
}
