using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.Views
{
    /// <summary>
    /// Mini panel đồ nội thất. Chọn xong → trả focus về bản vẽ (đang rê đồ thì rê tiếp). Sáu ô số (Tag W, D, H, E, C, M) đi chung một đường: Enter / rời ô = áp, Esc = trả số cũ.
    /// Kéo một ô trong Thư viện: thả lên ô khác = xếp lại, lên chip loại = chuyển loại, lên chip phòng = hiện thêm ở phòng đó.
    /// </summary>
    public partial class FurnitureQuickPanel : UserControl
    {
        private const double DragStart = 6;   // điểm ảnh: rê quá chừng này mới là kéo, chưa thì vẫn là bấm chọn món
        private const double ScrollEdge = 16;  // gần mép lưới chừng này thì lưới tự cuộn

        private readonly FurnitureQuickViewModel _viewModel;
        private readonly DispatcherTimer _scroll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        private FurnitureTile? _pressed;
        private FurnitureTile? _dragged;
        private Point _pressedAt;
        private object? _target;
        private bool _after;

        public FurnitureQuickPanel(FurnitureQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            _viewModel.LibraryOpen = LibraryMore.IsOpen;
            LibraryMore.OpenChanged += (sender, e) => _viewModel.LibraryOpen = LibraryMore.IsOpen;
            _viewModel.Used += (sender, e) =>
            {
                if (LibraryMore.IsOpen && !_viewModel.Pinned)
                {
                    LibraryMore.SetOpen(false);
                }
            };
            Faces.FieldPicked += (sender, field) => FocusField(field);
            Faces.FacePicked += (sender, face) =>
            {
                if (_viewModel.CanEditFaces)
                {
                    _viewModel.ActiveFace = face;
                }
            };
            LibraryGrid.PreviewMouseLeftButtonDown += OnTilePressed;
            PreviewMouseMove += OnTileMove;
            PreviewMouseLeftButtonUp += OnTileReleased;
            LostMouseCapture += (sender, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, this))
                {
                    EndDrag();
                }
            };
            _scroll.Tick += (sender, e) => AutoScroll();
            AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnGotFocus));
            AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnLostFocus));
            AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnFieldKey));
        }

        /// <summary>Phím T: mở / gập khối Thư viện.</summary>
        public void ToggleLibrary() => LibraryMore.SetOpen(!LibraryMore.IsOpen);

        /// <summary>Esc trong bảng: đang ở một ô số → trả số cũ, bảng vẫn mở; ở ô Tìm có chữ → xóa chữ tìm.</summary>
        public bool Escape()
        {
            if (_dragged != null)
            {
                EndDrag();
                return true;
            }

            if (Field(Keyboard.FocusedElement).Length > 0)
            {
                _viewModel.Revert();
                return true;
            }

            if (Keyboard.FocusedElement is TextBox && _viewModel.Query.Length > 0)
            {
                _viewModel.Query = string.Empty;
                return true;
            }

            return false;
        }

        private static string Field(object? source) => source is TextBox box && box.Tag is string tag ? tag : string.Empty;

        private void FocusField(string field)
        {
            foreach (TextBox box in new[] { WidthBox, DepthBox, HeightBox, ElevationBox, ClearBox, MiddleBox })
            {
                if (Field(box) == field && box.IsEnabled && box.IsVisible)
                {
                    Window.GetWindow(this)?.Activate(); // bảng hiện không lấy focus — gõ số cần focus bàn phím
                    Keyboard.Focus(box);
                    box.SelectAll();
                }
            }
        }

        private void OnGotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (Field(e.OriginalSource).Length > 0)
            {
                _viewModel.ActiveField = Field(e.OriginalSource);
            }
        }

        private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (Field(e.OriginalSource).Length > 0)
            {
                _viewModel.ActiveField = string.Empty;
                _viewModel.StaysInPanel = Field(e.NewFocus).Length > 0; // Tab sang ô số kế: áp ô này, không giật focus về bản vẽ
                try
                {
                    _viewModel.CommitCommand.Execute(null);
                }
                finally
                {
                    _viewModel.StaysInPanel = false;
                }
            }
        }

        private void OnFieldKey(object sender, KeyEventArgs e)
        {
            if (Field(e.OriginalSource).Length > 0 && e.Key == Key.Enter)
            {
                e.Handled = true;
                _viewModel.CommitCommand.Execute(null);
                QuickPanelWindow.FocusDrawing();
            }
        }

        // ---- kéo xếp ô trong Thư viện (không dùng DragDrop của Windows: nó giữ luồng giao diện của AutoCAD)

        private void OnTilePressed(object sender, MouseButtonEventArgs e)
        {
            _pressed = null;
            for (DependencyObject? at = e.OriginalSource as DependencyObject; at != null && !ReferenceEquals(at, LibraryGrid); at = VisualTreeHelper.GetParent(at))
            {
                if (at is Button button)
                {
                    if (button.Command == _viewModel.UseCommand && button.DataContext is FurnitureTile tile && _viewModel.CanDrag(tile))
                    {
                        (_pressed, _pressedAt) = (tile, e.GetPosition(this));
                    }

                    return; // ô tích / sao: chỉ bấm
                }
            }
        }

        private void OnTileMove(object sender, MouseEventArgs e)
        {
            if (_dragged is null)
            {
                Vector moved = e.GetPosition(this) - _pressedAt;
                if (_pressed is null || e.LeftButton != MouseButtonState.Pressed || Math.Max(Math.Abs(moved.X), Math.Abs(moved.Y)) < DragStart)
                {
                    return;
                }

                FurnitureTile tile = _pressed;
                _pressed = null;
                if (!Mouse.Capture(this)) // lấy chuột khỏi nút của ô → nhả ra không tính là bấm
                {
                    return;
                }

                _dragged = tile;
                Cursor = Cursors.SizeAll;
                _viewModel.BeginDrag(tile);
                _scroll.Start();
            }

            FindTarget(e.GetPosition(this));
        }

        private void OnTileReleased(object sender, MouseButtonEventArgs e)
        {
            _pressed = null;
            if (_dragged is FurnitureTile tile)
            {
                e.Handled = true;
                FindTarget(e.GetPosition(this));
                (object? target, bool after) = (_target, _after);
                EndDrag();
                if (target != null)
                {
                    _viewModel.Drop(tile, target, after);
                }

                QuickPanelWindow.FocusDrawing();
            }
        }

        private void EndDrag()
        {
            if (_dragged is FurnitureTile tile)
            {
                _dragged = null; // trước khi nhả chuột: LostMouseCapture gọi lại hàm này
                _target = null;
                _scroll.Stop();
                ClearValue(CursorProperty);
                _viewModel.EndDrag(tile);
                if (IsMouseCaptured)
                {
                    ReleaseMouseCapture();
                }
            }
        }

        private void FindTarget(Point at)
        {
            object? found = null;
            bool after = false;
            for (DependencyObject? hit = InputHitTest(at) as DependencyObject; hit != null && !ReferenceEquals(hit, this); hit = VisualTreeHelper.GetParent(hit))
            {
                object? data = (hit as FrameworkElement)?.DataContext;
                if (data is FurnitureTile tile && _dragged != null && _viewModel.CanDrag(tile) && FurnitureQuickViewModel.CanDropOn(_dragged, tile)
                    && LibraryGrid.ItemContainerGenerator.ContainerFromItem(tile) is FrameworkElement cell)
                {
                    after = TranslatePoint(at, cell).X > cell.ActualWidth / 2;
                    found = tile;
                }
                else if (data is FurnitureRoomDrop || (data is FurnitureTopicChip chip && _dragged != null && FurnitureQuickViewModel.CanDropOn(_dragged, chip)))
                {
                    found = data;
                }

                if (found != null || data is FurnitureTile || data is FurnitureTopicChip)
                {
                    break;
                }
            }

            if (!ReferenceEquals(found, _target) || after != _after)
            {
                (_target, _after) = (found, after);
                _viewModel.ShowDrop(found, after);
            }
        }

        private void AutoScroll()
        {
            Point at = Mouse.GetPosition(LibraryScroll);
            if (_dragged is null || at.X < 0 || at.X > LibraryScroll.ActualWidth || at.Y < 0 || at.Y > LibraryScroll.ActualHeight)
            {
                return;
            }

            double step = at.Y < ScrollEdge ? -14 : at.Y > LibraryScroll.ActualHeight - ScrollEdge ? 14 : 0;
            if (step != 0)
            {
                LibraryScroll.ScrollToVerticalOffset(LibraryScroll.VerticalOffset + step);
                LibraryScroll.UpdateLayout();
                FindTarget(Mouse.GetPosition(this));
            }
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
