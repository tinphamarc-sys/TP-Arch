using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Ô chọn nhanh thư viện cửa (<see cref="DoorLibraryPickerModel"/>): MỘT ô mở một lúc, đặt cạnh mini panel đang hiện (phải, hết chỗ thì trái), không lấy focus
    /// (dòng lệnh chọn trên bản vẽ chạy cùng lúc). Tự đóng khi: chọn / lưu xong, Esc, ×, mini panel đóng, hoặc người mở gọi <see cref="IDisposable.Dispose"/>.
    /// </summary>
    public partial class DoorLibraryPicker : Window
    {
        private static DoorLibraryPicker? _current;

        private DoorLibraryPicker(DoorLibraryPickerModel model)
        {
            InitializeComponent();
            DataContext = model;
            model.CloseRequested += (sender, args) => SafeClose();
            PreviewKeyDown += (sender, args) =>
            {
                if (args.Key == Key.Escape)
                {
                    args.Handled = true;
                    SafeClose();
                }
            };
            QuickPanelWindow.VisibilityChanged += OnPanelVisibility;
            Closed += (sender, args) =>
            {
                QuickPanelWindow.VisibilityChanged -= OnPanelVisibility;
                if (model.IsSave)
                {
                    QuickPanelWindow.FocusDrawing(); // chế độ Lưu đã lấy phím — đóng (Esc / × / Lưu) thì trả phím cho bản vẽ
                }

                if (ReferenceEquals(_current, this))
                {
                    _current = null;
                }
            };
        }

        /// <summary>Có ô chọn nhanh đang mở.</summary>
        public static bool IsOpen => _current != null;

        /// <summary>
        /// Mở ô (đóng ô cũ nếu có), chủ = cửa sổ AutoCAD <paramref name="owner"/>. Trả về vật đóng ô — người mở gọi Dispose khi lệnh chọn trên bản vẽ xong.
        /// </summary>
        /// <param name="anchor">Vùng (toạ độ màn hình, đơn vị WPF) để đặt ô bên cạnh — vd. ô mẫu trong bảng Mã cửa; null = cạnh mini panel đang hiện.</param>
        public static IDisposable Open(DoorLibraryPickerModel model, IntPtr owner, Rect? anchor = null)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            _current?.SafeClose();
            owner = owner != IntPtr.Zero ? owner : QuickPanelWindow.VisibleOwner;
            var picker = new DoorLibraryPicker(model) { _followPanels = anchor is null };
            if (owner != IntPtr.Zero)
            {
                new WindowInteropHelper(picker).Owner = owner;
            }

            _current = picker;
            picker.Show();
            picker.UpdateLayout();
            picker.Place(anchor);
            if (model.IsSave)
            {
                picker.Activate(); // gõ tên: ô này cần phím (chỉ ở chế độ Lưu)
                picker.NameBox.Focus();
                picker.NameBox.SelectAll();
            }

            return new Closer(picker);
        }

        /// <summary>Đóng ô đang mở (nếu có).</summary>
        public static void CloseCurrent() => _current?.SafeClose();

        private void Place(Rect? anchor)
        {
            Rect area = SystemParameters.WorkArea;
            Rect? panel = anchor ?? QuickPanelWindow.VisibleBounds;
            double left;
            double top;
            if (panel is Rect p)
            {
                left = p.Right - 14;
                if (left + ActualWidth > area.Right)
                {
                    left = p.Left - ActualWidth + 14;
                }

                top = p.Top;
            }
            else
            {
                (int x, int y) = QuickPanelWindow.CursorPosition();
                Matrix fromDevice = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
                Point at = fromDevice.Transform(new Point(x, y));
                left = at.X + 18;
                top = at.Y + 18;
            }

            Left = Math.Min(Math.Max(area.Left, left), area.Right - ActualWidth);
            Top = Math.Min(Math.Max(area.Top, top), area.Bottom - ActualHeight);
        }

        private void OnPanelVisibility(object? sender, EventArgs e)
        {
            if (_followPanels && !QuickPanelWindow.AnyVisible)
            {
                SafeClose(); // mini panel đóng (Esc / bỏ chọn) → ô chọn nhanh đi theo
            }
        }

        private void OnNameKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is DoorLibraryPickerModel model && model.SaveCommand.CanExecute(null))
            {
                e.Handled = true;
                model.SaveCommand.Execute(null);
            }
        }

        private bool _closed;
        private bool _followPanels = true; // mở cạnh mini panel → đóng theo panel; mở trong bảng (anchor) → đóng theo bảng chủ

        private void SafeClose()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            try
            {
                Close();
            }
            catch (InvalidOperationException)
            {
                // đang đóng
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly DoorLibraryPicker _picker;

            public Closer(DoorLibraryPicker picker)
            {
                _picker = picker;
            }

            public void Dispose() => _picker.Dispatcher.Invoke(_picker.SafeClose);
        }
    }
}
