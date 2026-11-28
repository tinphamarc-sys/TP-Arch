using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel cửa nền đối tác (đợt 2b). Ô số: Enter / rời ô → đẩy giá trị vào ViewModel (áp ngay), trả focus về bản vẽ.</summary>
    public partial class PartnerOpeningQuickPanel : UserControl
    {
        public PartnerOpeningQuickPanel(PartnerOpeningQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private static void Push(object sender) => (sender as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

        private void OnCommit(object sender, RoutedEventArgs e) => Push(sender);

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                Push(sender);
                e.Handled = true;
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
