using System;
using System.Windows.Controls;
using System.Windows.Input;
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

        private void OnGapLostFocus(object sender, KeyboardFocusChangedEventArgs e) => ((SheetQuickViewModel)DataContext).Arrange.CommitGapCommand.Execute(null);

        /// <summary>Enter: lưu khoảng (hàng xếp lại) rồi trả phím về bản vẽ.</summary>
        private void OnGapKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ((SheetQuickViewModel)DataContext).Arrange.CommitGapCommand.Execute(null);
                e.Handled = true;
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
