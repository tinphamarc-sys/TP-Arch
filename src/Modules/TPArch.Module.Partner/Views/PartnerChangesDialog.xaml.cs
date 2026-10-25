using System;
using System.Windows;
using TPArch.Module.Partner.ViewModels;

namespace TPArch.Module.Partner.Views
{
    /// <summary>Bảng thay đổi của đối tác. Mở bằng Application.ShowModalWindow; đóng khi ViewModel đặt hành động (áp / zoom).</summary>
    public partial class PartnerChangesDialog : Window
    {
        public PartnerChangesDialog(PartnerChangesViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            viewModel.CloseRequested += OnCloseRequested;
            Closed += (sender, args) => viewModel.CloseRequested -= OnCloseRequested;
        }

        private void OnCloseRequested(object? sender, EventArgs e) => DialogResult = true;
    }
}
