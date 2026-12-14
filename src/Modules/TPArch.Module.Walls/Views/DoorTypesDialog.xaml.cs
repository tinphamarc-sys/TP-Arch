using System.Collections.Generic;
using System.Windows;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Bảng Mã cửa (spec docs/specs/walls/door-codes.md). Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/> + <see cref="DoorTypesDialogViewModel.Removals"/>.</summary>
    public partial class DoorTypesDialog : Window
    {
        private readonly DoorTypesDialogViewModel _viewModel;

        public DoorTypesDialog(DoorTypesDialogViewModel viewModel)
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

        public List<DoorType>? Result { get; private set; }

        /// <summary>Mở bảng "Thông tin cửa" (dùng lại của lúc đặt cửa) cho kiểu đang chọn.</summary>
        private void OnEditParams(object sender, RoutedEventArgs e)
        {
            DoorTypeRowViewModel? row = _viewModel.Selected;
            if (row is null)
            {
                return;
            }

            var dialog = new OpeningDialog(new OpeningDialogViewModel(_viewModel.Settings, row.Template, isEdit: true)) { Owner = this };
            if (dialog.ShowDialog() == true && dialog.Result != null)
            {
                row.SetTemplate(dialog.Result);
            }
        }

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
