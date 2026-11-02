using System.Windows;
using TPArch.Module.Settings.ViewModels;

namespace TPArch.Module.Settings.Views
{
    /// <summary>Bảng Loại cửa. Mở bằng Application.ShowModalWindow (lệnh TPA_DOOR_CATEGORIES); Lưu → kiểm tra hợp lệ rồi DialogResult = true.</summary>
    public partial class DoorCategoriesDialog : Window
    {
        private readonly DoorCategoriesViewModel _viewModel;

        public DoorCategoriesDialog(DoorCategoriesViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            if (_viewModel.Validate())
            {
                DialogResult = true;
            }
        }
    }
}
