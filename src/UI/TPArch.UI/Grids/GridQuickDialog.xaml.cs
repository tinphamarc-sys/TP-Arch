using System.Windows;
using TPArch.Core.Grids;

namespace TPArch.UI.Grids
{
    /// <summary>Bảng vẽ lưới gọn (V4). Mở bằng Application.ShowModalWindow; lưới (toạ độ lưới, gốc = giao trục đầu) ở <see cref="Result"/>.</summary>
    public partial class GridQuickDialog : Window
    {
        private readonly GridQuickViewModel _viewModel;

        public GridQuickDialog(GridQuickViewModel viewModel)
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
