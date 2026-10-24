using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.Views
{
    /// <summary>Mini panel đồ nội thất. Chọn xong → trả focus về bản vẽ (đang rê đồ thì rê tiếp).</summary>
    public partial class FurnitureQuickPanel : UserControl
    {
        private readonly FurnitureQuickViewModel _viewModel;

        public FurnitureQuickPanel(FurnitureQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnSizeLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitSizeCommand.Execute(null);
    }
}
