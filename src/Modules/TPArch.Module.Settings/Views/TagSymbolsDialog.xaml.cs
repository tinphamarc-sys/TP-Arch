using System.Windows;
using TPArch.Module.Settings.ViewModels;

namespace TPArch.Module.Settings.Views
{
    /// <summary>Bảng Ký hiệu tag. Mở bằng Application.ShowModalWindow (lệnh TPA_TAG_SYMBOLS); OK → DialogResult = true.</summary>
    public partial class TagSymbolsDialog : Window
    {
        public TagSymbolsDialog(TagSymbolsDialogViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
