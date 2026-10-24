using System.Collections.Generic;
using System.Windows;
using TPArch.Core.Components;
using TPArch.Module.Components.ViewModels;

namespace TPArch.Module.Components.Views
{
    /// <summary>Bảng kiểu dầm. Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/>.</summary>
    public partial class BeamTypesDialog : Window
    {
        private readonly BeamTypesDialogViewModel _viewModel;

        public BeamTypesDialog(BeamTypesDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public List<BeamType>? Result { get; private set; }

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
