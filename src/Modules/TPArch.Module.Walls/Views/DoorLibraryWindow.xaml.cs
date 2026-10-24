using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Cửa sổ "Thư viện cửa". Mở bằng Application.ShowModalWindow (từ lệnh) hoặc ShowDialog (từ bảng cửa).
    /// Đóng khi ViewModel yêu cầu (nút cần thao tác trong bản vẽ / Dùng model); hỏi lưu nếu còn thay đổi.
    /// </summary>
    public partial class DoorLibraryWindow : Window
    {
        private const string Filter = "Thư viện cửa TP-Arch (*.json)|*.json";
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

            MessageBoxResult answer = MessageBox.Show(
                this, "Thư viện cửa có thay đổi chưa lưu. Lưu lại?", "TP-Arch", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (answer == MessageBoxResult.Cancel || (answer == MessageBoxResult.Yes && !_viewModel.TrySave()))
            {
                e.Cancel = true;
            }
        }

        private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.UseVisible && _viewModel.UseCommand.CanExecute(null))
            {
                _viewModel.UseCommand.Execute(null);
            }
        }

        private void OnImport(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = Filter, Title = "Nhập thư viện cửa" };
            if (dialog.ShowDialog(this) == true)
            {
                _viewModel.ImportFrom(dialog.FileName);
            }
        }

        private void OnExportSelected(object sender, RoutedEventArgs e) => Export(all: false);

        private void OnExportAll(object sender, RoutedEventArgs e) => Export(all: true);

        private void Export(bool all)
        {
            string name = all || _viewModel.Selected is null ? "thu-vien-cua" : _viewModel.Selected.Name;
            var dialog = new SaveFileDialog
            {
                Filter = Filter,
                Title = all ? "Xuất toàn bộ thư viện cửa" : "Xuất model đang chọn",
                FileName = Services.DoorLibraryStore.SafeFileName(name) + ".json",
            };
            if (dialog.ShowDialog(this) == true)
            {
                _viewModel.ExportTo(dialog.FileName, all);
            }
        }
    }
}
