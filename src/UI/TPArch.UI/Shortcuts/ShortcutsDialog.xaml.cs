using System.Windows;

namespace TPArch.UI.Shortcuts
{
    /// <summary>Bảng Phím tắt. Mở bằng Application.ShowModalWindow; Lưu → DialogResult = true, kết quả = <see cref="ShortcutsViewModel.Build"/>.</summary>
    public partial class ShortcutsDialog : Window
    {
        public ShortcutsDialog(ShortcutsViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            if (DataContext is ShortcutsViewModel vm && vm.CanSave)
            {
                DialogResult = true;
            }
        }
    }
}
