using System;
using System.Windows;
using TPArch.Module.Settings.ViewModels;

namespace TPArch.Module.Settings.Views
{
    /// <summary>Bảng Ký hiệu tag. Mở bằng Application.ShowModalWindow (lệnh TPA_TAG_SYMBOLS); OK → DialogResult = true.</summary>
    public partial class TagSymbolsDialog : Window
    {
        private readonly TagSymbolsDialogViewModel _viewModel;

        public TagSymbolsDialog(TagSymbolsDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            viewModel.CloseRequested += OnCloseRequested;
            Closed += (sender, args) => viewModel.CloseRequested -= OnCloseRequested;
        }

        private void OnCloseRequested(object? sender, EventArgs e) => DialogResult = false;

        private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
