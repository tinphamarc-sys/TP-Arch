using System;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel trục cos (V4). Rời ô = áp (bảng nhỏ không lấy focus); chọn mẫu xong → trả focus về bản vẽ.</summary>
    public partial class LevelAxisQuickPanel : UserControl
    {
        private readonly LevelAxisQuickViewModel _viewModel;

        public LevelAxisQuickPanel(LevelAxisQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnNameLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitNameCommand.Execute(null);

        private void OnCosLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitCosCommand.Execute(null);

        /// <summary>Ô Tỷ lệ (13/12): rời ô hoặc chọn trong danh sách = áp (như ô Tỷ lệ của lưới).</summary>
        private void OnScaleLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitScaleCommand.Execute(null);

        private void OnScaleDropDownClosed(object sender, EventArgs e) => _viewModel.CommitScaleCommand.Execute(null);
    }
}
