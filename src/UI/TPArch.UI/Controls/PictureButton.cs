using System.Windows;
using System.Windows.Controls;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Nút hình của giao diện kiểu E (ADR-0035): hình minh hoạ <see cref="Picture"/> trên, chữ ngắn <see cref="Label"/> dưới. Dáng ở style <c>Tpa.PictureTile</c> (Dark.xaml);
    /// nút lệnh TPA_* do <c>TPArch.UI.Shell.CommandTiles</c> dựng từ bảng Core, view chỉ dùng thẳng nút này cho việc không phải lệnh.
    /// </summary>
    public class PictureButton : Button
    {
        public static readonly DependencyProperty PictureProperty = DependencyProperty.Register(
            nameof(Picture), typeof(string), typeof(PictureButton), new PropertyMetadata(null));

        public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
            nameof(Label), typeof(string), typeof(PictureButton), new PropertyMetadata(string.Empty));

        public static readonly DependencyProperty IsAsideProperty = DependencyProperty.Register(
            nameof(IsAside), typeof(bool), typeof(PictureButton), new PropertyMetadata(false));

        /// <summary>Công cụ không dùng cho hình đang vẽ (vd. Hốc tường khi đang vẽ mặt cắt): hình + chữ mờ, vẫn bấm được.</summary>
        public bool IsAside
        {
            get => (bool)GetValue(IsAsideProperty);
            set => SetValue(IsAsideProperty, value);
        }

        /// <summary>Mã hình (Core <c>ToolPictures</c>).</summary>
        public string? Picture
        {
            get => (string?)GetValue(PictureProperty);
            set => SetValue(PictureProperty, value);
        }

        /// <summary>Chữ dưới hình, 1–3 chữ.</summary>
        public string Label
        {
            get => (string)GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }
    }
}
