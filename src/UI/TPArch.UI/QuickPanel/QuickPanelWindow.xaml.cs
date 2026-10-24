using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Mini panel dùng chung (R2b): khung bảng nhỏ cạnh con trỏ — đầu bảng (icon, tên, phụ đề, ×), nội dung (UserControl của module),
    /// dòng phím tắt. Không lấy focus khi hiện; module gọi <see cref="ReturnFocus"/> sau mỗi lần người dùng chọn để phím trở lại
    /// bản vẽ. Vị trí người dùng kéo tới được nhớ theo <see cref="PositionKey"/> (trong phiên AutoCAD).
    /// </summary>
    public partial class QuickPanelWindow : Window
    {
        public static readonly DependencyProperty PanelWidthProperty = DependencyProperty.Register(
            nameof(PanelWidth), typeof(double), typeof(QuickPanelWindow), new PropertyMetadata(236.0));

        private static readonly Dictionary<string, Point> Remembered = new Dictionary<string, Point>(StringComparer.Ordinal);

        public QuickPanelWindow()
        {
            InitializeComponent();
            PreviewKeyDown += OnPreviewKeyDown;
        }

        /// <summary>Người dùng bấm × hoặc Esc trong bảng.</summary>
        public event EventHandler? CloseRequested;

        /// <summary>
        /// Một bảng nhỏ vừa hiện (sender = bảng đó). Mọi lúc chỉ MỘT bảng nhỏ: bảng của module khác (tường, cửa, cột…) nghe sự kiện
        /// này và tự ẩn.
        /// </summary>
        public static event EventHandler? AnyShown;

        /// <summary>Hàm đưa focus về vùng vẽ (module gán: Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView).</summary>
        public static Action? ReturnFocus { get; set; }

        public double PanelWidth
        {
            get => (double)GetValue(PanelWidthProperty);
            set => SetValue(PanelWidthProperty, value);
        }

        /// <summary>Loại bảng (vd. "wall.draw") — nhớ vị trí riêng.</summary>
        public string PositionKey { get; set; } = "default";

        public void SetHeader(string title, string subtitle, string iconData)
        {
            TitleText.Text = title ?? string.Empty;
            SubtitleText.Text = subtitle ?? string.Empty;
            try
            {
                IconPath.Data = string.IsNullOrEmpty(iconData) ? null : Geometry.Parse(iconData);
            }
            catch (FormatException)
            {
                IconPath.Data = null;
            }
        }

        public void SetBody(object? content) => Body.Content = content;

        /// <summary>Dòng phím tắt: mỗi mục (phím, việc) — phím rỗng = chỉ chữ.</summary>
        public void SetHints(IEnumerable<(string Key, string Text)> hints)
        {
            Hints.Children.Clear();
            foreach ((string key, string text) in hints ?? Enumerable.Empty<(string Key, string Text)>())
            {
                var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 8, 3) };
                if (!string.IsNullOrEmpty(key))
                {
                    var kbd = new Border { Child = new TextBlock { Text = key, FontFamily = new FontFamily("Consolas"), FontSize = 10.5 } };
                    kbd.SetResourceReference(StyleProperty, "Tpa.Kbd");
                    ((TextBlock)kbd.Child).SetResourceReference(TextBlock.ForegroundProperty, "Tpa.Text");
                    item.Children.Add(kbd);
                }

                var label = new TextBlock { Text = text, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, "Tpa.TextMuted");
                item.Children.Add(label);
                Hints.Children.Add(item);
            }

            HintBar.Visibility = Hints.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>
        /// Hiện bảng (không lấy focus), chủ = cửa sổ AutoCAD. Đặt cạnh điểm màn hình (pixel) <paramref name="screenX"/>,
        /// <paramref name="screenY"/> — hoặc chỗ người dùng đã kéo tới lần trước.
        /// </summary>
        public void ShowNear(IntPtr owner, int screenX, int screenY)
        {
            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(this).Owner = owner;
            }

            AnyShown?.Invoke(this, EventArgs.Empty);
            if (!IsVisible)
            {
                Show();
            }

            UpdateLayout();
            if (Remembered.TryGetValue(PositionKey, out Point saved))
            {
                Left = saved.X;
                Top = saved.Y;
                return;
            }

            Matrix fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            Point at = fromDevice.Transform(new Point(screenX, screenY));
            Rect area = SystemParameters.WorkArea;
            double left = at.X + 18;
            double top = at.Y + 18;
            if (left + ActualWidth > area.Right)
            {
                left = at.X - ActualWidth - 18;
            }

            if (top + ActualHeight > area.Bottom)
            {
                top = area.Bottom - ActualHeight;
            }

            Left = Math.Max(area.Left, left);
            Top = Math.Max(area.Top, top);
        }

        /// <summary>Vị trí con trỏ chuột (pixel màn hình).</summary>
        public static (int X, int Y) CursorPosition() => GetCursorPos(out NativePoint p) ? (p.X, p.Y) : (200, 200);

        public static void FocusDrawing()
        {
            try
            {
                ReturnFocus?.Invoke();
            }
            catch (Exception)
            {
                // Không trả được focus: người dùng bấm vào bản vẽ là xong.
            }
        }

        private void OnHeaderDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed)
            {
                return;
            }

            try
            {
                DragMove();
                Remembered[PositionKey] = new Point(Left, Top);
            }
            catch (InvalidOperationException)
            {
                // DragMove chỉ chạy khi nút trái đang giữ.
            }

            FocusDrawing();
        }

        private void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);
    }
}
