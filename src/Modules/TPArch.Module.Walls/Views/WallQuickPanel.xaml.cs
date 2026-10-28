using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Mini panel tường. Chọn xong một ô → trả focus về bản vẽ (phím tắt, gõ chiều dài tiếp tục chạy).</summary>
    public partial class WallQuickPanel : UserControl
    {
        private readonly WallQuickViewModel _viewModel;

        public WallQuickPanel(WallQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnDropDownClosed(object sender, System.EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnOffsetLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitOffsetCommand.Execute(null);

        private void OnShellLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitShellCommand.Execute(null);

        private void OnHeightLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (!_viewModel.HeightByLevel)
            {
                _viewModel.CommitHeightCommand.Execute(null);
            }
        }
    }
}
