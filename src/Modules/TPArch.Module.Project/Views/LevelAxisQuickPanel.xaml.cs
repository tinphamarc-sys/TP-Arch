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
    }
}
