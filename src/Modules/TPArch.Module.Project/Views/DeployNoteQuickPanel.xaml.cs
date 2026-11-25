using System;
using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Views
{
    /// <summary>Mini panel ghi chú vật liệu (25/11). Rời ô = áp (bảng nhỏ không lấy focus); chọn xong → trả focus về bản vẽ.</summary>
    public partial class DeployNoteQuickPanel : UserControl
    {
        private readonly DeployNoteQuickViewModel _viewModel;

        public DeployNoteQuickPanel(DeployNoteQuickViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();

        private void OnTextLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitTextCommand.Execute(null);
    }
}
