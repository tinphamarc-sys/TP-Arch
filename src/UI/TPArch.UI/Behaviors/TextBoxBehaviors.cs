using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TPArch.UI.Behaviors
{
    /// <summary>
    /// Bấm vào ô nhập (hoặc Tab tới) → bôi đen toàn bộ chữ, gõ ngay là thay giá trị cũ.
    /// Bấm lần nữa khi đang nhập thì đặt con trỏ bình thường. Bật sẵn trong style Tpa.TextBox.
    /// </summary>
    public static class TextBoxBehaviors
    {
        public static readonly DependencyProperty SelectAllOnFocusProperty = DependencyProperty.RegisterAttached(
            "SelectAllOnFocus",
            typeof(bool),
            typeof(TextBoxBehaviors),
            new PropertyMetadata(false, OnChanged));

        public static bool GetSelectAllOnFocus(DependencyObject element) => (bool)element.GetValue(SelectAllOnFocusProperty);

        public static void SetSelectAllOnFocus(DependencyObject element, bool value) => element.SetValue(SelectAllOnFocusProperty, value);

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is TextBox box))
            {
                return;
            }

            box.GotKeyboardFocus -= OnGotKeyboardFocus;
            box.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            if ((bool)e.NewValue)
            {
                box.GotKeyboardFocus += OnGotKeyboardFocus;
                box.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            }
        }

        private static void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => ((TextBox)sender).SelectAll();

        private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var box = (TextBox)sender;
            if (!box.IsKeyboardFocusWithin && box.IsEnabled && !box.IsReadOnly)
            {
                // Lần bấm đầu: chỉ lấy focus (GotKeyboardFocus sẽ bôi đen), không để cú bấm bỏ bôi đen.
                box.Focus();
                e.Handled = true;
            }
        }
    }
}
