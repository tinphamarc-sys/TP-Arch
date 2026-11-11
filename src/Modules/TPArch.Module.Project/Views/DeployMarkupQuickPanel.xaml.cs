using System;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel ký hiệu mặt bằng gốc (V4). Rời ô = áp (bảng nhỏ không lấy focus); chọn xong → trả focus về bản vẽ.</summary>
    public partial class DeployMarkupQuickPanel : UserControl
    {
        private readonly DeployMarkupQuickViewModel _viewModel;

        public DeployMarkupQuickPanel(DeployMarkupQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnOffsetLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitOffsetCommand.Execute(null);

        private void OnRadiusLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitRadiusCommand.Execute(null);

        private void OnDetailLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitDetailCommand.Execute(null);

        private void OnCalloutNameLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitCalloutNameCommand.Execute(null);

        private void OnSheetLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitSheetCommand.Execute(null);

        private void OnWidthLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitWidthCommand.Execute(null);

        private void OnLinetypeScaleLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitLinetypeScaleCommand.Execute(null);
    }
}
