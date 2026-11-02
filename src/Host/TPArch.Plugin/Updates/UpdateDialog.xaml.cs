using System.Windows;

namespace TPArch.Plugin.Updates
{
    /// <summary>Bảng có bản mới. Mở bằng Application.ShowModalWindow (lệnh TPA_UPDATE); ViewModel báo đóng qua RequestClose.</summary>
    public partial class UpdateDialog : Window
    {
        internal UpdateDialog(UpdateDialogViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            viewModel.RequestClose += (sender, args) => Close();
        }
    }
}
