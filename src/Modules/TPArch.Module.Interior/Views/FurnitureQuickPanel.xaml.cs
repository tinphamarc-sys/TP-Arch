using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.Views
{
    /// <summary>
    /// Mini panel đồ nội thất. Chọn xong → trả focus về bản vẽ (đang rê đồ thì rê tiếp). Sáu ô số (Tag W, D, H, E, C, M) đi chung một đường: Enter / rời ô = áp, Esc = trả số cũ.
    /// </summary>
    public partial class FurnitureQuickPanel : UserControl
    {
        private readonly FurnitureQuickViewModel _viewModel;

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
            AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnGotFocus));
            AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnLostFocus));
            AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnFieldKey));
        }

        /// <summary>Rê vào / ra nút phạm vi (true = vào) — các món sắp đổi sáng lên trên bản vẽ.</summary>
        public event EventHandler<bool>? SpreadHover;

        /// <summary>Phím T: mở / gập khối Thư viện.</summary>
        public void ToggleLibrary() => LibraryMore.SetOpen(!LibraryMore.IsOpen);

        /// <summary>Esc trong bảng: đang ở một ô số → trả số cũ, bảng vẫn mở; ở ô Tìm có chữ → xóa chữ tìm.</summary>
        public bool Escape()
        {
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

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnSpreadEnter(object sender, MouseEventArgs e) => SpreadHover?.Invoke(this, true);

        private void OnSpreadLeave(object sender, MouseEventArgs e) => SpreadHover?.Invoke(this, false);
    }
}
