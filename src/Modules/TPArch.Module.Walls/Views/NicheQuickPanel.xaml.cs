using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Mini panel hốc tường. Rời ô số = áp như Enter; bấm chip → trả focus về bản vẽ.</summary>
    public partial class NicheQuickPanel : UserControl
    {
        private readonly NicheQuickViewModel _viewModel;

        public NicheQuickPanel(NicheQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnWidthLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitWidthCommand.Execute(null);

        private void OnDepthLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitDepthCommand.Execute(null);

        private void OnSillLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitSillCommand.Execute(null);

        private void OnHeightLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitHeightCommand.Execute(null);

        private void OnTopLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitTopCommand.Execute(null);

        private void OnNameLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitNameCommand.Execute(null);
    }
}
