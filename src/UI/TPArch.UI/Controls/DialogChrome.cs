using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Khung tự vẽ cho bảng giữa màn hình (bảng mở rộng — demo kiểu C duyệt 15/12, docs/reference/kieu-c/bang-mo-rong.pdf): bỏ thanh tiêu đề Windows,
    /// thay bằng thanh tên ô icon cam nhạt + tên đậm + ×, khung bo 10 có bóng; kéo thanh tên để dời, Esc / × = đóng như nút Hủy.
    /// Dùng: <c>&lt;Window … c:DialogChrome.Icon="Tpa.Icon.Grid"&gt;</c> (khóa icon trong Dark.xaml). Phải gắn TRƯỚC khi bảng hiện (gắn trong XAML là đúng).
    /// </summary>
    public static class DialogChrome
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
            "Icon", typeof(string), typeof(DialogChrome), new PropertyMetadata(null, OnIconChanged));

        public static string? GetIcon(DependencyObject element) => (string?)element.GetValue(IconProperty);

        public static void SetIcon(DependencyObject element, string? value) => element.SetValue(IconProperty, value);

        private static void OnIconChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is Window window) || e.OldValue != null)
            {
                return;
            }

            // Cửa sổ trong suốt + tự vẽ khung: phải đặt trước khi có HWND (lúc đọc XAML là đúng).
            window.WindowStyle = WindowStyle.None;
            window.AllowsTransparency = true;
            window.Background = Brushes.Transparent;
            window.Initialized += OnInitialized;
            window.PreviewKeyDown += OnPreviewKeyDown;
        }

        private static void OnInitialized(object? sender, EventArgs e)
        {
            if (!(sender is Window window) || !(window.TryFindResource("Tpa.Dialog.Template") is ControlTemplate template))
            {
                return;
            }

            // Nền thật do khung (Tpa.Dialog.Template) vẽ; Background của Window (XAML gán sau) phải trong suốt để thấy bo góc + bóng.
            window.Background = Brushes.Transparent;

            // Bảng kéo giãn được (CanResize…) → mép kéo của WindowChrome (khung tự vẽ không có viền Windows); bảng cố định giữ NoResize.
            if (window.ResizeMode != ResizeMode.NoResize)
            {
                window.ResizeMode = ResizeMode.CanResize;
                System.Windows.Shell.WindowChrome.SetWindowChrome(window, new System.Windows.Shell.WindowChrome
                {
                    CaptionHeight = 0,
                    ResizeBorderThickness = new Thickness(10),
                    GlassFrameThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(0),
                    UseAeroCaptionButtons = false,
                });
            }

            // lề bóng 12 px mỗi bên của Tpa.Dialog.Template (đọc sau khi XAML gán xong Width / Height)
            if (!double.IsNaN(window.Width))
            {
                window.Width += 24;
            }

            if (!double.IsNaN(window.Height))
            {
                window.Height += 24;
            }

            window.Template = template;
            window.ApplyTemplate();
            if (template.FindName("PART_Icon", window) is Path icon && window.TryFindResource(GetIcon(window) ?? string.Empty) is Geometry data)
            {
                icon.Data = data;
            }
            else if (template.FindName("PART_IconChip", window) is FrameworkElement chip)
            {
                chip.Visibility = Visibility.Collapsed;
            }

            if (template.FindName("PART_TitleBar", window) is UIElement bar)
            {
                bar.MouseLeftButtonDown += (s, a) =>
                {
                    if (a.ButtonState == MouseButtonState.Pressed)
                    {
                        try
                        {
                            window.DragMove();
                        }
                        catch (InvalidOperationException)
                        {
                            // nhả chuột giữa chừng — bỏ qua
                        }
                    }
                };
            }

            if (template.FindName("PART_Close", window) is Button close)
            {
                close.Click += (s, a) => Cancel(window);
            }
        }

        // Esc = như nút Hủy khi bảng không có nút IsCancel (bảng có nút Hủy IsCancel thì WPF tự xử lý trước).
        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && sender is Window window && !HasCancelButton(window))
            {
                e.Handled = true;
                Cancel(window);
            }
        }

        private static bool HasCancelButton(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is Button button && button.IsCancel && button.IsVisible)
                {
                    return true;
                }

                if (HasCancelButton(child))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Cancel(Window window)
        {
            try
            {
                window.DialogResult = false; // bảng ShowDialog: đóng như Hủy
            }
            catch (InvalidOperationException)
            {
                window.Close(); // bảng không mở bằng ShowDialog
            }
        }
    }
}
