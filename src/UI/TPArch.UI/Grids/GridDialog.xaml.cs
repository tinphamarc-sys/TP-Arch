using System.Windows;
using TPArch.Core.Grids;

namespace TPArch.UI.Grids
{
    /// <summary>Form "Vẽ lưới trục mặt bằng". Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/>.</summary>
    public partial class GridDialog : Window
    {
        private readonly GridDialogViewModel _viewModel;

        public GridDialog(GridDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public AxisGrid? Result { get; private set; }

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
