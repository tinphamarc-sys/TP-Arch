using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Bảng nhỏ "Khung nhìn": nối hình có số (<c>DimFigure</c>) và các ô gõ với <see cref="ViewQuickViewModel"/>.</summary>
    public partial class ViewQuickPanel : UserControl
    {
        public ViewQuickPanel(ViewQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            FigureBox.NumberChanged += viewModel.SetNumber;
            FigureBox.LabelChanged += viewModel.SetLabel;
            FigureBox.Entered += (sender, args) => QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Đang gõ dở trên hình → trả chữ cũ, true (Esc lần đầu không đóng bảng).</summary>
        public bool CancelTyping() => FigureBox.CancelTyping();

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
