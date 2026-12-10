using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TPArch.UI.QuickPanel
{
    /// <summary>Ô Cấu tạo của mini panel cửa (DataContext = <see cref="DoorBuildEditor"/>): Enter / rời ô → ghi; Enter trả focus về bản vẽ như các ô khác của panel.</summary>
    public partial class DoorBuildBox : UserControl
    {
        public DoorBuildBox()
        {
            InitializeComponent();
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
