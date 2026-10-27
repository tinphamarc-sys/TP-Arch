using System.Windows;
using TPArch.Core.Grids;

namespace TPArch.UI.Grids
{
    /// <summary>Bảng lưới trục v2. Mở bằng Application.ShowModalWindow; kết quả (lưới chung, toạ độ lưới) ở <see cref="Result"/>.</summary>
    public partial class GridDialog : Window
    {
        private readonly GridDialogViewModel _viewModel;

        public GridDialog(GridDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public GridSystem? Result { get; private set; }

        /// <summary>Người dùng bấm "＋ Thêm từ nét CAD…": bảng đóng, lệnh chọn nét rồi mở lại bảng với <see cref="Draft"/> + hệ trục mới (G8).</summary>
        public bool PickCurvesRequested { get; private set; }

        /// <summary>Lưới đang sửa lúc bấm "＋ Thêm từ nét CAD…".</summary>
        public GridSystem? Draft { get; private set; }

        private void OnOk(object sender, RoutedEventArgs e)
        {
            Result = _viewModel.TryBuild();
            if (Result != null)
            {
                DialogResult = true;
            }
        }

        private void OnPickCurves(object sender, RoutedEventArgs e)
        {
            Draft = _viewModel.TakeDraft();
            if (Draft != null)
            {
                PickCurvesRequested = true;
                DialogResult = false;
            }
        }
    }
}
