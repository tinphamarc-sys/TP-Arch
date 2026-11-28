using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel cấu kiện (C1c). Ô số / ô lớp: Enter / rời ô → đẩy giá trị vào ViewModel (áp ngay), trả focus về bản vẽ.</summary>
    public partial class DeployPartQuickPanel : UserControl
    {
        private readonly DeployPartQuickViewModel _viewModel;

        public DeployPartQuickPanel(DeployPartQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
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

        /// <summary>Ô của một lớp sàn: chỉ gửi danh sách lớp khi chữ thật sự đổi.</summary>
        private bool PushLayer(object sender)
        {
            if (!(sender is TextBox box) || !(box.DataContext is DeployPartLayerRow row))
            {
                return false;
            }

            string before = row.Name + "\n" + row.Thickness;
            Push(sender);
            return before != row.Name + "\n" + row.Thickness;
        }

        private void OnLayerCommit(object sender, RoutedEventArgs e)
        {
            if (PushLayer(sender))
            {
                _viewModel.CommitLayers();
            }
        }

        private void OnLayerKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (PushLayer(sender))
                {
                    _viewModel.CommitLayers();
                }

                e.Handled = true;
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
