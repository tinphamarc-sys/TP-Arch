using System;
using System.Windows.Controls;
using TPArch.Module.Sheets.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Sheets.Views
{
    /// <summary>Mini panel khung bản vẽ (B6b). Chọn xong → trả focus về bản vẽ.</summary>
    public partial class SheetQuickPanel : UserControl
    {
        public SheetQuickPanel(SheetQuickViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
