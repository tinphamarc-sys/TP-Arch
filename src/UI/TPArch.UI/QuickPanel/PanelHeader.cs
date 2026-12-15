using System.Windows;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Nút thao tác trên ĐẦU mini panel, cạnh × (kiểu C, demo duyệt 15/12 — docs/reference/kieu-c/mini-panel.pdf: lật, xóa đỏ, ⟳…): khai báo ngay trong XAML thân panel,
    /// <see cref="QuickPanelWindow.SetBody"/> tự đưa lên đầu bảng, cùng DataContext với thân panel.
    /// <code>
    /// &lt;q:PanelHeader.Actions&gt;&lt;StackPanel Orientation="Horizontal"&gt;…nút Tpa.IconButton / Tpa.IconButton.Danger…&lt;/StackPanel&gt;&lt;/q:PanelHeader.Actions&gt;
    /// </code>
    /// </summary>
    public static class PanelHeader
    {
        public static readonly DependencyProperty ActionsProperty = DependencyProperty.RegisterAttached(
            "Actions", typeof(FrameworkElement), typeof(PanelHeader), new PropertyMetadata(null));

        public static FrameworkElement? GetActions(DependencyObject element) => (FrameworkElement?)element.GetValue(ActionsProperty);

        public static void SetActions(DependencyObject element, FrameworkElement? value) => element.SetValue(ActionsProperty, value);
    }
}
