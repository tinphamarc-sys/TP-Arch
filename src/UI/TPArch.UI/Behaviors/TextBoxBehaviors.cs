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

        /// <summary>Ô hiện ra (vd. bấm ✎ đổi tên ngay trên dòng) → tự lấy focus + bôi đen, gõ luôn không phải bấm thêm.</summary>
        public static readonly DependencyProperty FocusWhenVisibleProperty = DependencyProperty.RegisterAttached(
            "FocusWhenVisible",
            typeof(bool),
            typeof(TextBoxBehaviors),
            new PropertyMetadata(false, OnFocusWhenVisibleChanged));

        public static bool GetFocusWhenVisible(DependencyObject element) => (bool)element.GetValue(FocusWhenVisibleProperty);

        public static void SetFocusWhenVisible(DependencyObject element, bool value) => element.SetValue(FocusWhenVisibleProperty, value);

        private static void OnFocusWhenVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is TextBox box))
            {
                return;
            }

            box.IsVisibleChanged -= OnVisibleChanged;
            if ((bool)e.NewValue)
            {
                box.IsVisibleChanged += OnVisibleChanged;
            }
        }

        private static void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is TextBox box && box.IsVisible)
            {
                box.Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    box.Focus();
                    box.SelectAll();
                }), System.Windows.Threading.DispatcherPriority.Input);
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
