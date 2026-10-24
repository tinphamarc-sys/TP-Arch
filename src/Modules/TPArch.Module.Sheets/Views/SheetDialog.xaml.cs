using System.Windows;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.ViewModels;

namespace TPArch.Module.Sheets.Views
{
    /// <summary>Bảng khung bản vẽ. Mở bằng Application.ShowModalWindow; kết quả ở <see cref="Result"/>.</summary>
    public partial class SheetDialog : Window
    {
        private readonly SheetDialogViewModel _viewModel;

        public SheetDialog(SheetDialogViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            Loaded += (sender, args) =>
            {
                NameBox.Focus();
                NameBox.SelectAll();
            };
        }

        public SheetFrame? Result { get; private set; }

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
