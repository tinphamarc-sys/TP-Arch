using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Components.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Components.Views
{
    /// <summary>Mini panel cột. Chọn xong một ô → trả focus về bản vẽ (đang rê cột thì rê tiếp được ngay).</summary>
    public partial class ColumnQuickPanel : UserControl
    {
        private readonly ColumnQuickViewModel _viewModel;

        public ColumnQuickPanel(ColumnQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnAngleLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitAngleCommand.Execute(null);

        private void OnHeightLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (!_viewModel.HeightByLevel)
            {
                _viewModel.CommitHeightCommand.Execute(null);
            }
        }
    }
}
