using System.Collections.Generic;
using System.Windows;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Bảng tick nhóm của template dự án (V5). Mở bằng Application.ShowModalWindow; các nhóm đã tick ở <see cref="Result"/>.</summary>
    public partial class TemplateGroupsDialog : Window
    {
        private readonly TemplateGroupsViewModel _viewModel;

        public TemplateGroupsDialog(TemplateGroupsViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public IReadOnlyList<string>? Result { get; private set; }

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
