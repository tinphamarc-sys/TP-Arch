using System.Collections.Generic;
using System.Windows;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Views
{
    /// <summary>Bảng Vẽ cao độ gọn (13/12). Mở bằng Application.ShowModalWindow; các tầng (dưới → trên) ở <see cref="Result"/>.</summary>
    public partial class LevelQuickDialog : Window
    {
        private readonly LevelQuickViewModel _viewModel;

        public LevelQuickDialog(LevelQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public List<BuildingLevel>? Result { get; private set; }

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
