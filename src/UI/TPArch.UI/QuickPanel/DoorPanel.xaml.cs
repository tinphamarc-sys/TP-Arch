using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Mini panel cửa dùng chung (11/12) — một bố cục cho cửa tool vẽ trong file, cửa xref ở file tổng, ô cửa nền đối tác (<see cref="DoorPanelModel"/>). Ô số: Enter / rời ô → đẩy
    /// giá trị vào ViewModel (áp ngay); chọn xong → trả focus về bản vẽ.
    /// </summary>
    public partial class DoorPanel : UserControl
    {
        public DoorPanel(DoorPanelModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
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

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
