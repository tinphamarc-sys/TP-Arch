using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.Controls;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Cửa sổ "Thư viện cửa" TP_Doors. Mở bằng Application.ShowModalWindow (từ lệnh) hoặc ShowDialog (từ bảng cửa).
    /// Đóng khi ViewModel yêu cầu (nút cần thao tác trong bản vẽ / Dùng bộ cửa); hỏi lưu nếu còn thay đổi.
    /// </summary>
    public partial class DoorLibraryWindow : Window
    {
        private readonly DoorLibraryViewModel _viewModel;
        private bool _closingByRequest;

        public DoorLibraryWindow(DoorLibraryViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            viewModel.CloseRequested += (sender, args) =>
            {
                _closingByRequest = true;
                Close();
            };
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_closingByRequest || !_viewModel.IsDirty)
            {
                return;
            }

            if (!_viewModel.TrySave())
            {
                e.Cancel = true; // như đổi mẫu / đổi phần: tự lưu; lưu lỗi → giữ bảng, lỗi ở chân bảng
            }
        }

        private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.UseVisible && _viewModel.UseCommand.CanExecute(null))
            {
                _viewModel.UseCommand.Execute(null);
            }
        }

        /// <summary>Icon thư mục: chọn thư mục thư viện mới (mở sẵn thư mục đang dùng).</summary>
        private void OnChangeRoot(object sender, RoutedEventArgs e)
        {
            string? folder = FolderPicker.Pick(new WindowInteropHelper(this).Handle, _viewModel.RootPath, "Chọn thư mục thư viện cửa (TP_Doors)");
            if (folder != null)
            {
                _viewModel.ChangeRoot(folder);
            }
        }

        /// <summary>Xóa nhóm: nhóm có mẫu → hỏi lại (xóa cả file mẫu trong nhóm).</summary>
        private void OnDeleteGroup(object sender, RoutedEventArgs e)
        {
            if (!_viewModel.CanEditGroup)
            {
                return;
            }

            int count = _viewModel.SelectedGroupCount;
            if (count > 0 && MessageBox.Show(this, $"Xóa nhóm \"{_viewModel.SelectedGroup?.Name}\" cùng {count} mẫu trong nhóm?", "TP-Arch",
                MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK)
            {
                return;
            }

            _viewModel.DeleteGroupCommand.Execute(null);
        }

        private void OnGroupBoxLostFocus(object sender, RoutedEventArgs e)
        {
            if (_viewModel.RenameGroupCommand.CanExecute(null))
            {
                _viewModel.RenameGroupCommand.Execute(null);
            }
        }
    }
}
