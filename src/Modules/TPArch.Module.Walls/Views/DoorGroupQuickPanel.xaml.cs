using System;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Walls.Views
{
    /// <summary>Mini panel Nhóm cửa. Chọn / gõ xong một ô → trả focus về bản vẽ (lệnh đang chờ bấm cửa).</summary>
    public partial class DoorGroupQuickPanel : UserControl
    {
        private readonly DoorGroupQuickViewModel _viewModel;

        public DoorGroupQuickPanel(DoorGroupQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnSizeLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitSizeCommand.Execute(null);

        private void OnCodeLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitCodeCommand.Execute(null);
    }
}
