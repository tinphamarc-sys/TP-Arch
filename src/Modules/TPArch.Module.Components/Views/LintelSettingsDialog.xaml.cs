using System.Windows;
using TPArch.Core.Components;
using TPArch.Module.Components.ViewModels;

namespace TPArch.Module.Components.Views
{
    /// <summary>Bảng thiết lập lanh tô. Kết quả ở <see cref="Result"/>.</summary>
    public partial class LintelSettingsDialog : Window
    {
        private readonly LintelSettingsViewModel _viewModel;

        public LintelSettingsDialog(LintelSettingsViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public LintelSettings? Result { get; private set; }

        private void OnOk(object sender, RoutedEventArgs e)
        {
            Result = _viewModel.TryBuild();
            if (Result != null)
            {
                DialogResult = true;
            }
        }
    }
}
