using System.Collections.Generic;
using System.Windows;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Bảng kịch bản bản vẽ. Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/>.</summary>
    public partial class ViewTemplatesDialog : Window
    {
        private readonly ViewTemplatesDialogViewModel _viewModel;

        public ViewTemplatesDialog(ViewTemplatesDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public List<ViewTemplate>? Result { get; private set; }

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
