using System;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Components.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Components.Views
{
    /// <summary>Mini panel dầm. Chọn xong một ô → trả focus về bản vẽ.</summary>
    public partial class BeamQuickPanel : UserControl
    {
        private readonly BeamQuickViewModel _viewModel;

        public BeamQuickPanel(BeamQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnOffsetLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitOffsetCommand.Execute(null);

        private void OnLengthLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitLengthCommand.Execute(null);
    }
}
