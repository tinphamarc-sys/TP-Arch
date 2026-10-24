using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Components.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Components.Views
{
    /// <summary>Mini panel sàn. Chọn xong một ô → trả focus về bản vẽ.</summary>
    public partial class SlabQuickPanel : UserControl
    {
        private readonly SlabQuickViewModel _viewModel;

        public SlabQuickPanel(SlabQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnTopLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (!_viewModel.TopByLevel)
            {
                _viewModel.CommitTopCommand.Execute(null);
            }
        }
    }
}
