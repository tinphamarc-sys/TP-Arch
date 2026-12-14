using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Mini panel cửa dùng chung (11/12) — một bố cục cho cửa tool vẽ trong file, cửa xref ở file tổng, ô cửa nền đối tác (<see cref="DoorPanelModel"/>). Ô số: Enter / rời ô → đẩy
    /// giá trị vào ViewModel (áp ngay); chọn xong → trả focus về bản vẽ.
    /// </summary>
    public partial class DoorPanel : UserControl
    {
        public DoorPanel(DoorPanelModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            Unloaded += (_, __) => ResetDrag(); // panel ẩn / đóng giữa lúc kéo → không để con trỏ kéo kẹt
            IsVisibleChanged += (_, e) =>
            {
                if (!(bool)e.NewValue)
                {
                    ResetDrag();
                }
            };
        }

        private static void Push(object sender) => (sender as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

        private void OnCommit(object sender, RoutedEventArgs e) => Push(sender);

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                Push(sender);
                e.Handled = true;
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        // ---------------------------------------------------------------- nhấn giữ ô mẫu → kéo ra bản vẽ (14/12)

        /// <summary>Chỗ nhấn chuột trên ô mẫu (toạ độ panel) + mặt của ô; null = không nhấn.</summary>
        private Point? _press;

        private string _pressView = string.Empty;

        /// <summary>Ô đang được nhấn (kéo chỉ tính trên đúng ô đã nhấn).</summary>
        private object? _pressSender;

        private bool _dragging;

        private void OnSampleDown(object sender, MouseButtonEventArgs e)
        {
            _press = e.GetPosition(this);
            _pressView = (sender as Button)?.CommandParameter as string ?? string.Empty;
            _pressSender = sender;
            _dragging = false;
        }

        private void OnSampleMove(object sender, MouseEventArgs e)
        {
            if (_press is null || _dragging || !ReferenceEquals(sender, _pressSender) || !((sender as UIElement)?.IsMouseCaptured ?? false)
                || e.LeftButton != MouseButtonState.Pressed || !(DataContext is DoorPanelModel model) || !model.CanDrag(_pressView))
            {
                return;
            }

            Vector moved = e.GetPosition(this) - _press.Value;
            if (Math.Abs(moved.X) > SystemParameters.MinimumHorizontalDragDistance * 2 || Math.Abs(moved.Y) > SystemParameters.MinimumVerticalDragDistance * 2)
            {
                _dragging = true; // ô vẫn giữ chuột (nút bấm bắt chuột) → nhả ở đâu cũng về đây
                Mouse.OverrideCursor = Cursors.SizeAll;
            }
        }

        private void OnSampleUp(object sender, MouseButtonEventArgs e)
        {
            bool dragging = _dragging;
            string view = _pressView;
            ResetDrag();
            if (!dragging)
            {
                return; // bấm thường → nút chạy lệnh quét mẫu như cũ
            }

            e.Handled = true; // không phải bấm: không quét mẫu
            (sender as UIElement)?.ReleaseMouseCapture();
            Window? window = Window.GetWindow(this);
            Point at = window is null ? new Point(-1, -1) : e.GetPosition(window);
            bool outside = window is null || at.X < 0 || at.Y < 0 || at.X > window.ActualWidth || at.Y > window.ActualHeight;
            if (outside && DataContext is DoorPanelModel model)
            {
                model.DragOut(view); // nhả ngoài panel → lệnh đặt cửa: cửa theo con trỏ, bấm chỗ đặt
            }
        }

        private void OnSampleLost(object sender, MouseEventArgs e) => ResetDrag(); // Alt+Tab / AutoCAD giành chuột: bỏ lần nhấn (cả khi chưa thành kéo)

        private void ResetDrag()
        {
            bool dragging = _dragging;
            _press = null;
            _pressSender = null;
            _dragging = false;
            if (dragging)
            {
                Mouse.OverrideCursor = null; // chỉ trả con trỏ do chính panel đặt
            }
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
