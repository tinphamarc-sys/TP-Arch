using System.Windows;
using System.Windows.Data;

namespace TPArch.UI.Shell
{
    /// <summary>
    /// Nút thao tác chính của một tab đặt ở đầu trang, bên phải tên tab (quy tắc giao diện 11 — vd. 💾 Lưu của tab Dự án), không để dưới đáy.
    /// Trong view của tab: <c>&lt;shell:TabHeader.Actions&gt;…&lt;/shell:TabHeader.Actions&gt;</c>; khung <see cref="TpaShell"/> hiện nó cạnh tên tab,
    /// DataContext = DataContext của view.
    /// </summary>
    public static class TabHeader
    {
        public static readonly DependencyProperty ActionsProperty = DependencyProperty.RegisterAttached(
            "Actions", typeof(FrameworkElement), typeof(TabHeader), new PropertyMetadata(null, OnActionsChanged));

        public static FrameworkElement? GetActions(DependencyObject element) => (FrameworkElement?)element.GetValue(ActionsProperty);

        public static void SetActions(DependencyObject element, FrameworkElement? value) => element.SetValue(ActionsProperty, value);

        private static void OnActionsChanged(DependencyObject view, DependencyPropertyChangedEventArgs e)
        {
            if (e.NewValue is FrameworkElement actions && view is FrameworkElement owner)
            {
                // Nút nằm ở khung (ngoài cây của view) → mượn DataContext của view.
                actions.SetBinding(FrameworkElement.DataContextProperty, new Binding(nameof(FrameworkElement.DataContext)) { Source = owner });
            }
        }
    }
}
