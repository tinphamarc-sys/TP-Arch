using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Lỗi nhập theo ô (Quy chuẩn UI v2 — D3): ô có lỗi → viền đỏ; dưới ô một dòng icon ✕ + câu ngắn (không chỉ dựa vào màu viền).
    /// Dùng ở bảng biết lỗi theo từng ô; bảng chỉ có một lỗi chung thì giữ dòng lỗi ở chân bảng. Ví dụ:
    /// <code>
    /// &lt;TextBox Style="{StaticResource Tpa.Field.Box}" c:FieldError.Message="{Binding HeightError}" /&gt;
    /// &lt;c:FieldError Message="{Binding HeightError}" /&gt;
    /// </code>
    /// </summary>
    public sealed class FieldError : ContentControl
    {
        public static readonly DependencyProperty MessageProperty = DependencyProperty.RegisterAttached(
            "Message", typeof(string), typeof(FieldError), new PropertyMetadata(string.Empty, OnMessageChanged));

        private readonly TextBlock _text;

        public FieldError()
        {
            Focusable = false;
            IsTabStop = false;
            var icon = new System.Windows.Shapes.Path
            {
                Width = 20,
                Height = 20,
                Stretch = Stretch.None,
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.65, 0.65),
                Margin = new Thickness(-4, -4, -2, -4),
            };
            icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Tpa.Danger");
            icon.SetResourceReference(System.Windows.Shapes.Path.DataProperty, "Tpa.Icon.Error");

            _text = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            _text.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.Danger");

            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(_text);
            Content = row;
            Visibility = Visibility.Collapsed;
        }

        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public static string GetMessage(DependencyObject element) => (string)element.GetValue(MessageProperty);

        public static void SetMessage(DependencyObject element, string value) => element.SetValue(MessageProperty, value);

        private static void OnMessageChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            string text = e.NewValue as string ?? string.Empty;
            bool hasError = text.Trim().Length > 0;

            if (d is FieldError self)
            {
                self._text.Text = text;
                self.Visibility = hasError ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            if (d is Control control)
            {
                if (hasError)
                {
                    control.SetResourceReference(Control.BorderBrushProperty, "Tpa.Danger");
                }
                else
                {
                    control.ClearValue(Control.BorderBrushProperty);
                }
            }
        }
    }
}
