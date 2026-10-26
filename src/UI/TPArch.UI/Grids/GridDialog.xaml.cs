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
