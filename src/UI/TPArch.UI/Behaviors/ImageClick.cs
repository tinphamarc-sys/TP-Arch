using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TPArch.UI.Behaviors
{
    /// <summary>
    /// Bấm vào ảnh → chạy lệnh với điểm bấm CHUẨN HÓA (0..1 theo bề rộng / cao ảnh đang hiện) — ViewModel tự đổi ra toạ độ bản vẽ (vd. bảng lưới:
    /// bấm trục trên ảnh xem trước = chọn dòng). Dùng cho <see cref="Image"/> Stretch="Uniform" (ảnh không có khoảng trống quanh hình).
    /// </summary>
    public static class ImageClick
    {
        public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
            "Command",
            typeof(ICommand),
            typeof(ImageClick),
            new PropertyMetadata(null, OnChanged));

        public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

        public static void SetCommand(DependencyObject element, ICommand? value) => element.SetValue(CommandProperty, value);

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (!(d is FrameworkElement element))
            {
                return;
            }

            element.MouseLeftButtonUp -= OnClick;
            if (e.NewValue != null)
            {
                element.MouseLeftButtonUp += OnClick;
            }
        }

        private static void OnClick(object sender, MouseButtonEventArgs e)
        {
            var element = (FrameworkElement)sender;
            ICommand? command = GetCommand(element);
            if (command is null || element.ActualWidth <= 0 || element.ActualHeight <= 0)
            {
                return;
            }

            Point p = e.GetPosition(element);
            var normalized = new Point(p.X / element.ActualWidth, p.Y / element.ActualHeight);
            if (command.CanExecute(normalized))
            {
                command.Execute(normalized);
            }
        }
    }
}
