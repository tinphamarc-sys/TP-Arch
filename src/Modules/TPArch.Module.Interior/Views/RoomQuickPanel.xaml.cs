using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.Views
{
    /// <summary>Mini panel phòng. Ô chữ: chọn trong danh sách / Enter / rời ô → đẩy giá trị vào ViewModel (áp ngay), trả focus về bản vẽ.</summary>
    public partial class RoomQuickPanel : UserControl
    {
        public RoomQuickPanel(RoomQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private static void Push(object sender)
        {
            if (sender is ComboBox combo)
            {
                combo.GetBindingExpression(ComboBox.TextProperty)?.UpdateSource();
            }
            else if (sender is TextBox box)
            {
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            }
        }

        private void OnCommit(object sender, RoutedEventArgs e) => Push(sender);

        /// <summary>Chọn một mục trong danh sách: chữ của ô cập nhật sau sự kiện này → đẩy giá trị ở lượt kế tiếp.</summary>
        private void OnPicked(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ComboBox combo)
            {
                Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    Push(combo);
                    QuickPanelWindow.FocusDrawing();
                }));
            }
        }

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
