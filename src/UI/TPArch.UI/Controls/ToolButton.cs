using System.Windows;
using System.Windows.Controls;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Nút công cụ của giao diện kiểu F (ADR-0037, spec docs/specs/ui/icon-tabs.md): icon nét <see cref="Icon"/> trên, chữ ngắn <see cref="Label"/> dưới. Dáng ở style
    /// <c>Tpa.ToolTile</c>, chỉ icon = <c>Tpa.ToolTile.Icon</c> (Dark.xaml). Nút lệnh TPA_* do <c>TPArch.UI.Shell.CommandTiles</c> dựng từ bảng Core; view chỉ dùng thẳng nút này
    /// cho việc không phải lệnh (thẻ nội dung mặt bằng).
    /// </summary>
    public class ToolButton : Button
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
            nameof(Icon), typeof(string), typeof(ToolButton), new PropertyMetadata(null));

        public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
            nameof(Label), typeof(string), typeof(ToolButton), new PropertyMetadata(string.Empty));

        /// <summary>Mã icon (Core <c>ToolIcons</c>).</summary>
        public string? Icon
        {
            get => (string?)GetValue(IconProperty);
            set => SetValue(IconProperty, value);
        }

        /// <summary>Chữ dưới icon, 1–3 chữ.</summary>
        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }
    }
}
