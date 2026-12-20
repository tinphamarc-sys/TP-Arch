using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Interior.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Interior.Views
{
    /// <summary>Mini panel chỉ trần. Rời ô = áp như Enter; bấm nút gạt → trả focus về bản vẽ.</summary>
    public partial class MoldingQuickPanel : UserControl
    {
        private readonly MoldingQuickViewModel _viewModel;

        public MoldingQuickPanel(MoldingQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnPicked(object sender, RoutedEventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnWidthLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitWidthCommand.Execute(null);

        private void OnHeightLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitHeightCommand.Execute(null);

        private void OnCosLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitCosCommand.Execute(null);

        private void OnSupplierLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitSupplierCommand.Execute(null);

        private void OnPriceLost(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitPriceCommand.Execute(null);
    }
}
