using System.Windows.Controls;
using System.Windows.Input;
using TPArch.Module.Sheets.ViewModels;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Sheets.Views
{
    public partial class SheetArrangePanel : UserControl
    {
        private readonly SheetArrangeViewModel _viewModel;

        public SheetArrangePanel(SheetArrangeViewModel viewModel)
        {
            _viewModel = viewModel;
            DataContext = viewModel;
            InitializeComponent();
        }

        private void OnGapLostFocus(object sender, KeyboardFocusChangedEventArgs e) => _viewModel.CommitGapCommand.Execute(null);

        /// <summary>Enter: lưu số rồi trả phím về bản vẽ (Esc / Space / gõ lệnh như thường — quy tắc 20).</summary>
        private void OnGapKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                _viewModel.CommitGapCommand.Execute(null);
                e.Handled = true;
                QuickPanelWindow.FocusDrawing();
            }
        }
    }
}
