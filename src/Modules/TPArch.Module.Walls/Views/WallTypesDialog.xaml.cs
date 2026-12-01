using System.Collections.Generic;
using System.Windows;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Bảng kiểu tường. Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/>.</summary>
    public partial class WallTypesDialog : Window
    {
        private readonly WallTypesDialogViewModel _viewModel;

        public WallTypesDialog(WallTypesDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        /// <summary>Kiểu đang chọn (kiểu của đối tượng vừa bấm trên mini panel) luôn hiện trong danh sách, không phải cuộn tìm.</summary>
        private void OnListLoaded(object sender, RoutedEventArgs e)
        {
            if (TypeList.SelectedItem != null)
            {
                TypeList.ScrollIntoView(TypeList.SelectedItem);
            }
        }

        public List<WallType>? Result { get; private set; }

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
